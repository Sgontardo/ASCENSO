using System.Net;
using System.Net.Http.Json;
using System.Text;
using System.Text.Json;
using Ascenso.Reporteria.Application.Institucional;
using Ascenso.Reporteria.Domain.Comun;
using Ascenso.Reporteria.Infrastructure.Institucional;
using Ascenso.Reporteria.Infrastructure.Mensajeria;
using Ascenso.Reporteria.Infrastructure.Persistencia;
using Ascenso.Reporteria.Integration.Tests.Apoyo;
using Ascenso.Reporteria.Integration.Tests.Bitacora;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace Ascenso.Reporteria.Integration.Tests.Institucional;

/// <summary>HU-69 de punta a punta: eventos de Postulaciones y Programas → consolidado → exportación.</summary>
public sealed class ConsolidadoInstitucionalTests : IClassFixture<ApiDePrueba>
{
    private static readonly JsonSerializerOptions Web = new(JsonSerializerDefaults.Web);
    private static readonly DateTimeOffset EnElPeriodo = new(2026, 8, 10, 14, 0, 0, TimeSpan.Zero);

    private readonly ApiDePrueba _api;

    public ConsolidadoInstitucionalTests(ApiDePrueba api) => _api = api;

    [Fact]
    public async Task CA_69_1_TotalesDelProgramaConElSobreDePostulaciones()
    {
        var (programa, universidad, carrera) = (Guid.NewGuid(), Guid.NewGuid(), Guid.NewGuid());
        var (p1, p2, p3) = (Guid.NewGuid(), Guid.NewGuid(), Guid.NewGuid());
        foreach (var p in new[] { p1, p2, p3 })
            await PublicarPostulacion("PostulacionRecibida", new
            {
                postulacionId = p, programaId = programa, universidadId = universidad, carreraId = carrera, nombrePrograma = "Becas Ingeniería",
                recibidaEn = EnElPeriodo
            });
        await PublicarPostulacion("PostulacionOtorgada", new { postulacionId = p1, programaId = programa }, EnElPeriodo.AddDays(5));
        await PublicarPostulacion("PostulacionRechazada", new { postulacionId = p2, programaId = programa }, EnElPeriodo.AddDays(6));
        // Un evento que llega tarde no pisa el estado más reciente.
        await PublicarPostulacion("PostulacionEnEvaluacion", new { postulacionId = p1, programaId = programa }, EnElPeriodo.AddDays(2));
        await Publicar("AporteRegistrado", new
        {
            programaId = programa, aporteId = Guid.NewGuid(), donanteId = Guid.NewGuid(), periodoAcademicoId = Guid.NewGuid(), monto = 12_000m,
            presupuestoTotal = 12_000m
        }, EnElPeriodo);
        await Procesar();

        var c = await Consultar($"periodo=2026-2&programaId={programa}&agrupar=programa");

        c.Totales.Postulaciones.Should().Be(3);
        c.Totales.PostulacionesPorEstado.Should().BeEquivalentTo(new Dictionary<string, int> { ["Otorgada"] = 1, ["Rechazada"] = 1, ["Recibida"] = 1 });
        c.Totales.PresupuestoGestionado.Should().Be(12_000m);
        c.Filas.Should().ContainSingle().Which.Nombre.Should().Be("Becas Ingeniería");
        c.ActualizadoEn.Should().NotBeNull();
        (c.Desde, c.Filtros.Periodo).Should().Be((new DateOnly(2026, 7, 1), "2026-2"));
    }

    [Fact]
    public async Task FA_2_SinDatosTodoEnCeroConLosFiltrosElegidos()
    {
        var programa = Guid.NewGuid();

        var c = await Consultar($"periodo=2026-2&programaId={programa}");

        (c.Totales.Postulaciones, c.Totales.BecariosActivos, c.Totales.PresupuestoDesembolsado).Should().Be((0, 0, 0m));
        c.Filtros.ProgramaId.Should().Be(programa);
    }

