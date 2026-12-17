using System.Net;
using System.Net.Http.Json;
using System.Text;
using System.Text.Json;
using System.Text.RegularExpressions;
using Ascenso.Desembolsos.Application.Abstracciones;
using Ascenso.Desembolsos.Domain.Comun;
using Ascenso.Desembolsos.Integration.Tests.Infraestructura;
using Microsoft.EntityFrameworkCore;
using Npgsql;

namespace Ascenso.Desembolsos.Integration.Tests.Api;

[Collection(PostgresCollection.Nombre)]
public sealed class ModificacionDeDatosDePagoApiTests : IDisposable
{
    private const string Banco = "Banco Uno";
    private const string Tipo = "Ahorro";
    private const string C1234 = "01020000000000001234";
    private const string C9876 = "01020000000000009876";
    private const string C5555 = "01020000000000005555";
    private const string C1111 = "01020000000000001111";
    private const string IdBecario = "V-12345678"; // = identificacion por defecto de ApiDePrueba.Token

    private const string Base = "/api/desembolsos";
    private const string MiSolicitud = Base + "/mi-beca/datos-de-pago/modificacion/solicitud";
    private const string MiConfirmacion = Base + "/mi-beca/datos-de-pago/modificacion/confirmacion";
    private const string MiHistorial = Base + "/mi-beca/datos-de-pago/historial";
    private const string MisDatos = Base + "/mi-beca/datos-de-pago";

    private static string FinSolicitud(Guid id) => $"{Base}/becarios/{id}/datos-de-pago/modificacion/solicitud";
    private static string FinConfirmacion(Guid id) => $"{Base}/becarios/{id}/datos-de-pago/modificacion/confirmacion";
    private static string FinHistorial(Guid id) => $"{Base}/becarios/{id}/datos-de-pago/historial";

    private readonly PostgresFixture _pg;
    private readonly ApiDePrueba _api;

    public ModificacionDeDatosDePagoApiTests(PostgresFixture pg)
    {
        _pg = pg;
        _api = new ApiDePrueba(pg);
    }

    public void Dispose() => _api.Dispose();

    private sealed record Becario(UsuarioId Sujeto, BecarioId Id, HttpClient Cliente);

    private async Task<Becario> SembrarAsync(string cuenta = C1234)
    {
        var sujeto = UsuarioId.Nuevo();
        var id = BecarioId.Nuevo();
        var beca = BecaId.Nuevo();
        _api.Seguimiento.Registrar(beca, id, EstadoDeLaBeca.Activa);

        var cliente = _api.ConToken(ApiDePrueba.Token(sujeto, new[] { "Becario" }, id));
        var respuesta = await cliente.PostAsJsonAsync(MisDatos, new Dictionary<string, object?>
        {
            ["becaId"] = beca.Valor,
            ["banco"] = Banco,
            ["tipoDeCuenta"] = Tipo,
            ["numeroDeCuenta"] = cuenta,
            ["titular"] = new { nombre = "Titular Prueba", identificacion = IdBecario },
            ["confirmaTitularTercero"] = false
        });
        respuesta.StatusCode.Should().Be(HttpStatusCode.Created, await respuesta.Content.ReadAsStringAsync());
        return new Becario(sujeto, id, cliente);
    }

    private (HttpClient Cliente, UsuarioId Sujeto) Finanzas(bool segundoFactor = true)
    {
        var sujeto = UsuarioId.Nuevo();
        return (_api.ConToken(ApiDePrueba.Token(sujeto, new[] { "AdministradorFinanciero" }, null,
            identificacion: null, segundoFactor: segundoFactor)), sujeto);
    }

    private static Dictionary<string, object?> DatosBecario(string cuenta, string? codigo = null) => Cuerpo(
        cuenta, IdBecario, tercero: false, codigo);

    // Finanzas manda un titular tercero confirmado: la identificación del becario puede ser desconocida y el dominio falla cerrado.
    private static Dictionary<string, object?> DatosFinanzas(string cuenta, string? codigo = null) => Cuerpo(
        cuenta, "V-99999999", tercero: true, codigo);

