using System.Text.Json;
using Ascenso.Evaluacion.Application.Abstracciones;
using Ascenso.Evaluacion.Application.Asignaciones;
using Ascenso.Evaluacion.Application.Asignaciones.Asignar;
using Ascenso.Evaluacion.Domain.Ciclos;
using Ascenso.Evaluacion.Domain.Comites;
using Ascenso.Evaluacion.Domain.Comun;
using Ascenso.Evaluacion.Domain.Evaluaciones;
using Ascenso.Evaluacion.Infrastructure.Contexto;
using Ascenso.Evaluacion.Infrastructure.Persistencia;
using Ascenso.Evaluacion.Integration.Tests.Apoyo;
using MediatR;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;

namespace Ascenso.Evaluacion.Integration.Tests.Persistencia;

using Evaluacion = Ascenso.Evaluacion.Domain.Evaluaciones.Evaluacion;

/// <summary>
/// HU-16 contra PostgreSQL real: persistencia del periodo y las excepciones, conflictos del ciclo (RD-52),
/// conteos de la bandeja (RD-54), índice único ante asignaciones simultáneas (RD-50) y bitácora/outbox
/// de la asignación (RN-03, CA-16.3).
/// </summary>
[Collection(ColeccionBaseDeDatos.Nombre)]
public class AsignacionPersistenciaTests
{
    private const string Licencia = "Comité reducido por licencia de un miembro";
    private static readonly DateTimeOffset Apertura = new(2026, 11, 10, 8, 0, 0, TimeSpan.Zero);
    private static readonly DateTimeOffset Limite = DateTimeOffset.UtcNow.AddDays(15);
    private readonly BaseDeDatosFixture _bd;

    public AsignacionPersistenciaTests(BaseDeDatosFixture bd) => _bd = bd;

    private sealed record Escenario(
        ServiceProvider Servicios, ProgramaId Programa, CicloId Ciclo,
        MiembroCandidato Ana, MiembroCandidato Luis, MiembroCandidato Marta) : IAsyncDisposable
    {
        public ValueTask DisposeAsync() => Servicios.DisposeAsync();
    }

    /// <summary>Ciclo del programa con rúbrica Vigente y un comité con Ana, Luis y Marta activos.</summary>
    private async Task<Escenario> Preparar()
    {
        var programa = ProgramaId.Nuevo();
        var ciclo = _bd.Ciclo(programa, Apertura);
        var servicios = _bd.CrearServicios(s =>
        {
            s.RemoveAll<ICatalogoDeCiclos>();
            s.AddSingleton(_bd.Catalogo);
        });
        var miembros = new[] { "Ana Pérez", "Luis Gómez", "Marta Ruiz" }
            .Select(n => new MiembroCandidato(UsuarioId.Nuevo(), n, TipoDeMiembro.Interno)).ToArray();

        await using (var alcance = servicios.ComoCoordinador(programa))
        {
            var cicloDeEvaluacion = CicloDeEvaluacion.Abrir(ciclo, programa, Apertura);
            cicloDeEvaluacion.GuardarRubrica(new DefinicionDeRubrica(
                new[] { new DefinicionDeCriterio("Mérito", "Promedio de notas", 100m, 0m, 10m) }, 20m, null),
                DateTimeOffset.UtcNow).EsExito.Should().BeTrue();
            var comite = ComiteEvaluador.Conformar(programa);
            foreach (var miembro in miembros)
                comite.AgregarMiembro(miembro, DateTimeOffset.UtcNow);

            alcance.ServiceProvider.GetRequiredService<ICicloDeEvaluacionRepository>().Agregar(cicloDeEvaluacion);
            alcance.ServiceProvider.GetRequiredService<IComiteEvaluadorRepository>().Agregar(comite);
            await Confirmar(alcance.ServiceProvider);
        }

        return new Escenario(servicios, programa, ciclo, miembros[0], miembros[1], miembros[2]);
    }

    private static async Task Confirmar(IServiceProvider sp)
    {
        var unidad = sp.GetRequiredService<IUnidadDeTrabajo>();
        await using var transaccion = await unidad.IniciarTransaccionAsync();
        await unidad.ConfirmarAsync();
        await transaccion.CompletarAsync();
    }

    private static AsignacionSolicitada Para(PostulacionEnEvaluacion postulacion, string? justificacion,
        params MiembroCandidato[] evaluadores) =>
        new(postulacion.PostulacionId.Valor, evaluadores.Select(m => m.UsuarioId.Valor).ToList(), justificacion);

