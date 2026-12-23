using System.Diagnostics;
using System.Net;
using System.Net.Http.Json;
using System.Text;
using System.Text.Json;
using Ascenso.Reporteria.Application.Impacto;
using Ascenso.Reporteria.Infrastructure.Impacto;
using Ascenso.Reporteria.Infrastructure.Mensajeria;
using Ascenso.Reporteria.Infrastructure.Persistencia;
using Ascenso.Reporteria.Integration.Tests.Apoyo;
using Ascenso.Reporteria.Integration.Tests.Bitacora;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace Ascenso.Reporteria.Integration.Tests.Impacto;

/// <summary>HU-68 de punta a punta: eventos de Programas → reporte → PDF → envío al donante y envío programado.</summary>
public sealed class ReporteDeImpactoTests : IClassFixture<ApiDePrueba>
{
    private static readonly JsonSerializerOptions Web = new(JsonSerializerDefaults.Web);
    private static readonly DateTimeOffset EnElPeriodo = new(2026, 8, 10, 14, 0, 0, TimeSpan.Zero);

    private readonly ApiDePrueba _api;

    public ReporteDeImpactoTests(ApiDePrueba api) => _api = api;

    [Fact]
    public async Task CA_68_1_DonanteConDosProgramasYTreintaBecarios()
    {
        var donante = Guid.NewGuid();
        var (ucv, ing) = await Universidad("Universidad Central", "Ingeniería");
        var (usb, med) = await Universidad("Universidad Simón Bolívar", "Medicina");
        var a = await Programa(donante, 20_000m, Enumerable.Repeat((ucv, ing), 12).Concat(Enumerable.Repeat((usb, med), 8)));
        var b = await Programa(donante, 10_000m, Enumerable.Repeat((ucv, ing), 10));
        await Procesar();

        var reporte = await Generar(new { donanteId = donante, periodo = "2026-2" });

        reporte.Contenido.Becarios.Should().Be(30);
        reporte.Contenido.AporteTotal.Should().Be(30_000m);
        reporte.Programas.Should().BeEquivalentTo(new[] { a.Programa, b.Programa });
        reporte.Contenido.Programas.Single(p => p.ProgramaId == a.Programa).PorUniversidad.Select(g => g.Nombre)
            .Should().Equal("Universidad Central", "Universidad Simón Bolívar");
        reporte.AvisoDePerfiles.Should().NotBeNull("nadie consintió (FA-2)");
        (await Bitacora(reporte.Id)).Should().Contain("ReporteDeImpactoGenerado");
    }

    [Fact]
    public async Task Generar_ProgramaElegido_SoloIncluyeEsePrograma()
    {
        var donante = Guid.NewGuid();
        var (u, c) = await Universidad("ULA", "Derecho");
        var a = await Programa(donante, 5_000m, Enumerable.Repeat((u, c), 6));
        await Programa(donante, 5_000m, Enumerable.Repeat((u, c), 7));
        await Procesar();

        var reporte = await Generar(new { donanteId = donante, periodo = "2026-2", programas = new[] { a.Programa } });

        reporte.Programas.Should().Equal(a.Programa);
        reporte.Contenido.Becarios.Should().Be(6);
    }

    [Fact]
    public async Task CA_68_3_LosQueConsintieronAparecenConLoQueAutorizaron()
    {
        var donante = Guid.NewGuid();
        var (u, c) = await Universidad("UCAB", "Comunicación Social");
        var programa = await Programa(donante, 5_000m, Enumerable.Repeat((u, c), 6), nombres: true);
        await Procesar();
        var (beca, usuario) = programa.Becas[0];
        (await _api.ClienteDe("Becario", usuario).PostAsJsonAsync($"api/reporteria/becas/{beca}/consentimiento/otorgamiento",
            new { datos = new[] { "Nombre", "Testimonio" }, testimonio = "La beca me abrió puertas." })).EnsureSuccessStatusCode();

        var reporte = await Generar(new { donanteId = donante, periodo = "2026-2" });

        var perfil = reporte.Contenido.Perfiles.Should().ContainSingle().Subject;
        (perfil.Nombre, perfil.Testimonio, perfil.Universidad, perfil.Carrera).Should()
            .Be(("Becario 0", "La beca me abrió puertas.", null, null));
        reporte.AvisoDePerfiles.Should().BeNull();
    }

