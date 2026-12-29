using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text;
using System.Text.Json;
using Ascenso.Programas.Application.Compromisos;
using Ascenso.Programas.Domain.Compromisos;
using Ascenso.Programas.Infrastructure.Persistence;
using Ascenso.Programas.Infrastructure.Persistence.Entities;
using Ascenso.Programas.Integration.Tests.Apoyo;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace Ascenso.Programas.Integration.Tests.Api;

/// <summary>HU-37 tareas 4.1 y 5.1: entrega del compromiso de extremo a extremo (CA-37.1 a CA-37.5).</summary>
[Collection(ColeccionPostgreSql.Nombre)]
public class ApiCompromisoDelBecarioTests : IClassFixture<ApiDePrueba>
{
    private static readonly byte[] PdfFirmado = Encoding.ASCII.GetBytes("%PDF-1.4\n% compromiso firmado\n%%EOF\n");
    private readonly ApiDePrueba _api;

    public ApiCompromisoDelBecarioTests(ApiDePrueba api) => _api = api;

    private static async Task<JsonElement> Json(HttpResponseMessage r) => await r.Content.ReadFromJsonAsync<JsonElement>();

    private sealed record BecaDePrueba(Guid BecaId, Guid Usuario, bool ConCompromiso);

    /// <summary>Oferta emitida y aceptada por el postulante: devuelve la beca y el usuario (ya becario).</summary>
    private async Task<BecaDePrueba> BecaAsync(bool exigeCompromiso = true)
    {
        var universidad = await _api.RegistrarUniversidadAsync();
        var programa = await _api.RegistrarProgramaVigenteAsync(5_000m, 2, null, false, universidad, exigeCompromiso);
        var carrera = universidad.Carreras["Ingeniería Informática"];
        var detalle = await _api.Cliente("Direccion").GetFromJsonAsync<JsonElement>($"/api/programas/universidades/{universidad.Id}");
        var periodo = detalle.GetProperty("costos").EnumerateArray().Single(c => c.GetProperty("carreraId").GetGuid() == carrera)
            .GetProperty("periodoAcademicoId").GetGuid();
        var postulacion = Guid.NewGuid();
        var usuario = Guid.NewGuid();
        (await _api.Cliente("Integracion", con2FA: false).PostAsJsonAsync("/internos/eventos", new
        {
            eventoId = Guid.NewGuid(), tipo = "RankingEmitido", origen = "Ascenso.Evaluacion", ocurridoEn = DateTimeOffset.UtcNow, correlacion = "hu37",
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
        var aceptacion = await Json(await _api.Cliente("Postulante", con2FA: false, usuarioId: usuario)
            .PostAsync($"/api/programas/ofertas/{oferta}/aceptacion", null));
        return new BecaDePrueba(aceptacion.GetProperty("becaId").GetGuid(), usuario, exigeCompromiso);
    }

    private HttpClient Becario(BecaDePrueba b) => _api.Cliente("Becario", con2FA: false, usuarioId: b.Usuario);

    private static MultipartFormDataContent Archivo(byte[] contenido, string tipo = "application/pdf", string nombre = "compromiso.pdf")
    {
        var archivo = new ByteArrayContent(contenido);
        archivo.Headers.ContentType = new MediaTypeHeaderValue(tipo);
        return new MultipartFormDataContent { { archivo, "archivo", nombre } };
    }

    private Task<HttpResponseMessage> CargarAsync(BecaDePrueba b, byte[] contenido, string tipo = "application/pdf")
        => Becario(b).PostAsync($"/api/programas/becas/{b.BecaId}/compromiso/versiones", Archivo(contenido, tipo));

    private async Task<bool> HabilitaAsync(Guid beca)
        => (await Json(await _api.Cliente("Integracion", con2FA: false).GetAsync($"/api/programas/becas/{beca}/compromiso/habilita-desembolsos")))
            .GetProperty("habilitaDesembolsos").GetBoolean();

    [Fact]
    public async Task CA371_CA373_CargaValida_EnRevision_EnFirebase_YSinDesembolsos()
    {
        var b = await BecaAsync();
        (await HabilitaAsync(b.BecaId)).Should().BeFalse();

        var r = await CargarAsync(b, PdfFirmado);

        r.StatusCode.Should().Be(HttpStatusCode.Created);
        (await Json(r)).GetProperty("estado").GetString().Should().Be("EnRevision");
        var mio = await Json(await Becario(b).GetAsync($"/api/programas/becas/{b.BecaId}/compromiso"));
        mio.GetProperty("estado").GetString().Should().Be("EnRevision");
        mio.GetProperty("versiones").GetArrayLength().Should().Be(1);
        (await HabilitaAsync(b.BecaId)).Should().BeFalse();                                         // CA-37.3

        using var scope = _api.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<BecasDbContext>();
        var compromiso = await db.Compromisos.Include("_versiones").AsNoTracking().SingleAsync(c => c.BecaId == b.BecaId);
        var ruta = compromiso.Versiones.Single().Archivo.Ruta;
        File.Exists(Path.Combine(Path.GetTempPath(), "ascenso-pruebas-documentos", ruta)).Should().BeTrue();
        (await db.Set<MensajeDeOutbox>().AsNoTracking().Where(m => m.Tipo == "CompromisoCargado").Select(m => m.Contenido).ToListAsync())
            .Should().Contain(c => c.Contains(b.BecaId.ToString()));
    }

    [Fact]
    public async Task CA372_RecargaTrasRechazo_ConservaLaAnterior_YFA4_EnRevision409()
    {
        var b = await BecaAsync();
        await CargarAsync(b, PdfFirmado);
        (await CargarAsync(b, PdfFirmado)).StatusCode.Should().Be(HttpStatusCode.Conflict);          // FA-4

        using (var scope = _api.Services.CreateScope())
        {
            // El rechazo es de la HU-38: se simula el estado.
            await scope.ServiceProvider.GetRequiredService<BecasDbContext>().Database
                .ExecuteSqlInterpolatedAsync($"UPDATE programas.compromisos_del_becario SET estado = 'Rechazado' WHERE beca_id = {b.BecaId}");
        }

        (await CargarAsync(b, PdfFirmado)).StatusCode.Should().Be(HttpStatusCode.Created);

        var mio = await Json(await Becario(b).GetAsync($"/api/programas/becas/{b.BecaId}/compromiso"));
        mio.GetProperty("versiones").EnumerateArray().Select(v => v.GetProperty("numero").GetInt32()).Should().Equal(1, 2);
    }

    [Fact]
    public async Task FA1_ArchivoInvalido_400()
    {
        var b = await BecaAsync();

        var r = await CargarAsync(b, Encoding.ASCII.GetBytes("no soy un pdf"));

        r.StatusCode.Should().Be(HttpStatusCode.BadRequest);
        (await Json(r)).GetProperty("detail").GetString().Should().Contain("PDF, JPG o PNG");
        (await CargarAsync(b, PdfFirmado, "application/zip")).StatusCode.Should().Be(HttpStatusCode.BadRequest);
    }

    [Fact]
    public async Task CA373_BecaDesconocida_Devuelve404()
    {
        using var respuesta = await _api.Cliente("Integracion", con2FA: false)
            .GetAsync($"/api/programas/becas/{Guid.NewGuid()}/compromiso/habilita-desembolsos");

        respuesta.StatusCode.Should().Be(HttpStatusCode.NotFound);
        (await Json(respuesta)).GetProperty("title").GetString().Should().Be("Compromiso.BecaNoEncontrada");
    }

    [Fact]
    public async Task CA373_BecaConCompromisoObligatorioAusente_NoHabilitaDesembolsos()
    {
        var beca = await BecaAsync();
        using var scope = _api.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<BecasDbContext>();
        var eliminados = await db.Compromisos.Where(c => c.BecaId == beca.BecaId).ExecuteDeleteAsync();
        eliminados.Should().Be(1);

        (await HabilitaAsync(beca.BecaId)).Should().BeFalse();
    }

    [Fact]
    public async Task CA375_ProgramaSinCompromiso_NoHayCarga_YHabilitaDesembolsos()
    {
        var b = await BecaAsync(exigeCompromiso: false);

        (await Becario(b).GetAsync($"/api/programas/becas/{b.BecaId}/compromiso")).StatusCode.Should().Be(HttpStatusCode.NotFound);
        (await CargarAsync(b, PdfFirmado)).StatusCode.Should().Be(HttpStatusCode.NotFound);
        (await HabilitaAsync(b.BecaId)).Should().BeTrue();
    }

    [Fact]
    public async Task Documento_PdfConObligaciones_YAjeno404()
    {
        var b = await BecaAsync();

        var r = await Becario(b).GetAsync($"/api/programas/becas/{b.BecaId}/compromiso/documento");

        r.StatusCode.Should().Be(HttpStatusCode.OK);
        r.Content.Headers.ContentType!.MediaType.Should().Be("application/pdf");
        var texto = Encoding.Latin1.GetString(await r.Content.ReadAsByteArrayAsync());
        texto.Should().StartWith("%PDF-1.4").And.Contain("Me comprometo").And.Contain("V-12345678").And.Contain("Monto por periodo: 1.200,00");
        (await _api.Cliente("Becario", con2FA: false, usuarioId: Guid.NewGuid()).GetAsync($"/api/programas/becas/{b.BecaId}/compromiso/documento"))
            .StatusCode.Should().Be(HttpStatusCode.NotFound);
    }

    [Fact]
    public async Task BecaRevocadaPorElArea5_NoAdmiteCarga()
    {
        var b = await BecaAsync();
        (await _api.Cliente("Integracion", con2FA: false).PostAsJsonAsync("/internos/eventos", new
        {
            eventoId = Guid.NewGuid(), tipo = "BecaRevocada", origen = "Ascenso.Becas", ocurridoEn = DateTimeOffset.UtcNow, correlacion = "hu37",
            contenido = new { becaId = b.BecaId }
        })).EnsureSuccessStatusCode();

        using var scope = _api.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<BecasDbContext>();
        await db.Database.ExecuteSqlInterpolatedAsync(
            $"UPDATE programas.compromisos_del_becario SET fecha_limite_de_entrega = {DateTimeOffset.UtcNow.AddDays(-1)} WHERE beca_id = {b.BecaId}");
        await scope.ServiceProvider.GetRequiredService<AlertaDeCompromisosVencidos>().AlertarAsync(CancellationToken.None);
        (await db.Compromisos.AsNoTracking().SingleAsync(c => c.BecaId == b.BecaId)).AlertaDeVencimientoEmitida.Should().BeFalse();

        var r = await CargarAsync(b, PdfFirmado);

        r.StatusCode.Should().Be(HttpStatusCode.UnprocessableEntity);
        (await Json(r)).GetProperty("title").GetString().Should().Be("Compromiso.BecaNoOtorgada");
    }

    [Fact]
    public async Task CA374_AlertaDeVencimiento_UnaSolaVez_YTodaviaPuedeCargar()
    {
        var b = await BecaAsync();
        using (var scope = _api.Services.CreateScope())
        {
            await scope.ServiceProvider.GetRequiredService<BecasDbContext>().Database.ExecuteSqlInterpolatedAsync(
                $"UPDATE programas.compromisos_del_becario SET fecha_limite_de_entrega = {DateTimeOffset.UtcNow.AddDays(-1)} WHERE beca_id = {b.BecaId}");
        }

        using (var scope = _api.Services.CreateScope())
            (await scope.ServiceProvider.GetRequiredService<AlertaDeCompromisosVencidos>().AlertarAsync(CancellationToken.None)).Should().BeGreaterThanOrEqualTo(1);
        using (var scope = _api.Services.CreateScope())
            await scope.ServiceProvider.GetRequiredService<AlertaDeCompromisosVencidos>().AlertarAsync(CancellationToken.None);

        using var lectura = _api.Services.CreateScope();
        var db = lectura.ServiceProvider.GetRequiredService<BecasDbContext>();
        var compromiso = await db.Compromisos.AsNoTracking().SingleAsync(c => c.BecaId == b.BecaId);
        (compromiso.AlertaDeVencimientoEmitida, compromiso.Estado).Should().Be((true, EstadoCompromiso.Pendiente));
        var alertas = (await db.Set<MensajeDeOutbox>().AsNoTracking().Where(m => m.Tipo == "CompromisoNoEntregadoATiempo").Select(m => m.Contenido).ToListAsync())
            .Count(c => c.Contains(b.BecaId.ToString()));
        alertas.Should().Be(1);
        (await CargarAsync(b, PdfFirmado)).StatusCode.Should().Be(HttpStatusCode.Created);              // FA-3
    }

    [Fact]
    public async Task ConsultarCompromiso_Postulante_DevuelveProhibido()
    {
        var b = await BecaAsync();

        (await _api.Cliente("Postulante", con2FA: false, usuarioId: b.Usuario).GetAsync($"/api/programas/becas/{b.BecaId}/compromiso"))
            .StatusCode.Should().Be(HttpStatusCode.Forbidden);
        (await _api.Cliente("AdministradorFinanciero").GetAsync($"/api/programas/becas/{b.BecaId}/compromiso/habilita-desembolsos"))
            .StatusCode.Should().Be(HttpStatusCode.OK);
        (await Becario(b).GetAsync($"/api/programas/becas/{b.BecaId}/compromiso/habilita-desembolsos")).StatusCode.Should().Be(HttpStatusCode.Forbidden);
    }
}
