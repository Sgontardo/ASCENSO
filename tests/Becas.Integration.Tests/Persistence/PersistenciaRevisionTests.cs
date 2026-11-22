using Becas.Application.Abstractions;
using Becas.Domain.Programas;
using Becas.Infrastructure.Persistence;
using Becas.Infrastructure.Persistence.Repositories;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;

namespace Becas.Integration.Tests.Persistence;

/// <summary>
/// HU-28 tareas 4.1 y 4.2: versión de revisión (token de concurrencia), fecha de envío, observaciones,
/// historial en JSON, bandeja de pendientes y traducción del conflicto de concurrencia.
/// </summary>
public class PersistenciaRevisionTests : IDisposable
{
    private readonly SqliteConnection _connection;
    private readonly DbContextOptions<BecasDbContext> _options;
    private static readonly DateTimeOffset Ahora = new(2026, 11, 22, 12, 0, 0, TimeSpan.Zero);
    private static readonly Guid Direccion = Guid.NewGuid();

    public PersistenciaRevisionTests()
    {
        _connection = new SqliteConnection("DataSource=:memory:");
        _connection.Open();
        _options = new DbContextOptionsBuilder<BecasDbContext>().UseSqlite(_connection).Options;
        using var context = new BecasDbContext(_options);
        context.Database.EnsureCreated();
    }

    public void Dispose() => _connection.Dispose();

    private BecasDbContext Contexto() => new(_options);

    private static ProgramaDeBeca Pendiente(DateTimeOffset enviadoEn, Guid? coordinador = null)
    {
        var coord = coordinador ?? Guid.NewGuid();
        var programa = ProgramaDeBeca.Registrar(
            NombrePrograma.Crear("Beca Revisable " + Guid.NewGuid().ToString()[..6]).Valor, null, Guid.NewGuid(),
            Cobertura.Total(), Cupo.Crear(10).Valor, DuracionEnPeriodos.Crear(4).Valor, false, false, coord,
            [new NuevoAporte(Guid.NewGuid(), Dinero.Crear(50_000m).Valor)], Ahora).Valor;
        var configuracion = ConfiguracionDelPrograma.Crear(new BorradorDeConfiguracion(
            [UniversidadElegible.Crear(Guid.NewGuid(), [Guid.NewGuid()]).Valor],
            [CondicionDePermanencia.Crear("Promedio mínimo", TipoDeDato.Numero, 15m, null, true, Consecuencia.Suspension, true).Valor],
            ReglasDeRenovacion.Crear(14m, 30, false).Valor,
            PlazosDelPrograma.Crear(10, null, 180, 20, 5).Valor,
            null), exigeCompromiso: false).Valor;
        programa.GuardarConfiguracion(configuracion, coord, Ahora);
        programa.EnviarAAprobacion(coord, enviadoEn).EsExito.Should().BeTrue();
        programa.LimpiarEventos();
        return programa;
    }

    private async Task GuardarAsync(params ProgramaDeBeca[] programas)
    {
        await using var ctx = Contexto();
        var repo = new ProgramaRepository(ctx);
        foreach (var p in programas) await repo.AgregarAsync(p);
        await ctx.SaveChangesAsync();
    }

    [Fact]
    public async Task GuardarYRecuperar_VersionFechaObservacionesEHistorial()
    {
        var programa = Pendiente(Ahora);
        await GuardarAsync(programa);

        await using (var ctx = Contexto())
        {
            var cargado = (await new ProgramaRepository(ctx).ObtenerPorIdAsync(programa.Id))!;
            cargado.Devolver(Direccion, cargado.VersionDeRevision, Observaciones.Crear("Falta Derecho").Valor, Ahora.AddDays(1)).EsExito.Should().BeTrue();
            cargado.EnviarAAprobacion(cargado.CoordinadorId, Ahora.AddDays(2)).EsExito.Should().BeTrue();
            cargado.Aprobar(Direccion, cargado.VersionDeRevision, "Listo", Ahora.AddDays(3)).EsExito.Should().BeTrue();
            await ctx.SaveChangesAsync();
        }

        await using (var ctx = Contexto())
        {
            var r = (await new ProgramaRepository(ctx).ObtenerPorIdAsync(programa.Id))!;
            r.Estado.Should().Be(EstadoPrograma.Vigente);
            r.PuedePublicarCiclos.Should().BeTrue();
            r.EnviadoAAprobacionEn.Should().Be(Ahora.AddDays(2));
            r.UltimasObservaciones!.Valor.Should().Be("Falta Derecho");
            r.VersionDeRevision.Should().Be(programa.VersionDeRevision + 3);
            r.HistorialDeRevisiones.Select(d => (d.Tipo, d.Texto, d.DecisorId, d.Fecha)).Should().Equal(
                (TipoDeDecision.Devuelto, "Falta Derecho", Direccion, Ahora.AddDays(1)),
                (TipoDeDecision.Aprobado, "Listo", Direccion, Ahora.AddDays(3)));
        }
    }

