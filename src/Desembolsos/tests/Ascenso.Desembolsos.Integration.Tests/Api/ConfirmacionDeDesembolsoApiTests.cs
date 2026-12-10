using System.Net;
using System.Net.Http.Json;
using System.Text;
using System.Text.Json;
using System.Text.RegularExpressions;
using Ascenso.Desembolsos.Application.Abstracciones;
using Ascenso.Desembolsos.Application.Calendario;
using Ascenso.Desembolsos.Domain.Calendario;
using Ascenso.Desembolsos.Domain.Comun;
using Ascenso.Desembolsos.Infrastructure.Persistencia;
using Ascenso.Desembolsos.Integration.Tests.Infraestructura;
using Microsoft.EntityFrameworkCore;
using Npgsql;

namespace Ascenso.Desembolsos.Integration.Tests.Api;

[Collection(PostgresCollection.Nombre)]
public sealed class ConfirmacionDeDesembolsoApiTests : IDisposable
{
    private const string Banco = "Banco Uno";
    private const string Tipo = "Ahorro";
    private const string Cuenta1234 = "01020000000000001234";
    private const string Cuenta9876 = "01020000000000009876";
    private const string IdBecario = "V-12345678";
    private static readonly DateOnly FechaProgramada = new(2026, 3, 1);
    private static readonly DateOnly FechaPago = new(2026, 3, 1);

    private readonly PostgresFixture _pg;
    private readonly ApiDePrueba _api;

    public ConfirmacionDeDesembolsoApiTests(PostgresFixture pg)
    {
        _pg = pg;
        _api = new ApiDePrueba(pg);
    }

    public void Dispose() => _api.Dispose();

    private static string RutaProgramados(DateOnly? fecha = null, Guid? programa = null)
    {
        var qs = new List<string>();
        if (fecha is { } f) qs.Add($"fecha={f:yyyy-MM-dd}");
        if (programa is { } p) qs.Add($"programa={p}");
        return "/api/desembolsos/programados" + (qs.Count == 0 ? "" : "?" + string.Join("&", qs));
    }

    private static string RutaSolicitud(Guid desembolsoId) =>
        $"/api/desembolsos/{desembolsoId}/confirmacion/solicitud";

    private static string RutaConfirmacion(Guid desembolsoId) =>
        $"/api/desembolsos/{desembolsoId}/confirmacion";

    private (HttpClient Cliente, UsuarioId Sujeto) Finanzas(bool segundoFactor = true)
    {
        var sujeto = UsuarioId.Nuevo();
        var cliente = _api.ConToken(ApiDePrueba.Token(
            sujeto,
            new[] { RolesDeAscenso.AdministradorFinanciero },
            null,
            identificacion: null,
            segundoFactor: segundoFactor));
        return (cliente, sujeto);
    }

    private sealed record EscenarioApi(
        BecaId Beca,
        BecarioId Becario,
        UsuarioId SujetoBecario,
        HttpClient ClienteBecario,
        Guid ProgramaId,
        Guid DesembolsoId);