    private static Dictionary<string, object?> Cuerpo(string cuenta, string identificacion, bool tercero, string? codigo)
    {
        var d = new Dictionary<string, object?>
        {
            ["banco"] = Banco,
            ["tipoDeCuenta"] = Tipo,
            ["numeroDeCuenta"] = cuenta,
            ["titular"] = new { nombre = "Titular Prueba", identificacion },
            ["confirmaTitularTercero"] = tercero
        };
        if (codigo is not null) d["codigo"] = codigo;
        return d;
    }

    private string CodigoEmitidoPara(UsuarioId actor)
    {
        var linea = _api.Logs.Mensajes.Last(m => m.Contains("OTP SIMULADO") && m.Contains(actor.Valor.ToString()));
        return Regex.Match(linea, @"(\d{6})\s*$").Groups[1].Value;
    }

    private static async Task<JsonElement> LeerJsonAsync(HttpResponseMessage r) =>
        await r.Content.ReadFromJsonAsync<JsonElement>();

    private static async Task<string> TituloAsync(HttpResponseMessage r) =>
        (await LeerJsonAsync(r)).GetProperty("title").GetString()!;

    private static async Task<int> CantidadEnHistorialAsync(HttpClient c, string ruta)
    {
        var r = await c.GetAsync(ruta);
        r.StatusCode.Should().Be(HttpStatusCode.OK);
        return (await LeerJsonAsync(r)).GetProperty("historial").GetArrayLength();
    }

    // ---------- Flujo completo ----------

    [Fact]
    public async Task CA_41_1_Becario_modifica_con_su_codigo_y_la_anterior_queda_en_el_historial()
    {
        var b = await SembrarAsync();

        var solicitud = await b.Cliente.PostAsJsonAsync(MiSolicitud, DatosBecario(C9876));
        solicitud.StatusCode.Should().Be(HttpStatusCode.Accepted);
        (await LeerJsonAsync(solicitud)).TryGetProperty("venceEn", out _).Should().BeTrue();

        var confirmacion = await b.Cliente.PostAsJsonAsync(MiConfirmacion, DatosBecario(C9876, CodigoEmitidoPara(b.Sujeto)));
        var cuerpo = await confirmacion.Content.ReadAsStringAsync();
        confirmacion.StatusCode.Should().Be(HttpStatusCode.OK, cuerpo);
        cuerpo.Should().Contain("9876").And.NotContain(C9876);

        var historial = await (await b.Cliente.GetAsync(MiHistorial)).Content.ReadAsStringAsync();
        historial.Should().Contain("1234").And.Contain("9876").And.NotContain(C1234).And.NotContain(C9876);
        (await CantidadEnHistorialAsync(b.Cliente, MiHistorial)).Should().Be(1);

        await using var db = _pg.CrearContexto();
        var bitacora = await db.Bitacora.AsNoTracking()
            .Where(x => x.BecarioId == b.Id.Valor)
            .ToListAsync();
        bitacora.Should().Contain(x => x.Evento == "CodigoDeVerificacionEnviado");
        var modificado = bitacora.Single(x => x.Evento == "DatosDePagoModificados");
        modificado.ActorId.Should().Be(b.Sujeto.Valor);
        modificado.ActorRol.Should().Be("Becario");
        modificado.DatosJson.Should().Contain("1234").And.Contain("9876").And.Contain("Becario");

        (await db.Outbox.AsNoTracking().AnyAsync(x => x.Id == modificado.Id && x.TipoEvento == "DatosDePagoModificados"))
            .Should().BeTrue();
        var enviadoId = bitacora.Single(x => x.Evento == "CodigoDeVerificacionEnviado").Id;
        (await db.Outbox.AsNoTracking().AnyAsync(x => x.Id == enviadoId)).Should().BeFalse();
    }