    [Fact]
    public async Task CA_68_4_YCA_68_2_GruposPequenosEnOtrasYSinDatosSensiblesEnElPdf()
    {
        var donante = Guid.NewGuid();
        var (u, ing) = await Universidad("UCV", "Ingeniería");
        var (_, arq) = await Universidad("UCV Arquitectura", "Arquitectura");
        var programa = await Programa(donante, 5_000m, Enumerable.Repeat((u, ing), 10).Concat(Enumerable.Repeat((u, arq), 2)));
        await Procesar();

        var reporte = await Generar(new { donanteId = donante, periodo = "2026-2" });
        var pdf = await Direccion().GetAsync($"api/reporteria/reportes-de-impacto/{reporte.Id}/pdf");

        reporte.Contenido.Programas.Single().PorCarrera.Select(g => g.Nombre).Should().NotContain("Arquitectura").And.Contain("Otras");
        pdf.Content.Headers.ContentType!.MediaType.Should().Be("application/pdf");
        var texto = Encoding.Latin1.GetString(await pdf.Content.ReadAsByteArrayAsync());
        texto.Should().StartWith("%PDF").And.NotContain("Arquitectura").And.NotContain("ngreso familiar (");
        programa.Becas.Should().NotBeEmpty();
    }

    [Fact]
    public async Task CA_68_5_ElDonanteRecibeElEnlaceYLaDescargaFuncionaSinCuenta()
    {
        var donante = Guid.NewGuid();
        var (u, c) = await Universidad("USB", "Física");
        await Programa(donante, 5_000m, Enumerable.Repeat((u, c), 5));
        await Procesar();
        _api.Services.GetRequiredService<ContactoDeDonantesSimulado>().Registrar(donante, "Fundación Amiga", "contacto@amiga.org");
        var reporte = await Generar(new { donanteId = donante, periodo = "2026-2" });
        var usuario = Guid.NewGuid();

        var enviado = await Leer<ReporteDeImpactoDto>(await _api.ClienteDe("Direccion", usuario)
            .PostAsync($"api/reporteria/reportes-de-impacto/{reporte.Id}/envio", null));

        enviado.Estado.Should().Be("Enviado");
        enviado.EnviadoA.Should().Be("contacto@amiga.org");
        var evento = await Outbox("ReporteDeImpactoEnviado", reporte.Id);
        evento.Should().Contain(usuario.ToString()).And.Contain(donante.ToString()).And.Contain("2026-2").And.Contain(".pdf");
        var enlace = JsonDocument.Parse(evento).RootElement.GetProperty("enlace").GetString()!;
        var descarga = await _api.CreateClient().GetAsync(new Uri(enlace).PathAndQuery.TrimStart('/'));
        descarga.StatusCode.Should().Be(HttpStatusCode.OK);
        descarga.Content.Headers.ContentType!.MediaType.Should().Be("application/pdf");
        (await _api.CreateClient().GetAsync("api/reporteria/reportes-de-impacto/enlaces/inventado")).StatusCode.Should().Be(HttpStatusCode.Gone);
    }

    [Fact]
    public async Task FA_4_SinCorreoQuedaParaDescargarYSeAvisaActualizarElContacto()
    {
        var donante = Guid.NewGuid();
        var (u, c) = await Universidad("UNIMET", "Economía");
        await Programa(donante, 5_000m, Enumerable.Repeat((u, c), 5));
        await Procesar();
        var reporte = await Generar(new { donanteId = donante, periodo = "2026-2" });

        var resultado = await Leer<ReporteDeImpactoDto>(await Direccion().PostAsync($"api/reporteria/reportes-de-impacto/{reporte.Id}/envio", null));

        resultado.Estado.Should().Be("GeneradoSinEnvio");
        resultado.Aviso.Should().Contain("actualice el contacto");
        (await Direccion().GetAsync($"api/reporteria/reportes-de-impacto/{reporte.Id}/pdf")).StatusCode.Should().Be(HttpStatusCode.OK);
        (await Outbox("ReporteDeImpactoGeneradoSinEnvio", reporte.Id)).Should().Contain(donante.ToString());
    }

