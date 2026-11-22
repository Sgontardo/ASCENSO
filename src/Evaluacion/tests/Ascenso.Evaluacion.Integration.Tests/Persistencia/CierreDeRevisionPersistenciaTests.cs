using System.Text.Json;
using Ascenso.Evaluacion.Application.Abstracciones;
using Ascenso.Evaluacion.Application.MisEvaluaciones;
using Ascenso.Evaluacion.Application.MisEvaluaciones.Declarar;
using Ascenso.Evaluacion.Application.MisEvaluaciones.Registrar;
using Ascenso.Evaluacion.Application.Revision.Cerrar;
using Ascenso.Evaluacion.Domain.Ciclos;
using Ascenso.Evaluacion.Domain.Comites;
using Ascenso.Evaluacion.Domain.Comun;
using Ascenso.Evaluacion.Domain.Evaluaciones;
using Ascenso.Evaluacion.Infrastructure.Contexto;
using Ascenso.Evaluacion.Infrastructure.Mensajeria;
using Ascenso.Evaluacion.Infrastructure.Persistencia;
using Ascenso.Evaluacion.Integration.Tests.Apoyo;
using MediatR;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Npgsql;

namespace Ascenso.Evaluacion.Integration.Tests.Persistencia;

using Evaluacion = Ascenso.Evaluacion.Domain.Evaluaciones.Evaluacion;

/// <summary>
/// HU-19 contra PostgreSQL real: migración Hu19CierreDeRevision, bloqueos FOR UPDATE / FOR SHARE (RD-77),
/// consulta de vencidos (FA-3, RD-78), lectura de revisión, trabajo Hangfire con actor Sistema y bitácora (RN-03).
/// </summary>
[Collection(ColeccionBaseDeDatos.Nombre)]
public class CierreDeRevisionPersistenciaTests
{
    private static readonly DateTimeOffset Apertura = new(2026, 11, 10, 8, 0, 0, TimeSpan.Zero);
    private readonly BaseDeDatosFixture _bd;

    public CierreDeRevisionPersistenciaTests(BaseDeDatosFixture bd) => _bd = bd;

    private sealed record Escenario(
        ServiceProvider Servicios, ProgramaId Programa, CicloId Ciclo, UsuarioId Coordinador,
        UsuarioId Ana, UsuarioId Luis, CriterioId Merito) : IAsyncDisposable
    {
        public ValueTask DisposeAsync() => Servicios.DisposeAsync();
    }

    private static AsyncServiceScope ComoCoordinadorConId(ServiceProvider servicios, ProgramaId programa, UsuarioId coordinador)
    {
        var alcance = servicios.CreateAsyncScope();
        alcance.ServiceProvider.GetRequiredService<ContextoDeEjecucion>()
            .EstablecerUsuario(coordinador, "Coordinador", [programa], tiene2FA: true);
        return alcance;
    }

    private async Task<Escenario> Preparar(DateTimeOffset? fechaLimite = null)
    {
        var programa = ProgramaId.Nuevo();
        var ciclo = _bd.Ciclo(programa, Apertura);
        var servicios = _bd.CrearServicios(s =>
        {
            s.RemoveAll<ICatalogoDeCiclos>();
            s.AddSingleton(_bd.Catalogo);
        });
        var coordinador = UsuarioId.Nuevo();
        var ana = UsuarioId.Nuevo();
        var luis = UsuarioId.Nuevo();
        CriterioId merito;

        await using (var alcance = ComoCoordinadorConId(servicios, programa, coordinador))
        {
            var ahora = DateTimeOffset.UtcNow;
            var comite = ComiteEvaluador.Conformar(programa);
            comite.AgregarMiembro(new MiembroCandidato(ana, "Ana Pérez", TipoDeMiembro.Interno), ahora);
            comite.AgregarMiembro(new MiembroCandidato(luis, "Luis Gómez", TipoDeMiembro.Externo), ahora);
            alcance.ServiceProvider.GetRequiredService<IComiteEvaluadorRepository>().Agregar(comite);

            var cicloDeEvaluacion = CicloDeEvaluacion.Abrir(ciclo, programa, Apertura);
            cicloDeEvaluacion.GuardarRubrica(new DefinicionDeRubrica(
                [new DefinicionDeCriterio("Mérito", "Promedio", 100m, 0m, 10m)], 20m, null), ahora);
            var baseParaLimite = fechaLimite is { } fl && fl <= ahora ? fl.AddDays(-1) : ahora;
            var limite = FechaLimite.Crear(fechaLimite ?? ahora.AddDays(15), baseParaLimite).Valor;
            cicloDeEvaluacion.RegistrarAsignacion(limite, baseParaLimite);
            merito = cicloDeEvaluacion.Rubrica.Criterios[0].Id;

            alcance.ServiceProvider.GetRequiredService<ICicloDeEvaluacionRepository>().Agregar(cicloDeEvaluacion);
            await Confirmar(alcance.ServiceProvider);
        }

        return new Escenario(servicios, programa, ciclo, coordinador, ana, luis, merito);
    }