    [Fact]
    public async Task ProgramaNuevo_SinHistorialNiObservaciones()
    {
        var programa = ProgramaDeBeca.Registrar(NombrePrograma.Crear("Beca Nueva " + Guid.NewGuid().ToString()[..6]).Valor, null, Guid.NewGuid(),
            Cobertura.Total(), Cupo.Crear(10).Valor, DuracionEnPeriodos.Crear(4).Valor, false, false, Guid.NewGuid(),
            [new NuevoAporte(Guid.NewGuid(), Dinero.Crear(1_000m).Valor)], Ahora).Valor;
        await GuardarAsync(programa);

        await using var ctx = Contexto();
        var r = (await new ProgramaRepository(ctx).ObtenerPorIdAsync(programa.Id))!;
        r.VersionDeRevision.Should().Be(1);
        r.EnviadoAAprobacionEn.Should().BeNull();
        r.UltimasObservaciones.Should().BeNull();
        r.HistorialDeRevisiones.Should().BeEmpty();
    }

    [Fact]
    public async Task Bandeja_SoloPendientes_DelEnvioMasAntiguoAlMasReciente()
    {
        var reciente = Pendiente(Ahora.AddDays(5));
        var antiguo = Pendiente(Ahora.AddDays(1));
        var medio = Pendiente(Ahora.AddDays(3));
        var vigente = Pendiente(Ahora);
        vigente.Aprobar(Direccion, vigente.VersionDeRevision, null, Ahora);
        var enConfiguracion = ProgramaDeBeca.Registrar(NombrePrograma.Crear("Beca Sin Enviar " + Guid.NewGuid().ToString()[..6]).Valor, null, Guid.NewGuid(),
            Cobertura.Total(), Cupo.Crear(10).Valor, DuracionEnPeriodos.Crear(4).Valor, false, false, Guid.NewGuid(),
            [new NuevoAporte(Guid.NewGuid(), Dinero.Crear(1_000m).Valor)], Ahora).Valor;
        await GuardarAsync(reciente, antiguo, medio, vigente, enConfiguracion);

        await using var ctx = Contexto();
        var bandeja = await new ProgramaRepository(ctx).ObtenerPendientesDeAprobacionAsync();

        bandeja.Select(p => p.Id).Should().Equal(antiguo.Id, medio.Id, reciente.Id);
        bandeja.Should().OnlyContain(p => p.Aportes.Count == 1);
    }

    [Fact]
    public async Task DecisionesSimultaneas_LaSegundaRecibeConflictoDeConcurrencia()
    {
        var programa = Pendiente(Ahora);
        await GuardarAsync(programa);

        await using var ctxA = Contexto();
        await using var ctxB = Contexto();
        var enA = (await new ProgramaRepository(ctxA).ObtenerPorIdAsync(programa.Id))!;
        var enB = (await new ProgramaRepository(ctxB).ObtenerPorIdAsync(programa.Id))!;

        enA.Aprobar(Direccion, enA.VersionDeRevision, null, Ahora).EsExito.Should().BeTrue();
        enB.Devolver(Guid.NewGuid(), enB.VersionDeRevision, Observaciones.Crear("Falta Derecho").Valor, Ahora).EsExito.Should().BeTrue();

        await new UnitOfWork(ctxA).SaveChangesAsync();
        var segunda = () => new UnitOfWork(ctxB).SaveChangesAsync();

        await segunda.Should().ThrowAsync<ConflictoDeConcurrenciaException>();
        await using var lectura = Contexto();
        (await new ProgramaRepository(lectura).ObtenerPorIdAsync(programa.Id))!.Estado.Should().Be(EstadoPrograma.Vigente);
    }

    [Fact]
    public async Task GuardadosSimultaneosDeLaConfiguracion_TambienDetectanElConflicto()
    {
        // Cierra el riesgo "sin token de concurrencia" que quedó abierto en la HU-27.
        var programa = ProgramaDeBeca.Registrar(NombrePrograma.Crear("Beca Concurrente " + Guid.NewGuid().ToString()[..6]).Valor, null, Guid.NewGuid(),
            Cobertura.Total(), Cupo.Crear(10).Valor, DuracionEnPeriodos.Crear(4).Valor, false, false, Guid.NewGuid(),
            [new NuevoAporte(Guid.NewGuid(), Dinero.Crear(1_000m).Valor)], Ahora).Valor;
        await GuardarAsync(programa);

        await using var ctxA = Contexto();
        await using var ctxB = Contexto();
        var enA = (await new ProgramaRepository(ctxA).ObtenerPorIdAsync(programa.Id))!;
        var enB = (await new ProgramaRepository(ctxB).ObtenerPorIdAsync(programa.Id))!;
        enA.AumentarCupo(Cupo.Crear(20).Valor);
        enB.AumentarCupo(Cupo.Crear(30).Valor);

        await new UnitOfWork(ctxA).SaveChangesAsync();
        var segunda = () => new UnitOfWork(ctxB).SaveChangesAsync();

        await segunda.Should().ThrowAsync<ConflictoDeConcurrenciaException>();
    }
}