    [Fact]
    public async Task FA_3_UnPeriodoSinAportesNiBecariosNoGeneraReporte()
    {
        var respuesta = await Direccion().PostAsJsonAsync("api/reporteria/reportes-de-impacto",
            new { donanteId = Guid.NewGuid(), periodo = "2025-1" });

        respuesta.StatusCode.Should().Be(HttpStatusCode.UnprocessableEntity);
        (await respuesta.Content.ReadAsStringAsync()).Should().Contain("no tiene aportes ni becarios");
    }

    [Fact]
    public async Task CA_68_6_TresProgramasEnMenosDeDosMinutos()
    {
        var donante = Guid.NewGuid();
        var (u, c) = await Universidad("UCV", "Ingeniería");
        for (var i = 0; i < 3; i++)
            await Programa(donante, 10_000m, Enumerable.Repeat((u, c), 40));
        await Procesar();

        var reloj = Stopwatch.StartNew();
        var reporte = await Generar(new { donanteId = donante, periodo = "2026-2" });
        reloj.Stop();

        reporte.Contenido.Becarios.Should().Be(120);
        reloj.Elapsed.Should().BeLessThan(TimeSpan.FromMinutes(2));
    }

    [Fact]
    public async Task FA_5_AlCerrarElPeriodoSeGeneraYEnviaElReporteProgramado()
    {
        var donante = Guid.NewGuid();
        var (u, c) = await Universidad("UCLA", "Agronomía");
        await Programa(donante, 5_000m, Enumerable.Repeat((u, c), 5));
        await Procesar();
        _api.Services.GetRequiredService<ContactoDeDonantesSimulado>().Registrar(donante, "Donante Programado", "programado@donante.org");
        (await Direccion().PostAsJsonAsync("api/reporteria/reportes-de-impacto/programaciones", new { donanteId = donante }))
            .EnsureSuccessStatusCode();

        await Publicar("PeriodoActualCambiado", "Ascenso.Administracion",
            new { anterior = "2026-2", actual = "2027-1", fechaInicio = "2027-01-01", fechaFin = "2027-06-30", anticipado = false });
        await Procesar();
        await _api.Services.GetRequiredService<TrabajoReportesDeImpactoProgramados>().Ejecutar();

        var reportes = await Leer<List<ReporteDeImpactoDto>>(await Direccion().GetAsync($"api/reporteria/reportes-de-impacto?donanteId={donante}"));
        var programado = reportes.Should().ContainSingle().Subject;
        (programado.Periodo, programado.Estado, programado.Programado, programado.EnviadoA).Should()
            .Be(("2026-2", "Enviado", true, "programado@donante.org"));
    }

    [Fact]
    public async Task GenerarOProgramar_Coordinador_SeRechaza()
    {
        var coordinador = _api.ClienteDe("Coordinador", Guid.NewGuid());

        (await coordinador.PostAsJsonAsync("api/reporteria/reportes-de-impacto", new { donanteId = Guid.NewGuid(), periodo = "2026-2" }))
            .StatusCode.Should().Be(HttpStatusCode.Forbidden);
        (await coordinador.PostAsJsonAsync("api/reporteria/reportes-de-impacto/programaciones", new { donanteId = Guid.NewGuid() }))
            .StatusCode.Should().Be(HttpStatusCode.Forbidden);
    }

    [Fact]
    public async Task Generar_ProgramaQueElDonanteNoFinancia_SeRechaza()
    {
        var donante = Guid.NewGuid();
        var (u, c) = await Universidad("UNEG", "Química");
        await Programa(donante, 1_000m, Enumerable.Repeat((u, c), 5));
        await Procesar();

        var respuesta = await Direccion().PostAsJsonAsync("api/reporteria/reportes-de-impacto",
            new { donanteId = donante, periodo = "2026-2", programas = new[] { Guid.NewGuid() } });

        respuesta.StatusCode.Should().Be(HttpStatusCode.BadRequest);
    }

    [Fact]
    public async Task Generar_Pdf_SeGuardaConClaveSanitizada()
    {
        var donante = Guid.NewGuid();
        var (u, c) = await Universidad("UCV", "Ingeniería");
        await Programa(donante, 5_000m, Enumerable.Repeat((u, c), 5));
        await Procesar();

        var reporte = await Generar(new { donanteId = donante, periodo = "2026-2" });

        _api.Almacen.Rutas.Should().Contain($"reporteria/impacto/{reporte.Id:D}.pdf");
        var pdf = await Direccion().GetAsync($"api/reporteria/reportes-de-impacto/{reporte.Id}/pdf");
        pdf.StatusCode.Should().Be(HttpStatusCode.OK);
        Encoding.Latin1.GetString(await pdf.Content.ReadAsByteArrayAsync()).Should().StartWith("%PDF");
    }