    private static async Task Confirmar(IServiceProvider sp)
    {
        var unidad = sp.GetRequiredService<IUnidadDeTrabajo>();
        await using var transaccion = await unidad.IniciarTransaccionAsync();
        await unidad.ConfirmarAsync();
        await transaccion.CompletarAsync();
    }

    private async Task<(Evaluacion DeAna, Evaluacion DeLuis)> AsignarPostulacion(Escenario e, bool enviarAmbas = false)
    {
        var postulacion = _bd.Postulaciones.Registrar(e.Ciclo, e.Programa, nombre: "María López");
        var ahora = DateTimeOffset.UtcNow;
        var limite = FechaLimite.Crear(ahora.AddDays(15), ahora).Valor;
        var deAna = Evaluacion.Asignar(e.Ciclo, e.Programa, postulacion.PostulacionId, postulacion.PostulanteId, e.Ana, limite, ahora);
        var deLuis = Evaluacion.Asignar(e.Ciclo, e.Programa, postulacion.PostulacionId, postulacion.PostulanteId, e.Luis, limite, ahora);

        await using (var alcance = ComoCoordinadorConId(e.Servicios, e.Programa, e.Coordinador))
        {
            var repo = alcance.ServiceProvider.GetRequiredService<IEvaluacionRepository>();
            repo.Agregar(deAna);
            repo.Agregar(deLuis);
            await Confirmar(alcance.ServiceProvider);
        }

        if (enviarAmbas)
        {
            await DeclararYEnviar(e, deAna.Id, e.Ana, 8m, "Muy bien");
            await DeclararYEnviar(e, deLuis.Id, e.Luis, 9m, "Excelente");
        }

        return (deAna, deLuis);
    }

    private static async Task DeclararYEnviar(Escenario e, EvaluacionId id, UsuarioId evaluador, decimal nota, string comentario)
    {
        await using (var alcance = e.Servicios.ComoEvaluador(evaluador))
            (await alcance.ServiceProvider.GetRequiredService<ISender>().Send(new DeclararSinConflicto(id.Valor)))
                .EsExito.Should().BeTrue();

        await using (var alcance = e.Servicios.ComoEvaluador(evaluador))
            (await alcance.ServiceProvider.GetRequiredService<ISender>().Send(
                new EnviarEvaluacion(id.Valor, [new NotaSolicitada(e.Merito.Valor, nota, comentario)])))
                .EsExito.Should().BeTrue();
    }

    private async Task<PostgresException> TomarDesdeOtraConexion(string sql)
    {
        await using var conexion = new NpgsqlConnection(_bd.CadenaDeConexion);
        await conexion.OpenAsync();
        await using var transaccion = await conexion.BeginTransactionAsync();
        await using var comando = new NpgsqlCommand(sql, conexion, transaccion);
        var accion = () => comando.ExecuteScalarAsync();
        return (await accion.Should().ThrowAsync<PostgresException>()).Which;
    }

    // ── 4.2 Bloqueos, consulta de vencidos y lectura ──

    [Fact]
    public async Task RD_77_ObtenerParaModificar_BloqueaConForUpdate_EImpideForShareDesdeOtraConexion()
    {
        await using var e = await Preparar();

        await using var alcance = ComoCoordinadorConId(e.Servicios, e.Programa, e.Coordinador);
        var unidad = alcance.ServiceProvider.GetRequiredService<IUnidadDeTrabajo>();
        await using var transaccion = await unidad.IniciarTransaccionAsync();
        (await alcance.ServiceProvider.GetRequiredService<ICicloDeEvaluacionRepository>().ObtenerParaModificar(e.Ciclo))
            .Should().NotBeNull();

        var error = await TomarDesdeOtraConexion(
            $"SELECT 1 FROM evaluacion.ciclo_de_evaluacion WHERE ciclo_id = '{e.Ciclo.Valor}' FOR SHARE NOWAIT");
        error.SqlState.Should().Be(PostgresErrorCodes.LockNotAvailable);
        await transaccion.RevertirAsync();
    }

