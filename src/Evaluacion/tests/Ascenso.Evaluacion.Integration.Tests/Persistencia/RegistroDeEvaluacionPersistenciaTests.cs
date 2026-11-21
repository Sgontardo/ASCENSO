using System.Text.Json;
using Ascenso.Evaluacion.Application.Abstracciones;
using Ascenso.Evaluacion.Application.MisEvaluaciones;
using Ascenso.Evaluacion.Application.MisEvaluaciones.Declarar;
using Ascenso.Evaluacion.Application.MisEvaluaciones.Registrar;
using Ascenso.Evaluacion.Domain.Ciclos;
using Ascenso.Evaluacion.Domain.Comun;
using Ascenso.Evaluacion.Domain.Evaluaciones;
using Ascenso.Evaluacion.Infrastructure.Contexto;
using Ascenso.Evaluacion.Infrastructure.Persistencia;
using Ascenso.Evaluacion.Integration.Tests.Apoyo;
using MediatR;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Npgsql;

namespace Ascenso.Evaluacion.Integration.Tests.Persistencia;

using Evaluacion = Ascenso.Evaluacion.Domain.Evaluaciones.Evaluacion;

/// <summary>
/// HU-18 contra PostgreSQL real: notas, puntaje y fechas (FA-1, CA-18.1, RD-65), bloqueos FOR UPDATE de la evaluación
/// y FOR SHARE del ciclo (RD-70, decisiones 58 y 59), reloj en microsegundos (decisión 60), lectura de notas solo del
/// dueño (RD-69) y bitácora del envío sin notas (RN-03, RN-08).
/// </summary>
[Collection(ColeccionBaseDeDatos.Nombre)]
public class RegistroDeEvaluacionPersistenciaTests
{
    private static readonly DateTimeOffset Apertura = new(2026, 11, 10, 8, 0, 0, TimeSpan.Zero);
    private readonly BaseDeDatosFixture _bd;

    public RegistroDeEvaluacionPersistenciaTests(BaseDeDatosFixture bd) => _bd = bd;

    private sealed record Escenario(
        ServiceProvider Servicios, ProgramaId Programa, CicloId Ciclo, UsuarioId Evaluador, CriterioId Merito)
        : IAsyncDisposable
    {
        public ValueTask DisposeAsync() => Servicios.DisposeAsync();
    }

    /// <summary>Ciclo con la revisión abierta y una rúbrica de un criterio (Mérito, peso 100, rango 0–10).</summary>
    private async Task<Escenario> Preparar()
    {
        var programa = ProgramaId.Nuevo();
        var ciclo = _bd.Ciclo(programa, Apertura);
        var servicios = _bd.CrearServicios();
        CriterioId merito;
        await using (var alcance = servicios.ComoCoordinador(programa))
        {
            var ahora = DateTimeOffset.UtcNow;
            var cicloDeEvaluacion = CicloDeEvaluacion.Abrir(ciclo, programa, Apertura);
            cicloDeEvaluacion.GuardarRubrica(new DefinicionDeRubrica(
                new[] { new DefinicionDeCriterio("Mérito", "Promedio", 100m, 0m, 10m) }, 20m, null), ahora);
            cicloDeEvaluacion.RegistrarAsignacion(FechaLimite.Crear(ahora.AddDays(15), ahora).Valor, ahora);
            merito = cicloDeEvaluacion.Rubrica.Criterios[0].Id;
            alcance.ServiceProvider.GetRequiredService<ICicloDeEvaluacionRepository>().Agregar(cicloDeEvaluacion);
            await Confirmar(alcance.ServiceProvider);
        }

        return new Escenario(servicios, programa, ciclo, UsuarioId.Nuevo(), merito);
    }

    private static async Task Confirmar(IServiceProvider sp)
    {
        var unidad = sp.GetRequiredService<IUnidadDeTrabajo>();
        await using var transaccion = await unidad.IniciarTransaccionAsync();
        await unidad.ConfirmarAsync();
        await transaccion.CompletarAsync();
    }

