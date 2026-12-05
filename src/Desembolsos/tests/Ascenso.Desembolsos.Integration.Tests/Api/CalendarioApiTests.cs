using System.Net;
using System.Net.Http.Json;
using System.Text;
using System.Text.Json;
using Ascenso.Desembolsos.Application.Abstracciones;
using Ascenso.Desembolsos.Application.Calendario;
using Ascenso.Desembolsos.Domain.Calendario;
using Ascenso.Desembolsos.Domain.Comun;
using Ascenso.Desembolsos.Infrastructure.Persistencia;
using Ascenso.Desembolsos.Integration.Tests.Apoyo;
using Ascenso.Desembolsos.Integration.Tests.Infraestructura;
using Microsoft.EntityFrameworkCore;

namespace Ascenso.Desembolsos.Integration.Tests.Api;

[Collection(PostgresCollection.Nombre)]
public sealed class CalendarioApiTests : IDisposable
{
    private static readonly DateTimeOffset Ahora = new(2026, 2, 20, 15, 0, 0, TimeSpan.Zero);
    private static readonly CancellationToken Ct = CancellationToken.None;

    private readonly PostgresFixture _pg;
    private readonly ApiDePrueba _api;

    public CalendarioApiTests(PostgresFixture pg)
    {
        _pg = pg;
        _api = new ApiDePrueba(pg);
    }

    public void Dispose() => _api.Dispose();

    private HttpClient Finanzas(UsuarioId? sujeto = null, bool segundoFactor = true) =>
        _api.ConToken(ApiDePrueba.Token(
            sujeto ?? UsuarioId.Nuevo(),
            new[] { RolesDeAscenso.AdministradorFinanciero },
            null,
            segundoFactor: segundoFactor));

    private async Task<(BecaId Beca, BecarioId Becario, UniversidadId Universidad)> SembrarBecaAsync(
        EstadoDeLaBeca estado = EstadoDeLaBeca.Activa,
        string periodo = "2026-1",
        decimal monto = 1200m,
        bool compromisoExigido = false,
        bool compromisoAprobado = false,
        bool conDatosDePago = true,
        bool conUniversidad = true)
    {
        var beca = BecaId.Nuevo();
        var becario = BecarioId.Nuevo();
        var universidad = UniversidadId.Nuevo();

        await using var db = _pg.CrearContexto();
        await new BecasParaPagosRepository(db).AgregarAsync(
            new BecaParaPagos(
                beca, becario, Guid.NewGuid(), conUniversidad ? universidad : null, estado,
                Dinero.Crear(monto, "USD").Valor, PeriodoAcademico.Crear(periodo).Valor,
                compromisoExigido, compromisoAprobado, 1, Ahora),
            Ct);

        if (conDatosDePago)
        {
            await new DatosDePagoRepository(db, ApoyoDePersistencia.Protector, new RegistroDeAgregados())
                .AgregarAsync(ApoyoDePersistencia.Registrado(becario), Ct);
        }

        await db.SaveChangesAsync(Ct);
        return (beca, becario, universidad);
    }

    private static async Task<(HttpStatusCode Estado, JsonElement Json)> Leer(HttpResponseMessage respuesta)
    {
        var texto = await respuesta.Content.ReadAsStringAsync(Ct);
        return (respuesta.StatusCode, string.IsNullOrWhiteSpace(texto) ? default : JsonDocument.Parse(texto).RootElement);
    }

    private static string Titulo(JsonElement json) => json.GetProperty("title").GetString()!;

    // ── Autorización (tarea 4.1) ─────────────────────────────────────────────

    [Fact]
    public async Task Sin_token_los_cuatro_endpoints_responden_401()
    {
        var beca = Guid.NewGuid();
        using var anonimo = _api.CreateClient();

        (await anonimo.GetAsync("/api/desembolsos/becas-por-programar", Ct)).StatusCode
            .Should().Be(HttpStatusCode.Unauthorized);
        (await anonimo.PostAsJsonAsync($"/api/desembolsos/becas/{beca}/calendario/propuesta", new { }, Ct)).StatusCode
            .Should().Be(HttpStatusCode.Unauthorized);
        (await anonimo.PostAsJsonAsync($"/api/desembolsos/becas/{beca}/calendario", new { }, Ct)).StatusCode
            .Should().Be(HttpStatusCode.Unauthorized);
        (await anonimo.PostAsJsonAsync($"/api/desembolsos/becas/{beca}/calendario/desembolsos", new { }, Ct)).StatusCode
            .Should().Be(HttpStatusCode.Unauthorized);
    }

