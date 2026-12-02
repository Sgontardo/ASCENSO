using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text;
using System.Text.Json;
using Ascenso.Programas.Infrastructure.Persistence;
using Ascenso.Programas.Infrastructure.Persistence.Entities;
using Ascenso.Programas.Integration.Tests.Apoyo;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace Ascenso.Programas.Integration.Tests.Api;

/// <summary>HU-38 tareas 4.1 y 5.1: revisión del compromiso de extremo a extremo (CA-38.1 a CA-38.5, FA-3, RN-02).</summary>
[Collection(ColeccionPostgreSql.Nombre)]
public class ApiRevisionDeCompromisosTests : IClassFixture<ApiDePrueba>
{
    private static readonly byte[] PdfFirmado = Encoding.ASCII.GetBytes("%PDF-1.4\n% compromiso firmado\n%%EOF\n");
    private readonly ApiDePrueba _api;

    public ApiRevisionDeCompromisosTests(ApiDePrueba api) => _api = api;

    private static async Task<JsonElement> Json(HttpResponseMessage r) => await r.Content.ReadFromJsonAsync<JsonElement>();

    private sealed record Escenario(Guid BecaId, Guid CompromisoId, Guid Usuario, Guid Coordinador, Guid ProgramaId);

    /// <summary>Beca con compromiso; si <paramref name="cargar"/>, el becario ya lo cargó (En revisión).</summary>
    private async Task<Escenario> EscenarioAsync(bool cargar = true)
    {
        var universidad = await _api.RegistrarUniversidadAsync();
        var programa = await _api.RegistrarProgramaVigenteAsync(5_000m, 2, null, false, universidad, exigeCompromiso: true);
        var carrera = universidad.Carreras["Ingeniería Informática"];
        var detalle = await _api.Cliente("Direccion").GetFromJsonAsync<JsonElement>($"/api/programas/universidades/{universidad.Id}");
        var periodo = detalle.GetProperty("costos").EnumerateArray().Single(c => c.GetProperty("carreraId").GetGuid() == carrera)
            .GetProperty("periodoAcademicoId").GetGuid();
        var postulacion = Guid.NewGuid();
        var usuario = Guid.NewGuid();
        (await _api.Cliente("Integracion", con2FA: false).PostAsJsonAsync("/internos/eventos", new
        {
            eventoId = Guid.NewGuid(), tipo = "RankingEmitido", origen = "Ascenso.Evaluacion", ocurridoEn = DateTimeOffset.UtcNow, correlacion = "hu38",
            contenido = new
            {
                cicloId = Guid.NewGuid(), programaId = programa.Id,
                seleccionadas = new[]
                {
                    new { postulacionId = postulacion, postulanteId = usuario, nombreDelPostulante = "Ana Pérez", identificacion = "V-12345678",
                        universidadId = universidad.Id, carreraId = carrera, periodoAcademicoId = periodo }
                }
            }
        })).EnsureSuccessStatusCode();
        var emision = await Json(await _api.Cliente("Coordinador", usuarioId: programa.CoordinadorId)
            .PostAsJsonAsync($"/api/programas/{programa.Id}/ofertas", new { postulacionIds = new[] { postulacion } }));
        var oferta = emision.GetProperty("emitidas")[0].GetProperty("ofertaId").GetGuid();
        var beca = (await Json(await _api.Cliente("Postulante", con2FA: false, usuarioId: usuario)
            .PostAsync($"/api/programas/ofertas/{oferta}/aceptacion", null))).GetProperty("becaId").GetGuid();
        var becario = _api.Cliente("Becario", con2FA: false, usuarioId: usuario);
        if (cargar)
        {
            var archivo = new ByteArrayContent(PdfFirmado);
            archivo.Headers.ContentType = new MediaTypeHeaderValue("application/pdf");
            (await becario.PostAsync($"/api/programas/becas/{beca}/compromiso/versiones",
                new MultipartFormDataContent { { archivo, "archivo", "compromiso.pdf" } })).EnsureSuccessStatusCode();
        }
        var compromiso = (await Json(await becario.GetAsync($"/api/programas/becas/{beca}/compromiso"))).GetProperty("compromisoId").GetGuid();
        return new Escenario(beca, compromiso, usuario, programa.CoordinadorId, programa.Id);
    }

    private HttpClient Coordinador(Escenario e) => _api.Cliente("Coordinador", usuarioId: e.Coordinador);

    private async Task<bool> HabilitaAsync(Guid beca)
        => (await Json(await _api.Cliente("Integracion", con2FA: false).GetAsync($"/api/programas/becas/{beca}/compromiso/habilita-desembolsos")))
            .GetProperty("habilitaDesembolsos").GetBoolean();