    private static async Task<(Result<AsignacionRealizadaDto> Resultado, UsuarioId Coordinador)> Asignar(
        Escenario e, DateTimeOffset? fecha, params AsignacionSolicitada[] asignaciones)
    {
        await using var alcance = e.Servicios.ComoCoordinador(e.Programa);
        var coordinador = alcance.ServiceProvider.GetRequiredService<ContextoDeEjecucion>().Id;
        var resultado = await alcance.ServiceProvider.GetRequiredService<ISender>()
            .Send(new AsignarEvaluadores(e.Programa.Valor, e.Ciclo.Valor, fecha, asignaciones));
        return (resultado, coordinador);
    }

    private static async Task<T> EnAlcance<T>(Escenario e, Func<IServiceProvider, Task<T>> consulta)
    {
        await using var alcance = e.Servicios.ComoCoordinador(e.Programa);
        return await consulta(alcance.ServiceProvider);
    }

    /// <summary>Guarda evaluaciones ya existentes (p. ej. Anuladas por conflicto, que producirá la HU-17).</summary>
    private static async Task Sembrar(Escenario e, params Evaluacion[] evaluaciones)
    {
        await using var alcance = e.Servicios.ComoCoordinador(e.Programa);
        var db = alcance.ServiceProvider.GetRequiredService<EvaluacionDbContext>();
        db.Evaluaciones.AddRange(evaluaciones);
        await db.SaveChangesAsync();
    }

    private static Evaluacion Existente(Escenario e, PostulacionEnEvaluacion postulacion, MiembroCandidato evaluador,
        EstadoEvaluacion estado, MotivoDeAnulacion? motivo = null, CicloId? ciclo = null) =>
        Evaluacion.Restaurar(EvaluacionId.Nuevo(), ciclo ?? e.Ciclo, e.Programa, postulacion.PostulacionId,
            evaluador.UsuarioId, estado, postulacion.PostulanteId, motivo);

    // ── 4.1 / 4.2 Persistencia y lectura ──

    [Fact]
    public async Task LaPrimeraAsignacion_PersisteElPeriodoLaExcepcionYLasEvaluaciones()
    {
        await using var e = await Preparar();
        var p1 = _bd.Postulaciones.Registrar(e.Ciclo, e.Programa);
        var p2 = _bd.Postulaciones.Registrar(e.Ciclo, e.Programa);

        var (resultado, coordinador) = await Asignar(e, Limite,
            Para(p1, null, e.Ana, e.Luis), Para(p2, Licencia, e.Marta));

        resultado.EsExito.Should().BeTrue();
        var ciclo = await EnAlcance(e, sp => sp.GetRequiredService<ICicloDeEvaluacionRepository>().Obtener(e.Ciclo));
        ciclo!.Rubrica.Estado.Should().Be(EstadoRubrica.Congelada);
        ciclo.Periodo.Estado.Should().Be(EstadoPeriodo.Abierto);
        ciclo.Periodo.FechaLimite!.Valor.Should().BeCloseTo(Limite, TimeSpan.FromMilliseconds(1));
        ciclo.Excepciones.Should().ContainSingle().Which.Should().BeEquivalentTo(new
        {
            p2.PostulacionId,
            Justificacion = Justificacion.Crear(Licencia).Valor,
            CoordinadorId = coordinador
        });
        ciclo.MinimoDeEvaluacionesPara(p2.PostulacionId).Should().Be(1);

        var evaluaciones = await EnAlcance(e, sp => sp.GetRequiredService<IEvaluacionRepository>()
            .ObtenerDeLasPostulaciones(new[] { p1.PostulacionId, p2.PostulacionId }));
        evaluaciones.Should().HaveCount(3).And.OnlyContain(ev =>
            ev.Estado == EstadoEvaluacion.Asignada && ev.CicloId == e.Ciclo && ev.AsignadaEn != null);
        evaluaciones.Where(ev => ev.PostulacionId == p1.PostulacionId)
            .Should().OnlyContain(ev => ev.PostulanteId == p1.PostulanteId);
    }

    [Fact]
    public async Task UnCicloSinAsignaciones_SeCargaConElPeriodoNoIniciado()
    {
        await using var e = await Preparar();

        var ciclo = await EnAlcance(e, sp => sp.GetRequiredService<ICicloDeEvaluacionRepository>().Obtener(e.Ciclo));

        ciclo!.EsPrimeraAsignacion.Should().BeTrue();
        ciclo.Periodo.FechaLimite.Should().BeNull();
        ciclo.Excepciones.Should().BeEmpty();
    }

