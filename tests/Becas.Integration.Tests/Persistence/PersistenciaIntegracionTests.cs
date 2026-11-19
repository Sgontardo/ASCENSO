using Becas.Application.Abstractions;
using Becas.Domain.Programas;
using Becas.Infrastructure.Auditing;
using Becas.Infrastructure.Persistence;
using Becas.Infrastructure.Persistence.Repositories;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;

namespace Becas.Integration.Tests.Persistence;

public class PersistenciaIntegracionTests : IDisposable
{
    private readonly SqliteConnection _connection;
    private readonly DbContextOptions<BecasDbContext> _options;

    public PersistenciaIntegracionTests()
    {
        _connection = new SqliteConnection("DataSource=:memory:");
        _connection.Open();

        _options = new DbContextOptionsBuilder<BecasDbContext>()
            .UseSqlite(_connection)
            .Options;

        using var context = new BecasDbContext(_options);
        context.Database.EnsureCreated();
    }

    public void Dispose()
    {
        _connection.Dispose();
    }

    private BecasDbContext CrearContexto() => new(_options);

    // ── 3.1.8 Test de integración: guardar y recuperar programa con aportes y cobertura ───

    [Fact]
    public async Task GuardarYRecuperar_ProgramaConAportesYCobertura_PersisteCorrectamente()
    {
        var programaId = Guid.NewGuid();
        var periodoId = Guid.NewGuid();
        var coordinadorId = Guid.NewGuid();
        var donante1 = Guid.NewGuid();
        var donante2 = Guid.NewGuid();
        var ahora = DateTimeOffset.UtcNow;

        var programa = ProgramaDeBeca.Registrar(
            NombrePrograma.Crear("Beca Excelencia UCAB").Valor,
            "Descripción de prueba",
            periodoId,
            Cobertura.Parcial(60).Valor,
            Cupo.Crear(25).Valor,
            DuracionEnPeriodos.Crear(8).Valor,
            true,
            false,
            coordinadorId,
            new[]
            {
                new NuevoAporte(donante1, Dinero.Crear(30000m).Valor),
                new NuevoAporte(donante2, Dinero.Crear(20000m).Valor)
            },
            ahora).Valor;

        // Guardar
        await using (var context = CrearContexto())
        {
            var repo = new ProgramaDeBecaRepository(context);
            await repo.AgregarAsync(programa);
            await context.SaveChangesAsync();
        }

        // Recuperar en contexto nuevo
        await using (var context = CrearContexto())
        {
            var repo = new ProgramaDeBecaRepository(context);
            var recuperado = await repo.ObtenerPorIdAsync(programa.Id);

            recuperado.Should().NotBeNull();
            recuperado!.Nombre.Valor.Should().Be("Beca Excelencia UCAB");
            recuperado.Descripcion.Should().Be("Descripción de prueba");
            recuperado.Cupo.Valor.Should().Be(25);
            recuperado.Duracion.Valor.Should().Be(8);
            recuperado.Estado.Should().Be(EstadoPrograma.EnConfiguracion);
            recuperado.PresupuestoTotal.Valor.Should().Be(50000m);

            // Cobertura deserializada correctamente
            recuperado.Cobertura.Should().BeOfType<CoberturaParcial>();
            ((CoberturaParcial)recuperado.Cobertura).Porcentaje.Should().Be(60);

            // Aportes recuperados
            recuperado.Aportes.Should().HaveCount(2);
            recuperado.Aportes.Select(a => a.Monto.Valor).Should().Contain(new[] { 30000m, 20000m });
        }
    }

    // ── 3.1.9 Test de integración: índice único rechaza nombre duplicado en el periodo ───