    [Fact]
    public async Task CA_41_5_Finanzas_modifica_con_su_propio_codigo()
    {
        var b = await SembrarAsync();
        var (fin, finSujeto) = Finanzas();

        (await fin.PostAsJsonAsync(FinSolicitud(b.Id.Valor), DatosFinanzas(C5555)))
            .StatusCode.Should().Be(HttpStatusCode.Accepted);

        var confirmacion = await fin.PostAsJsonAsync(
            FinConfirmacion(b.Id.Valor), DatosFinanzas(C5555, CodigoEmitidoPara(finSujeto)));
        confirmacion.StatusCode.Should().Be(HttpStatusCode.OK, await confirmacion.Content.ReadAsStringAsync());

        (await CantidadEnHistorialAsync(b.Cliente, MiHistorial)).Should().Be(1);
        (await CantidadEnHistorialAsync(fin, FinHistorial(b.Id.Valor))).Should().Be(1);

        await using var db = _pg.CrearContexto();
        var modificado = await db.Bitacora.AsNoTracking()
            .SingleAsync(x => x.BecarioId == b.Id.Valor && x.Evento == "DatosDePagoModificados");
        modificado.ActorId.Should().Be(finSujeto.Valor);
        modificado.ActorRol.Should().Be("AdministradorFinanciero");
        modificado.DatosJson.Should().Contain("AdministradorFinanciero");
    }

    [Fact]
    public async Task Historial_de_dos_modificaciones_muestra_dos_anteriores_y_vigente()
    {
        var b = await SembrarAsync();

        await b.Cliente.PostAsJsonAsync(MiSolicitud, DatosBecario(C9876));
        (await b.Cliente.PostAsJsonAsync(MiConfirmacion, DatosBecario(C9876, CodigoEmitidoPara(b.Sujeto))))
            .StatusCode.Should().Be(HttpStatusCode.OK);

        await b.Cliente.PostAsJsonAsync(MiSolicitud, DatosBecario(C5555));
        (await b.Cliente.PostAsJsonAsync(MiConfirmacion, DatosBecario(C5555, CodigoEmitidoPara(b.Sujeto))))
            .StatusCode.Should().Be(HttpStatusCode.OK);

        var resp = await b.Cliente.GetAsync(MiHistorial);
        resp.StatusCode.Should().Be(HttpStatusCode.OK);
        var json = await LeerJsonAsync(resp);
        json.GetProperty("vigente").GetProperty("numeroEnmascarado").GetString().Should().Be("•••• 5555");
        var anteriores = json.GetProperty("historial").EnumerateArray()
            .Select(x => x.GetProperty("numeroEnmascarado").GetString())
            .ToList();
        anteriores.Should().Equal("•••• 9876", "•••• 1234");
    }

    [Fact]
    public async Task El_codigo_del_becario_no_sirve_para_Finanzas()
    {
        var b = await SembrarAsync();
        var (fin, _) = Finanzas();
        await b.Cliente.PostAsJsonAsync(MiSolicitud, DatosBecario(C5555));

        var r = await fin.PostAsJsonAsync(
            FinConfirmacion(b.Id.Valor), DatosFinanzas(C5555, CodigoEmitidoPara(b.Sujeto)));

        r.StatusCode.Should().Be(HttpStatusCode.UnprocessableEntity);
        (await CantidadEnHistorialAsync(b.Cliente, MiHistorial)).Should().Be(0);
    }

    // ---------- Código ----------

    [Fact]
    public async Task FA_2_Codigo_incorrecto_se_rechaza_informa_intentos_y_el_correcto_sigue_valiendo()
    {
        var b = await SembrarAsync();
        await b.Cliente.PostAsJsonAsync(MiSolicitud, DatosBecario(C9876));
        var correcto = CodigoEmitidoPara(b.Sujeto);
        var malo = correcto == "000000" ? "111111" : "000000";

        var fallo = await b.Cliente.PostAsJsonAsync(MiConfirmacion, DatosBecario(C9876, malo));
        fallo.StatusCode.Should().Be(HttpStatusCode.UnprocessableEntity);
        var json = await LeerJsonAsync(fallo);
        json.GetProperty("title").GetString().Should().Be("Otp.Incorrecto");
        json.GetProperty("detail").GetString().Should().Contain("2");

        (await b.Cliente.PostAsJsonAsync(MiConfirmacion, DatosBecario(C9876, correcto)))
            .StatusCode.Should().Be(HttpStatusCode.OK);
    }