    /// <summary>Una evaluación Asignada al evaluador, con la declaración sin conflicto ya registrada.</summary>
    private async Task<Evaluacion> Declarada(Escenario e, UsuarioId? evaluador = null)
    {
        var postulacion = _bd.Postulaciones.Registrar(e.Ciclo, e.Programa);
        var ahora = DateTimeOffset.UtcNow;
        var evaluacion = Evaluacion.Asignar(e.Ciclo, e.Programa, postulacion.PostulacionId, postulacion.PostulanteId,
            evaluador ?? e.Evaluador, FechaLimite.Crear(ahora.AddDays(15), ahora).Valor, ahora);
        await using (var alcance = e.Servicios.ComoCoordinador(e.Programa))
        {
            alcance.ServiceProvider.GetRequiredService<IEvaluacionRepository>().Agregar(evaluacion);
            await Confirmar(alcance.ServiceProvider);
        }

        (await Enviar(e, new DeclararSinConflicto(evaluacion.Id.Valor), evaluador)).EsExito.Should().BeTrue();
        return evaluacion;
    }

    private static async Task<TRespuesta> Enviar<TRespuesta>(
        Escenario e, IRequest<TRespuesta> comando, UsuarioId? como = null)
    {
        await using var alcance = e.Servicios.ComoEvaluador(como ?? e.Evaluador);
        return await alcance.ServiceProvider.GetRequiredService<ISender>().Send(comando);
    }

    private static async Task<Evaluacion> Recargar(Escenario e, EvaluacionId id)
    {
        await using var alcance = e.Servicios.CreateAsyncScope();
        return (await alcance.ServiceProvider.GetRequiredService<IEvaluacionRepository>().ObtenerPorId(id))!;
    }

    private static async Task<List<RegistroDeBitacora>> BitacoraDe(Escenario e)
    {
        await using var alcance = e.Servicios.CreateAsyncScope();
        return await alcance.ServiceProvider.GetRequiredService<EvaluacionDbContext>()
            .Bitacora.AsNoTracking().Where(b => b.ProgramaId == e.Programa.Valor).OrderBy(b => b.Id).ToListAsync();
    }

    private NotaSolicitada[] Nota(Escenario e, decimal? puntuacion, string? comentario) =>
        new[] { new NotaSolicitada(e.Merito.Valor, puntuacion, comentario) };

    // ── 4.2 Persistencia de notas, puntaje y fechas ──

    [Fact]
    public async Task FA_1_ElBorrador_SeGuardaYSeRecupera_YUnGuardadoNuevoLoReemplaza()
    {
        await using var e = await Preparar();
        var evaluacion = await Declarada(e);

        (await Enviar(e, new GuardarBorradorDeEvaluacion(evaluacion.Id.Valor, Nota(e, 7m, null)))).EsExito.Should().BeTrue();
        var primero = await Recargar(e, evaluacion.Id);
        primero.Estado.Should().Be(EstadoEvaluacion.EnBorrador);
        primero.Notas.Should().ContainSingle().Which.Should().Be(new NotaDeCriterio(e.Merito, 7m, null));

        (await Enviar(e, new GuardarBorradorDeEvaluacion(evaluacion.Id.Valor, Nota(e, null, "Revisar el ensayo"))))
            .EsExito.Should().BeTrue();
        var segundo = await Recargar(e, evaluacion.Id);
        segundo.Notas.Should().ContainSingle().Which.Comentario!.Texto.Should().Be("Revisar el ensayo");
        segundo.Notas.Single().Puntuacion.Should().BeNull();
        segundo.BorradorGuardadoEn.Should().BeAfter(primero.BorradorGuardadoEn!.Value);
    }