    [Fact]
    public async Task RD_77_ObtenerConPeriodoBloqueado_ForShare_ImpideForUpdateDesdeOtraConexion()
    {
        await using var e = await Preparar();

        await using var alcance = e.Servicios.ComoEvaluador(e.Ana);
        var unidad = alcance.ServiceProvider.GetRequiredService<IUnidadDeTrabajo>();
        await using var transaccion = await unidad.IniciarTransaccionAsync();
        (await alcance.ServiceProvider.GetRequiredService<ICicloDeEvaluacionRepository>().ObtenerConPeriodoBloqueado(e.Ciclo))
            .Should().NotBeNull();

        var error = await TomarDesdeOtraConexion(
            $"SELECT 1 FROM evaluacion.ciclo_de_evaluacion WHERE ciclo_id = '{e.Ciclo.Valor}' FOR UPDATE NOWAIT");
        error.SqlState.Should().Be(PostgresErrorCodes.LockNotAvailable);
        await transaccion.RevertirAsync();
    }

    [Fact]
    public async Task ConRevisionVencidaSinAlerta_ExcluyeCerradosNoVencidosYYaAlertados()
    {
        var ahora = DateTimeOffset.UtcNow;
        await using var vencido = await Preparar(ahora.AddHours(-2));
        await using var futuro = await Preparar(ahora.AddDays(5));
        await using var yaAlertado = await Preparar(ahora.AddHours(-2));
        await using var cerrado = await Preparar(ahora.AddHours(-2));

        await using (var alcance = ComoCoordinadorConId(yaAlertado.Servicios, yaAlertado.Programa, yaAlertado.Coordinador))
        {
            var repo = alcance.ServiceProvider.GetRequiredService<ICicloDeEvaluacionRepository>();
            var c = (await repo.Obtener(yaAlertado.Ciclo))!;
            c.RegistrarVencimientoDeLaRevision(1, ahora);
            await Confirmar(alcance.ServiceProvider);
        }

        await using (var alcance = ComoCoordinadorConId(cerrado.Servicios, cerrado.Programa, cerrado.Coordinador))
        {
            var repo = alcance.ServiceProvider.GetRequiredService<ICicloDeEvaluacionRepository>();
            var c = (await repo.Obtener(cerrado.Ciclo))!;
            c.CerrarPeriodoDeRevision(AvanceDeRevision.Vacio, cerrado.Coordinador, ahora).EsExito.Should().BeTrue();
            await Confirmar(alcance.ServiceProvider);
        }

        await using (var alcance = vencido.Servicios.CreateAsyncScope())
        {
            var unidad = alcance.ServiceProvider.GetRequiredService<IUnidadDeTrabajo>();
            await using var transaccion = await unidad.IniciarTransaccionAsync();
            var encontrados = await alcance.ServiceProvider.GetRequiredService<ICicloDeEvaluacionRepository>()
                .ConRevisionVencidaSinAlerta(ahora);

            encontrados.Select(c => c.Id).Should().Contain(vencido.Ciclo)
                .And.NotContain(futuro.Ciclo)
                .And.NotContain(yaAlertado.Ciclo)
                .And.NotContain(cerrado.Ciclo);
            await transaccion.RevertirAsync();
        }
    }

    [Fact]
    public async Task LecturaDeRevision_DevuelveEstadosPuntajesYNotasDelCiclo()
    {
        await using var e = await Preparar();
        var (deAna, deLuis) = await AsignarPostulacion(e, enviarAmbas: false);
        await DeclararYEnviar(e, deAna.Id, e.Ana, 8.5m, "Buena postulación");

        await using var alcance = e.Servicios.CreateAsyncScope();
        var filas = await alcance.ServiceProvider.GetRequiredService<ILecturaDeRevision>().EvaluacionesDelCiclo(e.Ciclo);

        filas.Should().HaveCount(2);
        var filaAna = filas.Single(f => f.EvaluacionId == deAna.Id);
        filaAna.Estado.Should().Be(EstadoEvaluacion.Enviada);
        filaAna.Puntaje.Should().Be(85.00m);
        filaAna.Notas.Should().ContainSingle().Which.Should().Be(new NotaEnRevision(e.Merito, 8.5m, "Buena postulación"));

        var filaLuis = filas.Single(f => f.EvaluacionId == deLuis.Id);
        filaLuis.Estado.Should().Be(EstadoEvaluacion.Asignada);
        filaLuis.Puntaje.Should().BeNull();
    }