    [Fact]
    public async Task Generar_AlmacenFallaAlGuardar_NoConfirmaYResponde503()
    {
        var donante = Guid.NewGuid();
        var (u, c) = await Universidad("UCV", "Ingeniería");
        await Programa(donante, 5_000m, Enumerable.Repeat((u, c), 5));
        await Procesar();
        _api.Almacen.FallarGuardar = true;
        try
        {
            var respuesta = await Direccion().PostAsJsonAsync("api/reporteria/reportes-de-impacto",
                new { donanteId = donante, periodo = "2026-2" });

            respuesta.StatusCode.Should().Be(HttpStatusCode.ServiceUnavailable);
            (await respuesta.Content.ReadFromJsonAsync<ProblemDetails>())!.Title
                .Should().Be("Integracion.AlmacenDeArchivosNoDisponible");
        }
        finally
        {
            _api.Almacen.FallarGuardar = false;
        }

        await using var alcance = _api.Services.CreateAsyncScope();
        var db = alcance.ServiceProvider.GetRequiredService<ReporteriaDbContext>();
        (await db.ReportesDeImpacto.AsNoTracking().CountAsync(r => r.DonanteId == donante)).Should().Be(0);
    }

    [Fact]
    public async Task DescargarPdf_LecturaFallidaOAusente_Responde503O404O410()
    {
        var donante = Guid.NewGuid();
        var (u, c) = await Universidad("USB", "Física");
        await Programa(donante, 5_000m, Enumerable.Repeat((u, c), 5));
        await Procesar();
        _api.Services.GetRequiredService<ContactoDeDonantesSimulado>().Registrar(donante, "Fundación Amiga", "contacto@amiga.org");
        var reporte = await Generar(new { donanteId = donante, periodo = "2026-2" });
        var url = $"api/reporteria/reportes-de-impacto/{reporte.Id}/pdf";
        var direccion = Direccion();
        (await direccion.GetAsync(url)).StatusCode.Should().Be(HttpStatusCode.OK);

        _api.Almacen.FallarLeer = true;
        try
        {
            var fallo = await direccion.GetAsync(url);
            fallo.StatusCode.Should().Be(HttpStatusCode.ServiceUnavailable);
            (await fallo.Content.ReadFromJsonAsync<ProblemDetails>())!.Title
                .Should().Be("Integracion.AlmacenDeArchivosNoDisponible");
        }
        finally
        {
            _api.Almacen.FallarLeer = false;
        }

        var enviado = await Leer<ReporteDeImpactoDto>(await Direccion().PostAsync(
            $"api/reporteria/reportes-de-impacto/{reporte.Id}/envio", null));
        enviado.Estado.Should().Be("Enviado");
        var evento = await Outbox("ReporteDeImpactoEnviado", reporte.Id);
        var enlace = JsonDocument.Parse(evento).RootElement.GetProperty("enlace").GetString()!;
        (await _api.Almacen.EliminarAsync($"reporteria/impacto/{reporte.Id:D}.pdf")).EsExito.Should().BeTrue();

        (await direccion.GetAsync(url)).StatusCode.Should().Be(HttpStatusCode.NotFound);
        var porEnlace = await _api.CreateClient().GetAsync(new Uri(enlace).PathAndQuery.TrimStart('/'));
        porEnlace.StatusCode.Should().Be(HttpStatusCode.Gone);
    }

    // ── Apoyo ─────────────────────────────────────────────────────────────────────────────────────────────────

    private HttpClient Direccion() => _api.ClienteDe("Direccion", Guid.NewGuid());

    private async Task<(Guid Universidad, Guid Carrera)> Universidad(string nombre, string carrera)
    {
        var (universidad, idCarrera) = (Guid.NewGuid(), Guid.NewGuid());
        await Publicar("UniversidadAliadaRegistrada", "Ascenso.Programas", new
        {
            universidadId = universidad, nombre, convenioId = Guid.NewGuid(), inicio = "2026-01-01", fin = "2028-12-31",
            carreras = new[] { new { carreraId = idCarrera, nombre = carrera } }
        });
        return (universidad, idCarrera);
    }