    private Task<HttpResponseMessage> EnviarEventoAsync(string tipo, object contenido, string origen = "Ascenso.Otra")
        => _api.Cliente("Integracion", con2FA: false).PostAsJsonAsync("/internos/eventos", new
        {
            eventoId = Guid.NewGuid(), tipo, origen, ocurridoEn = DateTimeOffset.UtcNow, correlacion = "hu38", contenido
        });

    [Fact]
    public async Task CA381_CA382_Aprobar_HabilitaDesembolsos_YPublicaParaElArea5()
    {
        var e = await EscenarioAsync();
        var bandeja = await Json(await Coordinador(e).GetAsync("/api/programas/compromisos/por-revisar"));
        bandeja.EnumerateArray().Should().Contain(c => c.GetProperty("compromisoId").GetGuid() == e.CompromisoId);
        (await HabilitaAsync(e.BecaId)).Should().BeFalse();
        (await EstadoEnHistorialAsync(e)).Should().Be("Otorgada");

        (await Coordinador(e).PostAsync($"/api/programas/compromisos/{e.CompromisoId}/aprobacion", null)).StatusCode.Should().Be(HttpStatusCode.NoContent);

        (await HabilitaAsync(e.BecaId)).Should().BeTrue();
        using var scope = _api.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<BecasDbContext>();
        var mensajes = await db.Set<MensajeDeOutbox>().AsNoTracking()
            .Where(m => m.Tipo == "OfertaAceptada" || m.Tipo == "CompromisoAprobado").ToListAsync();
        var aceptada = ContenidoDe(mensajes, "OfertaAceptada", e.BecaId);
        var aprobado = ContenidoDe(mensajes, "CompromisoAprobado", e.BecaId);
        aceptada.GetProperty("exigeCompromiso").GetBoolean().Should().BeTrue();
        aceptada.GetProperty("programaId").GetGuid().Should().Be(e.ProgramaId);
        aprobado.GetProperty("compromisoId").GetGuid().Should().Be(e.CompromisoId);
        aprobado.GetProperty("becarioId").GetGuid().Should().Be(aceptada.GetProperty("becarioId").GetGuid());
        (await Json(await Coordinador(e).GetAsync("/api/programas/compromisos/por-revisar"))).EnumerateArray()
            .Should().NotContain(c => c.GetProperty("compromisoId").GetGuid() == e.CompromisoId);

        (await EstadoEnHistorialAsync(e)).Should().Be("Otorgada");
        using var activacion = await EnviarEventoAsync("BecaActivada", new { becaId = e.BecaId }, "Ascenso.Seguimiento");
        activacion.EnsureSuccessStatusCode();
        (await EstadoEnHistorialAsync(e)).Should().Be("Activa");
    }

    [Fact]
    public async Task ArchivoFirmado_SoloCoordinadorResponsableConSegundoFactorYSinConflicto()
    {
        var e = await EscenarioAsync();
        var ruta = $"/api/programas/compromisos/{e.CompromisoId}/versiones/1/archivo";
        using var coordinador = Coordinador(e);
        using var respuesta = await coordinador.GetAsync(ruta);
        respuesta.StatusCode.Should().Be(HttpStatusCode.OK);
        respuesta.Content.Headers.ContentType!.MediaType.Should().Be("application/pdf");
        respuesta.Headers.CacheControl!.NoStore.Should().BeTrue();
        (await respuesta.Content.ReadAsByteArrayAsync()).Should().Equal(PdfFirmado);

        (await coordinador.GetAsync(ruta.Replace("/1/", "/2/"))).StatusCode.Should().Be(HttpStatusCode.NotFound);
        (await _api.Cliente("Coordinador").GetAsync(ruta)).StatusCode.Should().Be(HttpStatusCode.Forbidden);
        (await _api.Cliente("Coordinador", con2FA: false, usuarioId: e.Coordinador).GetAsync(ruta))
            .StatusCode.Should().Be(HttpStatusCode.Forbidden);

        (await EnviarEventoAsync("ConflictoDeInteresDeclarado",
            new { declaranteId = e.Coordinador, personaId = e.Usuario, causa = "Parentesco" })).EnsureSuccessStatusCode();
        (await coordinador.GetAsync(ruta)).StatusCode.Should().Be(HttpStatusCode.Forbidden);
    }