    [Theory]
    [InlineData("Coordinador")]
    [InlineData("AdministradorFinanciero")]
    public async Task Consultar_RolDistintoDeDireccion_SeRechaza(string rol)
    {
        var respuesta = await _api.ClienteDe(rol, Guid.NewGuid()).GetAsync("api/reporteria/consolidado-institucional?periodo=2026-2");

        respuesta.StatusCode.Should().Be(HttpStatusCode.Forbidden);
    }

    [Fact]
    public async Task Consultar_FiltroInvalido_Responde400()
    {
        var respuesta = await Direccion().GetAsync("api/reporteria/consolidado-institucional?periodo=2026-2&agrupar=planeta");

        respuesta.StatusCode.Should().Be(HttpStatusCode.BadRequest);
    }

    [Fact]
    public async Task CA_69_2_ExportarCsvAlInstanteQuedaEnLaBitacora()
    {
        var programa = Guid.NewGuid();
        await PublicarPostulacion("PostulacionRecibida", new { postulacionId = Guid.NewGuid(), programaId = programa, recibidaEn = EnElPeriodo });
        await Procesar();

        var solicitante = _api.ClienteDe("Direccion", Guid.NewGuid());
        var respuesta = await solicitante.PostAsJsonAsync("api/reporteria/consolidado-institucional/exportaciones",
            new { periodo = "2026-2", programaId = programa, formato = "csv" });

        respuesta.StatusCode.Should().Be(HttpStatusCode.OK, await respuesta.Content.ReadAsStringAsync());
        var exportacion = (await respuesta.Content.ReadFromJsonAsync<ExportacionDeReporteDto>(Web))!;
        exportacion.Estado.Should().Be("Lista");
        var archivo = await solicitante.GetAsync($"api/reporteria/consolidado-institucional/exportaciones/{exportacion.Id}/archivo");
        archivo.Content.Headers.ContentType!.MediaType.Should().Be("text/csv");
        var csv = Encoding.UTF8.GetString(await archivo.Content.ReadAsByteArrayAsync());
        csv.Should().Contain("Postulaciones Recibida").And.Contain("Total");
        (await Bitacora(exportacion.Id)).Should().Contain("ReporteInstitucionalExportado");
        (await Direccion().GetAsync($"api/reporteria/consolidado-institucional/exportaciones/{exportacion.Id}/archivo"))
            .StatusCode.Should().Be(HttpStatusCode.NotFound, "solo quien la pidió la descarga");
    }

    [Fact]
    public async Task FA_1_TodosLosPeriodosYProgramasVaEnSegundoPlanoYSeAvisa()
    {
        var solicitante = Guid.NewGuid();
        var cliente = _api.ClienteDe("Direccion", solicitante);
        var respuesta = await cliente.PostAsJsonAsync("api/reporteria/consolidado-institucional/exportaciones",
            new { periodo = "todos", agrupar = "periodo", formato = "pdf" });

        respuesta.StatusCode.Should().Be(HttpStatusCode.Accepted, await respuesta.Content.ReadAsStringAsync());
        var exportacion = (await respuesta.Content.ReadFromJsonAsync<ExportacionDeReporteDto>(Web))!;
        exportacion.Estado.Should().Be("EnProceso");
        (await cliente.GetAsync($"api/reporteria/consolidado-institucional/exportaciones/{exportacion.Id}/archivo"))
            .StatusCode.Should().Be(HttpStatusCode.UnprocessableEntity);

        await _api.Services.GetRequiredService<TrabajoExportacionesInstitucionales>().Ejecutar();

        var lista = await cliente.GetFromJsonAsync<ExportacionDeReporteDto>($"api/reporteria/consolidado-institucional/exportaciones/{exportacion.Id}", Web);
        lista!.Estado.Should().Be("Lista");
        var pdf = await cliente.GetAsync($"api/reporteria/consolidado-institucional/exportaciones/{exportacion.Id}/archivo");
        Encoding.Latin1.GetString(await pdf.Content.ReadAsByteArrayAsync()).Should().StartWith("%PDF");
        var evento = await Outbox("ReporteInstitucionalExportado", exportacion.Id);
        evento.Should().Contain(solicitante.ToString()).And.Contain("\"enSegundoPlano\": true");
    }