    private async Task<EscenarioApi> SembrarDesembolsoProgramadoAsync(
        decimal monto = 300m, DateOnly? fecha = null, string cuenta = Cuenta1234)
    {
        var beca = BecaId.Nuevo();
        var becario = BecarioId.Nuevo();
        var sujetoBecario = UsuarioId.Nuevo();
        var programaId = Guid.NewGuid();
        var fechaDesembolso = fecha ?? FechaProgramada;

        _api.Seguimiento.Registrar(beca, becario, EstadoDeLaBeca.Activa);

        // 1. El becario registra sus datos de pago a través de la API real (HU-40).
        var clienteBecario = _api.ConToken(ApiDePrueba.Token(sujetoBecario, new[] { RolesDeAscenso.Becario }, becario));
        var regDatos = await clienteBecario.PostAsJsonAsync("/api/desembolsos/mi-beca/datos-de-pago", new
        {
            becaId = beca.Valor,
            banco = Banco,
            tipoDeCuenta = Tipo,
            numeroDeCuenta = cuenta,
            titular = new { nombre = "Ana Pérez", identificacion = IdBecario },
            confirmaTitularTercero = false
        });
        regDatos.StatusCode.Should().Be(HttpStatusCode.Created, await regDatos.Content.ReadAsStringAsync());

        // 2. Réplica local de la beca para poder programar el calendario (HU-42).
        await using (var db = _pg.CrearContexto())
        {
            await new BecasParaPagosRepository(db).AgregarAsync(
                new BecaParaPagos(
                    beca, becario, programaId, UniversidadId.Nuevo(), EstadoDeLaBeca.Activa,
                    Dinero.Crear(1200m, "USD").Valor, PeriodoAcademico.Crear("2026-1").Valor,
                    false, false, 1, DateTimeOffset.UtcNow),
                CancellationToken.None);
            await db.SaveChangesAsync();
        }

        // 3. El Administrador financiero programa el calendario por API (HU-42).
        var (finanzas, _) = Finanzas();
        var prog = await finanzas.PostAsJsonAsync($"/api/desembolsos/becas/{beca.Valor}/calendario", new
        {
            modalidad = "Mensual",
            desembolsos = new[]
            {
                new { monto, fecha = fechaDesembolso.ToString("yyyy-MM-dd"), destinatario = "Becario" }
            }
        });
        prog.StatusCode.Should().Be(HttpStatusCode.Created, await prog.Content.ReadAsStringAsync());
        var calJson = await prog.Content.ReadFromJsonAsync<JsonElement>();
        var desembolsoId = calJson.GetProperty("desembolsos")[0].GetProperty("id").GetGuid();

        return new EscenarioApi(beca, becario, sujetoBecario, clienteBecario, programaId, desembolsoId);
    }

    private static Dictionary<string, object?> CuerpoPago(
        BecarioId becario,
        decimal? monto = 300m,
        DateOnly? fechaDePago = null,
        string? metodo = "Transferencia",
        string? referencia = "REF-API-001",
        string? destinatarioTipo = "Becario",
        bool parcial = false,
        string? codigo = null)
    {
        var d = new Dictionary<string, object?>
        {
            ["fechaDePago"] = (fechaDePago ?? FechaPago).ToString("yyyy-MM-dd"),
            ["monto"] = monto,
            ["moneda"] = "USD",
            ["metodo"] = metodo,
            ["referencia"] = referencia,
            ["destinatarioTipo"] = destinatarioTipo,
            ["destinatarioId"] = destinatarioTipo is null ? null : becario.Valor,
            ["confirmaPagoParcial"] = parcial
        };
        if (codigo is not null)
            d["codigo"] = codigo;
        return d;
    }

    private string CodigoEmitidoPara(UsuarioId actor)
    {
        var linea = _api.Logs.Mensajes.Last(m => m.Contains("OTP SIMULADO") && m.Contains(actor.Valor.ToString()));
        return Regex.Match(linea, @"(\d{6})\s*$").Groups[1].Value;
    }

    private static async Task<JsonElement> LeerJsonAsync(HttpResponseMessage r) =>
        await r.Content.ReadFromJsonAsync<JsonElement>();

    // ---------- CA-43.1 de punta a punta y GET /programados ----------