    private static JsonElement ContenidoDe(IEnumerable<MensajeDeOutbox> mensajes, string tipo, Guid becaId) =>
        mensajes.Where(m => m.Tipo == tipo)
            .Select(m => JsonSerializer.Deserialize<JsonElement>(m.Contenido))
            .Single(c => c.GetProperty("becaId").GetGuid() == becaId);

    private async Task<string?> EstadoEnHistorialAsync(Escenario escenario)
    {
        using var direccion = _api.Cliente("Direccion");
        var historial = await direccion.GetFromJsonAsync<JsonElement>($"/api/programas/historial?programaId={escenario.ProgramaId}");
        return historial.GetProperty("elementos").EnumerateArray()
            .Single(e => e.GetProperty("tipo").GetString() == "Beca" && e.GetProperty("id").GetGuid() == escenario.BecaId)
            .GetProperty("estado").GetString();
    }

    [Fact]
    public async Task CA383_CA384_RechazoConMotivo_YSinMotivo400()
    {
        var e = await EscenarioAsync();

        (await Coordinador(e).PostAsJsonAsync($"/api/programas/compromisos/{e.CompromisoId}/rechazo", new { motivo = "" }))
            .StatusCode.Should().Be(HttpStatusCode.BadRequest);
        (await Coordinador(e).PostAsJsonAsync($"/api/programas/compromisos/{e.CompromisoId}/rechazo", new { motivo = "falta la firma" }))
            .StatusCode.Should().Be(HttpStatusCode.NoContent);

        var mio = await Json(await _api.Cliente("Becario", con2FA: false, usuarioId: e.Usuario).GetAsync($"/api/programas/becas/{e.BecaId}/compromiso"));
        (mio.GetProperty("estado").GetString(), mio.GetProperty("motivoDelUltimoRechazo").GetString()).Should().Be(("Rechazado", "falta la firma"));
        (await HabilitaAsync(e.BecaId)).Should().BeFalse();
    }

    [Fact]
    public async Task CA385_Pendiente_409()
    {
        var e = await EscenarioAsync(cargar: false);

        var r = await Coordinador(e).PostAsync($"/api/programas/compromisos/{e.CompromisoId}/aprobacion", null);

        r.StatusCode.Should().Be(HttpStatusCode.Conflict);
        (await Json(r)).GetProperty("title").GetString().Should().Be("Compromiso.NoEstaEnRevision");
    }

    [Fact]
    public async Task FA3_BecaRevocada_NoSeAprueba()
    {
        var e = await EscenarioAsync();
        await EnviarEventoAsync("BecaRevocada", new { becaId = e.BecaId });

        var r = await Coordinador(e).PostAsync($"/api/programas/compromisos/{e.CompromisoId}/aprobacion", null);

        r.StatusCode.Should().Be(HttpStatusCode.UnprocessableEntity);
        (await HabilitaAsync(e.BecaId)).Should().BeFalse();
    }

    [Fact]
    public async Task RN02_ConflictoDeclarado_403_YFueraDeLaBandeja()
    {
        var e = await EscenarioAsync();
        await EnviarEventoAsync("ConflictoDeInteresDeclarado", new { declaranteId = e.Coordinador, personaId = e.Usuario, causa = "Parentesco" });

        (await Coordinador(e).PostAsync($"/api/programas/compromisos/{e.CompromisoId}/aprobacion", null)).StatusCode.Should().Be(HttpStatusCode.Forbidden);
        (await Json(await Coordinador(e).GetAsync("/api/programas/compromisos/por-revisar"))).EnumerateArray()
            .Should().NotContain(c => c.GetProperty("compromisoId").GetGuid() == e.CompromisoId);
    }

    [Fact]
    public async Task OtroCoordinador_403_Inexistente_404_Becario_403()
    {
        var e = await EscenarioAsync();

        (await _api.Cliente("Coordinador").PostAsync($"/api/programas/compromisos/{e.CompromisoId}/aprobacion", null)).StatusCode.Should().Be(HttpStatusCode.Forbidden);
        (await Coordinador(e).PostAsync($"/api/programas/compromisos/{Guid.NewGuid()}/aprobacion", null)).StatusCode.Should().Be(HttpStatusCode.NotFound);
        (await _api.Cliente("Becario", con2FA: false, usuarioId: e.Usuario).GetAsync("/api/programas/compromisos/por-revisar"))
            .StatusCode.Should().Be(HttpStatusCode.Forbidden);
        (await _api.Cliente("Coordinador", con2FA: false, usuarioId: e.Coordinador).PostAsync($"/api/programas/compromisos/{e.CompromisoId}/aprobacion", null))
            .StatusCode.Should().Be(HttpStatusCode.Forbidden);
    }
}
