using System.Net;
using System.Net.Http.Json;
using System.Text;
using System.Text.Json;
using System.Text.RegularExpressions;
using Ascenso.Desembolsos.Application.Abstracciones;
using Ascenso.Desembolsos.Application.Calendario;
using Ascenso.Desembolsos.Application.Desembolsos;
using Ascenso.Desembolsos.Domain.Calendario;
using Ascenso.Desembolsos.Domain.Comun;
using Ascenso.Desembolsos.Infrastructure.Persistencia;
using Ascenso.Desembolsos.Integration.Tests.Infraestructura;
using MediatR;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace Ascenso.Desembolsos.Integration.Tests.Api;

[Collection(PostgresCollection.Nombre)]
public sealed class ResolucionDeDesembolsoApiTests : IDisposable
{
    private const string Banco = "Banco Uno";
    private const string Tipo = "Ahorro";
    private const string Cuenta1234 = "01020000000000001234";
    private const string IdBecario = "V-12345678";
    private static readonly DateOnly FechaProgramada = new(2026, 3, 1);
    private static readonly DateOnly FechaPago = new(2026, 3, 2);
    private static readonly DateOnly FechaIncidencia = new(2026, 3, 6);
    private static readonly DateOnly FechaReprogramada = new(2026, 12, 15);

    private readonly PostgresFixture _pg;
    private readonly ApiDePrueba _api;

    public ResolucionDeDesembolsoApiTests(PostgresFixture pg)
    {
        _pg = pg;
        _api = new ApiDePrueba(pg);
    }

    public void Dispose() => _api.Dispose();

    private static string RutaPorResolver(Guid? programa = null) =>
        programa is { } p ? $"/api/desembolsos/por-resolver?programa={p}" : "/api/desembolsos/por-resolver";