    [Fact]
    public async Task CA_41_2_Tres_incorrectos_invalidan_el_codigo_registra_VerificacionFallida_y_no_cambia()
    {
        var b = await SembrarAsync();
        await b.Cliente.PostAsJsonAsync(MiSolicitud, DatosBecario(C9876));
        var correcto = CodigoEmitidoPara(b.Sujeto);
        var malo = correcto == "000000" ? "111111" : "000000";

        for (var i = 0; i < 3; i++)
            (await b.Cliente.PostAsJsonAsync(MiConfirmacion, DatosBecario(C9876, malo)))
                .StatusCode.Should().Be(HttpStatusCode.UnprocessableEntity);

        (await b.Cliente.PostAsJsonAsync(MiConfirmacion, DatosBecario(C9876, correcto)))
            .StatusCode.Should().Be(HttpStatusCode.UnprocessableEntity);
        (await CantidadEnHistorialAsync(b.Cliente, MiHistorial)).Should().Be(0);

        await using var db = _pg.CrearContexto();
        var fallidas = await db.Bitacora.AsNoTracking()
            .Where(x => x.BecarioId == b.Id.Valor && x.Evento == "VerificacionFallida")
            .ToListAsync();
        fallidas.Should().HaveCount(4);
        var idsFallidas = fallidas.Select(x => x.Id).ToList();
        (await db.Outbox.AsNoTracking().AnyAsync(x => idsFallidas.Contains(x.Id))).Should().BeFalse();
    }

    [Fact]
    public async Task Sin_solicitud_previa_la_confirmacion_se_rechaza()
    {
        var b = await SembrarAsync();

        var r = await b.Cliente.PostAsJsonAsync(MiConfirmacion, DatosBecario(C9876, "123456"));

        r.StatusCode.Should().Be(HttpStatusCode.UnprocessableEntity);
    }

    [Fact]
    public async Task FA_1_Formato_invalido_responde_422_y_no_emite_codigo()
    {
        var b = await SembrarAsync();

        var r = await b.Cliente.PostAsJsonAsync(MiSolicitud, DatosBecario("123"));

        r.StatusCode.Should().Be(HttpStatusCode.UnprocessableEntity);
        _api.Logs.Mensajes.Should().NotContain(m => m.Contains("OTP SIMULADO") && m.Contains(b.Sujeto.Valor.ToString()));
    }

    [Fact]
    public async Task Mismos_datos_responde_422_SinCambios()
    {
        var b = await SembrarAsync();

        var r = await b.Cliente.PostAsJsonAsync(MiSolicitud, DatosBecario(C1234));

        r.StatusCode.Should().Be(HttpStatusCode.UnprocessableEntity);
        (await TituloAsync(r)).Should().Be("DatosDePago.SinCambios");
    }

    [Fact]
    public async Task Cuerpo_vacio_o_malformado_responde_400()
    {
        var b = await SembrarAsync();

        (await b.Cliente.PostAsJsonAsync(MiSolicitud, new Dictionary<string, object?>()))
            .StatusCode.Should().Be(HttpStatusCode.BadRequest);
        (await b.Cliente.PostAsync(MiSolicitud, new StringContent("{ no es json", Encoding.UTF8, "application/json")))
            .StatusCode.Should().Be(HttpStatusCode.BadRequest);
        (await b.Cliente.PostAsync(MiConfirmacion, new StringContent("{ no es json", Encoding.UTF8, "application/json")))
            .StatusCode.Should().Be(HttpStatusCode.BadRequest);
    }

    // ---------- Autorización ----------

    [Theory]
    [InlineData("Coordinador", true)]
    [InlineData("MiembroDelComite", true)]
    [InlineData("Becario", true)]
    [InlineData("AdministradorFinanciero", false)]
    public async Task Rutas_de_Finanzas_niegan_a_roles_sin_permiso_o_sin_segundo_factor(string rol, bool segundoFactor)
    {
        var objetivo = Guid.NewGuid();
        var cliente = _api.ConToken(ApiDePrueba.Token(
            UsuarioId.Nuevo(), new[] { rol }, rol == "Becario" ? BecarioId.Nuevo() : null, segundoFactor: segundoFactor));

        (await cliente.PostAsJsonAsync(FinSolicitud(objetivo), DatosFinanzas(C5555))).StatusCode.Should().Be(HttpStatusCode.Forbidden);
        (await cliente.PostAsJsonAsync(FinConfirmacion(objetivo), DatosFinanzas(C5555, "123456"))).StatusCode.Should().Be(HttpStatusCode.Forbidden);
        (await cliente.GetAsync(FinHistorial(objetivo))).StatusCode.Should().Be(HttpStatusCode.Forbidden);
    }