    [Fact]
    public async Task CA_43_1_flujo_completo_lista_programado_solicita_codigo_confirma_y_publica_DesembolsoPagado()
    {
        var esc = await SembrarDesembolsoProgramadoAsync(300m);
        var (finanzas, sujetoFinanzas) = Finanzas();

        var listaAntes = await finanzas.GetAsync(RutaProgramados(FechaProgramada, esc.ProgramaId));
        listaAntes.StatusCode.Should().Be(HttpStatusCode.OK, await listaAntes.Content.ReadAsStringAsync());
        var filasAntes = (await LeerJsonAsync(listaAntes)).EnumerateArray().ToList();
        filasAntes.Should().ContainSingle(x => x.GetProperty("desembolsoId").GetGuid() == esc.DesembolsoId);

        var solicitud = await finanzas.PostAsJsonAsync(
            RutaSolicitud(esc.DesembolsoId), CuerpoPago(esc.Becario));
        solicitud.StatusCode.Should().Be(HttpStatusCode.Accepted, await solicitud.Content.ReadAsStringAsync());
        (await LeerJsonAsync(solicitud)).TryGetProperty("venceEn", out _).Should().BeTrue();

        var codigo = CodigoEmitidoPara(sujetoFinanzas);
        var confirmacion = await finanzas.PostAsJsonAsync(
            RutaConfirmacion(esc.DesembolsoId), CuerpoPago(esc.Becario, codigo: codigo));
        var cuerpoConfirmacion = await confirmacion.Content.ReadAsStringAsync();
        confirmacion.StatusCode.Should().Be(HttpStatusCode.OK, cuerpoConfirmacion);

        var json = JsonDocument.Parse(cuerpoConfirmacion).RootElement;
        json.GetProperty("pagado").GetProperty("id").GetGuid().Should().Be(esc.DesembolsoId);
        json.GetProperty("pagado").GetProperty("estado").GetString().Should().Be("Pagado");
        json.GetProperty("pagado").GetProperty("monto").GetDecimal().Should().Be(300m);
        json.GetProperty("diferencia").ValueKind.Should().Be(JsonValueKind.Null);

        var listaDespues = await finanzas.GetAsync(RutaProgramados(FechaProgramada, esc.ProgramaId));
        (await LeerJsonAsync(listaDespues)).EnumerateArray()
            .Should().NotContain(x => x.GetProperty("desembolsoId").GetGuid() == esc.DesembolsoId);

        await using var db = _pg.CrearContexto();
        var bitacora = await db.Bitacora.AsNoTracking()
            .SingleAsync(b => b.BecarioId == esc.Becario.Valor && b.Evento == nameof(DesembolsoPagado));
        bitacora.ActorId.Should().Be(sujetoFinanzas.Valor);
        bitacora.DatosJson.Should().Contain("REF-API-001").And.Contain("1234").And.NotContain(Cuenta1234);

        var outbox = await db.Outbox.AsNoTracking().SingleAsync(o => o.Id == bitacora.Id);
        outbox.TipoEvento.Should().Be(nameof(DesembolsoPagado));
        outbox.PayloadJson.Should().Contain("300").And.Contain("REF-API-001").And.NotContain(Cuenta1234);
        using var evento = JsonDocument.Parse(outbox.PayloadJson);
        evento.RootElement.GetProperty("periodo").GetString().Should().Be("2026-1");
    }

    // ---------- CA-41.6: datos de pago vigentes al confirmar ----------

    [Fact]
    public async Task CA_41_6_confirmar_despues_de_modificar_datos_de_pago_usa_la_cuenta_vigente()
    {
        var esc = await SembrarDesembolsoProgramadoAsync(300m, cuenta: Cuenta1234);

        // El becario cambia su cuenta de 1234 a 9876 después de programado el calendario.
        var solMod = await esc.ClienteBecario.PostAsJsonAsync(
            "/api/desembolsos/mi-beca/datos-de-pago/modificacion/solicitud", new
            {
                banco = Banco,
                tipoDeCuenta = Tipo,
                numeroDeCuenta = Cuenta9876,
                titular = new { nombre = "Ana Pérez", identificacion = IdBecario },
                confirmaTitularTercero = false
            });
        solMod.StatusCode.Should().Be(HttpStatusCode.Accepted);
        var confMod = await esc.ClienteBecario.PostAsJsonAsync(
            "/api/desembolsos/mi-beca/datos-de-pago/modificacion/confirmacion", new
            {
                banco = Banco,
                tipoDeCuenta = Tipo,
                numeroDeCuenta = Cuenta9876,
                titular = new { nombre = "Ana Pérez", identificacion = IdBecario },
                confirmaTitularTercero = false,
                codigo = CodigoEmitidoPara(esc.SujetoBecario)
            });
        confMod.StatusCode.Should().Be(HttpStatusCode.OK);

        var (finanzas, sujetoFinanzas) = Finanzas();
        (await finanzas.PostAsJsonAsync(RutaSolicitud(esc.DesembolsoId), CuerpoPago(esc.Becario)))
            .StatusCode.Should().Be(HttpStatusCode.Accepted);
        var confirmacion = await finanzas.PostAsJsonAsync(
            RutaConfirmacion(esc.DesembolsoId), CuerpoPago(esc.Becario, codigo: CodigoEmitidoPara(sujetoFinanzas)));
        confirmacion.StatusCode.Should().Be(HttpStatusCode.OK);

        await using var db = _pg.CrearContexto();
        var evento = await db.Bitacora.AsNoTracking()
            .SingleAsync(b => b.BecarioId == esc.Becario.Valor && b.Evento == nameof(DesembolsoPagado));
        evento.DatosJson.Should().Contain("9876").And.NotContain(Cuenta9876).And.NotContain("1234");
    }