    [Theory]
    [InlineData("Becario")]
    [InlineData("Coordinador")]
    public async Task Becario_y_Coordinador_reciben_403_en_los_cuatro_endpoints(string rol)
    {
        var beca = Guid.NewGuid();
        var becario = rol == "Becario" ? BecarioId.Nuevo() : (BecarioId?)null;
        using var cliente = _api.ConToken(ApiDePrueba.Token(UsuarioId.Nuevo(), new[] { rol }, becario));

        (await cliente.GetAsync("/api/desembolsos/becas-por-programar", Ct)).StatusCode
            .Should().Be(HttpStatusCode.Forbidden);
        (await cliente.PostAsJsonAsync($"/api/desembolsos/becas/{beca}/calendario/propuesta",
            new { modalidad = "Mensual" }, Ct)).StatusCode.Should().Be(HttpStatusCode.Forbidden);
        (await cliente.PostAsJsonAsync($"/api/desembolsos/becas/{beca}/calendario",
            new { modalidad = "Mensual", desembolsos = Array.Empty<object>() }, Ct)).StatusCode
            .Should().Be(HttpStatusCode.Forbidden);
        (await cliente.PostAsJsonAsync($"/api/desembolsos/becas/{beca}/calendario/desembolsos",
            new { monto = 300m, fecha = "2026-03-01", destinatario = "Becario" }, Ct)).StatusCode
            .Should().Be(HttpStatusCode.Forbidden);
    }

    [Fact]
    public async Task AdministradorFinanciero_sin_segundo_factor_recibe_403()
    {
        var beca = Guid.NewGuid();
        using var sinOtp = Finanzas(segundoFactor: false);

        (await sinOtp.GetAsync("/api/desembolsos/becas-por-programar", Ct)).StatusCode
            .Should().Be(HttpStatusCode.Forbidden);
        (await sinOtp.PostAsJsonAsync($"/api/desembolsos/becas/{beca}/calendario/propuesta",
            new { modalidad = "Mensual" }, Ct)).StatusCode.Should().Be(HttpStatusCode.Forbidden);
        (await sinOtp.PostAsJsonAsync($"/api/desembolsos/becas/{beca}/calendario",
            new { modalidad = "Mensual", desembolsos = Array.Empty<object>() }, Ct)).StatusCode
            .Should().Be(HttpStatusCode.Forbidden);
        (await sinOtp.PostAsJsonAsync($"/api/desembolsos/becas/{beca}/calendario/desembolsos",
            new { monto = 300m, fecha = "2026-03-01", destinatario = "Becario" }, Ct)).StatusCode
            .Should().Be(HttpStatusCode.Forbidden);
    }

    // ── Bandeja y propuesta ──────────────────────────────────────────────────

    [Fact]
    public async Task Bandeja_devuelve_solo_becas_Activas_o_Renovadas_del_periodo_sin_calendario()
    {
        var (activa, _, _) = await SembrarBecaAsync(EstadoDeLaBeca.Activa, "2042-1", conDatosDePago: true);
        var (renovada, _, _) = await SembrarBecaAsync(EstadoDeLaBeca.Renovada, "2042-I", conDatosDePago: false);
        var (suspendida, _, _) = await SembrarBecaAsync(EstadoDeLaBeca.Suspendida, "2042-1");
        var (conCalendario, becarioCal, _) = await SembrarBecaAsync(EstadoDeLaBeca.Activa, "2042-1");

        await using (var db = _pg.CrearContexto())
        {
            db.Calendarios.Add(new CalendarioFila
            {
                CalendarioId = Guid.NewGuid(), BecaId = conCalendario.Valor, BecarioId = becarioCal.Valor,
                Periodo = "2042-I", PeriodoAnio = 2042, PeriodoNumero = 1, Modalidad = "Mensual",
                MontoAprobado = 1200m, Moneda = "USD", CreadoEn = Ahora, ActualizadoEn = Ahora
            });
            await db.SaveChangesAsync(Ct);
        }

        using var finanzas = Finanzas();
        var (estado, json) = await Leer(await finanzas.GetAsync("/api/desembolsos/becas-por-programar?periodo=2042-1", Ct));

        estado.Should().Be(HttpStatusCode.OK);
        var ids = json.EnumerateArray().Select(x => x.GetProperty("becaId").GetGuid()).ToList();
        ids.Should().BeEquivalentTo(new[] { activa.Valor, renovada.Valor });
        ids.Should().NotContain(suspendida.Valor);
        ids.Should().NotContain(conCalendario.Valor);
        json.EnumerateArray().Single(x => x.GetProperty("becaId").GetGuid() == activa.Valor)
            .GetProperty("tieneDatosDePago").GetBoolean().Should().BeTrue();
        json.EnumerateArray().Single(x => x.GetProperty("becaId").GetGuid() == renovada.Valor)
            .GetProperty("tieneDatosDePago").GetBoolean().Should().BeFalse();
    }