    [Fact]
    public async Task IndiceUnico_NombreDuplicadoEnMismoPeriodo_LanzaDbUpdateException()
    {
        var periodoId = Guid.NewGuid();
        var ahora = DateTimeOffset.UtcNow;

        var programa1 = ProgramaDeBeca.Registrar(
            NombrePrograma.Crear("Beca Liderazgo").Valor,
            null, periodoId, Cobertura.Total(), Cupo.Crear(5).Valor, DuracionEnPeriodos.Crear(2).Valor,
            false, false, Guid.NewGuid(),
            new[] { new NuevoAporte(Guid.NewGuid(), Dinero.Crear(10000m).Valor) },
            ahora).Valor;

        var programa2 = ProgramaDeBeca.Registrar(
            NombrePrograma.Crear("  beca liderazgo  ").Valor, // Mismo nombre normalizado
            null, periodoId, Cobertura.Total(), Cupo.Crear(10).Valor, DuracionEnPeriodos.Crear(4).Valor,
            false, false, Guid.NewGuid(),
            new[] { new NuevoAporte(Guid.NewGuid(), Dinero.Crear(15000m).Valor) },
            ahora).Valor;

        await using (var context = CrearContexto())
        {
            await context.Programas.AddAsync(programa1);
            await context.SaveChangesAsync();
        }

        await using (var context = CrearContexto())
        {
            await context.Programas.AddAsync(programa2);
            var act = async () => await context.SaveChangesAsync();

            await act.Should().ThrowAsync<DbUpdateException>("El índice único (PeriodoInicioId, NombreNormalizado) debe rechazar nombres repetidos.");
        }
    }

    // ── 3.1.10 Test de integración: transacción revierte ante fallo (todo o nada) ───

    [Fact]
    public async Task Transaccion_SiOcurreFallo_RevierteProgramaAportesYBitacora()
    {
        var uowContext = CrearContexto();
        var uow = new UnitOfWork(uowContext);
        var bitacoraWriter = new BitacoraWriter(uowContext);

        var programa = ProgramaDeBeca.Registrar(
            NombrePrograma.Crear("Beca Transaccional").Valor,
            null, Guid.NewGuid(), Cobertura.Total(), Cupo.Crear(5).Valor, DuracionEnPeriodos.Crear(2).Valor,
            false, false, Guid.NewGuid(),
            new[] { new NuevoAporte(Guid.NewGuid(), Dinero.Crear(10000m).Valor) },
            DateTimeOffset.UtcNow).Valor;

        var tx = await uow.BeginAsync();

        await uowContext.Programas.AddAsync(programa);
        await bitacoraWriter.RegistrarAsync(new BitacoraEntry(
            "ProgramaDeBecaRegistrado", Guid.NewGuid(), "Direccion", DateTimeOffset.UtcNow, programa.Id, "Registro"));

        await uow.SaveChangesAsync();

        // Simular fallo y rollback
        await tx.RollbackAsync();

        // En nuevo contexto, nada debe haber sido persistido
        await using var verificarContext = CrearContexto();
        var programaPersistido = await verificarContext.Programas.FindAsync(programa.Id);
        var bitacoraPersistida = await verificarContext.Bitacora.AnyAsync(b => b.AgregadoId == programa.Id);

        programaPersistido.Should().BeNull();
        bitacoraPersistida.Should().BeFalse();
    }

    // ── 3.2.3 Test de integración: entrada de bitácora con actor, fecha, hora y justificación ───

    [Fact]
    public async Task BitacoraWriter_323_PersisteEntradaConCamposCompletos()
    {
        var actorId = Guid.NewGuid();
        var programaId = Guid.NewGuid();
        var fechaHora = new DateTimeOffset(2026, 11, 16, 15, 30, 0, TimeSpan.Zero);

        await using (var context = CrearContexto())
        {
            var writer = new BitacoraWriter(context);
            await writer.RegistrarAsync(new BitacoraEntry(
                Evento: "ProgramaDeBecaRegistrado",
                ActorId: actorId,
                ActorRol: "Direccion",
                FechaHora: fechaHora,
                AgregadoId: programaId,
                Justificacion: "Aprobación de presupuesto anual",
                Datos: new { Cupo = 20, Presupuesto = 50000m }));

            await context.SaveChangesAsync();
        }

        await using (var context = CrearContexto())
        {
            var entrada = await context.Bitacora.FirstOrDefaultAsync(b => b.AgregadoId == programaId);

            entrada.Should().NotBeNull();
            entrada!.Evento.Should().Be("ProgramaDeBecaRegistrado");
            entrada.ActorId.Should().Be(actorId);
            entrada.ActorRol.Should().Be("Direccion");
            entrada.FechaHora.Should().Be(fechaHora);
            entrada.Justificacion.Should().Be("Aprobación de presupuesto anual");
            entrada.Datos.Should().Contain("50000");
        }
    }
}
