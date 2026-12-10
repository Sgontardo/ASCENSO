using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Ascenso.Programas.Application.Programas.Abstractions;
using Ascenso.Programas.Domain.Programas.Reservas;
using Ascenso.Programas.Infrastructure.Persistence;
using Ascenso.Programas.Infrastructure.Persistence.Entities;
using Ascenso.Programas.Integration.Tests.Apoyo;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace Ascenso.Programas.Integration.Tests.Api;

/// <summary>
/// HU-33 tareas 4.1 y 5.1: reservas de extremo a extremo sobre PostgreSQL, incluida la concurrencia real con el
/// bloqueo FOR UPDATE (CA-33.1 a CA-33.5).
/// </summary>
[Collection(ColeccionPostgreSql.Nombre)]
public class ApiReservasDePresupuestoTests : IClassFixture<ApiDePrueba>
{
    private readonly ApiDePrueba _api;

    public ApiReservasDePresupuestoTests(ApiDePrueba api) => _api = api;

    private HttpClient Servicio() => _api.Cliente("Integracion", con2FA: false);
    private static async Task<JsonElement> Json(HttpResponseMessage r) => await r.Content.ReadFromJsonAsync<JsonElement>();

    private Task<HttpResponseMessage> ReservarAsync(Guid programa, decimal monto, string origen = "Oferta", Guid? origenId = null,
        Guid? operacion = null, HttpClient? cliente = null)
        => (cliente ?? Servicio()).PostAsJsonAsync($"/api/programas/{programa}/reservas", new
        {
            Origen = origen,
            OrigenId = origenId ?? Guid.NewGuid(),
            PeriodoAcademicoId = Guid.NewGuid(),
            Monto = monto,
            OperacionId = operacion ?? Guid.NewGuid()
        });

    private Task<HttpResponseMessage> LiberarAsync(Guid programa, Guid origen, Guid? operacion = null)
        => Servicio().PostAsJsonAsync($"/api/programas/{programa}/reservas/{origen}/liberacion",
            new { OperacionId = operacion ?? Guid.NewGuid() });

    [Fact]
    public async Task VincularUnaReserva_AceptaRepetirLaMismaOperacionYRechazaOtroVinculo()
    {
        var programa = await _api.RegistrarProgramaVigenteAsync(5_000m, cupo: 1);
        var ofertaId = Guid.NewGuid();
        var becaId = Guid.NewGuid();
        var operacionId = Guid.NewGuid();
        using var servicio = Servicio();
        using var creada = await ReservarAsync(programa.Id, 1_200m, origenId: ofertaId, operacion: operacionId, cliente: servicio);
        creada.EnsureSuccessStatusCode();
        var reservaId = (await Json(creada)).GetProperty("reservaId").GetGuid();
        var ruta = $"/api/programas/{programa.Id}/reservas/{reservaId}/vinculo-beca";

        for (var intento = 0; intento < 2; intento++)
        {
            using var vinculada = await servicio.PutAsJsonAsync(ruta, new { ofertaId, becaId });
            vinculada.StatusCode.Should().Be(HttpStatusCode.NoContent);
        }

        using var otraOferta = await servicio.PutAsJsonAsync(ruta, new { ofertaId = Guid.NewGuid(), becaId });
        otraOferta.StatusCode.Should().Be(HttpStatusCode.Conflict);
        using var otraBeca = await servicio.PutAsJsonAsync(ruta, new { ofertaId, becaId = Guid.NewGuid() });
        otraBeca.StatusCode.Should().Be(HttpStatusCode.Conflict);
        using var direccion = _api.Cliente("Direccion");
        using var prohibida = await direccion.PutAsJsonAsync(ruta, new { ofertaId, becaId });
        prohibida.StatusCode.Should().Be(HttpStatusCode.Forbidden);
        var cifras = await direccion.GetFromJsonAsync<JsonElement>($"/api/programas/{programa.Id}/reservas");
        var reserva = Assert.Single(cifras.GetProperty("reservas").EnumerateArray());
        reserva.GetProperty("id").GetGuid().Should().Be(reservaId);
        reserva.GetProperty("origenId").GetGuid().Should().Be(becaId);
        cifras.GetProperty("comprometido").GetDecimal().Should().Be(1_200m);
        cifras.GetProperty("cupoDisponible").GetInt32().Should().Be(0);
        var operacion = await servicio.GetFromJsonAsync<JsonElement>($"/api/programas/{programa.Id}/reservas/operaciones/{operacionId}");
        operacion.GetProperty("reservaId").GetGuid().Should().Be(reservaId);
        operacion.GetProperty("ofertaOriginalId").GetGuid().Should().Be(ofertaId);
        operacion.GetProperty("origenId").GetGuid().Should().Be(becaId);
        operacion.GetProperty("estado").GetString().Should().Be("Vigente");
    }