    // ---------- Validaciones de negocio y pago parcial (CA-43.2, FA-1, FA-2, CA-43.6) ----------

    [Fact]
    public async Task CA_43_2_monto_mayor_al_programado_responde_422_y_sigue_Programado()
    {
        var esc = await SembrarDesembolsoProgramadoAsync(300m);
        var (finanzas, _) = Finanzas();

        var r = await finanzas.PostAsJsonAsync(
            RutaSolicitud(esc.DesembolsoId), CuerpoPago(esc.Becario, monto: 350m));

        r.StatusCode.Should().Be(HttpStatusCode.UnprocessableEntity);
        (await LeerJsonAsync(r)).GetProperty("title").GetString().Should().Be("Desembolso.MontoSuperaLoProgramado");

        await using var db = _pg.CrearContexto();
        (await db.Desembolsos.AsNoTracking().SingleAsync(d => d.DesembolsoId == esc.DesembolsoId))
            .Estado.Should().Be("Programado");
    }

    [Fact]
    public async Task FA_1_datos_incompletos_responden_400_senalando_el_campo_y_no_emiten_codigo()
    {
        var esc = await SembrarDesembolsoProgramadoAsync(300m);
        var (finanzas, sujetoFinanzas) = Finanzas();

        var r = await finanzas.PostAsJsonAsync(
            RutaSolicitud(esc.DesembolsoId), CuerpoPago(esc.Becario, referencia: ""));

        r.StatusCode.Should().Be(HttpStatusCode.BadRequest);
        (await LeerJsonAsync(r)).GetProperty("detail").GetString().Should().Contain("referencia");
        _api.Logs.Mensajes.Should().NotContain(m => m.Contains("OTP SIMULADO") && m.Contains(sujetoFinanzas.Valor.ToString()));
    }

    [Fact]
    public async Task Fecha_de_pago_futura_responde_422()
    {
        var esc = await SembrarDesembolsoProgramadoAsync(300m);
        var (finanzas, _) = Finanzas();
        var futura = DateOnly.FromDateTime(DateTime.UtcNow).AddDays(5);

        var r = await finanzas.PostAsJsonAsync(
            RutaSolicitud(esc.DesembolsoId), CuerpoPago(esc.Becario, fechaDePago: futura));

        r.StatusCode.Should().Be(HttpStatusCode.UnprocessableEntity);
        (await LeerJsonAsync(r)).GetProperty("title").GetString().Should().Be("Desembolso.FechaDePagoFutura");
    }

    [Fact]
    public async Task CA_43_6_pago_parcial_exige_confirmar_y_luego_devuelve_Pagado_y_nuevo_Programado()
    {
        var esc = await SembrarDesembolsoProgramadoAsync(300m);
        var (finanzas, sujetoFinanzas) = Finanzas();

        var sinConfirmar = await finanzas.PostAsJsonAsync(
            RutaSolicitud(esc.DesembolsoId), CuerpoPago(esc.Becario, monto: 200m, parcial: false));
        sinConfirmar.StatusCode.Should().Be(HttpStatusCode.UnprocessableEntity);
        (await LeerJsonAsync(sinConfirmar)).GetProperty("title").GetString()
            .Should().Be("Desembolso.PagoParcialSinConfirmar");

        (await finanzas.PostAsJsonAsync(
            RutaSolicitud(esc.DesembolsoId), CuerpoPago(esc.Becario, monto: 200m, parcial: true)))
            .StatusCode.Should().Be(HttpStatusCode.Accepted);

        var confirmacion = await finanzas.PostAsJsonAsync(
            RutaConfirmacion(esc.DesembolsoId),
            CuerpoPago(esc.Becario, monto: 200m, parcial: true, codigo: CodigoEmitidoPara(sujetoFinanzas)));
        confirmacion.StatusCode.Should().Be(HttpStatusCode.OK);

        var json = await LeerJsonAsync(confirmacion);
        json.GetProperty("pagado").GetProperty("monto").GetDecimal().Should().Be(200m);
        json.GetProperty("pagado").GetProperty("estado").GetString().Should().Be("Pagado");
        json.GetProperty("diferencia").GetProperty("monto").GetDecimal().Should().Be(100m);
        json.GetProperty("diferencia").GetProperty("estado").GetString().Should().Be("Programado");
    }