    // ── 4.3 Trabajo recurrente Hangfire ──

    [Fact]
    public async Task FA_3_TrabajoAlertarRevisionesVencidas_RegistraEventoConActorSistema_YEsIdempotente()
    {
        await using var e = await Preparar(DateTimeOffset.UtcNow.AddHours(-1));
        await AsignarPostulacion(e, enviarAmbas: false);

        var trabajo = new TrabajoAlertarRevisionesVencidas(e.Servicios.GetRequiredService<IServiceScopeFactory>());
        await trabajo.Ejecutar();
        await trabajo.Ejecutar();

        await using var alcance = e.Servicios.CreateAsyncScope();
        var db = alcance.ServiceProvider.GetRequiredService<EvaluacionDbContext>();
        var alertas = await db.Bitacora.AsNoTracking()
            .Where(b => b.ProgramaId == e.Programa.Valor && b.Evento == nameof(FechaLimiteDeRevisionVencida))
            .ToListAsync();

        var alerta = alertas.Should().ContainSingle().Subject;
        alerta.ActorRol.Should().Be("Sistema");
        using var datos = JsonDocument.Parse(alerta.Datos);
        datos.RootElement.GetProperty("pendientes").GetInt32().Should().Be(2);

        var cicloRecargado = await db.Ciclos.AsNoTracking().SingleAsync(c => c.Id == e.Ciclo);
        cicloRecargado.Periodo.EstaAbierto.Should().BeTrue();
        cicloRecargado.VencimientoNotificadoEn.Should().NotBeNull();
    }

    // ── 4.4 Bitácora del cierre ──

    [Fact]
    public async Task RN_03_ElCierre_PersisteEstadoCerradoYDejaBitacoraConCoordinadorYEvaluadores()
    {
        await using var e = await Preparar();
        await AsignarPostulacion(e, enviarAmbas: true);

        await using (var alcance = ComoCoordinadorConId(e.Servicios, e.Programa, e.Coordinador))
        {
            var res = await alcance.ServiceProvider.GetRequiredService<ISender>()
                .Send(new CerrarPeriodoDeRevision(e.Programa.Valor, e.Ciclo.Valor));
            res.EsExito.Should().BeTrue();
        }

        await using var verif = e.Servicios.CreateAsyncScope();
        var db = verif.ServiceProvider.GetRequiredService<EvaluacionDbContext>();
        var ciclo = await db.Ciclos.AsNoTracking().SingleAsync(c => c.Id == e.Ciclo);
        ciclo.Periodo.EstaCerrado.Should().BeTrue();
        ciclo.Periodo.FechaDeCierre.Should().NotBeNull();

        var registro = await db.Bitacora.AsNoTracking()
            .SingleAsync(b => b.ProgramaId == e.Programa.Valor && b.Evento == nameof(PeriodoDeRevisionCerrado));
        registro.ActorId.Should().Be(e.Coordinador.Valor);
        registro.ActorRol.Should().Be("Coordinador");
        using var datos = JsonDocument.Parse(registro.Datos);
        var evaluadores = datos.RootElement.GetProperty("evaluadores").EnumerateArray().Select(x => x.GetGuid()).ToList();
        evaluadores.Should().BeEquivalentTo([e.Ana.Valor, e.Luis.Valor]);
    }

    [Fact]
    public async Task RN_03_CierreRechazado_NoDejaRegistroEnBitacora()
    {
        await using var e = await Preparar();
        await AsignarPostulacion(e, enviarAmbas: false);

        await using (var alcance = ComoCoordinadorConId(e.Servicios, e.Programa, e.Coordinador))
        {
            var res = await alcance.ServiceProvider.GetRequiredService<ISender>()
                .Send(new CerrarPeriodoDeRevision(e.Programa.Valor, e.Ciclo.Valor));
            res.EsFallo.Should().BeTrue();
        }

        await using var verif = e.Servicios.CreateAsyncScope();
        var db = verif.ServiceProvider.GetRequiredService<EvaluacionDbContext>();
        var hayCierre = await db.Bitacora.AsNoTracking()
            .AnyAsync(b => b.ProgramaId == e.Programa.Valor && b.Evento == nameof(PeriodoDeRevisionCerrado));
        hayCierre.Should().BeFalse();
    }
}
