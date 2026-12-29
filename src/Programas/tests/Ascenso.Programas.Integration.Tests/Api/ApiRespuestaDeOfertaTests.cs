using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Ascenso.Programas.Domain.Compromisos;
using Ascenso.Programas.Domain.Ofertas;
using Ascenso.Programas.Infrastructure.Persistence;
using Ascenso.Programas.Infrastructure.Persistence.Entities;
using Ascenso.Programas.Infrastructure.Persistence.Migraciones;
using Ascenso.Programas.Integration.Tests.Apoyo;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace Ascenso.Programas.Integration.Tests.Api;

/// <summary>HU-35 tareas 4.1 y 5.1: responder la oferta de extremo a extremo (CA-35.1 a CA-35.5, FA-5).</summary>
[Collection(ColeccionPostgreSql.Nombre)]
public class ApiRespuestaDeOfertaTests : IClassFixture<ApiDePrueba>
{
    private readonly ApiDePrueba _api;

    public ApiRespuestaDeOfertaTests(ApiDePrueba api) => _api = api;

    private static async Task<JsonElement> Json(HttpResponseMessage r) => await r.Content.ReadFromJsonAsync<JsonElement>();

    private sealed record OfertaDePrueba(
        Guid OfertaId, Guid ProgramaId, Guid PostulanteId, Guid PostulacionId, Guid CicloId, Guid UniversidadId);

    /// <summary>Programa Vigente, postulación seleccionada por el Área 2 y oferta emitida por el Coordinador.</summary>
    private async Task<OfertaDePrueba> OfertaEmitidaAsync(bool exigeCompromiso = false, Guid? postulante = null, int cupo = 2)
    {
        var universidad = await _api.RegistrarUniversidadAsync();
        var programa = await _api.RegistrarProgramaVigenteAsync(5_000m, cupo, null, false, universidad, exigeCompromiso);
        var carrera = universidad.Carreras["Ingeniería Informática"];
        var detalle = await _api.Cliente("Direccion").GetFromJsonAsync<JsonElement>($"/api/programas/universidades/{universidad.Id}");
        var periodo = detalle.GetProperty("costos").EnumerateArray().Single(c => c.GetProperty("carreraId").GetGuid() == carrera)
            .GetProperty("periodoAcademicoId").GetGuid();
        var postulacion = Guid.NewGuid();
        var postulanteId = postulante ?? Guid.NewGuid();
        var cicloId = Guid.NewGuid();
        (await _api.Cliente("Integracion", con2FA: false).PostAsJsonAsync("/internos/eventos", new
        {
            eventoId = Guid.NewGuid(), tipo = "RankingEmitido", origen = "Ascenso.Evaluacion", ocurridoEn = DateTimeOffset.UtcNow, correlacion = "hu35",
            contenido = new
            {
                cicloId, programaId = programa.Id,
                seleccionadas = new[]
                {
                    new { postulacionId = postulacion, postulanteId, nombreDelPostulante = "Ana Pérez", identificacion = "V-12345678",
                        universidadId = universidad.Id, carreraId = carrera, periodoAcademicoId = periodo }
                }
            }
        })).EnsureSuccessStatusCode();
        var emision = await Json(await _api.Cliente("Coordinador", usuarioId: programa.CoordinadorId)
            .PostAsJsonAsync($"/api/programas/{programa.Id}/ofertas", new { postulacionIds = new[] { postulacion } }));
        emision.GetProperty("totalEmitidas").GetInt32().Should().Be(1, "la emisión devolvió {0}", emision.GetRawText());
        return new OfertaDePrueba(emision.GetProperty("emitidas")[0].GetProperty("ofertaId").GetGuid(), programa.Id, postulanteId,
            postulacion, cicloId, universidad.Id);
    }

    private HttpClient Postulante(OfertaDePrueba o) => _api.Cliente("Postulante", con2FA: false, usuarioId: o.PostulanteId);

    [Theory]
    [InlineData("Becario", "Postulante")]
    [InlineData("Postulante", "Becario")]
    public async Task DescargarCarta_DosRolesExternos_SoloPermiteAlTitular(string primero, string segundo)
    {
        var oferta = await OfertaEmitidaAsync();
        var ruta = $"/api/programas/ofertas/{oferta.OfertaId}/carta";
        using var titular = _api.ConToken(ApiDePrueba.Token(primero, false, oferta.PostulanteId, otrosRoles: [segundo]));
        using var ajeno = _api.ConToken(ApiDePrueba.Token(primero, false, Guid.NewGuid(), otrosRoles: [segundo]));
        (await titular.GetAsync(ruta)).StatusCode.Should().Be(HttpStatusCode.OK);
        (await ajeno.GetAsync(ruta)).StatusCode.Should().Be(HttpStatusCode.NotFound);
    }

