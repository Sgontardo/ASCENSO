using System.Text.Json;
using Ascenso.Evaluacion.Application.Abstracciones;
using Ascenso.Evaluacion.Application.MisEvaluaciones;
using Ascenso.Evaluacion.Application.MisEvaluaciones.Declarar;
using Ascenso.Evaluacion.Domain.Ciclos;
using Ascenso.Evaluacion.Domain.Comun;
using Ascenso.Evaluacion.Domain.Evaluaciones;
using Ascenso.Evaluacion.Infrastructure.Persistencia;
using Ascenso.Evaluacion.Integration.Tests.Apoyo;
using MediatR;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Npgsql;

namespace Ascenso.Evaluacion.Integration.Tests.Persistencia;

using Evaluacion = Ascenso.Evaluacion.Domain.Evaluaciones.Evaluacion;

/// <summary>
/// HU-17 contra PostgreSQL real: persistencia de la declaración, bandeja del evaluador (RD-60), exclusión futura
/// (CA-17.5), bitácora de las declaraciones (CA-17.2, CA-17.3, RD-61) e inmutabilidad (CA-17.6).
/// </summary>
[Collection(ColeccionBaseDeDatos.Nombre)]
public class DeclaracionPersistenciaTests
{
    private static readonly DateTimeOffset Apertura = new(2026, 11, 10, 8, 0, 0, TimeSpan.Zero);
    private readonly BaseDeDatosFixture _bd;

    public DeclaracionPersistenciaTests(BaseDeDatosFixture bd) => _bd = bd;

    private sealed record Escenario(ServiceProvider Servicios, ProgramaId Programa, CicloId Ciclo, UsuarioId Evaluador)
        : IAsyncDisposable
    {
        public ValueTask DisposeAsync() => Servicios.DisposeAsync();
    }

    /// <summary>Ciclo del programa con la revisión abierta.</summary>
    private async Task<Escenario> Preparar()
    {
        var programa = ProgramaId.Nuevo();
        var ciclo = _bd.Ciclo(programa, Apertura);
        var servicios = _bd.CrearServicios();
        await using (var alcance = servicios.ComoCoordinador(programa))
        {
            var ahora = DateTimeOffset.UtcNow;
            var cicloDeEvaluacion = CicloDeEvaluacion.Abrir(ciclo, programa, Apertura);
            cicloDeEvaluacion.GuardarRubrica(new DefinicionDeRubrica(
                new[] { new DefinicionDeCriterio("Mérito", "Promedio", 100m, 0m, 10m) }, 20m, null), ahora);
            cicloDeEvaluacion.RegistrarAsignacion(FechaLimite.Crear(ahora.AddDays(15), ahora).Valor, ahora);
            alcance.ServiceProvider.GetRequiredService<ICicloDeEvaluacionRepository>().Agregar(cicloDeEvaluacion);
            await Confirmar(alcance.ServiceProvider);
        }

        return new Escenario(servicios, programa, ciclo, UsuarioId.Nuevo());
    }

    private static async Task Confirmar(IServiceProvider sp)
    {
        var unidad = sp.GetRequiredService<IUnidadDeTrabajo>();
        await using var transaccion = await unidad.IniciarTransaccionAsync();
        await unidad.ConfirmarAsync();
        await transaccion.CompletarAsync();
    }

    /// <summary>Asigna al evaluador una postulación nueva (como la HU-16) y la guarda.</summary>
    private async Task<(Evaluacion Evaluacion, PostulacionEnEvaluacion Postulacion)> Asignada(
        Escenario e, UsuarioId? evaluador = null, PostulanteId? postulante = null)
    {
        var postulacion = _bd.Postulaciones.Registrar(e.Ciclo, e.Programa, postulante);
        var ahora = DateTimeOffset.UtcNow;
        var evaluacion = Evaluacion.Asignar(e.Ciclo, e.Programa, postulacion.PostulacionId, postulacion.PostulanteId,
            evaluador ?? e.Evaluador, FechaLimite.Crear(ahora.AddDays(15), ahora).Valor, ahora);
        await using var alcance = e.Servicios.ComoCoordinador(e.Programa);
        alcance.ServiceProvider.GetRequiredService<IEvaluacionRepository>().Agregar(evaluacion);
        await Confirmar(alcance.ServiceProvider);
        return (evaluacion, postulacion);
    }

    private static async Task<Result<DeclaracionRegistradaDto>> Declarar(
        Escenario e, IRequest<Result<DeclaracionRegistradaDto>> comando, UsuarioId? como = null)
    {
        await using var alcance = e.Servicios.ComoEvaluador(como ?? e.Evaluador);
        return await alcance.ServiceProvider.GetRequiredService<ISender>().Send(comando);
    }