    // ---------- Estado de la beca y Seguimiento (CA-43.3 y 503) ----------

    [Theory]
    [InlineData(EstadoDeLaBeca.Revocada)]
    [InlineData(EstadoDeLaBeca.Suspendida)]
    public async Task CA_43_3_beca_revocada_o_suspendida_al_confirmar_responde_422_e_informa_el_estado(
        EstadoDeLaBeca nuevoEstado)
    {
        var esc = await SembrarDesembolsoProgramadoAsync(300m);
        var (finanzas, sujetoFinanzas) = Finanzas();

        (await finanzas.PostAsJsonAsync(RutaSolicitud(esc.DesembolsoId), CuerpoPago(esc.Becario)))
            .StatusCode.Should().Be(HttpStatusCode.Accepted);
        var codigo = CodigoEmitidoPara(sujetoFinanzas);

        // La beca cambia de estado mientras el Administrador financiero ingresa el código.
        _api.Seguimiento.Registrar(esc.Beca, esc.Becario, nuevoEstado);

        var r = await finanzas.PostAsJsonAsync(
            RutaConfirmacion(esc.DesembolsoId), CuerpoPago(esc.Becario, codigo: codigo));

        r.StatusCode.Should().Be(HttpStatusCode.UnprocessableEntity);
        var json = await LeerJsonAsync(r);
        json.GetProperty("title").GetString().Should().Be("Calendario.BecaNoHabilitada");
        json.GetProperty("detail").GetString().Should().Contain(nuevoEstado.ToString());
    }

    [Fact]
    public async Task Seguimiento_no_disponible_al_confirmar_responde_503_y_no_confirma()
    {
        var esc = await SembrarDesembolsoProgramadoAsync(300m);
        var (finanzas, sujetoFinanzas) = Finanzas();

        (await finanzas.PostAsJsonAsync(RutaSolicitud(esc.DesembolsoId), CuerpoPago(esc.Becario)))
            .StatusCode.Should().Be(HttpStatusCode.Accepted);
        var codigo = CodigoEmitidoPara(sujetoFinanzas);

        _api.Seguimiento.Falla = new HttpRequestException("Seguimiento no disponible");
        try
        {
            var r = await finanzas.PostAsJsonAsync(
                RutaConfirmacion(esc.DesembolsoId), CuerpoPago(esc.Becario, codigo: codigo));

            r.StatusCode.Should().Be(HttpStatusCode.ServiceUnavailable);
            (await LeerJsonAsync(r)).GetProperty("title").GetString()
                .Should().Be("Calendario.EstadoDeBecaNoVerificable");
        }
        finally
        {
            _api.Seguimiento.Falla = null;
        }
    }

    // ---------- Código OTP: incorrecto, agotado y reinicio (CA-43.4, FA-5, FA-6) ----------