    [Fact]
    public async Task CA_18_1_ElEnvio_GuardaNotasPuntajeYFecha()
    {
        await using var e = await Preparar();
        var evaluacion = await Declarada(e);

        var resultado = await Enviar(e, new EnviarEvaluacion(evaluacion.Id.Valor, Nota(e, 7.6m, "Buen promedio")));

        resultado.EsExito.Should().BeTrue();
        var recargada = await Recargar(e, evaluacion.Id);
        recargada.Estado.Should().Be(EstadoEvaluacion.Enviada);
        recargada.Puntaje!.Valor.Should().Be(76.00m);
        recargada.Notas.Should().ContainSingle().Which.Comentario!.Texto.Should().Be("Buen promedio");
        recargada.EnviadaEn.Should().Be(resultado.Valor.EnviadaEn); // decisión 60: idéntica, sin BeCloseTo
    }

    [Fact]
    public async Task RD_69_NotasDe_NoDevuelveLasNotasDeOtroEvaluador()
    {
        await using var e = await Preparar();
        var evaluacion = await Declarada(e);
        await Enviar(e, new GuardarBorradorDeEvaluacion(evaluacion.Id.Valor, Nota(e, 7m, "x")));

        await using var alcance = e.Servicios.CreateAsyncScope();
        var lectura = alcance.ServiceProvider.GetRequiredService<ILecturaDeEvaluaciones>();

        (await lectura.NotasDe(e.Evaluador, evaluacion.Id))!.Notas.Should().ContainSingle();
        (await lectura.NotasDe(UsuarioId.Nuevo(), evaluacion.Id)).Should().BeNull();
    }

    // ── 4.2 Bloqueos ──

    private async Task<PostgresException> TomarDesdeOtraConexion(string sql)
    {
        await using var conexion = new NpgsqlConnection(_bd.CadenaDeConexion);
        await conexion.OpenAsync();
        await using var transaccion = await conexion.BeginTransactionAsync();
        await using var comando = new NpgsqlCommand(sql, conexion, transaccion);
        var accion = () => comando.ExecuteScalarAsync();
        return (await accion.Should().ThrowAsync<PostgresException>()).Which;
    }

    private async Task TomarDesdeOtraConexionSinError(string sql)
    {
        await using var conexion = new NpgsqlConnection(_bd.CadenaDeConexion);
        await conexion.OpenAsync();
        await using var transaccion = await conexion.BeginTransactionAsync();
        await using var comando = new NpgsqlCommand(sql, conexion, transaccion);
        await comando.ExecuteScalarAsync();
    }

    [Fact]
    public async Task RD_70_ObtenerParaModificar_TomaLaEvaluacionConForUpdate()
    {
        await using var e = await Preparar();
        var evaluacion = await Declarada(e);

        await using var alcance = e.Servicios.ComoEvaluador(e.Evaluador);
        var unidad = alcance.ServiceProvider.GetRequiredService<IUnidadDeTrabajo>();
        await using var transaccion = await unidad.IniciarTransaccionAsync();
        (await alcance.ServiceProvider.GetRequiredService<IEvaluacionRepository>().ObtenerParaModificar(evaluacion.Id))
            .Should().NotBeNull();

        var error = await TomarDesdeOtraConexion(
            $"SELECT 1 FROM evaluacion.evaluacion WHERE id = '{evaluacion.Id.Valor}' FOR UPDATE NOWAIT");
        error.SqlState.Should().Be(PostgresErrorCodes.LockNotAvailable);
        await transaccion.RevertirAsync();
    }

    [Fact]
    public async Task ObtenerConPeriodoBloqueado_TomaElCicloConForShare()
    {
        await using var e = await Preparar();

        await using var alcance = e.Servicios.ComoEvaluador(e.Evaluador);
        var unidad = alcance.ServiceProvider.GetRequiredService<IUnidadDeTrabajo>();
        await using var transaccion = await unidad.IniciarTransaccionAsync();
        (await alcance.ServiceProvider.GetRequiredService<ICicloDeEvaluacionRepository>().ObtenerConPeriodoBloqueado(e.Ciclo))
            .Should().NotBeNull();

        var cierre = await TomarDesdeOtraConexion(
            $"SELECT 1 FROM evaluacion.ciclo_de_evaluacion WHERE ciclo_id = '{e.Ciclo.Valor}' FOR UPDATE NOWAIT");
        cierre.SqlState.Should().Be(PostgresErrorCodes.LockNotAvailable);
        // Otro evaluador sí puede leerlo a la vez (CA-18.6).
        await TomarDesdeOtraConexionSinError(
            $"SELECT 1 FROM evaluacion.ciclo_de_evaluacion WHERE ciclo_id = '{e.Ciclo.Valor}' FOR SHARE NOWAIT");
        await transaccion.RevertirAsync();
    }