    private static async Task VerificarEventoDeAceptacion(BecasDbContext db, OfertaDePrueba oferta, Guid becaId, bool exigeCompromiso)
    {
        var mensajes = await db.Set<MensajeDeOutbox>().AsNoTracking().Where(m => m.Tipo == "OfertaAceptada")
            .Select(m => m.Contenido).ToListAsync();
        var evento = mensajes.Select(c => JsonSerializer.Deserialize<JsonElement>(c))
            .Single(c => c.GetProperty("ofertaId").GetGuid() == oferta.OfertaId);
        evento.GetProperty("universidadId").GetGuid().Should().Be(oferta.UniversidadId);
        evento.GetProperty("becaId").GetGuid().Should().Be(becaId);
        evento.GetProperty("exigeCompromiso").GetBoolean().Should().Be(exigeCompromiso);
    }

    [Fact]
    public async Task CartaDeOtorgamiento_SoloPuedeAbrirlaElPostulanteDueño()
    {
        var oferta = await OfertaEmitidaAsync();
        var ruta = $"/api/programas/ofertas/{oferta.OfertaId}/carta";
        using var dueño = Postulante(oferta);
        using var carta = await dueño.GetAsync(ruta);
        carta.StatusCode.Should().Be(HttpStatusCode.OK);
        carta.Content.Headers.ContentType!.MediaType.Should().Be("application/pdf");
        carta.Headers.CacheControl!.NoStore.Should().BeTrue();
        var pdf = System.Text.Encoding.Latin1.GetString(await carta.Content.ReadAsByteArrayAsync());
        pdf.Should().StartWith("%PDF-1.4").And.Contain("V-12345678");

        using var ajeno = _api.Cliente("Postulante", con2FA: false, usuarioId: Guid.NewGuid());
        (await ajeno.GetAsync(ruta)).StatusCode.Should().Be(HttpStatusCode.NotFound);
        (await dueño.GetAsync($"/api/programas/ofertas/{Guid.NewGuid()}/carta")).StatusCode.Should().Be(HttpStatusCode.NotFound);
        using var coordinador = _api.Cliente("Coordinador");
        (await coordinador.GetAsync(ruta)).StatusCode.Should().Be(HttpStatusCode.Forbidden);
        using var sinSesion = _api.CreateClient();
        (await sinSesion.GetAsync(ruta)).StatusCode.Should().Be(HttpStatusCode.Unauthorized);
    }