    private async Task<(Guid Programa, List<(Guid Beca, Guid Usuario)> Becas)> Programa(Guid donante, decimal aporte,
        IEnumerable<(Guid Universidad, Guid Carrera)> becarios, bool nombres = false)
    {
        var programa = Guid.NewGuid();
        await Publicar("DonanteRegistrado", "Ascenso.Programas", new { donanteId = donante, nombre = "Donante de prueba" });
        await Publicar("AporteRegistrado", "Ascenso.Programas", new
        {
            programaId = programa, aporteId = Guid.NewGuid(), donanteId = donante, periodoAcademicoId = Guid.NewGuid(), monto = aporte,
            presupuestoTotal = aporte
        }, EnElPeriodo);
        var becas = new List<(Guid, Guid)>();
        var i = 0;
        foreach (var (universidad, carrera) in becarios)
        {
            var (oferta, beca, becario, usuario) = (Guid.NewGuid(), Guid.NewGuid(), Guid.NewGuid(), Guid.NewGuid());
            await Publicar("OfertaEmitida", "Ascenso.Programas", new { ofertaId = oferta, programaId = programa, universidadId = universidad, carreraId = carrera });
            await Publicar("OfertaAceptada", "Ascenso.Programas", new
            {
                ofertaId = oferta, programaId = programa, becaId = beca, becarioId = becario, postulanteId = Guid.NewGuid()
            }, EnElPeriodo);
            await Publicar("BecarioHabilitado", "Ascenso.Programas", nombres
                ? new { becarioId = becario, usuarioId = usuario, nombre = $"Becario {i}" }
                : (object)new { becarioId = becario, usuarioId = usuario });
            becas.Add((beca, usuario));
            i++;
        }
        return (programa, becas);
    }

    private async Task<ReporteDeImpactoDto> Generar(object cuerpo)
    {
        var respuesta = await Direccion().PostAsJsonAsync("api/reporteria/reportes-de-impacto", cuerpo);
        respuesta.StatusCode.Should().Be(HttpStatusCode.Created, await respuesta.Content.ReadAsStringAsync());
        return (await respuesta.Content.ReadFromJsonAsync<ReporteDeImpactoDto>(Web))!;
    }

    private static async Task<T> Leer<T>(HttpResponseMessage respuesta)
    {
        respuesta.StatusCode.Should().Be(HttpStatusCode.OK, await respuesta.Content.ReadAsStringAsync());
        return (await respuesta.Content.ReadFromJsonAsync<T>(Web))!;
    }

    private async Task Publicar(string tipo, string origen, object contenido, DateTimeOffset? cuando = null)
    {
        var sobre = new SobreDePrueba(Guid.NewGuid(), tipo, origen, cuando ?? DateTimeOffset.UtcNow, "prueba", contenido);
        var respuesta = await _api.ClienteDeServicio().PostAsJsonAsync("internos/eventos", sobre);
        respuesta.IsSuccessStatusCode.Should().BeTrue(await respuesta.Content.ReadAsStringAsync());
    }

    private async Task Procesar()
    {
        while (await _api.Services.GetRequiredService<ProcesadorDeEventosRecibidos>().ProcesarPendientes() > 0) { }
    }

    private async Task<string> Outbox(string tipo, Guid reporte)
    {
        await using var alcance = _api.Services.CreateAsyncScope();
        var mensajes = await alcance.ServiceProvider.GetRequiredService<ReporteriaDbContext>().Outbox.AsNoTracking()
            .Where(m => m.Tipo == tipo).Select(m => m.Contenido).ToListAsync();
        return mensajes.Single(m => m.Contains(reporte.ToString()));
    }

    private async Task<List<string>> Bitacora(Guid reporte)
    {
        await using var alcance = _api.Services.CreateAsyncScope();
        return await alcance.ServiceProvider.GetRequiredService<ReporteriaDbContext>().RegistrosDeBitacora.AsNoTracking()
            .Where(r => r.EntidadId == reporte.ToString()).Select(r => r.Accion).ToListAsync();
    }
}