    [Fact]
    public async Task Propuesta_PorSemestre_devuelve_un_solo_pago_al_inicio_del_periodo()
    {
        var (beca, _, _) = await SembrarBecaAsync();
        using var finanzas = Finanzas();

        var (estado, json) = await Leer(await finanzas.PostAsJsonAsync(
            $"/api/desembolsos/becas/{beca.Valor}/calendario/propuesta",
            new { modalidad = "PorSemestre" }, Ct));

        estado.Should().Be(HttpStatusCode.OK);
        var desembolsos = json.GetProperty("desembolsos").EnumerateArray().ToList();
        desembolsos.Should().ContainSingle();
        desembolsos[0].GetProperty("monto").GetDecimal().Should().Be(1200m);
        desembolsos[0].GetProperty("fecha").GetString().Should().Be("2026-03-01");
        desembolsos[0].GetProperty("destinatarioTipo").GetString().Should().Be("Becario");
    }

    // ── CA-42.1 a CA-42.6 de punta a punta (tarea 4.2) ──────────────────────

    [Fact]
    public async Task CA_42_1_Mensual_propone_cuatro_de_300_y_al_confirmar_persiste_bitacora_y_outbox()
    {
        var actor = UsuarioId.Nuevo();
        var (beca, becario, _) = await SembrarBecaAsync();
        using var finanzas = Finanzas(actor);

        var (estProp, propJson) = await Leer(await finanzas.PostAsJsonAsync(
            $"/api/desembolsos/becas/{beca.Valor}/calendario/propuesta",
            new { modalidad = "Mensual" }, Ct));

        estProp.Should().Be(HttpStatusCode.OK);
        var propDesembolsos = propJson.GetProperty("desembolsos").EnumerateArray().ToList();
        propDesembolsos.Should().HaveCount(4);
        propDesembolsos.Should().OnlyContain(d =>
            d.GetProperty("monto").GetDecimal() == 300m
            && d.GetProperty("destinatarioTipo").GetString() == "Becario");

        var (estProg, progJson) = await Leer(await finanzas.PostAsJsonAsync(
            $"/api/desembolsos/becas/{beca.Valor}/calendario",
            new
            {
                modalidad = "Mensual",
                desembolsos = propDesembolsos.Select(d => new
                {
                    monto = d.GetProperty("monto").GetDecimal(),
                    fecha = d.GetProperty("fecha").GetString(),
                    destinatario = d.GetProperty("destinatarioTipo").GetString()
                })
            }, Ct));

        estProg.Should().Be(HttpStatusCode.Created);
        var guardados = progJson.GetProperty("desembolsos").EnumerateArray().ToList();
        guardados.Should().HaveCount(4);
        guardados.Should().OnlyContain(d => d.GetProperty("estado").GetString() == "Programado");

        await using var db = _pg.CrearContexto();
        var bitacora = await db.Bitacora.AsNoTracking().Where(b => b.BecarioId == becario.Valor).ToListAsync(Ct);
        bitacora.Count(b => b.Evento == nameof(CalendarioDeDesembolsosProgramado) && b.ActorId == actor.Valor).Should().Be(1);
        bitacora.Count(b => b.Evento == nameof(DesembolsoProgramado)).Should().Be(4);
        var ids = bitacora.Select(b => b.Id).ToList();
        (await db.Outbox.CountAsync(o => ids.Contains(o.Id), Ct)).Should().Be(5);
    }