    [Fact]
    public async Task CA_43_4_FA_5_y_FA_6_intentos_agotados_invalidan_el_codigo_y_reiniciar_permite_confirmar()
    {
        var esc = await SembrarDesembolsoProgramadoAsync(300m);
        var (finanzas, sujetoFinanzas) = Finanzas();

        (await finanzas.PostAsJsonAsync(RutaSolicitud(esc.DesembolsoId), CuerpoPago(esc.Becario)))
            .StatusCode.Should().Be(HttpStatusCode.Accepted);
        var primero = CodigoEmitidoPara(sujetoFinanzas);
        var incorrecto = primero == "000000" ? "111111" : "000000";

        // FA-5: primer intento incorrecto informa 2 intentos restantes.
        var fallo1 = await finanzas.PostAsJsonAsync(
            RutaConfirmacion(esc.DesembolsoId), CuerpoPago(esc.Becario, codigo: incorrecto));
        fallo1.StatusCode.Should().Be(HttpStatusCode.UnprocessableEntity);
        var json1 = await LeerJsonAsync(fallo1);
        json1.GetProperty("title").GetString().Should().Be("Otp.Incorrecto");
        json1.GetProperty("detail").GetString().Should().Contain("2");

        // CA-43.4: agotar los 3 intentos invalida el código y registra VerificacionFallida.
        await finanzas.PostAsJsonAsync(RutaConfirmacion(esc.DesembolsoId), CuerpoPago(esc.Becario, codigo: incorrecto));
        var agotado = await finanzas.PostAsJsonAsync(
            RutaConfirmacion(esc.DesembolsoId), CuerpoPago(esc.Becario, codigo: incorrecto));
        agotado.StatusCode.Should().Be(HttpStatusCode.UnprocessableEntity);
        (await LeerJsonAsync(agotado)).GetProperty("title").GetString().Should().Be("Otp.IntentosAgotados");

        (await finanzas.PostAsJsonAsync(RutaConfirmacion(esc.DesembolsoId), CuerpoPago(esc.Becario, codigo: primero)))
            .StatusCode.Should().Be(HttpStatusCode.UnprocessableEntity);

        // FA-6: reiniciar la confirmación emite un código nuevo con el que sí se confirma.
        (await finanzas.PostAsJsonAsync(RutaSolicitud(esc.DesembolsoId), CuerpoPago(esc.Becario)))
            .StatusCode.Should().Be(HttpStatusCode.Accepted);
        var nuevo = CodigoEmitidoPara(sujetoFinanzas);

        var exito = await finanzas.PostAsJsonAsync(
            RutaConfirmacion(esc.DesembolsoId), CuerpoPago(esc.Becario, codigo: nuevo));
        exito.StatusCode.Should().Be(HttpStatusCode.OK);
    }

    // ---------- Doble confirmación concurrente (CA-43.5) ----------

    [Fact]
    public async Task CA_43_5_dos_confirmaciones_simultaneas_responden_200_y_409_con_un_solo_efecto()
    {
        var esc = await SembrarDesembolsoProgramadoAsync(300m);
        var (fin1, sujeto1) = Finanzas();
        var (fin2, sujeto2) = Finanzas();

        (await fin1.PostAsJsonAsync(RutaSolicitud(esc.DesembolsoId), CuerpoPago(esc.Becario)))
            .StatusCode.Should().Be(HttpStatusCode.Accepted);
        var codigo1 = CodigoEmitidoPara(sujeto1);

        (await fin2.PostAsJsonAsync(RutaSolicitud(esc.DesembolsoId), CuerpoPago(esc.Becario)))
            .StatusCode.Should().Be(HttpStatusCode.Accepted);
        var codigo2 = CodigoEmitidoPara(sujeto2);

        _api.Otp.ArmarBarrera(2);
        try
        {
            var respuestas = await Task.WhenAll(
                fin1.PostAsJsonAsync(RutaConfirmacion(esc.DesembolsoId), CuerpoPago(esc.Becario, codigo: codigo1)),
                fin2.PostAsJsonAsync(RutaConfirmacion(esc.DesembolsoId), CuerpoPago(esc.Becario, codigo: codigo2)));

            respuestas.Select(r => r.StatusCode).Should()
                .BeEquivalentTo(new[] { HttpStatusCode.OK, HttpStatusCode.Conflict });

            var conflicto = respuestas.Single(r => r.StatusCode == HttpStatusCode.Conflict);
            (await LeerJsonAsync(conflicto)).GetProperty("title").GetString().Should().Be("Desembolso.YaProcesado");
        }
        finally
        {
            _api.Otp.ArmarBarrera(0);
        }

        await using var db = _pg.CrearContexto();
        (await db.Bitacora.CountAsync(b => b.BecarioId == esc.Becario.Valor && b.Evento == nameof(DesembolsoPagado)))
            .Should().Be(1);
    }

    // ---------- Autorización (RN-12: 401 y 403) ----------

    [Fact]
    public async Task Sin_token_los_tres_endpoints_responden_401()
    {
        var id = Guid.NewGuid();
        using var anonimo = _api.CreateClient();

        (await anonimo.GetAsync(RutaProgramados())).StatusCode.Should().Be(HttpStatusCode.Unauthorized);
        (await anonimo.PostAsJsonAsync(RutaSolicitud(id), new { })).StatusCode.Should().Be(HttpStatusCode.Unauthorized);
        (await anonimo.PostAsJsonAsync(RutaConfirmacion(id), new { })).StatusCode.Should().Be(HttpStatusCode.Unauthorized);
    }