    [Theory]
    [InlineData("BecaConcluida", false)]
    [InlineData("BecaRevocada", false)]
    [InlineData("BecaConcluida", true)]
    [InlineData("BecaRevocada", true)]
    public async Task PagoDevolucionYFinDeLaBeca_TrasladanOLiberanElSaldoUnaSolaVez(string finalizacion, bool renovada)
    {
        var oferta = await OfertaEmitidaAsync();
        using var postulante = Postulante(oferta);
        using var aceptada = await postulante.PostAsync($"/api/programas/ofertas/{oferta.OfertaId}/aceptacion", null);
        aceptada.EnsureSuccessStatusCode();
        var becaId = (await Json(aceptada)).GetProperty("becaId").GetGuid();
        var desembolsoId = Guid.NewGuid();
        using var integracion = _api.Cliente("Integracion", con2FA: false);
        using var direccion = _api.Cliente("Direccion");
        var ruta = $"/api/programas/{oferta.ProgramaId}/reservas";
        Guid? periodoAcademicoId = renovada ? Guid.NewGuid() : null;
        var renovacionId = Guid.NewGuid();
        if (renovada)
        {
            var solicitudDeRenovacion = new
            {
                origen = "Renovacion", origenId = renovacionId, periodoAcademicoId,
                monto = 900m, operacionId = Guid.NewGuid(), becaDeRenovacionId = becaId
            };
            using var reserva = await integracion.PostAsJsonAsync(ruta, solicitudDeRenovacion);
            reserva.StatusCode.Should().Be(HttpStatusCode.Created);
            using var repetida = await integracion.PostAsJsonAsync(ruta, solicitudDeRenovacion);
            repetida.StatusCode.Should().Be(HttpStatusCode.Created);
            (await Json(repetida)).GetProperty("reservaId").GetGuid().Should().Be((await Json(reserva)).GetProperty("reservaId").GetGuid());
            using var diferente = await integracion.PostAsJsonAsync(ruta, solicitudDeRenovacion with { monto = 901m });
            diferente.StatusCode.Should().Be(HttpStatusCode.Conflict);
        }
        var inicial = await direccion.GetFromJsonAsync<JsonElement>(ruta);

        async Task Recibir(string tipo, Guid id, object contenido, string origen = "Ascenso.Desembolsos")
        {
            using var respuesta = await integracion.PostAsJsonAsync("/internos/eventos", new
            {
                eventoId = id, tipo, origen, ocurridoEn = DateTimeOffset.UtcNow, contenido
            });
            respuesta.EnsureSuccessStatusCode();
        }

        var pago = new { becaId, desembolsoId, monto = 600m, moneda = "USD", periodoAcademicoId };
        await Recibir("DesembolsoPagado", Guid.NewGuid(), pago);
        await Recibir("DesembolsoPagado", Guid.NewGuid(), pago);
        var pagado = await direccion.GetFromJsonAsync<JsonElement>(ruta);
        pagado.GetProperty("desembolsado").GetDecimal().Should().Be(600m);
        pagado.GetProperty("comprometido").GetDecimal().Should().Be(inicial.GetProperty("comprometido").GetDecimal() - 600m);

        var devolucionId = Guid.NewGuid();
        var devolucion = new { becaId, desembolsoId, montoDevuelto = 150m, moneda = "USD", periodoAcademicoId };
        await Recibir("DesembolsoDevuelto", devolucionId, devolucion);
        await Recibir("DesembolsoDevuelto", devolucionId, devolucion);
        var devuelto = await direccion.GetFromJsonAsync<JsonElement>(ruta);
        devuelto.GetProperty("desembolsado").GetDecimal().Should().Be(450m);
        devuelto.GetProperty("comprometido").GetDecimal().Should().Be(inicial.GetProperty("comprometido").GetDecimal() - 450m);
        devuelto.GetProperty("disponible").GetDecimal().Should().Be(inicial.GetProperty("disponible").GetDecimal());
        devuelto.GetProperty("cupoDisponible").GetInt32().Should().Be(inicial.GetProperty("cupoDisponible").GetInt32());

        var cancelado = new { becaId, desembolsoId = Guid.NewGuid(), monto = 300m, moneda = "USD",
            periodoAcademicoId = periodoAcademicoId ?? inicial.GetProperty("reservas")[0].GetProperty("periodoAcademicoId").GetGuid(),
            causa = "PeriodoCerrado" };
        await Recibir("DesembolsoCancelado", Guid.NewGuid(), cancelado);
        await Recibir("DesembolsoCancelado", Guid.NewGuid(), cancelado);
        var parcial = await direccion.GetFromJsonAsync<JsonElement>(ruta);
        parcial.GetProperty("disponible").GetDecimal().Should().Be(devuelto.GetProperty("disponible").GetDecimal() + 300m);
        parcial.GetProperty("desembolsado").GetDecimal().Should().Be(450m);
        parcial.GetProperty("cupoDisponible").GetInt32().Should().Be(devuelto.GetProperty("cupoDisponible").GetInt32());

        await Recibir(finalizacion, Guid.NewGuid(), new { becaId }, "Ascenso.GestionDeBecas");
        await Recibir(finalizacion, Guid.NewGuid(), new { becaId }, "Ascenso.GestionDeBecas");
        await Recibir("DesembolsoCancelado", Guid.NewGuid(), cancelado with { desembolsoId = Guid.NewGuid() });
        var cerrada = await direccion.GetFromJsonAsync<JsonElement>(ruta);
        cerrada.GetProperty("comprometido").GetDecimal().Should().Be(0m);
        cerrada.GetProperty("desembolsado").GetDecimal().Should().Be(450m);
        cerrada.GetProperty("disponible").GetDecimal().Should().Be(4_550m);
        cerrada.GetProperty("cupoDisponible").GetInt32().Should().Be(2);
        var reservas = cerrada.GetProperty("reservas").EnumerateArray().ToArray();
        reservas.Should().OnlyContain(r => r.GetProperty("estado").GetString() == "Liberada");
        reservas.Single(r => r.GetProperty("origenId").GetGuid() == (renovada ? renovacionId : becaId))
            .GetProperty("montoDesembolsado").GetDecimal().Should().Be(450m);
    }