    [Fact]
    public async Task Finanzas_no_puede_usar_las_rutas_de_mi_beca()
    {
        var (fin, _) = Finanzas();

        (await fin.PostAsJsonAsync(MiSolicitud, DatosBecario(C5555))).StatusCode.Should().Be(HttpStatusCode.Forbidden);
        (await fin.PostAsJsonAsync(MiConfirmacion, DatosBecario(C5555, "123456"))).StatusCode.Should().Be(HttpStatusCode.Forbidden);
        (await fin.GetAsync(MiHistorial)).StatusCode.Should().Be(HttpStatusCode.Forbidden);
    }

    [Fact]
    public async Task Sin_token_responde_401()
    {
        var anonimo = _api.CreateClient();

        (await anonimo.PostAsJsonAsync(MiSolicitud, DatosBecario(C5555))).StatusCode.Should().Be(HttpStatusCode.Unauthorized);
        (await anonimo.GetAsync(FinHistorial(Guid.NewGuid()))).StatusCode.Should().Be(HttpStatusCode.Unauthorized);
    }

    [Fact]
    public async Task Anti_IDOR_el_becario_no_puede_apuntar_a_otro_ni_declararse_Finanzas()
    {
        var a = await SembrarAsync();
        var b = await SembrarAsync(C1111);

        // El cuerpo intenta colar los campos que solo fija la ruta.
        var cuerpoA = DatosBecario(C9876);
        cuerpoA["comoFinanzas"] = true;
        cuerpoA["becarioIdObjetivo"] = b.Id.Valor;
        (await a.Cliente.PostAsJsonAsync(MiSolicitud, cuerpoA)).StatusCode.Should().Be(HttpStatusCode.Accepted);

        var conCodigo = DatosBecario(C9876, CodigoEmitidoPara(a.Sujeto));
        conCodigo["comoFinanzas"] = true;
        conCodigo["becarioIdObjetivo"] = b.Id.Valor;
        (await a.Cliente.PostAsJsonAsync(MiConfirmacion, conCodigo)).StatusCode.Should().Be(HttpStatusCode.OK);

        (await CantidadEnHistorialAsync(a.Cliente, MiHistorial)).Should().Be(1);
        (await CantidadEnHistorialAsync(b.Cliente, MiHistorial)).Should().Be(0);
        (await (await b.Cliente.GetAsync(MisDatos)).Content.ReadAsStringAsync()).Should().Contain("1111");
    }

    // ---------- Ruta de Finanzas ----------

    [Fact]
    public async Task Finanzas_con_becario_inexistente_responde_404()
    {
        var (fin, _) = Finanzas();

        (await fin.PostAsJsonAsync(FinSolicitud(Guid.NewGuid()), DatosFinanzas(C5555))).StatusCode.Should().Be(HttpStatusCode.NotFound);
        (await fin.GetAsync(FinHistorial(Guid.NewGuid()))).StatusCode.Should().Be(HttpStatusCode.NotFound);
    }

    [Fact]
    public async Task Finanzas_con_becarioId_vacio_responde_400()
    {
        var (fin, _) = Finanzas();

        (await fin.PostAsJsonAsync(FinSolicitud(Guid.Empty), DatosFinanzas(C5555))).StatusCode.Should().Be(HttpStatusCode.BadRequest);
        (await fin.GetAsync(FinHistorial(Guid.Empty))).StatusCode.Should().Be(HttpStatusCode.BadRequest);
    }

    // ---------- Servicio OTP caído ----------

    [Fact]
    public async Task Servicio_OTP_caido_responde_503_en_ambos_pasos_y_no_cambia_nada()
    {
        var b = await SembrarAsync();
        _api.Otp.Caido = true;

        (await b.Cliente.PostAsJsonAsync(MiSolicitud, DatosBecario(C9876))).StatusCode.Should().Be(HttpStatusCode.ServiceUnavailable);
        (await b.Cliente.PostAsJsonAsync(MiConfirmacion, DatosBecario(C9876, "123456"))).StatusCode.Should().Be(HttpStatusCode.ServiceUnavailable);

        _api.Otp.Caido = false;
        (await CantidadEnHistorialAsync(b.Cliente, MiHistorial)).Should().Be(0);
    }

