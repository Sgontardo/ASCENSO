using Ascenso.Desembolsos.Application.Abstracciones;
using Ascenso.Desembolsos.Domain.Comun;
using Ascenso.Desembolsos.Domain.DatosDePago;
using Ascenso.Desembolsos.Infrastructure.Persistencia;
using Ascenso.Desembolsos.Infrastructure.Seguridad;
using Ascenso.Desembolsos.Integration.Tests.Apoyo;
using Microsoft.AspNetCore.DataProtection;

namespace Ascenso.Desembolsos.Integration.Tests.Infraestructura;

[Collection(PostgresCollection.Nombre)]
public class DatosDePagoQueriesTests
{
    private const string Cuenta = "01020000001234567891";
    private static readonly DateTimeOffset Ahora = new(2026, 11, 27, 15, 0, 0, TimeSpan.Zero);
    private readonly PostgresFixture _pg;

    public DatosDePagoQueriesTests(PostgresFixture pg) => _pg = pg;

    [Fact]
    public async Task CA_40_4_Devuelve_solo_el_dto_enmascarado()
    {
        var id = BecarioId.Nuevo();
        var titular = TitularDeLaCuenta.Crear("Ana Pérez", "V-12345678").Valor;
        var datos = DatosBancarios.Crear("Banco Uno", TipoDeCuenta.Ahorro, Cuenta, titular, new ReglaDeCuenta(20, null)).Valor;
        var agregado = DatosDePagoDelBecario.Registrar(id, "V-12345678", datos, false, Ahora).Valor;

        await using (var escritura = _pg.CrearContexto())
        {
            var repo = new DatosDePagoRepository(
                escritura, new ProtectorDeDatos(new EphemeralDataProtectionProvider()), new RegistroDeAgregados());
            await repo.AgregarAsync(agregado, CancellationToken.None);
            await escritura.SaveChangesAsync();
        }

        await using var db = _pg.CrearContexto();
        var dto = await new DatosDePagoQueries(db).ObtenerMisDatosAsync(id, CancellationToken.None);

        dto.Should().NotBeNull();
        dto!.NumeroEnmascarado.Should().Be("•••• 7891");
        dto.Banco.Should().Be("Banco Uno");
        dto.TipoDeCuenta.Should().Be("Ahorro");
        dto.TitularNombre.Should().Be("Ana Pérez");
        dto.RegistradoEn.Should().Be(Ahora);
        dto.ToString().Should().NotContain(Cuenta);
    }

    [Fact]
    public async Task Sin_registro_devuelve_null()
    {
        await using var db = _pg.CrearContexto();

        (await new DatosDePagoQueries(db).ObtenerMisDatosAsync(BecarioId.Nuevo(), CancellationToken.None))
            .Should().BeNull();
    }

    [Fact]
    public void El_lado_de_lectura_no_tiene_acceso_al_protector_de_datos()
    {
        // Sin IProtectorDeDatos no puede descifrar: la garantía es estructural.
        var parametros = typeof(DatosDePagoQueries).GetConstructors().Single()
            .GetParameters().Select(p => p.ParameterType);

        parametros.Should().NotContain(typeof(IProtectorDeDatos));
    }

    [Fact]
    public async Task Historial_solo_expone_ultimos_cuatro_del_mas_reciente_al_mas_antiguo()
    {
        var becario = BecarioId.Nuevo();
        var actor = UsuarioId.Nuevo();
        await using (var db = _pg.CrearContexto())
        {
            await new DatosDePagoRepository(db, ApoyoDePersistencia.Protector, new RegistroDeAgregados())
                .AgregarAsync(ApoyoDePersistencia.Registrado(becario, "1234"), CancellationToken.None);
            await db.SaveChangesAsync();
        }

        foreach (var (ult, cuando) in new[] { ("9876", ApoyoDePersistencia.Ahora), ("5555", ApoyoDePersistencia.Ahora.AddDays(1)) })
        {
            var nuevos = ApoyoDePersistencia.Bancarios(ult);
            await using var db = _pg.CrearContexto();
            var repo = new DatosDePagoRepository(db, ApoyoDePersistencia.Protector, new RegistroDeAgregados());
            var a = (await repo.ObtenerParaActualizarAsync(becario, CancellationToken.None))!;
            a.Modificar(
                nuevos, false, ApoyoDePersistencia.IdBecario,
                ApoyoDePersistencia.Comprobante(actor, becario, nuevos), actor, "Becario", cuando);
            await repo.ActualizarAsync(a, CancellationToken.None);
            await db.SaveChangesAsync();
        }

        await using var lectura = _pg.CrearContexto();
        var h = (await new DatosDePagoQueries(lectura).ObtenerHistorialAsync(becario, CancellationToken.None))!;

        h.Vigente.NumeroEnmascarado.Should().Be("•••• 5555");
        h.ActualizadoEn.Should().Be(ApoyoDePersistencia.Ahora.AddDays(1));
        h.Historial.Select(x => x.NumeroEnmascarado).Should().Equal("•••• 9876", "•••• 1234");
        h.ToString().Should()
            .NotContain(ApoyoDePersistencia.Cuenta("1234"))
            .And.NotContain(ApoyoDePersistencia.Cuenta("9876"));
    }

    [Fact]
    public async Task Historial_sin_datos_devuelve_null()
    {
        await using var db = _pg.CrearContexto();
        (await new DatosDePagoQueries(db).ObtenerHistorialAsync(BecarioId.Nuevo(), CancellationToken.None))
            .Should().BeNull();
    }
}