    /// <summary>
    /// Un movimiento que Programas no puede asentar nunca (beca ya finalizada, beca sin reserva, otra moneda o devolución
    /// de un pago no asentado) se confirma al emisor, conserva los saldos y queda en la bitácora para conciliación.
    /// Así el outbox de Desembolsos no lo reintenta sin fin ni bloquea a los demás destinos.
    /// </summary>
    [Theory]
    [InlineData("PagoTrasRevocar")]
    [InlineData("BecaSinReserva")]
    [InlineData("OtraMoneda")]
    [InlineData("DevolucionSinPago")]
    public async Task MovimientoNoContabilizable_SeConfirmaYQuedaPendienteDeConciliacion(string caso)
    {
        var oferta = await OfertaEmitidaAsync();
        using var postulante = Postulante(oferta);
        using var aceptada = await postulante.PostAsync($"/api/programas/ofertas/{oferta.OfertaId}/aceptacion", null);
        aceptada.EnsureSuccessStatusCode();
        var becaId = (await Json(aceptada)).GetProperty("becaId").GetGuid();
        using var integracion = _api.Cliente("Integracion", con2FA: false);
        using var direccion = _api.Cliente("Direccion");
        var ruta = $"/api/programas/{oferta.ProgramaId}/reservas";

        async Task Recibir(string tipo, Guid id, object contenido, string origen = "Ascenso.Desembolsos")
        {
            using var respuesta = await integracion.PostAsJsonAsync("/internos/eventos", new
            {
                eventoId = id, tipo, origen, ocurridoEn = DateTimeOffset.UtcNow, contenido
            });
            respuesta.EnsureSuccessStatusCode();
        }

        if (caso == "PagoTrasRevocar")
            await Recibir("BecaRevocada", Guid.NewGuid(), new { becaId }, "Ascenso.GestionDeBecas");
        var antes = await direccion.GetFromJsonAsync<JsonElement>(ruta);

        var desembolsoId = Guid.NewGuid();
        var eventoId = Guid.NewGuid();
        var (tipo, contenido) = caso switch
        {
            "BecaSinReserva" => ("DesembolsoPagado", (object)new { becaId = Guid.NewGuid(), desembolsoId, monto = 600m, moneda = "USD" }),
            "OtraMoneda" => ("DesembolsoPagado", new { becaId, desembolsoId, monto = 600m, moneda = "VES" }),
            "DevolucionSinPago" => ("DesembolsoDevuelto", new { becaId, desembolsoId, montoDevuelto = 150m, moneda = "USD" }),
            _ => ("DesembolsoPagado", new { becaId, desembolsoId, monto = 600m, moneda = "USD" })
        };
        await Recibir(tipo, eventoId, contenido);
        await Recibir(tipo, eventoId, contenido);

        var despues = await direccion.GetFromJsonAsync<JsonElement>(ruta);
        foreach (var cifra in new[] { "comprometido", "desembolsado", "disponible" })
            despues.GetProperty(cifra).GetDecimal().Should().Be(antes.GetProperty(cifra).GetDecimal());
        despues.GetProperty("cupoDisponible").GetInt32().Should().Be(antes.GetProperty("cupoDisponible").GetInt32());

        using var scope = _api.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<BecasDbContext>();
        var pendientes = await db.Bitacora.AsNoTracking()
            .Where(b => b.Evento == "DesembolsoPendienteDeConciliacion")
            .ToListAsync();
        pendientes.Where(b => b.Datos != null && b.Datos.Contains(desembolsoId.ToString())).Should().ContainSingle();
    }

