using System.Net;
using System.Text.Json;
using Ascenso.Desembolsos.Application.Abstracciones;
using Ascenso.Desembolsos.Application.Calendario;
using Ascenso.Desembolsos.Domain.Calendario;
using Ascenso.Desembolsos.Domain.Comun;
using Ascenso.Desembolsos.Infrastructure.Persistencia;
using Ascenso.Desembolsos.Integration.Tests.Infraestructura;

namespace Ascenso.Desembolsos.Integration.Tests.Api;

[Collection(PostgresCollection.Nombre)]
public sealed class MiBecaDesembolsosApiTests : IDisposable
{
    private const string Ruta = "/api/desembolsos/mi-beca/desembolsos";
    private static readonly DateTimeOffset Ahora = new(2026, 12, 1, 12, 0, 0, TimeSpan.Zero);

    private readonly PostgresFixture _pg;
    private readonly ApiDePrueba _api;

    public MiBecaDesembolsosApiTests(PostgresFixture pg)
    {
        _pg = pg;
        _api = new ApiDePrueba(pg);
    }

    public void Dispose() => _api.Dispose();

    private HttpClient ClienteBecario(BecarioId becarioId) =>
        _api.ConToken(ApiDePrueba.Token(UsuarioId.Nuevo(), new[] { "Becario" }, becarioId));

    private static async Task<(HttpStatusCode Estado, JsonElement Json)> Leer(HttpResponseMessage r)
    {
        var texto = await r.Content.ReadAsStringAsync();
        return (r.StatusCode, string.IsNullOrWhiteSpace(texto) ? default : JsonDocument.Parse(texto).RootElement);
    }

    [Fact]
    public async Task Sin_token_responde_401()
    {
        var respuesta = await _api.CreateClient().GetAsync(Ruta);

        respuesta.StatusCode.Should().Be(HttpStatusCode.Unauthorized);
    }

    [Theory]
    [InlineData("AdministradorFinanciero", true)]
    [InlineData("Coordinador", true)]
    [InlineData("Becario", false)]
    public async Task Otros_roles_o_becario_sin_claim_becarioId_responden_403(string rol, bool conBecarioId)
    {
        var token = ApiDePrueba.Token(
            UsuarioId.Nuevo(),
            new[] { rol },
            conBecarioId ? BecarioId.Nuevo() : null,
            segundoFactor: true);

        var respuesta = await _api.ConToken(token).GetAsync(Ruta);

        respuesta.StatusCode.Should().Be(HttpStatusCode.Forbidden);
    }