    [Fact]
    public async Task RD_52_ConflictosDelPostulante_SoloLasAnuladasPorConflictoDelMismoCiclo()
    {
        await using var e = await Preparar();
        var p1 = _bd.Postulaciones.Registrar(e.Ciclo, e.Programa);
        var mismoPostulante = _bd.Postulaciones.Registrar(e.Ciclo, e.Programa, p1.PostulanteId);
        var otroPostulante = _bd.Postulaciones.Registrar(e.Ciclo, e.Programa);
        var otroCiclo = CicloId.Nuevo();
        var deOtroCiclo = new PostulacionEnEvaluacion(PostulacionId.Nuevo(), p1.PostulanteId, otroCiclo, e.Programa,
            "Mismo postulante, otro ciclo", Apertura);
        await Sembrar(e,
            Existente(e, mismoPostulante, e.Ana, EstadoEvaluacion.Anulada, MotivoDeAnulacion.Conflicto),
            Existente(e, p1, e.Luis, EstadoEvaluacion.Anulada, MotivoDeAnulacion.MiembroDesactivado),
            Existente(e, otroPostulante, e.Marta, EstadoEvaluacion.Anulada, MotivoDeAnulacion.Conflicto),
            Existente(e, deOtroCiclo, e.Marta, EstadoEvaluacion.Anulada, MotivoDeAnulacion.Conflicto, otroCiclo));

        var conflictos = await EnAlcance(e, sp => sp.GetRequiredService<IEvaluacionRepository>()
            .MiembrosConConflictoCon(p1.PostulanteId, e.Ciclo));

        conflictos.Should().BeEquivalentTo(new[] { e.Ana.UsuarioId });
    }

    [Fact]
    public async Task LecturaDeAsignaciones_CuentaValidasYAnuladas_YLeeElCiclo()
    {
        await using var e = await Preparar();
        var p1 = _bd.Postulaciones.Registrar(e.Ciclo, e.Programa);
        var p2 = _bd.Postulaciones.Registrar(e.Ciclo, e.Programa);
        await Sembrar(e,
            Existente(e, p1, e.Ana, EstadoEvaluacion.Asignada),
            Existente(e, p1, e.Luis, EstadoEvaluacion.Enviada),
            Existente(e, p2, e.Marta, EstadoEvaluacion.Anulada, MotivoDeAnulacion.Conflicto));
        (await Asignar(e, Limite, Para(p2, Licencia, e.Ana))).Resultado.EsExito.Should().BeTrue();

        var (ciclo, conteos) = await EnAlcance(e, async sp =>
        {
            var lectura = sp.GetRequiredService<ILecturaDeAsignaciones>();
            return (await lectura.ObtenerCiclo(e.Ciclo), await lectura.ContarPorPostulacion(e.Ciclo));
        });

        ciclo!.EstadoRubrica.Should().Be("Congelada");
        ciclo.EstadoPeriodo.Should().Be("Abierto");
        ciclo.FechaLimiteDeRevision.Should().BeCloseTo(Limite, TimeSpan.FromMilliseconds(1));
        ciclo.ConExcepcion.Should().BeEquivalentTo(new[] { p2.PostulacionId });
        conteos[p1.PostulacionId].Should().Be(new ConteoDeEvaluaciones(2, 0));
        conteos[p2.PostulacionId].Should().Be(new ConteoDeEvaluaciones(1, 1));
    }

    [Fact]
    public async Task RD_54_LaAlertaDeReasignacionDeLaHu14_DesapareceAlAsignarUnSustituto()
    {
        await using var e = await Preparar();
        var p1 = _bd.Postulaciones.Registrar(e.Ciclo, e.Programa);
        var anulada = Existente(e, p1, e.Ana, EstadoEvaluacion.Anulada, MotivoDeAnulacion.MiembroDesactivado);
        await Sembrar(e, anulada, Existente(e, p1, e.Luis, EstadoEvaluacion.Asignada));

        Task<IReadOnlyList<Application.Evaluaciones.EvaluacionPorReasignarDto>> Alertas() =>
            EnAlcance(e, sp => sp.GetRequiredService<ILecturaDeEvaluaciones>().QueRequierenReasignacion(e.Programa));

        (await Alertas()).Should().ContainSingle().Which.EvaluacionId.Should().Be(anulada.Id.Valor);

        (await Asignar(e, Limite, Para(p1, null, e.Marta))).Resultado.EsExito.Should().BeTrue();

        (await Alertas()).Should().BeEmpty();
    }