    [Fact]
    public async Task CA351_AceptarSinCompromiso_OfertaAceptada_BecarioYEventoParaElArea5()
    {
        var o = await OfertaEmitidaAsync();
        var direccion = _api.Cliente("Direccion");
        var reservasAntes = await Json(await direccion.GetAsync($"/api/programas/{o.ProgramaId}/reservas"));

        var r = await Postulante(o).PostAsync($"/api/programas/ofertas/{o.OfertaId}/aceptacion", null);

        r.StatusCode.Should().Be(HttpStatusCode.OK);
        var aceptacion = await Json(r);
        aceptacion.GetProperty("compromisoPendiente").GetBoolean().Should().BeFalse();
        var becaId = aceptacion.GetProperty("becaId").GetGuid();

        using var scope = _api.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<BecasDbContext>();
        (await db.Ofertas.AsNoTracking().SingleAsync(x => x.Id == o.OfertaId)).Estado.Should().Be(EstadoOferta.Aceptada);
        (await db.Becarios.AsNoTracking().SingleAsync(b => b.PostulanteId == o.PostulanteId)).Identificacion.Should().Be("V-12345678");
        await VerificarEventoDeAceptacion(db, o, becaId, exigeCompromiso: false);
        (await db.Compromisos.AnyAsync(c => c.BecaId == becaId)).Should().BeFalse();

        var reservasDespues = await Json(await direccion.GetAsync($"/api/programas/{o.ProgramaId}/reservas"));
        var reserva = reservasDespues.GetProperty("reservas").EnumerateArray().Single();
        reserva.GetProperty("id").GetGuid().Should().Be(reservasAntes.GetProperty("reservas")[0].GetProperty("id").GetGuid());
        reserva.GetProperty("origen").GetString().Should().Be("Beca");
        reserva.GetProperty("origenId").GetGuid().Should().Be(becaId);
        reserva.GetProperty("ocupaCupo").GetBoolean().Should().BeTrue();

        var presupuesto = await Json(await direccion.GetAsync($"/api/programas/{o.ProgramaId}/presupuesto"));
        var cifras = presupuesto.GetProperty("cifras");
        cifras.GetProperty("becasSinDesembolsar").GetDecimal().Should().Be(1_200m);
        cifras.GetProperty("ofertasEmitidas").GetDecimal().Should().Be(0m);
        cifras.GetProperty("comprometido").GetDecimal().Should().Be(reservasAntes.GetProperty("comprometido").GetDecimal());
        cifras.GetProperty("disponible").GetDecimal().Should().Be(reservasAntes.GetProperty("disponible").GetDecimal());
        cifras.GetProperty("cupoDisponible").GetInt32().Should().Be(reservasAntes.GetProperty("cupoDisponible").GetInt32());

        var consulta = await Json(await Postulante(o).GetAsync($"/api/programas/ofertas/{o.OfertaId}"));
        consulta.GetProperty("estado").GetString().Should().Be("Aceptada");
    }

    [Fact]
    public async Task CA351_ReservaLiberada_NoConfirmaLaAceptacion()
    {
        var o = await OfertaEmitidaAsync();
        using var liberacion = await _api.Cliente("Integracion", con2FA: false).PostAsJsonAsync(
            $"/api/programas/{o.ProgramaId}/reservas/{o.OfertaId}/liberacion", new { OperacionId = Guid.NewGuid() });
        liberacion.EnsureSuccessStatusCode();

        using var respuesta = await Postulante(o).PostAsync($"/api/programas/ofertas/{o.OfertaId}/aceptacion", null);
        respuesta.StatusCode.Should().Be(HttpStatusCode.Conflict);
        (await Json(respuesta)).GetProperty("title").GetString().Should().Be("Reserva.NoVigenteParaOferta");

        using var scope = _api.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<BecasDbContext>();
        (await db.Ofertas.AsNoTracking().SingleAsync(x => x.Id == o.OfertaId)).Estado.Should().Be(EstadoOferta.Emitida);
        (await db.Becarios.AnyAsync(b => b.PostulanteId == o.PostulanteId)).Should().BeFalse();
    }