    [Fact]
    public async Task CA331_CA335_ReservarYLiberar()
    {
        var p = await _api.RegistrarProgramaVigenteAsync(5_000m, cupo: 1);
        var oferta = Guid.NewGuid();

        var r = await ReservarAsync(p.Id, 1_200m, origenId: oferta);

        r.StatusCode.Should().Be(HttpStatusCode.Created);
        var reserva = await Json(r);
        reserva.GetProperty("disponible").GetDecimal().Should().Be(3_800m);
        reserva.GetProperty("cupoDisponible").GetInt32().Should().Be(0);

        var liberada = await LiberarAsync(p.Id, oferta);
        liberada.StatusCode.Should().Be(HttpStatusCode.OK);
        (await Json(liberada)).GetProperty("montoLiberado").GetDecimal().Should().Be(1_200m);

        var cifras = await Json(await _api.Cliente("AdministradorFinanciero").GetAsync($"/api/programas/{p.Id}/reservas"));
        cifras.GetProperty("disponible").GetDecimal().Should().Be(5_000m);
        cifras.GetProperty("cupoDisponible").GetInt32().Should().Be(1);
        cifras.GetProperty("reservas")[0].GetProperty("estado").GetString().Should().Be("Liberada");
    }

    [Fact]
    public async Task ReintentoDeLiberacionAnterior_ConservaLaReservaNuevaEnPostgreSql()
    {
        var programa = await _api.RegistrarProgramaVigenteAsync(5_000m, cupo: 1);
        var oferta = Guid.NewGuid();
        var operacion = Guid.NewGuid();
        using var anterior = await ReservarAsync(programa.Id, 1_200m, origenId: oferta);
        anterior.StatusCode.Should().Be(HttpStatusCode.Created);
        using var liberacion = await LiberarAsync(programa.Id, oferta, operacion);
        liberacion.StatusCode.Should().Be(HttpStatusCode.OK);
        using var nueva = await ReservarAsync(programa.Id, 1_000m, origenId: oferta);
        nueva.StatusCode.Should().Be(HttpStatusCode.Created);
        var reservaNuevaId = (await Json(nueva)).GetProperty("reservaId").GetGuid();

        using var reintento = await LiberarAsync(programa.Id, oferta, operacion);

        reintento.StatusCode.Should().Be(HttpStatusCode.OK);
        var resultado = await Json(reintento);
        resultado.GetProperty("montoLiberado").GetDecimal().Should().Be(0m);
        resultado.GetProperty("disponible").GetDecimal().Should().Be(4_000m);
        resultado.GetProperty("cupoDisponible").GetInt32().Should().Be(0);
        using var servicio = Servicio();
        using var confirmado = await servicio.PostAsJsonAsync($"/api/programas/{programa.Id}/reservas/{oferta}/liberacion",
            new { operacionId = operacion, repetirMontoConfirmado = true });
        confirmado.StatusCode.Should().Be(HttpStatusCode.OK);
        (await Json(confirmado)).GetProperty("montoLiberado").GetDecimal().Should().Be(1_200m);
        using var finanzas = _api.Cliente("AdministradorFinanciero");
        var cifras = await finanzas.GetFromJsonAsync<JsonElement>($"/api/programas/{programa.Id}/reservas");
        cifras.GetProperty("comprometido").GetDecimal().Should().Be(1_000m);
        cifras.GetProperty("reservas").EnumerateArray()
            .Single(r => r.GetProperty("id").GetGuid() == reservaNuevaId)
            .GetProperty("estado").GetString().Should().Be("Vigente");
    }