    [Fact]
    public async Task CA_42_2_PagoDirecto_no_exige_datos_del_becario_paga_a_universidad_y_avisa_en_datos_de_pago()
    {
        var (beca, becario, universidad) = await SembrarBecaAsync(conDatosDePago: false);
        using var finanzas = Finanzas();

        var (estProp, propJson) = await Leer(await finanzas.PostAsJsonAsync(
            $"/api/desembolsos/becas/{beca.Valor}/calendario/propuesta",
            new { modalidad = "PagoDirectoALaUniversidad" }, Ct));
        estProp.Should().Be(HttpStatusCode.OK);
        var d0 = propJson.GetProperty("desembolsos").EnumerateArray().Single();
        d0.GetProperty("destinatarioTipo").GetString().Should().Be("UniversidadAliada");

        var (estProg, progJson) = await Leer(await finanzas.PostAsJsonAsync(
            $"/api/desembolsos/becas/{beca.Valor}/calendario",
            new
            {
                modalidad = "PagoDirectoALaUniversidad",
                desembolsos = new[]
                {
                    new { monto = 1200m, fecha = "2026-03-01", destinatario = "UniversidadAliada" }
                }
            }, Ct));

        estProg.Should().Be(HttpStatusCode.Created);
        var desembolso = progJson.GetProperty("desembolsos").EnumerateArray().Single();
        desembolso.GetProperty("destinatarioTipo").GetString().Should().Be("UniversidadAliada");
        desembolso.GetProperty("destinatarioId").GetGuid().Should().Be(universidad.Valor);

        // HU-40 FA-4 de punta a punta: al intentar registrar datos propios, recibe aviso.
        _api.Seguimiento.Registrar(beca, becario, EstadoDeLaBeca.Activa);
        using var clienteBecario = _api.ConToken(ApiDePrueba.Token(UsuarioId.Nuevo(), new[] { "Becario" }, becario));
        var (estDatos, datosJson) = await Leer(await clienteBecario.PostAsJsonAsync(
            "/api/desembolsos/mi-beca/datos-de-pago",
            new
            {
                becaId = beca.Valor,
                banco = "Banco Uno",
                tipoDeCuenta = "Ahorro",
                numeroDeCuenta = "01020000001234567891",
                titular = new { nombre = "Ana Pérez", identificacion = "V-12345678" },
                confirmaTitularTercero = false
            }, Ct));

        estDatos.Should().Be(HttpStatusCode.UnprocessableEntity);
        Titulo(datosJson).Should().Be("DatosDePago.NoRequeridos");
    }

    [Fact]
    public async Task CA_42_3_Tope_excedido_responde_422_con_maximo_disponible_y_no_deja_rastro()
    {
        var (beca, becario, _) = await SembrarBecaAsync(monto: 1200m);
        using var finanzas = Finanzas();

        var (estado, json) = await Leer(await finanzas.PostAsJsonAsync(
            $"/api/desembolsos/becas/{beca.Valor}/calendario",
            new
            {
                modalidad = "Mensual",
                desembolsos = new[]
                {
                    new { monto = 700m, fecha = "2026-03-01", destinatario = "Becario" },
                    new { monto = 600m, fecha = "2026-04-01", destinatario = "Becario" }
                }
            }, Ct));

        estado.Should().Be(HttpStatusCode.UnprocessableEntity);
        Titulo(json).Should().Be("Calendario.TopeExcedido");
        json.GetProperty("detail").GetString().Should().Contain("1200.00 USD");

        await using var db = _pg.CrearContexto();
        (await db.Calendarios.AnyAsync(c => c.BecaId == beca.Valor, Ct)).Should().BeFalse();
        (await db.Bitacora.AnyAsync(b => b.BecarioId == becario.Valor, Ct)).Should().BeFalse();
    }

    [Fact]
    public async Task CA_42_4_Compromiso_pendiente_responde_422()
    {
        var (beca, _, _) = await SembrarBecaAsync(compromisoExigido: true, compromisoAprobado: false);
        using var finanzas = Finanzas();

        var (estado, json) = await Leer(await finanzas.PostAsJsonAsync(
            $"/api/desembolsos/becas/{beca.Valor}/calendario",
            new
            {
                modalidad = "PorSemestre",
                desembolsos = new[] { new { monto = 1200m, fecha = "2026-03-01", destinatario = "Becario" } }
            }, Ct));

        estado.Should().Be(HttpStatusCode.UnprocessableEntity);
        Titulo(json).Should().Be("Calendario.CompromisoNoAprobado");
    }

    [Fact]
    public async Task CA_42_5_Beca_suspendida_responde_422_con_su_estado()
    {
        var (beca, _, _) = await SembrarBecaAsync(estado: EstadoDeLaBeca.Suspendida);
        using var finanzas = Finanzas();

        var (estado, json) = await Leer(await finanzas.PostAsJsonAsync(
            $"/api/desembolsos/becas/{beca.Valor}/calendario",
            new
            {
                modalidad = "PorSemestre",
                desembolsos = new[] { new { monto = 1200m, fecha = "2026-03-01", destinatario = "Becario" } }
            }, Ct));

        estado.Should().Be(HttpStatusCode.UnprocessableEntity);
        Titulo(json).Should().Be("Calendario.BecaNoActiva");
        json.GetProperty("detail").GetString().Should().Contain("Suspendida");
    }