    [Fact]
    public async Task RD_54_ConExcepcion_UnaValidaBastaParaQueNoHayaAlerta()
    {
        await using var e = await Preparar();
        var p1 = _bd.Postulaciones.Registrar(e.Ciclo, e.Programa);
        await Sembrar(e, Existente(e, p1, e.Ana, EstadoEvaluacion.Anulada, MotivoDeAnulacion.Conflicto));

        (await Asignar(e, Limite, Para(p1, Licencia, e.Luis))).Resultado.EsExito.Should().BeTrue();

        (await EnAlcance(e, sp => sp.GetRequiredService<ILecturaDeEvaluaciones>().QueRequierenReasignacion(e.Programa)))
            .Should().BeEmpty();
    }

    // ── 4.3 Índice único ante asignaciones simultáneas ──

    [Fact]
    public async Task RD_50_DosAsignacionesSimultaneasDelMismoPar_UnaFallaPorConcurrencia()
    {
        await using var e = await Preparar();
        var p1 = _bd.Postulaciones.Registrar(e.Ciclo, e.Programa);
        var limite = FechaLimite.Crear(Limite, DateTimeOffset.UtcNow).Valor;

        await using var alcanceA = e.Servicios.ComoCoordinador(e.Programa);
        await using var alcanceB = e.Servicios.ComoCoordinador(e.Programa);
        alcanceA.ServiceProvider.GetRequiredService<IEvaluacionRepository>().Agregar(Evaluacion.Asignar(
            e.Ciclo, e.Programa, p1.PostulacionId, p1.PostulanteId, e.Ana.UsuarioId, limite, DateTimeOffset.UtcNow));
        alcanceB.ServiceProvider.GetRequiredService<IEvaluacionRepository>().Agregar(Evaluacion.Asignar(
            e.Ciclo, e.Programa, p1.PostulacionId, p1.PostulanteId, e.Ana.UsuarioId, limite, DateTimeOffset.UtcNow));

        await Confirmar(alcanceA.ServiceProvider);
        var segunda = () => Confirmar(alcanceB.ServiceProvider);

        await segunda.Should().ThrowAsync<ConflictoDeConcurrenciaException>();
        (await EnAlcance(e, sp => sp.GetRequiredService<IEvaluacionRepository>()
            .ObtenerDeLasPostulaciones(new[] { p1.PostulacionId }))).Should().ContainSingle();
    }

    // ── 4.4 Bitácora y outbox ──

    private static async Task<List<RegistroDeBitacora>> BitacoraDe(Escenario e)
    {
        await using var alcance = e.Servicios.CreateAsyncScope();
        return await alcance.ServiceProvider.GetRequiredService<EvaluacionDbContext>()
            .Bitacora.AsNoTracking().Where(b => b.ProgramaId == e.Programa.Valor).OrderBy(b => b.Id).ToListAsync();
    }

    [Fact]
    public async Task LaAsignacion_DejaEvaluadorAsignadoEnBitacoraYOutbox_ConSusDatos()
    {
        await using var e = await Preparar();
        var p1 = _bd.Postulaciones.Registrar(e.Ciclo, e.Programa);
        var antes = (await BitacoraDe(e)).Count;

        var (resultado, coordinador) = await Asignar(e, Limite, Para(p1, null, e.Ana, e.Luis));

        resultado.EsExito.Should().BeTrue();
        var nuevas = (await BitacoraDe(e)).Skip(antes).ToList();
        nuevas.Select(b => b.Evento).Should().BeEquivalentTo(
            nameof(RubricaCongelada), nameof(EvaluadorAsignado), nameof(EvaluadorAsignado));
        nuevas.Should().OnlyContain(b => b.ActorId == coordinador.Valor && b.ActorRol == "Coordinador");
        var asignaciones = nuevas.Where(b => b.Evento == nameof(EvaluadorAsignado)).ToList();
        asignaciones.Should().OnlyContain(b => b.Agregado == "Evaluacion");
        var datos = asignaciones.Select(b => JsonDocument.Parse(b.Datos).RootElement).ToList();
        datos.Select(d => d.GetProperty("evaluadorId").GetGuid())
            .Should().BeEquivalentTo(new[] { e.Ana.UsuarioId.Valor, e.Luis.UsuarioId.Valor });
        datos.Should().OnlyContain(d =>
            d.GetProperty("postulacionId").GetGuid() == p1.PostulacionId.Valor &&
            d.GetProperty("cicloId").GetGuid() == e.Ciclo.Valor &&
            d.GetProperty("fechaLimite").GetDateTimeOffset() > DateTimeOffset.UtcNow);

        await using var consulta = e.Servicios.CreateAsyncScope();
        var ids = nuevas.Select(b => b.EventoId).ToList();
        (await consulta.ServiceProvider.GetRequiredService<EvaluacionDbContext>()
                .Outbox.AsNoTracking().CountAsync(o => ids.Contains(o.Id)))
            .Should().Be(3);
    }