    [Fact]
    public async Task PagosYDevolucionesConservanSuIdempotenciaAlRecargarElPrograma()
    {
        var programa = await _api.RegistrarProgramaVigenteAsync();
        var ahora = DateTimeOffset.UtcNow;
        var pago = Guid.NewGuid();
        var devolucion = Guid.NewGuid();
        Guid reservaId;

        await using (var scope = _api.Services.CreateAsyncScope())
        {
            var repo = scope.ServiceProvider.GetRequiredService<IProgramaDeBecaRepository>();
            var agregado = (await repo.ObtenerPorIdAsync(programa.Id))!;
            var oferta = Guid.NewGuid();
            var solicitud = new SolicitudDeReserva(OrigenDeReserva.Oferta, oferta, Guid.NewGuid(), 1_200m, Guid.NewGuid());
            reservaId = agregado.Reservar(solicitud, ahora).Valor.ReservaId!.Value;
            agregado.VincularReservaABeca(reservaId, oferta, Guid.NewGuid()).EsExito.Should().BeTrue();
            agregado.ImputarDesembolso(reservaId, 600m, pago, ahora).EsExito.Should().BeTrue();
            await scope.ServiceProvider.GetRequiredService<BecasDbContext>().SaveChangesAsync();
        }

        await using (var scope = _api.Services.CreateAsyncScope())
        {
            var repo = scope.ServiceProvider.GetRequiredService<IProgramaDeBecaRepository>();
            var agregado = (await repo.ObtenerPorIdAsync(programa.Id))!;
            agregado.ImputarDesembolso(reservaId, 600m, pago, ahora).EsExito.Should().BeTrue();
            agregado.RevertirDesembolso(pago, 150m, devolucion, ahora).EsExito.Should().BeTrue();
            await scope.ServiceProvider.GetRequiredService<BecasDbContext>().SaveChangesAsync();
        }

        await using (var scope = _api.Services.CreateAsyncScope())
        {
            var repo = scope.ServiceProvider.GetRequiredService<IProgramaDeBecaRepository>();
            var agregado = (await repo.ObtenerPorIdAsync(programa.Id))!;
            var version = agregado.VersionDeRevision;
            agregado.ImputarDesembolso(reservaId, 600m, pago, ahora).EsExito.Should().BeTrue();
            agregado.RevertirDesembolso(pago, 150m, devolucion, ahora).EsExito.Should().BeTrue();

            (agregado.Comprometido.Valor, agregado.Desembolsado.Valor, agregado.Disponible.Valor)
                .Should().Be((750m, 450m, 3_800m));
            agregado.VersionDeRevision.Should().Be(version);
            agregado.EventosDominio.Should().BeEmpty();
        }
    }

    [Fact]
    public async Task CA332_MontoExcesivo_422ConElDisponible_YQuedaEnLaBitacora()
    {
        var p = await _api.RegistrarProgramaVigenteAsync(1_000m, cupo: 3);

        var r = await ReservarAsync(p.Id, 1_200m);

        r.StatusCode.Should().Be(HttpStatusCode.UnprocessableEntity);
        var problema = await Json(r);
        problema.GetProperty("title").GetString().Should().Be("Reserva.Rechazada");
        problema.GetProperty("motivo").GetString().Should().Be("PresupuestoInsuficiente");
        problema.GetProperty("disponible").GetDecimal().Should().Be(1_000m);
        problema.GetProperty("montoSolicitado").GetDecimal().Should().Be(1_200m);
        problema.GetProperty("detail").GetString().Should().Contain("1.000");

        using var scope = _api.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<BecasDbContext>();
        (await db.Set<MensajeDeOutbox>().AsNoTracking().Where(m => m.Tipo == "ReservaDePresupuestoRechazada").Select(m => m.Contenido).ToListAsync())
            .Any(c => c.Contains(p.Id.ToString()))
            .Should().BeTrue();
    }

    [Fact]
    public async Task CA333_SinCupo_422()
    {
        var p = await _api.RegistrarProgramaVigenteAsync(10_000m, cupo: 1);
        await ReservarAsync(p.Id, 1_000m);

        var r = await ReservarAsync(p.Id, 1_000m);

        r.StatusCode.Should().Be(HttpStatusCode.UnprocessableEntity);
        (await Json(r)).GetProperty("motivo").GetString().Should().Be("SinCupoDisponible");
    }

    [Fact]
    public async Task CA334_DosOfertasSimultaneas_SoloUnaSeReserva()
    {
        var p = await _api.RegistrarProgramaVigenteAsync(1_500m, cupo: 5);

        var respuestas = await Task.WhenAll(Enumerable.Range(0, 2).Select(_ => ReservarAsync(p.Id, 1_000m, cliente: Servicio())));

        respuestas.Select(r => r.StatusCode).Should().BeEquivalentTo([HttpStatusCode.Created, HttpStatusCode.UnprocessableEntity]);
        var cifras = await Json(await _api.Cliente("Direccion").GetAsync($"/api/programas/{p.Id}/reservas"));
        cifras.GetProperty("disponible").GetDecimal().Should().Be(500m);
    }