    private static async Task<T> Leer<T>(Escenario e, Func<IServiceProvider, Task<T>> consulta)
    {
        await using var alcance = e.Servicios.ComoEvaluador(e.Evaluador);
        return await consulta(alcance.ServiceProvider);
    }

    private static async Task<List<RegistroDeBitacora>> BitacoraDe(Escenario e)
    {
        await using var alcance = e.Servicios.CreateAsyncScope();
        return await alcance.ServiceProvider.GetRequiredService<EvaluacionDbContext>()
            .Bitacora.AsNoTracking().Where(b => b.ProgramaId == e.Programa.Valor).OrderBy(b => b.Id).ToListAsync();
    }

    // ── 3.2 Persistencia y lectura ──

    [Fact]
    public async Task LaDeclaracionSinConflicto_SeGuardaYSeRecupera()
    {
        await using var e = await Preparar();
        var (evaluacion, _) = await Asignada(e);

        (await Declarar(e, new DeclararSinConflicto(evaluacion.Id.Valor))).EsExito.Should().BeTrue();

        var recargada = await Leer(e, sp => sp.GetRequiredService<IEvaluacionRepository>().ObtenerPorId(evaluacion.Id));
        recargada!.Declaracion!.TieneConflicto.Should().BeFalse();
        recargada.Declaracion.Causa.Should().BeNull();
        recargada.Declaracion.Explicacion.Should().BeNull();
        recargada.PuedeVerExpediente.Should().BeTrue();
    }

    [Fact]
    public async Task LaDeclaracionConConflicto_SeGuardaConCausaYExplicacion_YLaEvaluacionQuedaAnulada()
    {
        await using var e = await Preparar();
        var (evaluacion, _) = await Asignada(e);

        (await Declarar(e, new DeclararConflictoDeInteres(evaluacion.Id.Valor, "Parentesco", "Es mi sobrino")))
            .EsExito.Should().BeTrue();

        var recargada = await Leer(e, sp => sp.GetRequiredService<IEvaluacionRepository>().ObtenerPorId(evaluacion.Id));
        recargada!.Estado.Should().Be(EstadoEvaluacion.Anulada);
        recargada.MotivoDeAnulacion.Should().Be(MotivoDeAnulacion.Conflicto);
        recargada.Declaracion!.Causa.Should().Be(CausaDeConflicto.Parentesco);
        recargada.Declaracion.Explicacion!.Texto.Should().Be("Es mi sobrino");
    }

    [Fact]
    public async Task RD_60_LaBandeja_ExcluyeLasAnuladas_YLasDeOtrosEvaluadores()
    {
        await using var e = await Preparar();
        var (asignada, _) = await Asignada(e);
        var (conConflicto, _) = await Asignada(e);
        await Asignada(e, evaluador: UsuarioId.Nuevo());
        await Declarar(e, new DeclararConflictoDeInteres(conConflicto.Id.Valor, "Otra", "Motivo personal"));

        var bandeja = await Leer(e, sp => sp.GetRequiredService<ILecturaDeEvaluaciones>().DelEvaluador(e.Evaluador));
        var anulada = await Leer(e, sp => sp.GetRequiredService<ILecturaDeEvaluaciones>()
            .UnaDelEvaluador(e.Evaluador, conConflicto.Id));

        var fila = bandeja.Should().ContainSingle().Subject;
        fila.EvaluacionId.Should().Be(asignada.Id);
        fila.ProgramaId.Should().Be(e.Programa);
        fila.CicloId.Should().Be(e.Ciclo);
        fila.Estado.Should().Be(EstadoEvaluacion.Asignada);
        fila.TieneConflicto.Should().BeNull();
        fila.RevisionCerrada.Should().BeFalse();
        fila.FechaLimiteDeRevision.Should().NotBeNull();
        anulada!.Estado.Should().Be(EstadoEvaluacion.Anulada);
        anulada.TieneConflicto.Should().BeTrue();
    }

    [Fact]
    public async Task RD_56_LaLectura_NoDevuelveLaEvaluacionDeOtroEvaluador()
    {
        await using var e = await Preparar();
        var (ajena, _) = await Asignada(e, evaluador: UsuarioId.Nuevo());

        (await Leer(e, sp => sp.GetRequiredService<ILecturaDeEvaluaciones>().UnaDelEvaluador(e.Evaluador, ajena.Id)))
            .Should().BeNull();
    }

