using Becas.Application.Abstractions;
using Becas.Application.Programas.Aportes;
using Becas.Domain.Donantes;
using Becas.Domain.Programas;
using Becas.Infrastructure.Persistence;
using Becas.Infrastructure.Persistence.Repositories;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;

namespace Becas.Integration.Tests.Persistence;

/// <summary>
/// HU-29 tareas 4.1 y 4.2: donantes, aportes completos, ajustes, unicidad de la identificación,
/// inmutabilidad en la persistencia, concurrencia y lectura de aportes (CA-29.1, CA-29.3, CA-29.4, CA-29.5).
/// </summary>
public class PersistenciaDonantesYAportesTests : IDisposable
{
    private readonly SqliteConnection _connection;
    private readonly DbContextOptions<BecasDbContext> _options;
    private static readonly DateTimeOffset Ahora = new(2026, 11, 22, 12, 0, 0, TimeSpan.Zero);
    private static readonly Guid Periodo = Guid.NewGuid();

    public PersistenciaDonantesYAportesTests()
    {
        _connection = new SqliteConnection("DataSource=:memory:");
        _connection.Open();
        _options = new DbContextOptionsBuilder<BecasDbContext>().UseSqlite(_connection).Options;
        using var context = new BecasDbContext(_options);
        context.Database.EnsureCreated();
    }

    public void Dispose() => _connection.Dispose();

    private BecasDbContext Contexto() => new(_options);

    private static Donante Donante(string identificacion = "J-12345678-9", string nombre = "Empresas Polar",
        TipoDeDonante tipo = TipoDeDonante.Empresa)
        => Becas.Domain.Donantes.Donante.Registrar(NombreODenominacion.Crear(nombre).Valor, tipo,
            IdentificacionFiscal.Crear(tipo, identificacion).Valor,
            ContactoDelDonante.Crear("Ana Pérez", "ana@empresa.com", "0212-5551234").Valor, Ahora).Valor;

    private static ProgramaDeBeca Programa(Guid donanteId, string nombre = "Beca Excelencia", decimal monto = 50_000m)
        => ProgramaDeBeca.Registrar(NombrePrograma.Crear(nombre + " " + Guid.NewGuid().ToString()[..6]).Valor, null, Guid.NewGuid(),
            Cobertura.Total(), Cupo.Crear(10).Valor, DuracionEnPeriodos.Crear(4).Valor, false, false, Guid.NewGuid(),
            [new NuevoAporte(donanteId, Dinero.Crear(monto).Valor)], Ahora).Valor;

    private static NuevoAporte Aporte(Guid donanteId, decimal monto, Guid? periodo = null)
        => new(donanteId, Dinero.Crear(monto).Valor, periodo ?? Periodo, Ahora.AddDays(-1), "Acuerdo 2026-15");

    private async Task GuardarAsync(params object[] entidades)
    {
        await using var ctx = Contexto();
        foreach (var e in entidades)
        {
            if (e is Donante d) await new DonanteRepository(ctx).AgregarAsync(d);
            if (e is ProgramaDeBeca p) await new ProgramaRepository(ctx).AgregarAsync(p);
        }
        await ctx.SaveChangesAsync();
    }

    // ── Donantes ──────────────────────────────────────────────────────────────

    [Fact]
    public async Task Donante_GuardarYRecuperar_IdentificacionContactoYEstado()
    {
        var donante = Donante();
        donante.Desactivar(Ahora);
        await GuardarAsync(donante);

        await using var ctx = Contexto();
        var r = (await new DonanteRepository(ctx).ObtenerPorIdAsync(donante.Id))!;
        r.Nombre.Valor.Should().Be("Empresas Polar");
        r.Tipo.Should().Be(TipoDeDonante.Empresa);
        r.Identificacion.Valor.Should().Be("J-12345678-9");
        r.Identificacion.Normalizada.Should().Be("J123456789");
        r.Contacto.Correo.Should().Be("ana@empresa.com");
        r.Estado.Should().Be(EstadoDonante.Inactivo);
        r.RegistradoEn.Should().Be(Ahora);
    }

    [Fact]
    public async Task Donante_ObtenerPorIdentificacionNormalizada()
    {
        var donante = Donante();
        await GuardarAsync(donante);

        await using var ctx = Contexto();
        (await new DonanteRepository(ctx).ObtenerPorIdentificacionAsync("J123456789"))!.Id.Should().Be(donante.Id);
        (await new DonanteRepository(ctx).ObtenerPorIdentificacionAsync("J999999999")).Should().BeNull();
    }