    [Fact]
    public async Task MuchasReservasSimultaneas_NuncaSuperanElPresupuesto()
    {
        var p = await _api.RegistrarProgramaVigenteAsync(5_000m, cupo: 20);

        var respuestas = await Task.WhenAll(Enumerable.Range(0, 10).Select(_ => ReservarAsync(p.Id, 1_000m, cliente: Servicio())));

        respuestas.Count(r => r.StatusCode == HttpStatusCode.Created).Should().Be(5);
        var cifras = await Json(await _api.Cliente("Direccion").GetAsync($"/api/programas/{p.Id}/reservas"));
        cifras.GetProperty("disponible").GetDecimal().Should().Be(0m);
    }

    [Fact]
    public async Task MismaOperacion_NoDescuentaDosVeces()
    {
        var p = await _api.RegistrarProgramaVigenteAsync(5_000m, cupo: 3);
        var operacion = Guid.NewGuid();
        var oferta = Guid.NewGuid();

        var primera = await Json(await ReservarAsync(p.Id, 1_000m, origenId: oferta, operacion: operacion));
        var segunda = await ReservarAsync(p.Id, 1_000m, origenId: oferta, operacion: operacion);

        segunda.StatusCode.Should().Be(HttpStatusCode.Created);
        (await Json(segunda)).GetProperty("reservaId").GetGuid().Should().Be(primera.GetProperty("reservaId").GetGuid());
        (await Json(await _api.Cliente("Direccion").GetAsync($"/api/programas/{p.Id}/reservas"))).GetProperty("disponible").GetDecimal().Should().Be(4_000m);
    }

    [Fact]
    public async Task Errores_ProgramaInexistente404_NoVigente422_Formato400_OrigenRepetido409_LiberarSinReserva404()
    {
        (await ReservarAsync(Guid.NewGuid(), 1m)).StatusCode.Should().Be(HttpStatusCode.NotFound);

        var registro = await _api.Cliente("Direccion").PostAsJsonAsync("/api/programas", new
        {
            Nombre = "Beca En Configuracion " + Guid.NewGuid().ToString()[..8], PeriodoInicioId = Guid.NewGuid(), Cobertura = new { Tipo = 1 },
            Cupo = 2, DuracionPeriodos = 4, PermiteAcumulacion = false, ExigeCompromiso = false, CoordinadorId = Guid.NewGuid(),
            Aportes = new[] { new { DonanteId = await _api.RegistrarDonanteAsync(), Monto = 1_000m } }
        });
        var enConfiguracion = (await Json(registro)).GetProperty("id").GetGuid();
        var noVigente = await ReservarAsync(enConfiguracion, 100m);
        noVigente.StatusCode.Should().Be(HttpStatusCode.UnprocessableEntity);
        (await Json(noVigente)).GetProperty("title").GetString().Should().Be("Programa.NoVigente");

        var p = await _api.RegistrarProgramaVigenteAsync(5_000m, cupo: 3);
        (await ReservarAsync(p.Id, 0m)).StatusCode.Should().Be(HttpStatusCode.BadRequest);
        var oferta = Guid.NewGuid();
        await ReservarAsync(p.Id, 100m, origenId: oferta);
        (await ReservarAsync(p.Id, 100m, origenId: oferta)).StatusCode.Should().Be(HttpStatusCode.Conflict);
        (await LiberarAsync(p.Id, Guid.NewGuid())).StatusCode.Should().Be(HttpStatusCode.NotFound);
    }

    [Fact]
    public async Task Autorizacion_CoordinadorNoReserva_YSoloConsultaLosSuyos()
    {
        var p = await _api.RegistrarProgramaVigenteAsync();

        (await ReservarAsync(p.Id, 100m, cliente: _api.Cliente("Coordinador", usuarioId: p.CoordinadorId))).StatusCode.Should().Be(HttpStatusCode.Forbidden);
        (await ReservarAsync(p.Id, 100m, cliente: _api.Cliente("Direccion"))).StatusCode.Should().Be(HttpStatusCode.Forbidden);
        (await _api.Cliente("Coordinador", usuarioId: p.CoordinadorId).GetAsync($"/api/programas/{p.Id}/reservas")).StatusCode.Should().Be(HttpStatusCode.OK);
        (await _api.Cliente("Coordinador").GetAsync($"/api/programas/{p.Id}/reservas")).StatusCode.Should().Be(HttpStatusCode.Forbidden);
    }
}