    [Fact]
    public async Task CA_49_1_Becario_consulta_su_calendario_pagado_pendiente_y_destinatarios()
    {
        var becarioId = BecarioId.Nuevo();
        var becaId = Guid.NewGuid();
        var calId = Guid.NewGuid();
        var universidadId = Guid.NewGuid();

        await using (var db = _pg.CrearContexto())
        {
            db.BecasParaPagos.Add(new BecaParaPagosFila
            {
                BecaId = becaId,
                BecarioId = becarioId.Valor,
                ProgramaId = Guid.NewGuid(),
                UniversidadId = universidadId,
                Estado = EstadoDeLaBeca.Activa.ToString(),
                MontoAprobadoDelPeriodo = 1200m,
                Moneda = "USD",
                Periodo = "2026-1",
                PeriodoAnio = 2026,
                PeriodoNumero = 1,
                CompromisoExigido = true,
                CompromisoAprobado = true,
                VersionDeEstado = 2,
                ActualizadaEn = Ahora
            });
            db.Calendarios.Add(new CalendarioFila
            {
                CalendarioId = calId,
                BecaId = becaId,
                BecarioId = becarioId.Valor,
                Periodo = "2026-1",
                PeriodoAnio = 2026,
                PeriodoNumero = 1,
                Modalidad = ModalidadDePago.Mensual.ToString(),
                MontoAprobado = 1200m,
                Moneda = "USD",
                CreadoEn = Ahora,
                ActualizadoEn = Ahora
            });
            db.Desembolsos.AddRange(
                new DesembolsoFila
                {
                    DesembolsoId = Guid.NewGuid(),
                    CalendarioId = calId,
                    Monto = 300m,
                    FechaProgramada = new DateOnly(2026, 2, 15),
                    DestinatarioTipo = TipoDeDestinatario.Becario.ToString(),
                    DestinatarioId = becarioId.Valor,
                    Estado = EstadoDesembolso.Pagado.ToString(),
                    PagoFecha = new DateOnly(2026, 2, 15),
                    PagoMonto = 300m,
                    PagoReferencia = "REF-100"
                },
                new DesembolsoFila
                {
                    DesembolsoId = Guid.NewGuid(),
                    CalendarioId = calId,
                    Monto = 300m,
                    FechaProgramada = new DateOnly(2026, 3, 15),
                    DestinatarioTipo = TipoDeDestinatario.Becario.ToString(),
                    DestinatarioId = becarioId.Valor,
                    Estado = EstadoDesembolso.Programado.ToString()
                },
                new DesembolsoFila
                {
                    DesembolsoId = Guid.NewGuid(),
                    CalendarioId = calId,
                    Monto = 300m,
                    FechaProgramada = new DateOnly(2026, 4, 15),
                    DestinatarioTipo = TipoDeDestinatario.UniversidadAliada.ToString(),
                    DestinatarioId = universidadId,
                    Estado = EstadoDesembolso.Programado.ToString()
                },
                new DesembolsoFila
                {
                    DesembolsoId = Guid.NewGuid(),
                    CalendarioId = calId,
                    Monto = 300m,
                    FechaProgramada = new DateOnly(2026, 5, 15),
                    DestinatarioTipo = TipoDeDestinatario.Becario.ToString(),
                    DestinatarioId = becarioId.Valor,
                    Estado = EstadoDesembolso.Programado.ToString()
                });
            await db.SaveChangesAsync();
        }

        var (estado, json) = await Leer(await ClienteBecario(becarioId).GetAsync(Ruta));

        estado.Should().Be(HttpStatusCode.OK);
        json.GetProperty("montoAprobado").GetDecimal().Should().Be(1200m);
        json.GetProperty("totalPagado").GetDecimal().Should().Be(300m);
        json.GetProperty("pendiente").GetDecimal().Should().Be(900m);
        var items = json.GetProperty("desembolsos");
        items.GetArrayLength().Should().Be(4);
        items[0].GetProperty("destinatario").GetString().Should().Be("yo");
        items[0].GetProperty("fechaDePago").GetString().Should().Be("2026-02-15");
        items[0].GetProperty("referenciaDePago").GetString().Should().Be("REF-100");
        items[2].GetProperty("destinatario").GetString().Should().Be("mi universidad");
    }

    [Fact]
    public async Task CA_49_2_Y_CA_49_3_Devuelto_con_accion_y_beca_suspendida_con_motivo()
    {
        var becarioId = BecarioId.Nuevo();
        var becaId = Guid.NewGuid();
        var calId = Guid.NewGuid();

        await using (var db = _pg.CrearContexto())
        {
            db.BecasParaPagos.Add(new BecaParaPagosFila
            {
                BecaId = becaId,
                BecarioId = becarioId.Valor,
                ProgramaId = Guid.NewGuid(),
                Estado = EstadoDeLaBeca.Suspendida.ToString(),
                MontoAprobadoDelPeriodo = 600m,
                Moneda = "USD",
                Periodo = "2026-1",
                PeriodoAnio = 2026,
                PeriodoNumero = 1,
                VersionDeEstado = 3,
                ActualizadaEn = Ahora,
                Suspension = JsonSerializer.Serialize(new SuspensionParaPagos(
                    Guid.NewGuid(), "Academica", "Promedio insuficiente", "Presentar plan de nivelación",
                    new DateOnly(2026, 6, 30), false))
            });
            db.Calendarios.Add(new CalendarioFila
            {
                CalendarioId = calId,
                BecaId = becaId,
                BecarioId = becarioId.Valor,
                Periodo = "2026-1",
                PeriodoAnio = 2026,
                PeriodoNumero = 1,
                Modalidad = ModalidadDePago.Mensual.ToString(),
                MontoAprobado = 600m,
                Moneda = "USD",
                CreadoEn = Ahora,
                ActualizadoEn = Ahora
            });
            db.Desembolsos.AddRange(
                new DesembolsoFila
                {
                    DesembolsoId = Guid.NewGuid(),
                    CalendarioId = calId,
                    Monto = 300m,
                    FechaProgramada = new DateOnly(2026, 2, 15),
                    DestinatarioTipo = TipoDeDestinatario.Becario.ToString(),
                    DestinatarioId = becarioId.Valor,
                    Estado = EstadoDesembolso.Devuelto.ToString(),
                    PagoMonto = 300m,
                    DevolucionMonto = 300m,
                    DevolucionMotivo = "Cuenta inexistente"
                },
                new DesembolsoFila
                {
                    DesembolsoId = Guid.NewGuid(),
                    CalendarioId = calId,
                    Monto = 300m,
                    FechaProgramada = new DateOnly(2026, 3, 15),
                    DestinatarioTipo = TipoDeDestinatario.Becario.ToString(),
                    DestinatarioId = becarioId.Valor,
                    Estado = EstadoDesembolso.Detenido.ToString()
                });
            await db.SaveChangesAsync();
        }

        var (estado, json) = await Leer(await ClienteBecario(becarioId).GetAsync(Ruta));

        estado.Should().Be(HttpStatusCode.OK);
        json.GetProperty("estadoDeLaBeca").GetString().Should().Be("Suspendida");
        json.GetProperty("suspension").GetProperty("motivo").GetString().Should().Be("Promedio insuficiente");
        json.GetProperty("suspension").GetProperty("accionEsperada").GetString().Should().Contain("nivelación");

        var items = json.GetProperty("desembolsos");
        items[0].GetProperty("requiereAtencion").GetBoolean().Should().BeTrue();
        items[0].GetProperty("motivo").GetString().Should().Be("Cuenta inexistente");
        items[0].GetProperty("accionEsperada").GetString().Should().Contain("datos de pago");
        items[1].GetProperty("estado").GetString().Should().Be("Detenido");
    }

