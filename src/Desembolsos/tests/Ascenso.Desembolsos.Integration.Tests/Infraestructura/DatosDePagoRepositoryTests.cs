using Ascenso.Desembolsos.Application.Abstracciones;
using Ascenso.Desembolsos.Domain.Comun;
using Ascenso.Desembolsos.Domain.DatosDePago;
using Ascenso.Desembolsos.Infrastructure.Persistencia;
using Ascenso.Desembolsos.Infrastructure.Seguridad;
using Ascenso.Desembolsos.Integration.Tests.Apoyo;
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

    private static DatosDePagoRepository Repo(DesembolsosDbContext db) =>
        new(db, ApoyoDePersistencia.Protector, new RegistroDeAgregados());

    private async Task<BecarioId> SembrarParaModificarAsync(string ultimosCuatro = "1234")
    {
        var becario = BecarioId.Nuevo();
        await using var db = _pg.CrearContexto();
        await Repo(db).AgregarAsync(ApoyoDePersistencia.Registrado(becario, ultimosCuatro), Ct);
        await db.SaveChangesAsync(Ct);
        return becario;
    }

    private async Task ModificarAsync(BecarioId becario, UsuarioId actor, string ultimosCuatro, DateTimeOffset cuando)
    {
        var nuevos = ApoyoDePersistencia.Bancarios(ultimosCuatro);
        await using var db = _pg.CrearContexto();
        var repo = Repo(db);
        var a = (await repo.ObtenerParaActualizarAsync(becario, Ct))!;
        a.Modificar(
                nuevos, false, ApoyoDePersistencia.IdBecario,
                ApoyoDePersistencia.Comprobante(actor, becario, nuevos), actor, "Becario", cuando)
            .EsExito.Should().BeTrue();
        await repo.ActualizarAsync(a, Ct);
        await db.SaveChangesAsync(Ct);
    }

    [Fact]
    public async Task Registrar_persiste_la_identificacion_del_becario_y_actualizadoEn()
    {
        var becario = await SembrarParaModificarAsync();

        await using var db = _pg.CrearContexto();
        var fila = await db.DatosDePago.AsNoTracking().SingleAsync(x => x.BecarioId == becario.Valor, Ct);
        fila.IdentificacionDelBecario.Should().Be(ApoyoDePersistencia.IdBecario);
        fila.ActualizadoEn.Should().Be(ApoyoDePersistencia.T0);
    }

    [Fact]
    public async Task Modificar_actualiza_la_vigente_y_guarda_la_anterior_cifrada_en_el_historial()
    {
        var becario = await SembrarParaModificarAsync("1234");

        await ModificarAsync(becario, UsuarioId.Nuevo(), "9876", ApoyoDePersistencia.Ahora);

        await using var db = _pg.CrearContexto();
        var vigente = await db.DatosDePago.AsNoTracking().SingleAsync(x => x.BecarioId == becario.Valor, Ct);
        vigente.UltimosCuatro.Should().Be("9876");
        vigente.ActualizadoEn.Should().Be(ApoyoDePersistencia.Ahora);

        var hist = await db.DatosDePagoHistorial.AsNoTracking()
            .Where(h => h.BecarioId == becario.Valor).ToListAsync(Ct);
        var h0 = hist.Should().ContainSingle().Subject;
        h0.UltimosCuatro.Should().Be("1234");
        h0.NumeroCifrado.Should().NotContain(ApoyoDePersistencia.Cuenta("1234"));
        ApoyoDePersistencia.Protector.Desproteger(h0.NumeroCifrado).Should().Be(ApoyoDePersistencia.Cuenta("1234"));
        (h0.VigenteDesde, h0.VigenteHasta).Should().Be((ApoyoDePersistencia.T0, ApoyoDePersistencia.Ahora));
    }

    [Fact]
    public async Task Dos_modificaciones_dejan_dos_filas_sin_duplicar_la_primera()
    {
        var becario = await SembrarParaModificarAsync("1234");
        var actor = UsuarioId.Nuevo();

        await ModificarAsync(becario, actor, "9876", ApoyoDePersistencia.Ahora);
        await ModificarAsync(becario, actor, "5555", ApoyoDePersistencia.Ahora.AddDays(1));

        await using var db = _pg.CrearContexto();
        var hist = await db.DatosDePagoHistorial.AsNoTracking()
            .Where(h => h.BecarioId == becario.Valor).OrderBy(h => h.VigenteHasta).ToListAsync(Ct);
        hist.Select(h => h.UltimosCuatro).Should().Equal("1234", "9876");
    }

    [Fact]
    public async Task Lectura_reconstituye_el_historial_descifrado()
    {
        var becario = await SembrarParaModificarAsync("1234");
        await ModificarAsync(becario, UsuarioId.Nuevo(), "9876", ApoyoDePersistencia.Ahora);

        await using var db = _pg.CrearContexto();
        var a = (await Repo(db).ObtenerPorBecarioAsync(becario, Ct))!;

        a.Datos.UltimosCuatro().Should().Be("9876");
        a.Historial.Should().ContainSingle().Which.Datos.Numero.Should().Be(ApoyoDePersistencia.Cuenta("1234"));
        a.IdentificacionDelBecario.Should().Be(ApoyoDePersistencia.IdBecario);
    }

    [Fact]
    public async Task Dos_modificaciones_simultaneas_una_gana_y_la_otra_da_conflicto_de_concurrencia()
    {
        var becario = await SembrarParaModificarAsync("1234");
        var actor = UsuarioId.Nuevo();
        var n1 = ApoyoDePersistencia.Bancarios("9876");
        var n2 = ApoyoDePersistencia.Bancarios("5555");

        await using var dbA = _pg.CrearContexto();
        await using var dbB = _pg.CrearContexto();
        var repoA = Repo(dbA);
        var repoB = Repo(dbB);
        var a = (await repoA.ObtenerParaActualizarAsync(becario, Ct))!;
        var b = (await repoB.ObtenerParaActualizarAsync(becario, Ct))!;

        a.Modificar(n1, false, ApoyoDePersistencia.IdBecario,
            ApoyoDePersistencia.Comprobante(actor, becario, n1), actor, "Becario", ApoyoDePersistencia.Ahora);
        b.Modificar(n2, false, ApoyoDePersistencia.IdBecario,
            ApoyoDePersistencia.Comprobante(actor, becario, n2), actor, "Becario", ApoyoDePersistencia.Ahora);

        await repoA.ActualizarAsync(a, Ct);
        await dbA.SaveChangesAsync(Ct);
        await repoB.ActualizarAsync(b, Ct);
        var guardarB = () => dbB.SaveChangesAsync(Ct);

        await guardarB.Should().ThrowAsync<DbUpdateConcurrencyException>();
        await using var lectura = _pg.CrearContexto();
        (await lectura.DatosDePago.AsNoTracking().SingleAsync(x => x.BecarioId == becario.Valor, Ct))
            .UltimosCuatro.Should().Be("9876");
    }

    [Fact]
    public async Task El_historial_es_de_solo_insercion_en_la_base_de_datos()
    {
        var becario = await SembrarParaModificarAsync("1234");
        await ModificarAsync(becario, UsuarioId.Nuevo(), "9876", ApoyoDePersistencia.Ahora);

        await using var db = _pg.CrearContexto();
        var update = () => db.Database.ExecuteSqlRawAsync(
            "UPDATE desembolsos.datos_de_pago_historial SET banco = 'X' WHERE becario_id = {0}", becario.Valor);
        var delete = () => db.Database.ExecuteSqlRawAsync(
            "DELETE FROM desembolsos.datos_de_pago_historial WHERE becario_id = {0}", becario.Valor);
        var truncate = () => db.Database.ExecuteSqlRawAsync("TRUNCATE desembolsos.datos_de_pago_historial");

        await update.Should().ThrowAsync<Exception>().WithMessage("*solo inserción*");
        await delete.Should().ThrowAsync<Exception>().WithMessage("*solo inserción*");
        await truncate.Should().ThrowAsync<Exception>().WithMessage("*solo inserción*");
    }
}