    [Theory]
    [InlineData("Becario", true)]
    [InlineData("Coordinador", true)]
    [InlineData("MiembroDelComite", true)]
    [InlineData("AdministradorFinanciero", false)]
    public async Task Roles_sin_permiso_o_sin_segundo_factor_reciben_403_y_no_alteran_el_desembolso(
        string rol, bool segundoFactor)
    {
        var esc = await SembrarDesembolsoProgramadoAsync(300m);
        using var cliente = _api.ConToken(ApiDePrueba.Token(
            UsuarioId.Nuevo(),
            new[] { rol },
            rol == "Becario" ? esc.Becario : null,
            segundoFactor: segundoFactor));

        (await cliente.GetAsync(RutaProgramados())).StatusCode.Should().Be(HttpStatusCode.Forbidden);
        (await cliente.PostAsJsonAsync(RutaSolicitud(esc.DesembolsoId), CuerpoPago(esc.Becario)))
            .StatusCode.Should().Be(HttpStatusCode.Forbidden);
        (await cliente.PostAsJsonAsync(RutaConfirmacion(esc.DesembolsoId), CuerpoPago(esc.Becario, codigo: "123456")))
            .StatusCode.Should().Be(HttpStatusCode.Forbidden);

        await using var db = _pg.CrearContexto();
        (await db.Desembolsos.AsNoTracking().SingleAsync(d => d.DesembolsoId == esc.DesembolsoId))
            .Estado.Should().Be("Programado");
    }

    [Fact]
    public async Task Cuerpos_malformados_o_desembolso_inexistente_responden_400_y_404()
    {
        var (finanzas, _) = Finanzas();
        var inexistente = Guid.NewGuid();
        var becario = BecarioId.Nuevo();

        (await finanzas.PostAsync(
            RutaSolicitud(inexistente), new StringContent("{ malformado", Encoding.UTF8, "application/json")))
            .StatusCode.Should().Be(HttpStatusCode.BadRequest);
        (await finanzas.PostAsJsonAsync(RutaSolicitud(inexistente), CuerpoPago(becario)))
            .StatusCode.Should().Be(HttpStatusCode.NotFound);
    }

    [Fact]
    public async Task Ni_respuestas_ni_logs_ni_tablas_filtran_el_numero_de_cuenta_ni_el_codigo_OTP()
    {
        var esc = await SembrarDesembolsoProgramadoAsync(300m, cuenta: Cuenta1234);
        var (finanzas, sujetoFinanzas) = Finanzas();

        var r1 = await finanzas.PostAsJsonAsync(RutaSolicitud(esc.DesembolsoId), CuerpoPago(esc.Becario));
        var texto1 = await r1.Content.ReadAsStringAsync();
        var codigo = CodigoEmitidoPara(sujetoFinanzas);
        var r2 = await finanzas.PostAsJsonAsync(
            RutaConfirmacion(esc.DesembolsoId), CuerpoPago(esc.Becario, codigo: codigo));
        var texto2 = await r2.Content.ReadAsStringAsync();

        texto1.Should().NotContain(Cuenta1234).And.NotContain(codigo);
        texto2.Should().NotContain(Cuenta1234).And.NotContain(codigo);

        _api.Logs.Mensajes.Where(m => !m.Contains("OTP SIMULADO"))
            .Should().NotContain(m => m.Contains(Cuenta1234) || m.Contains(codigo));

        await using var cn = new NpgsqlConnection(_pg.CadenaDeConexion);
        await cn.OpenAsync();
        foreach (var tabla in new[] { "desembolsos.bitacora", "desembolsos.outbox" })
        {
            await using var cmd = new NpgsqlCommand($"SELECT row_to_json(t)::text FROM {tabla} t", cn);
            await using var lector = await cmd.ExecuteReaderAsync();
            while (await lector.ReadAsync())
            {
                var fila = lector.GetString(0);
                fila.Should().NotContain(Cuenta1234).And.NotContain(codigo);
            }
        }
    }
}