    [Fact]
    public async Task Exportar_Generada_SeGuardaYSeDescarga()
    {
        var programa = Guid.NewGuid();
        await PublicarPostulacion("PostulacionRecibida", new { postulacionId = Guid.NewGuid(), programaId = programa, recibidaEn = EnElPeriodo });
        await Procesar();
        var solicitante = _api.ClienteDe("Direccion", Guid.NewGuid());

        var respuesta = await solicitante.PostAsJsonAsync("api/reporteria/consolidado-institucional/exportaciones",
            new { periodo = "2026-2", programaId = programa, formato = "csv" });
        respuesta.StatusCode.Should().Be(HttpStatusCode.OK, await respuesta.Content.ReadAsStringAsync());
        var exportacion = (await respuesta.Content.ReadFromJsonAsync<ExportacionDeReporteDto>(Web))!;

        _api.Almacen.Rutas.Should().Contain($"reporteria/institucional/{exportacion.Id:D}");
        var archivo = await solicitante.GetAsync($"api/reporteria/consolidado-institucional/exportaciones/{exportacion.Id}/archivo");
        archivo.StatusCode.Should().Be(HttpStatusCode.OK);
    }

    [Fact]
    public async Task Exportar_SincronaConAlmacenFallido_Responde503SinConfirmar()
    {
        var programa = Guid.NewGuid();
        await PublicarPostulacion("PostulacionRecibida", new { postulacionId = Guid.NewGuid(), programaId = programa, recibidaEn = EnElPeriodo });
        await Procesar();
        var sujeto = Guid.NewGuid();
        var solicitante = _api.ClienteDe("Direccion", sujeto);
        _api.Almacen.FallarGuardar = true;
        try
        {
            var respuesta = await solicitante.PostAsJsonAsync("api/reporteria/consolidado-institucional/exportaciones",
                new { periodo = "2026-2", programaId = programa, formato = "csv" });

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
        (await db.ExportacionesDeReporte.AsNoTracking().CountAsync(e => e.SolicitanteId == new UsuarioId(sujeto))).Should().Be(0);
    }

    [Fact]
    public async Task Exportar_EnSegundoPlanoConAlmacenFallido_QuedaFallida()
    {
        var sujeto = Guid.NewGuid();
        var cliente = _api.ClienteDe("Direccion", sujeto);
        _api.Almacen.FallarGuardar = true;
        ExportacionDeReporteDto? exportacion;
        try
        {
            var respuesta = await cliente.PostAsJsonAsync("api/reporteria/consolidado-institucional/exportaciones",
                new { periodo = "todos", agrupar = "periodo", formato = "pdf" });
            respuesta.StatusCode.Should().Be(HttpStatusCode.Accepted, await respuesta.Content.ReadAsStringAsync());
            exportacion = (await respuesta.Content.ReadFromJsonAsync<ExportacionDeReporteDto>(Web))!;

            await _api.Services.GetRequiredService<TrabajoExportacionesInstitucionales>().Ejecutar();
        }
        finally
        {
            _api.Almacen.FallarGuardar = false;
        }

        var final = await cliente.GetFromJsonAsync<ExportacionDeReporteDto>(
            $"api/reporteria/consolidado-institucional/exportaciones/{exportacion!.Id}", Web);
        final!.Estado.Should().Be("Fallida");
        final.Motivo.Should().Contain("almacén");
    }

    [Fact]
    public async Task DescargarArchivo_LecturaFallidaOAusente_Responde503O404()
    {
        var programa = Guid.NewGuid();
        await PublicarPostulacion("PostulacionRecibida", new { postulacionId = Guid.NewGuid(), programaId = programa, recibidaEn = EnElPeriodo });
        await Procesar();
        var solicitante = _api.ClienteDe("Direccion", Guid.NewGuid());
        var respuesta = await solicitante.PostAsJsonAsync("api/reporteria/consolidado-institucional/exportaciones",
            new { periodo = "2026-2", programaId = programa, formato = "csv" });
        var exportacion = (await respuesta.Content.ReadFromJsonAsync<ExportacionDeReporteDto>(Web))!;
        var url = $"api/reporteria/consolidado-institucional/exportaciones/{exportacion.Id}/archivo";

        _api.Almacen.FallarLeer = true;
        try
        {
            var fallo = await solicitante.GetAsync(url);
            fallo.StatusCode.Should().Be(HttpStatusCode.ServiceUnavailable);
            (await fallo.Content.ReadFromJsonAsync<ProblemDetails>())!.Title
                .Should().Be("Integracion.AlmacenDeArchivosNoDisponible");
        }
        finally
        {
            _api.Almacen.FallarLeer = false;
        }

        (await _api.Almacen.EliminarAsync($"reporteria/institucional/{exportacion.Id:D}")).EsExito.Should().BeTrue();
        (await solicitante.GetAsync(url)).StatusCode.Should().Be(HttpStatusCode.NotFound);
    }

    private HttpClient Direccion() => _api.ClienteDe("Direccion", Guid.NewGuid());

    private async Task<ConsolidadoDto> Consultar(string filtros)
    {
        var respuesta = await Direccion().GetAsync($"api/reporteria/consolidado-institucional?{filtros}");
        respuesta.StatusCode.Should().Be(HttpStatusCode.OK, await respuesta.Content.ReadAsStringAsync());
        return (await respuesta.Content.ReadFromJsonAsync<ConsolidadoDto>(Web))!;
    }

    /// <summary>El sobre que publica Postulaciones: <c>nombre</c> y <c>datos</c> en vez de <c>tipo</c> y <c>contenido</c>.</summary>
    private async Task PublicarPostulacion(string nombre, object datos, DateTimeOffset? cuando = null)
    {
        var respuesta = await _api.ClienteDeServicio().PostAsJsonAsync("internos/eventos", new
        {
            eventoId = Guid.NewGuid(), nombre, version = 1, origen = "Ascenso.Postulaciones", ocurridoEn = cuando ?? EnElPeriodo,
            actor = "prueba", personaId = Guid.NewGuid(), datos
        });
        respuesta.IsSuccessStatusCode.Should().BeTrue(await respuesta.Content.ReadAsStringAsync());
    }

    private async Task Publicar(string tipo, object contenido, DateTimeOffset cuando)
    {
        var sobre = new SobreDePrueba(Guid.NewGuid(), tipo, "Ascenso.Programas", cuando, "prueba", contenido);
        (await _api.ClienteDeServicio().PostAsJsonAsync("internos/eventos", sobre)).EnsureSuccessStatusCode();
    }

    private async Task Procesar()
    {
        while (await _api.Services.GetRequiredService<ProcesadorDeEventosRecibidos>().ProcesarPendientes() > 0) { }
    }

    private async Task<string> Outbox(string tipo, Guid id)
    {
        await using var alcance = _api.Services.CreateAsyncScope();
        var mensajes = await alcance.ServiceProvider.GetRequiredService<ReporteriaDbContext>().Outbox.AsNoTracking()
            .Where(m => m.Tipo == tipo).Select(m => m.Contenido).ToListAsync();
        return mensajes.Single(m => m.Contains(id.ToString()));
    }

    private async Task<List<string>> Bitacora(Guid id)
    {
        await using var alcance = _api.Services.CreateAsyncScope();
        return await alcance.ServiceProvider.GetRequiredService<ReporteriaDbContext>().RegistrosDeBitacora.AsNoTracking()
            .Where(r => r.EntidadId == id.ToString()).Select(r => r.Accion).ToListAsync();
    }
}