    [Fact]
    public async Task FA_3_Sin_datos_de_pago_responde_422_y_deja_aviso_en_outbox()
    {
        var (beca, _, _) = await SembrarBecaAsync(conDatosDePago: false);
        using var finanzas = Finanzas();

        var (estado, json) = await Leer(await finanzas.PostAsJsonAsync(
            $"/api/desembolsos/becas/{beca.Valor}/calendario",
            new
            {
                modalidad = "PorSemestre",
                desembolsos = new[] { new { monto = 1200m, fecha = "2026-03-01", destinatario = "Becario" } }
            }, Ct));

        estado.Should().Be(HttpStatusCode.UnprocessableEntity);
        Titulo(json).Should().Be("Calendario.SinDatosDePago");

        await using var db = _pg.CrearContexto();
        var avisos = await db.Outbox.AsNoTracking()
            .Where(o => o.TipoEvento == nameof(BecarioDebeRegistrarDatosDePago))
            .ToListAsync(Ct);
        avisos.Should().ContainSingle(o => o.PayloadJson.Contains(beca.Valor.ToString()));
    }

    [Fact]
    public async Task FA_5_Fecha_fuera_del_periodo_responde_422()
    {
        var (beca, _, _) = await SembrarBecaAsync();
        using var finanzas = Finanzas();

        var (estado, json) = await Leer(await finanzas.PostAsJsonAsync(
            $"/api/desembolsos/becas/{beca.Valor}/calendario",
            new
            {
                modalidad = "PorSemestre",
                desembolsos = new[] { new { monto = 1200m, fecha = "2026-08-01", destinatario = "Becario" } }
            }, Ct));

        estado.Should().Be(HttpStatusCode.UnprocessableEntity);
        Titulo(json).Should().Be("Calendario.FechaFueraDelPeriodo");
    }

    [Fact]
    public async Task CA_42_6_Agregar_desembolso_que_excede_responde_422_y_dentro_del_tope_responde_200()
    {
        var (beca, _, _) = await SembrarBecaAsync(monto: 1200m);
        using var finanzas = Finanzas();

        (await finanzas.PostAsJsonAsync(
            $"/api/desembolsos/becas/{beca.Valor}/calendario",
            new
            {
                modalidad = "Mensual",
                desembolsos = new[] { new { monto = 900m, fecha = "2026-03-01", destinatario = "Becario" } }
            }, Ct)).StatusCode.Should().Be(HttpStatusCode.Created);

        var (estExcede, jsonExcede) = await Leer(await finanzas.PostAsJsonAsync(
            $"/api/desembolsos/becas/{beca.Valor}/calendario/desembolsos",
            new { monto = 400m, fecha = "2026-04-01", destinatario = "Becario" }, Ct));

        estExcede.Should().Be(HttpStatusCode.UnprocessableEntity);
        Titulo(jsonExcede).Should().Be("Calendario.TopeExcedido");
        jsonExcede.GetProperty("detail").GetString().Should().Contain("300.00 USD");

        var (estOk, jsonOk) = await Leer(await finanzas.PostAsJsonAsync(
            $"/api/desembolsos/becas/{beca.Valor}/calendario/desembolsos",
            new { monto = 300m, fecha = "2026-04-01", destinatario = "Becario" }, Ct));

        estOk.Should().Be(HttpStatusCode.OK);
        jsonOk.GetProperty("desembolsos").EnumerateArray().Should().HaveCount(2);
    }

    [Fact]
    public async Task Dos_programaciones_simultaneas_de_la_misma_beca_una_gana_y_la_otra_recibe_409()
    {
        var (beca, _, _) = await SembrarBecaAsync();
        using var f1 = Finanzas();
        using var f2 = Finanzas();
        var cuerpo = new
        {
            modalidad = "PorSemestre",
            desembolsos = new[] { new { monto = 1200m, fecha = "2026-03-01", destinatario = "Becario" } }
        };

        var resultados = await Task.WhenAll(
            Task.Run(() => f1.PostAsJsonAsync($"/api/desembolsos/becas/{beca.Valor}/calendario", cuerpo, Ct)),
            Task.Run(() => f2.PostAsJsonAsync($"/api/desembolsos/becas/{beca.Valor}/calendario", cuerpo, Ct)));

        resultados.Select(r => r.StatusCode).Should()
            .BeEquivalentTo(new[] { HttpStatusCode.Created, HttpStatusCode.Conflict });
    }

    [Fact]
    public async Task Cuerpo_malformado_responde_400()
    {
        using var finanzas = Finanzas();
        var respuesta = await finanzas.PostAsync(
            $"/api/desembolsos/becas/{Guid.NewGuid()}/calendario/propuesta",
            new StringContent("{ no es json", Encoding.UTF8, "application/json"), Ct);

        respuesta.StatusCode.Should().Be(HttpStatusCode.BadRequest);
    }
}