    [Fact]
    public async Task CA_17_5_TrasDeclararConflicto_ElMiembroQuedaExcluidoDelPostulanteEnElCiclo()
    {
        await using var e = await Preparar();
        var (evaluacion, postulacion) = await Asignada(e);

        await Declarar(e, new DeclararConflictoDeInteres(evaluacion.Id.Valor, "Parentesco", "Es mi prima"));

        (await Leer(e, sp => sp.GetRequiredService<IEvaluacionRepository>()
                .MiembrosConConflictoCon(postulacion.PostulanteId, e.Ciclo)))
            .Should().BeEquivalentTo(new[] { e.Evaluador });
    }

    // ── 3.3 Bitácora ──

    [Fact]
    public async Task CA_17_2_LaDeclaracionSinConflicto_QuedaEnBitacora_ConElEvaluadorComoActor()
    {
        await using var e = await Preparar();
        var (evaluacion, postulacion) = await Asignada(e);
        var antes = (await BitacoraDe(e)).Count;

        await Declarar(e, new DeclararSinConflicto(evaluacion.Id.Valor));

        var registro = (await BitacoraDe(e)).Skip(antes).Should().ContainSingle().Subject;
        registro.Evento.Should().Be(nameof(DeclaracionSinConflictoRegistrada));
        registro.ActorId.Should().Be(e.Evaluador.Valor);
        registro.ActorRol.Should().Be("MiembroDelComite");
        using var datos = JsonDocument.Parse(registro.Datos);
        datos.RootElement.GetProperty("postulacionId").GetGuid().Should().Be(postulacion.PostulacionId.Valor);
        datos.RootElement.GetProperty("evaluadorId").GetGuid().Should().Be(e.Evaluador.Valor);
    }

    [Fact]
    public async Task CA_17_3_RD_61_ElConflicto_DejaLaCausaYLaExplicacionEnBitacora_YLaAnulacionSinEllas()
    {
        await using var e = await Preparar();
        var (evaluacion, _) = await Asignada(e);
        var antes = (await BitacoraDe(e)).Count;

        await Declarar(e, new DeclararConflictoDeInteres(evaluacion.Id.Valor, "Parentesco", "Es mi sobrino"));

        var nuevos = (await BitacoraDe(e)).Skip(antes).ToList();
        nuevos.Select(b => b.Evento).Should().Equal(nameof(ConflictoDeInteresDeclarado), nameof(EvaluacionAnulada));
        using (var conflicto = JsonDocument.Parse(nuevos[0].Datos))
        {
            conflicto.RootElement.GetProperty("causa").GetString().Should().Be("Parentesco");
            conflicto.RootElement.GetProperty("explicacion").GetString().Should().Be("Es mi sobrino");
        }
        nuevos[1].Datos.Should().NotContain("sobrino").And.NotContain("explicacion");
        using (var anulada = JsonDocument.Parse(nuevos[1].Datos))
            anulada.RootElement.GetProperty("motivo").GetString().Should().Be("Conflicto");
    }

    [Fact]
    public async Task UnaDeclaracionRechazada_NoDejaBitacora()
    {
        await using var e = await Preparar();
        var (evaluacion, _) = await Asignada(e);
        var antes = (await BitacoraDe(e)).Count;

        var resultado = await Declarar(e, new DeclararConflictoDeInteres(evaluacion.Id.Valor, "Parentesco", "   "));

        resultado.Error.Should().Be(EvaluacionErrors.ExplicacionRequerida);
        (await BitacoraDe(e)).Should().HaveCount(antes);
    }

    [Fact]
    public async Task CA_17_6_LaDeclaracionEnBitacora_NoSePuedeEditarNiBorrar()
    {
        await using var e = await Preparar();
        var (evaluacion, _) = await Asignada(e);
        await Declarar(e, new DeclararSinConflicto(evaluacion.Id.Valor));
        var registro = (await BitacoraDe(e)).Single(b => b.Evento == nameof(DeclaracionSinConflictoRegistrada));

        await using var alcance = e.Servicios.CreateAsyncScope();
        var db = alcance.ServiceProvider.GetRequiredService<EvaluacionDbContext>();
        var editar = () => db.Database.ExecuteSqlInterpolatedAsync(
            $"UPDATE evaluacion.bitacora SET datos = '{{}}'::jsonb WHERE id = {registro.Id}");
        var borrar = () => db.Database.ExecuteSqlInterpolatedAsync(
            $"DELETE FROM evaluacion.bitacora WHERE id = {registro.Id}");

        await editar.Should().ThrowAsync<PostgresException>();
        await borrar.Should().ThrowAsync<PostgresException>();
        (await BitacoraDe(e)).Single(b => b.Id == registro.Id).Datos.Should().Be(registro.Datos);
    }
}