    [Fact]
    public async Task Donante_BuscarPorNombreOIdentificacion()
    {
        var polar = Donante("J-12345678-9", "Empresas Polar");
        var ana = Donante("V-12345678", "Ana Egresada", TipoDeDonante.Egresado);
        await GuardarAsync(polar, ana);

        await using var ctx = Contexto();
        var repo = new DonanteRepository(ctx);
        (await repo.BuscarAsync("polar")).Select(d => d.Id).Should().Equal(polar.Id);
        (await repo.BuscarAsync("v-1234")).Select(d => d.Id).Should().Equal(ana.Id);
        (await repo.BuscarAsync(null)).Select(d => d.Nombre.Valor).Should().Equal("Ana Egresada", "Empresas Polar");
    }

    [Fact]
    public async Task CA291_IdentificacionDuplicadaEnAltasSimultaneas_LaSegundaRecibeIdentificacionDuplicada()
    {
        await using var ctxA = Contexto();
        await using var ctxB = Contexto();
        await new DonanteRepository(ctxA).AgregarAsync(Donante("J-12345678-9", "Empresa A"));
        await new DonanteRepository(ctxB).AgregarAsync(Donante("j123456789", "Empresa B"));

        await new UnitOfWork(ctxA).SaveChangesAsync();
        var segunda = () => new UnitOfWork(ctxB).SaveChangesAsync();

        await segunda.Should().ThrowAsync<IdentificacionDuplicadaException>();
    }

    [Fact]
    public async Task LectorDeDonantes_ActivosEInactivosRegistrados()
    {
        var activo = Donante("J-11111111-1", "Activo");
        var inactivo = Donante("J-22222222-2", "Inactivo");
        inactivo.Desactivar(Ahora);
        await GuardarAsync(activo, inactivo);
        var desconocido = Guid.NewGuid();

        await using var ctx = Contexto();
        var lector = new DonanteRepository(ctx);
        (await lector.ObtenerActivosAsync([activo.Id, inactivo.Id, desconocido])).Should().Equal(activo.Id);
        (await lector.ObtenerInactivosAsync([activo.Id, inactivo.Id, desconocido])).Should().Equal(inactivo.Id);
    }

    // ── Aportes y ajustes ─────────────────────────────────────────────────────

    [Fact]
    public async Task Programa_GuardarYRecuperar_AportesCompletosYAjustes()
    {
        var donante = Donante();
        var programa = Programa(donante.Id);
        programa.RegistrarAporte(Aporte(donante.Id, 10_000m), Guid.NewGuid(), Ahora);
        var aporte = programa.Aportes.Last();
        programa.RegistrarAjuste(aporte.Id, MontoDeAjuste.Crear(-2_000m).Valor, Justificacion.Crear("Error de transcripción").Valor, Guid.NewGuid(), Ahora);
        await GuardarAsync(donante, programa);

        await using var ctx = Contexto();
        var r = (await new ProgramaRepository(ctx).ObtenerPorIdAsync(programa.Id))!;
        r.PresupuestoTotal.Valor.Should().Be(58_000m);
        var recuperado = r.Aportes.Single(a => a.Id == aporte.Id);
        recuperado.PeriodoAcademicoId.Should().Be(Periodo);
        recuperado.ReferenciaDelAcuerdo.Should().Be("Acuerdo 2026-15");
        var ajuste = r.Ajustes.Should().ContainSingle().Subject;
        ajuste.AporteOriginalId.Should().Be(aporte.Id);
        ajuste.Monto.Valor.Should().Be(-2_000m);
        ajuste.Justificacion.Valor.Should().Be("Error de transcripción");
    }

    [Fact]
    public async Task CA294_ModificarUnAporteEnLaBase_SeRechaza()
    {
        var programa = Programa(Guid.NewGuid());
        await GuardarAsync(programa);

        await using var ctx = Contexto();
        var aporte = await ctx.Aportes.FirstAsync(a => a.ProgramaId == programa.Id);
        ctx.Entry(aporte).Property(a => a.ReferenciaDelAcuerdo).CurrentValue = "Alterado";
        var guardar = () => ctx.SaveChangesAsync();

        await guardar.Should().ThrowAsync<InvalidOperationException>().WithMessage("*inmutable*");
    }

