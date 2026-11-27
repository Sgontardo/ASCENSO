using Ascenso.Desembolsos.Application.Abstracciones;
using Ascenso.Desembolsos.Domain.Comun;
using Ascenso.Desembolsos.Domain.DatosDePago;
using Ascenso.Desembolsos.Infrastructure.Persistencia;
using Ascenso.Desembolsos.Infrastructure.Seguridad;
using Microsoft.AspNetCore.DataProtection;
using Microsoft.EntityFrameworkCore;

namespace Ascenso.Desembolsos.Integration.Tests.Infraestructura;

[Collection(PostgresCollection.Nombre)]
public class DatosDePagoRepositoryTests
{
    private const string Cuenta = "01020000001234567891";
    private static readonly DateTimeOffset Ahora = new(2026, 11, 27, 15, 0, 0, TimeSpan.Zero);
    private static readonly CancellationToken Ct = CancellationToken.None;

    private readonly PostgresFixture _pg;
    private readonly IProtectorDeDatos _protector = new ProtectorDeDatos(new EphemeralDataProtectionProvider());

    public DatosDePagoRepositoryTests(PostgresFixture pg) => _pg = pg;

    private static DatosDePagoDelBecario Agregado(BecarioId id)
    {
        var titular = TitularDeLaCuenta.Crear("Ana Pérez", "V-12345678").Valor;
        var datos = DatosBancarios.Crear("Banco Uno", TipoDeCuenta.Ahorro, Cuenta, titular, new ReglaDeCuenta(20, null)).Valor;
        return DatosDePagoDelBecario.Registrar(id, "V-12345678", datos, false, Ahora).Valor;
    }

    private async Task Guardar(DatosDePagoDelBecario agregado, RegistroDeAgregados? registro = null)
    {
        await using var db = _pg.CrearContexto();
        var repo = new DatosDePagoRepository(db, _protector, registro ?? new RegistroDeAgregados());
        await repo.AgregarAsync(agregado, Ct);
        await db.SaveChangesAsync(Ct);
    }

    [Fact]
    public async Task CA_40_1_Guarda_el_numero_cifrado_y_los_ultimos_cuatro_aparte()
    {
        var id = BecarioId.Nuevo();
        await Guardar(Agregado(id));

        await using var db = _pg.CrearContexto();
        var fila = await db.DatosDePago.AsNoTracking().SingleAsync(x => x.BecarioId == id.Valor, Ct);

        fila.NumeroCifrado.Should().NotBe(Cuenta).And.NotContain(Cuenta);
        fila.UltimosCuatro.Should().Be("7891");
        _protector.Desproteger(fila.NumeroCifrado).Should().Be(Cuenta);
    }

    [Fact]
    public async Task ExisteParaBecario_refleja_si_hay_registro()
    {
        var id = BecarioId.Nuevo();
        await using var db = _pg.CrearContexto();
        var repo = new DatosDePagoRepository(db, _protector, new RegistroDeAgregados());

        (await repo.ExisteParaBecarioAsync(id, Ct)).Should().BeFalse();

        await Guardar(Agregado(id));

        (await repo.ExisteParaBecarioAsync(id, Ct)).Should().BeTrue();
    }

    [Fact]
    public async Task ObtenerPorBecario_reconstituye_el_agregado_con_el_numero_descifrado()
    {
        var id = BecarioId.Nuevo();
        await Guardar(Agregado(id));

        await using var db = _pg.CrearContexto();
        var repo = new DatosDePagoRepository(db, _protector, new RegistroDeAgregados());
        var leido = await repo.ObtenerPorBecarioAsync(id, Ct);

        leido.Should().NotBeNull();
        leido!.BecarioId.Should().Be(id);
        leido.Datos.Numero.Should().Be(Cuenta);
        leido.Datos.Banco.Should().Be("Banco Uno");
        leido.Datos.TipoDeCuenta.Should().Be(TipoDeCuenta.Ahorro);
        leido.Datos.Titular.Nombre.Should().Be("Ana Pérez");
        leido.TitularTerceroConfirmado.Should().BeFalse();
        leido.RegistradoEn.Should().Be(Ahora);
        leido.EventosPendientes.Should().BeEmpty();
    }

    [Fact]
    public async Task ObtenerPorBecario_sin_registro_devuelve_null()
    {
        await using var db = _pg.CrearContexto();
        var repo = new DatosDePagoRepository(db, _protector, new RegistroDeAgregados());

        (await repo.ObtenerPorBecarioAsync(BecarioId.Nuevo(), Ct)).Should().BeNull();
    }

    [Fact]
    public async Task AgregarAsync_no_persiste_hasta_que_la_unidad_de_trabajo_guarda()
    {
        var id = BecarioId.Nuevo();
        await using (var db = _pg.CrearContexto())
        {
            var repo = new DatosDePagoRepository(db, _protector, new RegistroDeAgregados());
            await repo.AgregarAsync(Agregado(id), Ct); // sin SaveChanges
        }

        await using var otro = _pg.CrearContexto();
        (await otro.DatosDePago.AnyAsync(x => x.BecarioId == id.Valor, Ct)).Should().BeFalse();
    }

    [Fact]
    public async Task AgregarAsync_anota_el_agregado_para_extraer_sus_eventos()
    {
        var registro = new RegistroDeAgregados();
        await Guardar(Agregado(BecarioId.Nuevo()), registro);

        registro.ExtraerEventos().Should().ContainSingle().Which.Should().BeOfType<DatosDePagoRegistrados>();
        registro.ExtraerEventos().Should().BeEmpty(); // ya se extrajeron
    }

    [Fact]
    public async Task CA_40_3_Dos_registros_simultaneos_producen_un_solo_guardado()
    {
        var id = BecarioId.Nuevo();

        async Task<DbUpdateException?> Intentar()
        {
            try { await Guardar(Agregado(id)); return null; }
            catch (DbUpdateException ex) { return ex; }
        }

        var resultados = await Task.WhenAll(Task.Run(Intentar), Task.Run(Intentar));

        resultados.Count(e => e is null).Should().Be(1);
        var fallo = resultados.Single(e => e is not null)!;
        ErroresDePersistencia.Traducir(fallo)!.Codigo.Should().Be("DatosDePago.YaRegistrados");

        await using var db = _pg.CrearContexto();
        (await db.DatosDePago.CountAsync(x => x.BecarioId == id.Valor, Ct)).Should().Be(1);
    }
}