    private static string RutaFalla(Guid id) => $"/api/desembolsos/{id}/falla";
    private static string RutaDevolucion(Guid id) => $"/api/desembolsos/{id}/devolucion";
    private static string RutaReprogramacion(Guid id) => $"/api/desembolsos/{id}/reprogramacion";
    private static string RutaSolicitudConfirmacion(Guid id) => $"/api/desembolsos/{id}/confirmacion/solicitud";
    private static string RutaConfirmacion(Guid id) => $"/api/desembolsos/{id}/confirmacion";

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
        Guid ProgramaId,
        IReadOnlyList<Guid> DesembolsosIds);

    private async Task<EscenarioApi> SembrarCalendarioPorApiAsync(params decimal[] montos)
    {
        var beca = BecaId.Nuevo();
        var becario = BecarioId.Nuevo();
        var programaId = Guid.NewGuid();
        var cuotas = montos.Length == 0 ? new[] { 300m } : montos;

        _api.Seguimiento.Registrar(beca, becario, EstadoDeLaBeca.Activa);

        var clienteBecario = _api.ConToken(ApiDePrueba.Token(UsuarioId.Nuevo(), new[] { RolesDeAscenso.Becario }, becario));
        var regDatos = await clienteBecario.PostAsJsonAsync("/api/desembolsos/mi-beca/datos-de-pago", new
        {
            becaId = beca.Valor,
            banco = Banco,
            tipoDeCuenta = Tipo,
            numeroDeCuenta = Cuenta1234,
            titular = new { nombre = "Ana Pérez", identificacion = IdBecario },
            confirmaTitularTercero = false
        });
        regDatos.StatusCode.Should().Be(HttpStatusCode.Created, await regDatos.Content.ReadAsStringAsync());

        await using (var db = _pg.CrearContexto())
        {
            await new BecasParaPagosRepository(db).AgregarAsync(
                new BecaParaPagos(
                    beca, becario, programaId, UniversidadId.Nuevo(), EstadoDeLaBeca.Activa,
                    Dinero.Crear(1200m, "USD").Valor, PeriodoAcademico.Crear("2026-1").Valor,
                    false, true, 1, DateTimeOffset.UtcNow),
                CancellationToken.None);
            await db.SaveChangesAsync();
        }

        var (finanzas, _) = Finanzas();
        var prog = await finanzas.PostAsJsonAsync($"/api/desembolsos/becas/{beca.Valor}/calendario", new
        {
            modalidad = "Mensual",
            desembolsos = cuotas.Select((m, i) => new
            {
                monto = m,
                fecha = FechaProgramada.AddMonths(i).ToString("yyyy-MM-dd"),
                destinatario = "Becario"
            }).ToArray()
        });
        prog.StatusCode.Should().Be(HttpStatusCode.Created, await prog.Content.ReadAsStringAsync());
        var calJson = await prog.Content.ReadFromJsonAsync<JsonElement>();
        var ids = calJson.GetProperty("desembolsos").EnumerateArray().Select(d => d.GetProperty("id").GetGuid()).ToList();

        return new EscenarioApi(beca, becario, programaId, ids);
    }

    private async Task ConfirmarPorApiAsync(Guid desembolsoId, BecarioId becario, decimal monto = 300m)
    {
        var (finanzas, sujeto) = Finanzas();
        var cuerpoSolicitud = new
        {
            fechaDePago = FechaPago.ToString("yyyy-MM-dd"),
            monto,
            moneda = "USD",
            metodo = "Transferencia",
            referencia = "REF-PAG-API",
            destinatarioTipo = "Becario",
            destinatarioId = becario.Valor,
            confirmaPagoParcial = false
        };
        var sol = await finanzas.PostAsJsonAsync(RutaSolicitudConfirmacion(desembolsoId), cuerpoSolicitud);
        sol.StatusCode.Should().Be(HttpStatusCode.Accepted, await sol.Content.ReadAsStringAsync());

        var linea = _api.Logs.Mensajes.Last(m => m.Contains("OTP SIMULADO") && m.Contains(sujeto.Valor.ToString()));
        var codigo = Regex.Match(linea, @"(\d{6})\s*$").Groups[1].Value;

        var conf = await finanzas.PostAsJsonAsync(RutaConfirmacion(desembolsoId), new
        {
            fechaDePago = FechaPago.ToString("yyyy-MM-dd"),
            monto,
            moneda = "USD",
            metodo = "Transferencia",
            referencia = "REF-PAG-API",
            destinatarioTipo = "Becario",
            destinatarioId = becario.Valor,
            confirmaPagoParcial = false,
            codigo
        });
        conf.StatusCode.Should().Be(HttpStatusCode.OK, await conf.Content.ReadAsStringAsync());
    }

    private async Task CambiarEstadoEnReplicaAsync(BecaId beca, EstadoDeLaBeca nuevoEstado)
    {
        await using var db = _pg.CrearContexto();
        var fila = await db.BecasParaPagos.SingleAsync(b => b.BecaId == beca.Valor);
        fila.Estado = nuevoEstado.ToString();
        fila.VersionDeEstado++;
        await db.SaveChangesAsync();
    }

    private static async Task<JsonElement> LeerJsonAsync(HttpResponseMessage r) =>
        await r.Content.ReadFromJsonAsync<JsonElement>();

    // ---------- CA-44.1 y CA-44.3: Devolución, bitácora, outbox y reprogramación ----------

    [Fact]
    public async Task CA_44_1_y_CA_44_3_flujo_completo_de_devolucion_bandeja_y_reprogramacion_de_punta_a_punta()
    {
        var esc = await SembrarCalendarioPorApiAsync(300m);
        var desembolsoId = esc.DesembolsosIds[0];
        await ConfirmarPorApiAsync(desembolsoId, esc.Becario, 300m);

        var (finanzas, sujetoFinanzas) = Finanzas();

        // CA-44.1: registrar devolución de 300.
        var dev = await finanzas.PostAsJsonAsync(RutaDevolucion(desembolsoId), new
        {
            fecha = FechaIncidencia.ToString("yyyy-MM-dd"),
            montoDevuelto = 300m,
            moneda = "USD",
            motivo = "Cuenta inexistente",
            referencia = "DEV-API-300"
        });
        dev.StatusCode.Should().Be(HttpStatusCode.OK, await dev.Content.ReadAsStringAsync());
        (await LeerJsonAsync(dev)).GetProperty("estado").GetString().Should().Be("Devuelto");

        // Aparece en la bandeja "Desembolsos por resolver".
        var bandejaAntes = await finanzas.GetAsync(RutaPorResolver(esc.ProgramaId));
        bandejaAntes.StatusCode.Should().Be(HttpStatusCode.OK);
        (await LeerJsonAsync(bandejaAntes)).EnumerateArray()
            .Should().ContainSingle(x => x.GetProperty("desembolsoId").GetGuid() == desembolsoId);

        // CA-44.3: reprogramar para el 2026-12-15 -> nuevo Programado de 300 con origen, original sigue Devuelto.
        var reprog = await finanzas.PostAsJsonAsync(RutaReprogramacion(desembolsoId), new
        {
            nuevaFecha = FechaReprogramada.ToString("yyyy-MM-dd")
        });
        reprog.StatusCode.Should().Be(HttpStatusCode.OK, await reprog.Content.ReadAsStringAsync());
        var reprogJson = await LeerJsonAsync(reprog);
        reprogJson.GetProperty("cancelado").GetBoolean().Should().BeFalse();
        reprogJson.GetProperty("origen").GetProperty("estado").GetString().Should().Be("Devuelto");
        reprogJson.GetProperty("nuevo").GetProperty("estado").GetString().Should().Be("Programado");
        reprogJson.GetProperty("nuevo").GetProperty("monto").GetDecimal().Should().Be(300m);
        reprogJson.GetProperty("nuevo").GetProperty("fecha").GetString().Should().Be("2026-12-15");

        // Ya resuelto: sale de la bandeja.
        var bandejaDespues = await finanzas.GetAsync(RutaPorResolver(esc.ProgramaId));
        (await LeerJsonAsync(bandejaDespues)).EnumerateArray().Should().BeEmpty();

        await using var db = _pg.CrearContexto();
        var bitacoraDev = await db.Bitacora.AsNoTracking()
            .SingleAsync(b => b.BecarioId == esc.Becario.Valor && b.Evento == nameof(DesembolsoDevuelto));
        bitacoraDev.ActorId.Should().Be(sujetoFinanzas.Valor);
        bitacoraDev.DatosJson.Should().Contain("Cuenta inexistente").And.Contain("DEV-API-300");

        var devueltoEnOutbox = await db.Outbox.AsNoTracking()
            .SingleAsync(o => o.Id == bitacoraDev.Id && o.TipoEvento == nameof(DesembolsoDevuelto));
        using var evento = JsonDocument.Parse(devueltoEnOutbox.PayloadJson);
        evento.RootElement.GetProperty("periodo").GetString().Should().Be("2026-1");
        (await db.Bitacora.AnyAsync(b => b.BecarioId == esc.Becario.Valor && b.Evento == nameof(DesembolsoReprogramado)))
            .Should().BeTrue();
    }

    // ---------- CA-44.2, CA-44.4 y CA-44.6: Falla, sin volver atrás y no cuenta como pagado ----------

    [Fact]
    public async Task CA_44_2_CA_44_4_y_CA_44_6_falla_no_cambia_desembolsado_no_vuelve_atras_y_sale_en_bandeja()
    {
        var esc = await SembrarCalendarioPorApiAsync(300m, 300m);
        var pagadoId = esc.DesembolsosIds[0];
        var programadoId = esc.DesembolsosIds[1];
        await ConfirmarPorApiAsync(pagadoId, esc.Becario, 300m);

        var (finanzas, _) = Finanzas();

        // Falla sobre un Pagado se rechaza con 422.
        var fallaRechazada = await finanzas.PostAsJsonAsync(RutaFalla(pagadoId), new
        {
            fecha = FechaIncidencia.ToString("yyyy-MM-dd"),
            motivo = "Error"
        });
        fallaRechazada.StatusCode.Should().Be(HttpStatusCode.UnprocessableEntity);
        (await LeerJsonAsync(fallaRechazada)).GetProperty("title").GetString()
            .Should().Be("Desembolso.TransicionNoPermitida");

        // CA-44.2: falla sobre el Programado de 300 -> queda Fallido.
        var fallaOk = await finanzas.PostAsJsonAsync(RutaFalla(programadoId), new
        {
            fecha = FechaIncidencia.ToString("yyyy-MM-dd"),
            motivo = "Transferencia rechazada"
        });
        fallaOk.StatusCode.Should().Be(HttpStatusCode.OK, await fallaOk.Content.ReadAsStringAsync());
        (await LeerJsonAsync(fallaOk)).GetProperty("estado").GetString().Should().Be("Fallido");

        // CA-44.4: un Fallido no puede confirmarse como Pagado ni volver a Programado.
        var intentoPago = await finanzas.PostAsJsonAsync(RutaSolicitudConfirmacion(programadoId), new
        {
            fechaDePago = FechaPago.ToString("yyyy-MM-dd"),
            monto = 300m,
            moneda = "USD",
            metodo = "Transferencia",
            referencia = "REF-NO",
            destinatarioTipo = "Becario",
            destinatarioId = esc.Becario.Valor,
            confirmaPagoParcial = false
        });
        intentoPago.StatusCode.Should().Be(HttpStatusCode.Conflict);

        // Bandeja muestra solo el Fallido sin resolver.
        var bandeja = await finanzas.GetAsync(RutaPorResolver(esc.ProgramaId));
        (await LeerJsonAsync(bandeja)).EnumerateArray()
            .Select(x => x.GetProperty("desembolsoId").GetGuid())
            .Should().Equal(programadoId);

        // CA-44.6: el Fallido de 300 no suma en desembolsado (solo suma el Pagado de 300).
        await using var alcance = _api.Services.CreateAsyncScope();
        var queries = alcance.ServiceProvider.GetRequiredService<IDesembolsosPorResolverQueries>();
        var total = await queries.ObtenerTotalDesembolsadoAsync(esc.ProgramaId, esc.Beca, CancellationToken.None);
        total.Monto.Should().Be(300m);
    }

    // ---------- FA-2, monto > pagado, devolución parcial y tope superado ----------

    [Fact]
    public async Task FA_2_sin_motivo_monto_excedido_devolucion_parcial_y_tope_superado_responden_422_o_200_segun_reglas()
    {
        // Tope 1.200: 300 Pagados + 900 Programados.
        var esc = await SembrarCalendarioPorApiAsync(300m, 900m);
        var pagadoId = esc.DesembolsosIds[0];
        await ConfirmarPorApiAsync(pagadoId, esc.Becario, 300m);

        var (finanzas, _) = Finanzas();

        // FA-2: devolución sin motivo -> 422 Desembolso.MotivoObligatorio.
        var sinMotivo = await finanzas.PostAsJsonAsync(RutaDevolucion(pagadoId), new
        {
            fecha = FechaIncidencia.ToString("yyyy-MM-dd"),
            montoDevuelto = 100m,
            moneda = "USD",
            motivo = "   ",
            referencia = "DEV-FA2"
        });
        sinMotivo.StatusCode.Should().Be(HttpStatusCode.UnprocessableEntity);
        (await LeerJsonAsync(sinMotivo)).GetProperty("title").GetString().Should().Be("Desembolso.MotivoObligatorio");

        // Monto devuelto > pagado (350 > 300) -> 422 Desembolso.DevolucionSuperaLoPagado.
        var excedido = await finanzas.PostAsJsonAsync(RutaDevolucion(pagadoId), new
        {
            fecha = FechaIncidencia.ToString("yyyy-MM-dd"),
            montoDevuelto = 350m,
            moneda = "USD",
            motivo = "Error",
            referencia = "DEV-350"
        });
        excedido.StatusCode.Should().Be(HttpStatusCode.UnprocessableEntity);
        (await LeerJsonAsync(excedido)).GetProperty("title").GetString()
            .Should().Be("Desembolso.DevolucionSuperaLoPagado");

        // Devolución parcial de 100 sobre 300 -> remanente 200 + 900 Programados = 1.100 comprometidos (quedan 100 libres).
        var devParcial = await finanzas.PostAsJsonAsync(RutaDevolucion(pagadoId), new
        {
            fecha = FechaIncidencia.ToString("yyyy-MM-dd"),
            montoDevuelto = 100m,
            moneda = "USD",
            motivo = "Devolución parcial",
            referencia = "DEV-100"
        });
        devParcial.StatusCode.Should().Be(HttpStatusCode.OK);

        // Si otro desembolso ocupa los 100 libres, reprogramar supera el tope e informa máximo 0.00.
        var agregar = await finanzas.PostAsJsonAsync($"/api/desembolsos/becas/{esc.Beca.Valor}/calendario/desembolsos", new
        {
            monto = 100m,
            fecha = "2026-05-15",
            destinatario = "Becario"
        });
        agregar.StatusCode.Should().Be(HttpStatusCode.OK);

        var reprogTope = await finanzas.PostAsJsonAsync(RutaReprogramacion(pagadoId), new
        {
            nuevaFecha = FechaReprogramada.ToString("yyyy-MM-dd")
        });
        reprogTope.StatusCode.Should().Be(HttpStatusCode.UnprocessableEntity);
        var jsonTope = await LeerJsonAsync(reprogTope);
        jsonTope.GetProperty("title").GetString().Should().Be("Calendario.TopeExcedido");
        jsonTope.GetProperty("detail").GetString().Should().Contain("0.00");
    }

    // ---------- FA-3 (beca Suspendida → Detenido) y CA-44.5 (beca Revocada → Cancelado) ----------

    [Fact]
    public async Task FA_3_beca_Suspendida_crea_Detenido_y_CA_44_5_beca_Revocada_cancela_y_publica_DesembolsoCancelado()
    {
        // FA-3: beca Suspendida.
        var escSusp = await SembrarCalendarioPorApiAsync(300m);
        var idSusp = escSusp.DesembolsosIds[0];
        var (finanzas, _) = Finanzas();

        (await finanzas.PostAsJsonAsync(RutaFalla(idSusp), new
        {
            fecha = FechaIncidencia.ToString("yyyy-MM-dd"),
            motivo = "Falla bancaria"
        })).StatusCode.Should().Be(HttpStatusCode.OK);

        await CambiarEstadoEnReplicaAsync(escSusp.Beca, EstadoDeLaBeca.Suspendida);

        var rSusp = await finanzas.PostAsJsonAsync(RutaReprogramacion(idSusp), new
        {
            nuevaFecha = FechaReprogramada.ToString("yyyy-MM-dd")
        });
        rSusp.StatusCode.Should().Be(HttpStatusCode.OK);
        (await LeerJsonAsync(rSusp)).GetProperty("nuevo").GetProperty("estado").GetString().Should().Be("Detenido");

        // CA-44.5: beca Revocada -> cancela el pendiente y publica DesembolsoCancelado.
        var escRev = await SembrarCalendarioPorApiAsync(300m);
        var idRev = escRev.DesembolsosIds[0];
        await ConfirmarPorApiAsync(idRev, escRev.Becario, 300m);

        (await finanzas.PostAsJsonAsync(RutaDevolucion(idRev), new
        {
            fecha = FechaIncidencia.ToString("yyyy-MM-dd"),
            montoDevuelto = 300m,
            moneda = "USD",
            motivo = "Cuenta cerrada",
            referencia = "DEV-REV"
        })).StatusCode.Should().Be(HttpStatusCode.OK);

        await CambiarEstadoEnReplicaAsync(escRev.Beca, EstadoDeLaBeca.Revocada);

        var rRev = await finanzas.PostAsJsonAsync(RutaReprogramacion(idRev), new { });
        rRev.StatusCode.Should().Be(HttpStatusCode.OK, await rRev.Content.ReadAsStringAsync());
        var jsonRev = await LeerJsonAsync(rRev);
        jsonRev.GetProperty("cancelado").GetBoolean().Should().BeTrue();
        jsonRev.GetProperty("origen").GetProperty("estado").GetString().Should().Be("Cancelado");
        jsonRev.GetProperty("nuevo").ValueKind.Should().Be(JsonValueKind.Null);

        await using var db = _pg.CrearContexto();
        var canceladosOutbox = await db.Outbox.AsNoTracking()
            .Where(o => o.TipoEvento == nameof(DesembolsoCancelado))
            .ToListAsync();
        canceladosOutbox.Should().Contain(o => o.PayloadJson.Contains(idRev.ToString()));
    }

    // ---------- Autorización RN-12 (401, 403, 400 y 404) ----------

    [Fact]
    public async Task Sin_token_los_cuatro_endpoints_responden_401()
    {
        var id = Guid.NewGuid();
        using var anonimo = _api.CreateClient();

        (await anonimo.GetAsync(RutaPorResolver())).StatusCode.Should().Be(HttpStatusCode.Unauthorized);
        (await anonimo.PostAsJsonAsync(RutaFalla(id), new { })).StatusCode.Should().Be(HttpStatusCode.Unauthorized);
        (await anonimo.PostAsJsonAsync(RutaDevolucion(id), new { })).StatusCode.Should().Be(HttpStatusCode.Unauthorized);
        (await anonimo.PostAsJsonAsync(RutaReprogramacion(id), new { })).StatusCode.Should().Be(HttpStatusCode.Unauthorized);
    }

    [Theory]
    [InlineData("Becario", true)]
    [InlineData("Coordinador", true)]
    [InlineData("MiembroDelComite", true)]
    [InlineData("AdministradorFinanciero", false)]
    public async Task Roles_sin_permiso_o_finanzas_sin_2FA_reciben_403_en_los_cuatro_endpoints_y_no_alteran_nada(
        string rol, bool segundoFactor)
    {
        var esc = await SembrarCalendarioPorApiAsync(300m);
        var id = esc.DesembolsosIds[0];

        using var cliente = _api.ConToken(ApiDePrueba.Token(
            UsuarioId.Nuevo(),
            new[] { rol },
            rol == "Becario" ? esc.Becario : null,
            segundoFactor: segundoFactor));

        (await cliente.GetAsync(RutaPorResolver())).StatusCode.Should().Be(HttpStatusCode.Forbidden);
        (await cliente.PostAsJsonAsync(RutaFalla(id), new { fecha = "2026-03-06", motivo = "M" }))
            .StatusCode.Should().Be(HttpStatusCode.Forbidden);
        (await cliente.PostAsJsonAsync(RutaDevolucion(id), new
        {
            fecha = "2026-03-06", montoDevuelto = 300m, moneda = "USD", motivo = "M", referencia = "R"
        })).StatusCode.Should().Be(HttpStatusCode.Forbidden);
        (await cliente.PostAsJsonAsync(RutaReprogramacion(id), new { nuevaFecha = "2026-12-15" }))
            .StatusCode.Should().Be(HttpStatusCode.Forbidden);

        await using var db = _pg.CrearContexto();
        (await db.Desembolsos.AsNoTracking().SingleAsync(d => d.DesembolsoId == id))
            .Estado.Should().Be("Programado");
    }

    [Fact]
    public async Task Cuerpos_malformados_o_desembolso_inexistente_responden_400_y_404()
    {
        var (finanzas, _) = Finanzas();
        var inexistente = Guid.NewGuid();

        (await finanzas.PostAsync(
            RutaFalla(inexistente), new StringContent("{ malformado", Encoding.UTF8, "application/json")))
            .StatusCode.Should().Be(HttpStatusCode.BadRequest);
        (await finanzas.PostAsJsonAsync(RutaFalla(inexistente), new { fecha = "2026-03-06", motivo = "Error" }))
            .StatusCode.Should().Be(HttpStatusCode.NotFound);
    }
}