    // ── 4.3 Reloj en microsegundos ──

    [Fact]
    public void ElRelojDelSistema_NoTieneFraccionDeMicrosegundo()
    {
        var ahora = new RelojDelSistema().Ahora;

        (ahora.Ticks % 10).Should().Be(0);
        ahora.Offset.Should().Be(TimeSpan.Zero);
        RelojDelSistema.RecortarAMicrosegundos(new DateTimeOffset(638_000_000_000_000_123, TimeSpan.Zero)).Ticks
            .Should().Be(638_000_000_000_000_120);
    }

    [Fact]
    public async Task UnaFechaDelReloj_SeReleeIdenticaDePostgres()
    {
        await using var e = await Preparar();
        var evaluacion = await Declarada(e);

        var resultado = await Enviar(e, new GuardarBorradorDeEvaluacion(evaluacion.Id.Valor, Nota(e, 5m, null)));

        (await Recargar(e, evaluacion.Id)).BorradorGuardadoEn.Should().Be(resultado.Valor.BorradorGuardadoEn);
    }

    // ── 4.4 Bitácora ──

    [Fact]
    public async Task ElEnvio_QuedaEnBitacoraConElPuntaje_SinNotasNiComentarios()
    {
        await using var e = await Preparar();
        var evaluacion = await Declarada(e);
        var antes = (await BitacoraDe(e)).Count;

        (await Enviar(e, new EnviarEvaluacion(evaluacion.Id.Valor, Nota(e, 8m, "Comentario reservado"))))
            .EsExito.Should().BeTrue();

        var registro = (await BitacoraDe(e)).Skip(antes).Should().ContainSingle().Subject;
        registro.Evento.Should().Be(nameof(EvaluacionEnviada));
        registro.ActorId.Should().Be(e.Evaluador.Valor);
        registro.ActorRol.Should().Be("MiembroDelComite");
        registro.Datos.Should().NotContain("Comentario reservado").And.NotContainEquivalentOf("notas");
        using var datos = JsonDocument.Parse(registro.Datos);
        datos.RootElement.GetProperty("puntaje").GetDecimal().Should().Be(80.00m);
        datos.RootElement.GetProperty("postulacionId").GetGuid().Should().Be(evaluacion.PostulacionId.Valor);
        datos.RootElement.GetProperty("evaluadorId").GetGuid().Should().Be(e.Evaluador.Valor);
    }

    [Fact]
    public async Task RD_65_ElBorrador_NoDejaBitacora()
    {
        await using var e = await Preparar();
        var evaluacion = await Declarada(e);
        var antes = (await BitacoraDe(e)).Count;

        (await Enviar(e, new GuardarBorradorDeEvaluacion(evaluacion.Id.Valor, Nota(e, 8m, "x")))).EsExito.Should().BeTrue();

        (await BitacoraDe(e)).Should().HaveCount(antes);
    }

    [Fact]
    public async Task UnEnvioRechazado_NoDejaNada()
    {
        await using var e = await Preparar();
        var evaluacion = await Declarada(e);
        var antes = (await BitacoraDe(e)).Count;

        (await Enviar(e, new EnviarEvaluacion(evaluacion.Id.Valor, Nota(e, 8m, null)))).EsFallo.Should().BeTrue();

        (await BitacoraDe(e)).Should().HaveCount(antes);
        var recargada = await Recargar(e, evaluacion.Id);
        recargada.Estado.Should().Be(EstadoEvaluacion.Asignada);
        recargada.Notas.Should().BeEmpty();
    }
}