    // ---------- Concurrencia ----------

    [Fact]
    public async Task Becario_y_Finanzas_confirman_a_la_vez_uno_gana_y_el_otro_recibe_409()
    {
        var b = await SembrarAsync();
        var (fin, finSujeto) = Finanzas();
        (await b.Cliente.PostAsJsonAsync(MiSolicitud, DatosBecario(C9876))).StatusCode.Should().Be(HttpStatusCode.Accepted);
        (await fin.PostAsJsonAsync(FinSolicitud(b.Id.Valor), DatosFinanzas(C5555))).StatusCode.Should().Be(HttpStatusCode.Accepted);
        var codigoBecario = CodigoEmitidoPara(b.Sujeto);
        var codigoFinanzas = CodigoEmitidoPara(finSujeto);

        _api.Otp.ArmarBarrera(2);
        try
        {
            var respuestas = await Task.WhenAll(
                b.Cliente.PostAsJsonAsync(MiConfirmacion, DatosBecario(C9876, codigoBecario)),
                fin.PostAsJsonAsync(FinConfirmacion(b.Id.Valor), DatosFinanzas(C5555, codigoFinanzas)));

            respuestas.Select(r => r.StatusCode).Should()
                .BeEquivalentTo(new[] { HttpStatusCode.OK, HttpStatusCode.Conflict });
        }
        finally { _api.Otp.ArmarBarrera(0); }

        (await CantidadEnHistorialAsync(b.Cliente, MiHistorial)).Should().Be(1);
    }

    // ---------- No filtración ----------

    [Fact]
    public async Task Ni_respuestas_ni_logs_ni_bitacora_contienen_el_numero_completo_y_el_codigo_no_sale_en_respuestas()
    {
        var b = await SembrarAsync();
        var respuestas = new List<string>();

        async Task<HttpResponseMessage> Enviar(string ruta, object cuerpo)
        {
            var r = await b.Cliente.PostAsJsonAsync(ruta, cuerpo);
            respuestas.Add(await r.Content.ReadAsStringAsync());
            return r;
        }

        await Enviar(MiSolicitud, DatosBecario(C9876));
        var correcto = CodigoEmitidoPara(b.Sujeto);
        var malo = correcto == "000000" ? "111111" : "000000";
        await Enviar(MiConfirmacion, DatosBecario(C9876, malo));
        await Enviar(MiConfirmacion, DatosBecario(C9876, correcto));
        respuestas.Add(await (await b.Cliente.GetAsync(MiHistorial)).Content.ReadAsStringAsync());
        respuestas.Add(await (await b.Cliente.GetAsync(MisDatos)).Content.ReadAsStringAsync());

        foreach (var cuerpo in respuestas)
        {
            cuerpo.Should().NotContain(C1234).And.NotContain(C9876).And.NotContain(correcto).And.NotContain(malo);
        }

        _api.Logs.Mensajes.Should().NotContain(m => m.Contains(C1234) || m.Contains(C9876));
        _api.Logs.Mensajes.Where(m => !m.Contains("OTP SIMULADO"))
            .Should().NotContain(m => m.Contains(correcto) || m.Contains(malo));

        await using var cn = new NpgsqlConnection(_pg.CadenaDeConexion);
        await cn.OpenAsync();
        foreach (var tabla in new[] { "desembolsos.bitacora", "desembolsos.outbox" })
        {
            await using var cmd = new NpgsqlCommand(
                $"SELECT row_to_json(t)::text FROM {tabla} t WHERE row_to_json(t)::text LIKE @titular", cn);
            cmd.Parameters.AddWithValue("titular", $"%{b.Id.Valor}%");
            await using var lector = await cmd.ExecuteReaderAsync();
            lector.HasRows.Should().BeTrue();
            while (await lector.ReadAsync())
            {
                var fila = lector.GetString(0);
                fila.Should().NotContain(C1234).And.NotContain(C9876).And.NotContain(correcto).And.NotContain(malo);
            }
        }
    }
}