    [Fact]
    public async Task Migracion_VinculaLaReservaDeUnaOfertaAceptadaPreviamente()
    {
        var o = await OfertaEmitidaAsync();
        var aceptacion = await Json(await Postulante(o).PostAsync($"/api/programas/ofertas/{o.OfertaId}/aceptacion", null));
        var becaId = aceptacion.GetProperty("becaId").GetGuid();
        using var scope = _api.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<BecasDbContext>();
        await db.Database.ExecuteSqlInterpolatedAsync($"""
            UPDATE programas.reservas_de_presupuesto
            SET origen = 'Oferta', origen_id = {o.OfertaId}
            WHERE programa_id = {o.ProgramaId} AND origen_id = {becaId};
            UPDATE programas.vista_presupuesto_de_programas
            SET ofertas_emitidas = 1200, becas_sin_desembolsar = 0
            WHERE programa_id = {o.ProgramaId};
            """);

        await db.Database.ExecuteSqlRawAsync(VincularReservasDeOfertasAceptadas.VincularSql);
        await db.Database.ExecuteSqlRawAsync(VincularReservasDeOfertasAceptadas.VincularSql);

        var direccion = _api.Cliente("Direccion");
        var reservas = await Json(await direccion.GetAsync($"/api/programas/{o.ProgramaId}/reservas"));
        var reserva = reservas.GetProperty("reservas").EnumerateArray().Single();
        reserva.GetProperty("origen").GetString().Should().Be("Beca");
        reserva.GetProperty("origenId").GetGuid().Should().Be(becaId);
        var presupuesto = await Json(await direccion.GetAsync($"/api/programas/{o.ProgramaId}/presupuesto"));
        var cifras = presupuesto.GetProperty("cifras");
        (cifras.GetProperty("ofertasEmitidas").GetDecimal(), cifras.GetProperty("becasSinDesembolsar").GetDecimal(),
            cifras.GetProperty("comprometido").GetDecimal(), cifras.GetProperty("cupoDisponible").GetInt32())
            .Should().Be((0m, 1_200m, 1_200m, 1));
    }

    [Fact]
    public async Task CA352_AceptarConCompromiso_PendienteYSinDesembolsos()
    {
        var o = await OfertaEmitidaAsync(exigeCompromiso: true);

        var aceptacion = await Json(await Postulante(o).PostAsync($"/api/programas/ofertas/{o.OfertaId}/aceptacion", null));

        aceptacion.GetProperty("compromisoPendiente").GetBoolean().Should().BeTrue();
        using var consulta = await Postulante(o).GetAsync($"/api/programas/ofertas/{o.OfertaId}");
        consulta.EnsureSuccessStatusCode();
        var ofertaReabierta = await Json(consulta);
        ofertaReabierta.GetProperty("estado").GetString().Should().Be("Aceptada");
        ofertaReabierta.GetProperty("exigeCompromiso").GetBoolean().Should().BeTrue();
        var becaId = aceptacion.GetProperty("becaId").GetGuid();
        ofertaReabierta.GetProperty("becaId").GetGuid().Should().Be(becaId);
        using var scope = _api.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<BecasDbContext>();
        await VerificarEventoDeAceptacion(db, o, becaId, exigeCompromiso: true);
        var compromiso = await db.Compromisos.AsNoTracking().SingleAsync(c => c.BecaId == becaId);
        (compromiso.Estado, compromiso.HabilitaDesembolsos).Should().Be((EstadoCompromiso.Pendiente, false));
        compromiso.TextoDeObligaciones.Should().Contain("Me comprometo");
    }

    [Fact]
    public async Task CA353_CA355_Rechazar_LiberaLaReserva_YLaPostulacionNoCambia()
    {
        var o = await OfertaEmitidaAsync(cupo: 2);
        var antes = await Json(await _api.Cliente("Direccion").GetAsync($"/api/programas/{o.ProgramaId}/reservas"));
        antes.GetProperty("comprometido").GetDecimal().Should().Be(1_200m);

        var r = await Postulante(o).PostAsJsonAsync($"/api/programas/ofertas/{o.OfertaId}/rechazo", new { motivo = "Acepté otra beca" });

        r.StatusCode.Should().Be(HttpStatusCode.OK);
        (await Json(r)).GetProperty("montoLiberado").GetDecimal().Should().Be(1_200m);
        var despues = await Json(await _api.Cliente("Direccion").GetAsync($"/api/programas/{o.ProgramaId}/reservas"));
        (despues.GetProperty("comprometido").GetDecimal(), despues.GetProperty("cupoDisponible").GetInt32()).Should().Be((0m, 2));

        using var repetido = await Postulante(o).PostAsJsonAsync($"/api/programas/ofertas/{o.OfertaId}/rechazo", new { motivo = "Acepté otra beca" });
        repetido.StatusCode.Should().Be(HttpStatusCode.Conflict);

        using var scope = _api.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<BecasDbContext>();
        var mensajes = (await db.Set<MensajeDeOutbox>().AsNoTracking().Select(m => new { m.Tipo, m.Contenido }).ToListAsync())
            .Where(m => m.Contenido.Contains(o.PostulacionId.ToString())).ToList();
        mensajes.Should().NotContain(m => m.Tipo.StartsWith("Postulacion")); // CA-35.5
        var evento = JsonSerializer.Deserialize<JsonElement>(mensajes.Single(m => m.Tipo == "OfertaRechazada").Contenido);
        evento.GetProperty("cicloId").GetGuid().Should().Be(o.CicloId);
        evento.GetProperty("montoLiberado").GetDecimal().Should().Be(1_200m);
    }