    [Fact]
    public async Task LaAsignacionEnLote_ComparteElMismoLoteIdEnBitacoraYOutbox()
    {
        await using var e = await Preparar();
        var p1 = _bd.Postulaciones.Registrar(e.Ciclo, e.Programa);
        var p2 = _bd.Postulaciones.Registrar(e.Ciclo, e.Programa);

        var (resultado, _) = await Asignar(e, Limite,
            Para(p1, null, e.Ana, e.Luis), Para(p2, null, e.Ana, e.Luis));

        resultado.EsExito.Should().BeTrue();
        var bitacora = (await BitacoraDe(e)).Where(b => b.Evento == nameof(EvaluadorAsignado)).ToList();
        bitacora.Should().HaveCount(4);
        var lotesDeBitacora = bitacora
            .Select(b => JsonDocument.Parse(b.Datos).RootElement.GetProperty("loteId").GetGuid())
            .Distinct().ToList();
        lotesDeBitacora.Should().ContainSingle();
        var lote = lotesDeBitacora[0];
        lote.Should().NotBe(Guid.Empty);

        await using var consulta = e.Servicios.CreateAsyncScope();
        var ids = bitacora.Select(b => b.EventoId).ToList();
        var mensajes = await consulta.ServiceProvider.GetRequiredService<EvaluacionDbContext>()
            .Outbox.AsNoTracking().Where(o => ids.Contains(o.Id)).ToListAsync();
        mensajes.Should().HaveCount(4);
        mensajes.Select(m => JsonDocument.Parse(m.Contenido).RootElement.GetProperty("loteId").GetGuid())
            .Distinct().Should().ContainSingle().Which.Should().Be(lote);
    }

    [Fact]
    public async Task CA_16_3_LaExcepcion_QuedaEnBitacoraConLaJustificacion()
    {
        await using var e = await Preparar();
        var p1 = _bd.Postulaciones.Registrar(e.Ciclo, e.Programa);

        (await Asignar(e, Limite, Para(p1, Licencia, e.Ana))).Resultado.EsExito.Should().BeTrue();

        var excepcion = (await BitacoraDe(e)).Single(b => b.Evento == nameof(ExcepcionDeEvaluadorUnicoAutorizada));
        excepcion.Agregado.Should().Be(nameof(CicloDeEvaluacion));
        using var datos = JsonDocument.Parse(excepcion.Datos);
        datos.RootElement.GetProperty("justificacion").GetString().Should().Be(Licencia);
        datos.RootElement.GetProperty("postulacionId").GetGuid().Should().Be(p1.PostulacionId.Valor);
    }

    [Fact]
    public async Task UnaAsignacionRechazada_NoDejaBitacoraNiEvaluaciones()
    {
        await using var e = await Preparar();
        var p1 = _bd.Postulaciones.Registrar(e.Ciclo, e.Programa);
        var p2 = _bd.Postulaciones.Registrar(e.Ciclo, e.Programa);
        var antes = (await BitacoraDe(e)).Count;

        var (resultado, _) = await Asignar(e, Limite, Para(p1, null, e.Ana, e.Luis), Para(p2, null, e.Marta));

        resultado.Error.Codigo.Should().Be(AsignacionErrors.CodigoJustificacionRequerida);
        (await BitacoraDe(e)).Should().HaveCount(antes);
        (await EnAlcance(e, sp => sp.GetRequiredService<IEvaluacionRepository>()
            .ObtenerDeLasPostulaciones(new[] { p1.PostulacionId, p2.PostulacionId }))).Should().BeEmpty();
        var ciclo = await EnAlcance(e, sp => sp.GetRequiredService<ICicloDeEvaluacionRepository>().Obtener(e.Ciclo));
        ciclo!.Rubrica.Estado.Should().Be(EstadoRubrica.Vigente);
        ciclo.EsPrimeraAsignacion.Should().BeTrue();
    }
}