    [Fact]
    public async Task CA_49_4_Otro_becario_no_puede_ver_desembolsos_ajenos_y_periodo_invalido_da_400()
    {
        var becarioPropietario = BecarioId.Nuevo();
        var otroBecario = BecarioId.Nuevo();
        var becaId = Guid.NewGuid();

        await using (var db = _pg.CrearContexto())
        {
            db.BecasParaPagos.Add(new BecaParaPagosFila
            {
                BecaId = becaId,
                BecarioId = becarioPropietario.Valor,
                ProgramaId = Guid.NewGuid(),
                Estado = EstadoDeLaBeca.Activa.ToString(),
                MontoAprobadoDelPeriodo = 1000m,
                Moneda = "USD",
                Periodo = "2026-1",
                PeriodoAnio = 2026,
                PeriodoNumero = 1,
                VersionDeEstado = 1,
                ActualizadaEn = Ahora
            });
            await db.SaveChangesAsync();
        }

        var respuestaAjena = await ClienteBecario(otroBecario).GetAsync($"{Ruta}?periodo=2026-1&becaId={becaId}");
        respuestaAjena.StatusCode.Should().Be(HttpStatusCode.NotFound);

        var respuestaInvalida = await ClienteBecario(becarioPropietario).GetAsync($"{Ruta}?periodo=invalido");
        respuestaInvalida.StatusCode.Should().Be(HttpStatusCode.BadRequest);
    }

    [Fact]
    public async Task FA_1_Sin_calendario_devuelve_pendiente_cero_y_accion_pendiente()
    {
        var becarioId = BecarioId.Nuevo();

        await using (var db = _pg.CrearContexto())
        {
            db.BecasParaPagos.Add(new BecaParaPagosFila
            {
                BecaId = Guid.NewGuid(),
                BecarioId = becarioId.Valor,
                ProgramaId = Guid.NewGuid(),
                Estado = EstadoDeLaBeca.Activa.ToString(),
                MontoAprobadoDelPeriodo = 1200m,
                Moneda = "USD",
                Periodo = "2026-1",
                PeriodoAnio = 2026,
                PeriodoNumero = 1,
                VersionDeEstado = 2,
                ActualizadaEn = Ahora
            });
            await db.SaveChangesAsync();
        }

        var (estado, json) = await Leer(await ClienteBecario(becarioId).GetAsync(Ruta));

        estado.Should().Be(HttpStatusCode.OK);
        json.GetProperty("tieneCalendario").GetBoolean().Should().BeFalse();
        json.GetProperty("pendiente").GetDecimal().Should().Be(0m);
        json.GetProperty("accionesPendientes")[0].GetProperty("codigo").GetString().Should().Be("RegistrarDatosDePago");
    }
}