    [Fact]
    public async Task CA294_BorrarUnAporteOUnAjuste_SeRechaza()
    {
        var programa = Programa(Guid.NewGuid());
        programa.RegistrarAjuste(programa.Aportes.Single().Id, MontoDeAjuste.Crear(-10m).Valor, Justificacion.Crear("Corrección").Valor, Guid.NewGuid(), Ahora);
        await GuardarAsync(programa);

        await using (var ctx = Contexto())
        {
            ctx.Remove(await ctx.Aportes.FirstAsync(a => a.ProgramaId == programa.Id));
            var borrar = () => ctx.SaveChangesAsync();
            await borrar.Should().ThrowAsync<InvalidOperationException>();
        }

        await using (var ctx = Contexto())
        {
            ctx.Remove(await ctx.AjustesDeAporte.FirstAsync(a => a.ProgramaId == programa.Id));
            var borrar = () => ctx.SaveChangesAsync();
            await borrar.Should().ThrowAsync<InvalidOperationException>();
        }
    }

    [Fact]
    public async Task AjustesSimultaneos_ElSegundoRecibeConflictoDeConcurrencia()
    {
        var programa = Programa(Guid.NewGuid(), monto: 1_500m);
        await GuardarAsync(programa);

        await using var ctxA = Contexto();
        await using var ctxB = Contexto();
        var enA = (await new ProgramaRepository(ctxA).ObtenerPorIdAsync(programa.Id))!;
        var enB = (await new ProgramaRepository(ctxB).ObtenerPorIdAsync(programa.Id))!;
        var aporteId = enA.Aportes.Single().Id;
        enA.RegistrarAjuste(aporteId, MontoDeAjuste.Crear(-1_000m).Valor, Justificacion.Crear("Primera").Valor, Guid.NewGuid(), Ahora).EsExito.Should().BeTrue();
        enB.RegistrarAjuste(aporteId, MontoDeAjuste.Crear(-1_000m).Valor, Justificacion.Crear("Segunda").Valor, Guid.NewGuid(), Ahora).EsExito.Should().BeTrue();

        await new UnitOfWork(ctxA).SaveChangesAsync();
        var segunda = () => new UnitOfWork(ctxB).SaveChangesAsync();

        await segunda.Should().ThrowAsync<ConflictoDeConcurrenciaException>();
        await using var lectura = Contexto();
        (await new ProgramaRepository(lectura).ObtenerPorIdAsync(programa.Id))!.Disponible.Valor.Should().Be(500m);
    }

    // ── CA-29.3: lector de aportes ────────────────────────────────────────────

    [Fact]
    public async Task CA293_AportesPorDonanteProgramaYPeriodo_ConAjustesYNeto()
    {
        var donanteA = Donante("J-11111111-1", "Donante A");
        var donanteB = Donante("J-22222222-2", "Donante B");
        var programa1 = Programa(donanteA.Id, "Beca Uno", 1_000m);
        var programa2 = Programa(donanteA.Id, "Beca Dos", 2_000m);
        var otroPeriodo = Guid.NewGuid();
        programa1.RegistrarAporte(Aporte(donanteB.Id, 500m, otroPeriodo), Guid.NewGuid(), Ahora);
        programa1.RegistrarAjuste(programa1.Aportes.First().Id, MontoDeAjuste.Crear(-100m).Valor, Justificacion.Crear("Corrección").Valor, Guid.NewGuid(), Ahora);
        await GuardarAsync(donanteA, donanteB, programa1, programa2);

        await using var ctx = Contexto();
        var lector = new AportesReader(ctx);

        var porDonante = await lector.ObtenerAsync(new CriterioDeAportes(donanteA.Id, null, null));
        porDonante.Select(a => a.ProgramaId).Should().BeEquivalentTo([programa1.Id, programa2.Id]);
        var conAjuste = porDonante.Single(a => a.ProgramaId == programa1.Id);
        conAjuste.NombreDonante.Should().Be("Donante A");
        conAjuste.NombrePrograma.Should().Be(programa1.Nombre.Valor);
        conAjuste.Ajustes.Should().ContainSingle().Which.Monto.Should().Be(-100m);
        conAjuste.Neto.Should().Be(900m);

        (await lector.ObtenerAsync(new CriterioDeAportes(null, programa1.Id, null))).Select(a => a.DonanteId)
            .Should().BeEquivalentTo([donanteA.Id, donanteB.Id]);
        (await lector.ObtenerAsync(new CriterioDeAportes(null, null, otroPeriodo))).Should().ContainSingle()
            .Which.Monto.Should().Be(500m);
        (await lector.ObtenerAsync(new CriterioDeAportes(donanteB.Id, programa2.Id, null))).Should().BeEmpty();
    }
}