    [Fact]
    public async Task FA5_RespuestaRepetida_409_OfertaAjena_403_Inexistente_404()
    {
        var o = await OfertaEmitidaAsync();
        await Postulante(o).PostAsync($"/api/programas/ofertas/{o.OfertaId}/aceptacion", null);

        var repetida = await Postulante(o).PostAsJsonAsync($"/api/programas/ofertas/{o.OfertaId}/rechazo", new { motivo = (string?)null });
        repetida.StatusCode.Should().Be(HttpStatusCode.Conflict);
        (await Json(repetida)).GetProperty("title").GetString().Should().Be("Oferta.YaRespondida");

        var ajeno = _api.Cliente("Postulante", con2FA: false, usuarioId: Guid.NewGuid());
        (await ajeno.PostAsync($"/api/programas/ofertas/{o.OfertaId}/aceptacion", null)).StatusCode.Should().Be(HttpStatusCode.Forbidden);
        (await ajeno.GetAsync($"/api/programas/ofertas/{o.OfertaId}")).StatusCode.Should().Be(HttpStatusCode.NotFound);
        (await Postulante(o).PostAsync($"/api/programas/ofertas/{Guid.NewGuid()}/aceptacion", null)).StatusCode.Should().Be(HttpStatusCode.NotFound);
        (await _api.Cliente("Coordinador").PostAsync($"/api/programas/ofertas/{o.OfertaId}/aceptacion", null)).StatusCode.Should().Be(HttpStatusCode.Forbidden);
    }

    [Theory]
    [InlineData("BecaRevocada", "Revocada")]
    [InlineData("BecaConcluida", "Concluida")]
    public async Task BecaCerrada_NoImpideEmitirNiAceptarOtraOferta(string tipo, string estado)
    {
        var postulante = Guid.NewGuid();
        var primera = await OfertaEmitidaAsync(postulante: postulante);
        using var respuesta = await Postulante(primera).PostAsync($"/api/programas/ofertas/{primera.OfertaId}/aceptacion", null);
        respuesta.EnsureSuccessStatusCode();
        var aceptada = await Json(respuesta);
        var becaId = aceptada.GetProperty("becaId").GetGuid();

        using var integracion = _api.Cliente("Integracion", con2FA: false);
        using var cierre = await integracion.PostAsJsonAsync("/internos/eventos", new
        {
            eventoId = Guid.NewGuid(), tipo, origen = "Ascenso.Seguimiento", ocurridoEn = DateTimeOffset.UtcNow,
            correlacion = "hu34-hu35-cierre", contenido = new { becaId, motivo = "Cierre de la beca" }
        });
        cierre.EnsureSuccessStatusCode();
        (await Json(cierre)).GetProperty("procesado").GetBoolean().Should().BeTrue();

        var segunda = await OfertaEmitidaAsync(postulante: postulante);
        using var nuevaRespuesta = await Postulante(segunda).PostAsync($"/api/programas/ofertas/{segunda.OfertaId}/aceptacion", null);
        nuevaRespuesta.EnsureSuccessStatusCode();
        var nuevaAceptada = await Json(nuevaRespuesta);

        using var lectura = _api.Services.CreateScope();
        var db = lectura.ServiceProvider.GetRequiredService<BecasDbContext>();
        var becario = await db.Becarios.AsNoTracking().SingleAsync(b => b.PostulanteId == postulante);
        nuevaAceptada.GetProperty("becarioId").GetGuid().Should().Be(becario.Id);
        aceptada.GetProperty("becarioId").GetGuid().Should().Be(becario.Id);
        (await db.Ofertas.AsNoTracking().SingleAsync(o => o.Id == primera.OfertaId)).Estado.Should().Be(EstadoOferta.Aceptada);
        (await db.HistorialBecas.AsNoTracking().SingleAsync(b => b.BecaId == becaId)).Estado.Should().Be(estado);
    }
}
