using System.IO.Compression;
using System.Net;
using System.Net.Http.Json;
using System.Text;
using System.Text.Json;
using Ascenso.Reporteria.Application.Exportaciones;
using Ascenso.Reporteria.Infrastructure.AuditoriaExterna;
using Ascenso.Reporteria.Infrastructure.Mensajeria;
using Ascenso.Reporteria.Infrastructure.Persistencia;
using Ascenso.Reporteria.Integration.Tests.Apoyo;
using Ascenso.Reporteria.Integration.Tests.Bitacora;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Npgsql;

namespace Ascenso.Reporteria.Integration.Tests.AuditoriaExterna;

/// <summary>HU-72 de punta a punta: eventos de Programas, Desembolsos y Evaluación → vista previa → paquete ZIP.</summary>
public sealed class ExportacionParaAuditoriaTests : IClassFixture<ApiDePrueba>
{
    private const string CuentaCompleta = "01020000111234564821";
    private static readonly JsonSerializerOptions Web = new(JsonSerializerDefaults.Web);

    private readonly ApiDePrueba _api;

    public ExportacionParaAuditoriaTests(ApiDePrueba api) => _api = api;

    [Fact]
    public async Task CA_72_1_ElPaqueteDeUnProgramaConVeinteDesembolsosTraeTodoLoQuePideLaAuditoria()
    {
        var programa = Guid.NewGuid();
        var beca = await Beca(programa, new DateTimeOffset(2026, 7, 10, 14, 0, 0, TimeSpan.Zero));
        for (var i = 0; i < 20; i++)
            await Pago(beca, new DateTimeOffset(2026, 8, 1, 14, 0, 0, TimeSpan.Zero).AddDays(i * 5), 150m + i);
        await Aporte(programa, new DateTimeOffset(2026, 7, 2, 14, 0, 0, TimeSpan.Zero), 50_000m);
        await Publicar("PresupuestoDelProgramaActualizado", "Ascenso.Programas", new
        {
            programaId = programa, presupuestoTotal = 50_000m, comprometido = 10_000m, desembolsado = 3_190m, disponible = 36_810m
        });
        await Publicar("RankingEmitido", "Ascenso.Evaluacion", new { cicloId = Guid.NewGuid(), programaId = programa },
            new DateTimeOffset(2026, 7, 5, 14, 0, 0, TimeSpan.Zero));
        await Publicar("UniversidadAliadaRegistrada", "Ascenso.Programas", new
        {
            universidadId = Guid.NewGuid(), nombre = "Universidad Aliada", convenioId = Guid.NewGuid(), inicio = "2026-01-01", fin = "2027-12-31"
        });
        await Procesar();
        var administrador = _api.ClienteDe("AdministradorFinanciero", Guid.NewGuid());
        var solicitud = new { programaId = programa, periodo = "2026-2" };

        var vista = await (await administrador.PostAsJsonAsync("api/reporteria/auditoria/exportaciones/vista-previa", solicitud))
            .Content.ReadFromJsonAsync<VistaPreviaDeAuditoriaDto>(Web);
        vista!.Desembolsos.Should().Be(20);
        vista.Aportes.Should().Be(1);
        vista.DocumentosPorTipo[TiposDeDocumento.Comprobante].Should().Be(20);
        vista.DocumentosPorTipo[TiposDeDocumento.CartaDeOtorgamiento].Should().Be(1);
        vista.DocumentosPorTipo[TiposDeDocumento.ActaDelComite].Should().Be(1);
        vista.DocumentosPorTipo[TiposDeDocumento.Convenio].Should().BeGreaterThanOrEqualTo(1);
        (vista.Desde, vista.Hasta).Should().Be((new DateOnly(2026, 7, 1), new DateOnly(2026, 12, 31)));
        (await Exportaciones(programa)).Should().Be(0, "la vista previa no genera nada");

        var exportacion = await Solicitar(administrador, solicitud);
        exportacion.Estado.Should().Be("Solicitada");
        await GenerarPendientes();

        var generada = await Estado(administrador, exportacion.Id);
        generada.Estado.Should().Be("Generada");
        generada.EnlaceVigente.Should().BeTrue();
        using var zip = await Paquete(administrador, exportacion.Id);
        zip.Entries.Select(e => e.FullName).Should().Contain(new[]
        {
            "LEEME.txt", "resumen-financiero.csv", "resumen-financiero.pdf", "desembolsos.csv", "aportes.csv"
        });
        zip.Entries.Count(e => e.FullName.StartsWith($"documentos/{TiposDeDocumento.Comprobante}/")).Should().Be(20);
        zip.Entries.Should().Contain(e => e.FullName.StartsWith($"documentos/{TiposDeDocumento.CartaDeOtorgamiento}/"));
        zip.Entries.Should().Contain(e => e.FullName.StartsWith($"documentos/{TiposDeDocumento.Convenio}/"));
        zip.Entries.Should().Contain(e => e.FullName.StartsWith($"documentos/{TiposDeDocumento.ActaDelComite}/"));
        Lineas(zip, "desembolsos.csv").Should().HaveCount(21);
        Texto(zip, "resumen-financiero.csv").Should().Contain(programa.ToString()).And.Contain("50000.00");
    }

    [Fact]
    public async Task UnRangoDeFechasSoloIncluyeLosDesembolsosDeEseRango()
    {
        var programa = Guid.NewGuid();
        var beca = await Beca(programa, new DateTimeOffset(2025, 12, 1, 14, 0, 0, TimeSpan.Zero));
        await Pago(beca, new DateTimeOffset(2026, 1, 15, 14, 0, 0, TimeSpan.Zero), 100m);
        await Pago(beca, new DateTimeOffset(2026, 1, 31, 23, 0, 0, TimeSpan.FromHours(-4)), 100m); // último día, hora de Venezuela
        await Pago(beca, new DateTimeOffset(2026, 2, 10, 14, 0, 0, TimeSpan.Zero), 100m);
        await Procesar();

        var respuesta = await _api.ClienteDe("Direccion", Guid.NewGuid()).PostAsJsonAsync("api/reporteria/auditoria/exportaciones/vista-previa",
            new { programaId = programa, desde = "2026-01-01", hasta = "2026-01-31" });

        (await respuesta.Content.ReadFromJsonAsync<VistaPreviaDeAuditoriaDto>(Web))!.Desembolsos.Should().Be(2);
    }

    [Fact]
    public async Task CA_72_3_UnPeriodoSinMovimientosNoGeneraArchivoEInformaElMotivo()
    {
        var administrador = _api.ClienteDe("AdministradorFinanciero", Guid.NewGuid());
        var solicitud = new { programaId = Guid.NewGuid(), periodo = "2026-1" };

        var vista = await (await administrador.PostAsJsonAsync("api/reporteria/auditoria/exportaciones/vista-previa", solicitud))
            .Content.ReadFromJsonAsync<VistaPreviaDeAuditoriaDto>(Web);
        var respuesta = await administrador.PostAsJsonAsync("api/reporteria/auditoria/exportaciones", solicitud);

        vista!.SinDatos.Should().BeTrue();
        vista.Aviso.Should().Be("No existen registros para los filtros seleccionados");
        respuesta.StatusCode.Should().Be(HttpStatusCode.UnprocessableEntity);
        (await respuesta.Content.ReadAsStringAsync()).Should().Contain("No existen registros para los filtros seleccionados");
    }

    [Fact]
    public async Task FA_2_UnComprobantePerdidoNoDetieneElPaqueteYQuedaEnFaltantes()
    {
        var programa = Guid.NewGuid();
        var beca = await Beca(programa, new DateTimeOffset(2026, 9, 1, 14, 0, 0, TimeSpan.Zero));
        var perdido = await Pago(beca, new DateTimeOffset(2026, 9, 15, 14, 0, 0, TimeSpan.Zero), 300m);
        await Pago(beca, new DateTimeOffset(2026, 10, 15, 14, 0, 0, TimeSpan.Zero), 300m);
        await Procesar();
        _api.Services.GetRequiredService<RecuperadorDeDocumentosSimulado>().MarcarPerdido(perdido);
        var administrador = _api.ClienteDe("AdministradorFinanciero", Guid.NewGuid());

        var exportacion = await Solicitar(administrador, new { programaId = programa, desde = "2026-09-01", hasta = "2026-10-31" });
        await GenerarPendientes();

        var generada = await Estado(administrador, exportacion.Id);
        generada.Estado.Should().Be("Generada");
        generada.Faltantes.Should().ContainSingle().Which.Referencia.Should().Be(perdido.ToString());
        using var zip = await Paquete(administrador, exportacion.Id);
        Texto(zip, "faltantes.csv").Should().Contain(perdido.ToString());
        var aviso = await Outbox("ExportacionParaAuditoriaGenerada", exportacion.Id);
        aviso.Should().Contain("\"documentosFaltantes\":1");
        (await Outbox("DocumentoFaltanteEnExportacion", exportacion.Id)).Should().Contain(perdido.ToString());
    }

    [Fact]
    public async Task CA_72_4_ElPaqueteNoTieneCuentasCompletasNiDestinatariosSinEnmascarar()
    {
        var programa = Guid.NewGuid();
        var beca = await Beca(programa, new DateTimeOffset(2026, 9, 1, 14, 0, 0, TimeSpan.Zero));
        var destinatario = Guid.NewGuid();
        await Pago(beca, new DateTimeOffset(2026, 9, 20, 14, 0, 0, TimeSpan.Zero), 300m, destinatario);
        await Procesar();
        var administrador = _api.ClienteDe("Direccion", Guid.NewGuid());

        var exportacion = await Solicitar(administrador, new { programaId = programa, desde = "2026-09-01", hasta = "2026-09-30" });
        await GenerarPendientes();

        using var zip = await Paquete(administrador, exportacion.Id);
        var todo = string.Join("\n", zip.Entries.Select(e => Encoding.Latin1.GetString(Bytes(e))));
        todo.Should().NotContain(CuentaCompleta).And.NotContain(destinatario.ToString());
        Texto(zip, "desembolsos.csv").Should().Contain("****4821").And.Contain($"Becario ****{destinatario.ToString("N")[^4..]}");
        todo.ToLowerInvariant().Should().NotContain("ingreso");
    }

    [Fact]
    public async Task FA_4_ConElEnlaceVencidoNoSeDescargaYSePuedeRegenerar()
    {
        var programa = Guid.NewGuid();
        var beca = await Beca(programa, new DateTimeOffset(2026, 9, 1, 14, 0, 0, TimeSpan.Zero));
        await Pago(beca, new DateTimeOffset(2026, 9, 20, 14, 0, 0, TimeSpan.Zero), 300m);
        await Procesar();
        var administrador = _api.ClienteDe("AdministradorFinanciero", Guid.NewGuid());
        var exportacion = await Solicitar(administrador, new { programaId = programa, desde = "2026-09-01", hasta = "2026-09-30" });
        await GenerarPendientes();
        await Sql($"UPDATE reporteria.exportacion_para_auditoria SET vence_en = now() - interval '1 day' WHERE id = '{exportacion.Id}'");

        var descarga = await administrador.GetAsync($"api/reporteria/auditoria/exportaciones/{exportacion.Id}/paquete");
        var regenerada = await administrador.PostAsync($"api/reporteria/auditoria/exportaciones/{exportacion.Id}/regeneracion", null);

        descarga.StatusCode.Should().Be(HttpStatusCode.Gone);
        (await descarga.Content.ReadAsStringAsync()).Should().Contain("regenerar");
        regenerada.StatusCode.Should().Be(HttpStatusCode.Accepted);
        var nueva = (await regenerada.Content.ReadFromJsonAsync<ExportacionDto>(Web))!;
        (nueva.RegeneradaDe, nueva.Desde, nueva.Hasta, nueva.ProgramaId).Should()
            .Be((exportacion.Id, exportacion.Desde, exportacion.Hasta, programa));
    }

    [Fact]
    public async Task CA_72_5_LaExportacionQuedaEnLaBitacoraConQuienCuandoYFiltros()
    {
        var programa = Guid.NewGuid();
        var beca = await Beca(programa, new DateTimeOffset(2026, 9, 1, 14, 0, 0, TimeSpan.Zero));
        await Pago(beca, new DateTimeOffset(2026, 9, 20, 14, 0, 0, TimeSpan.Zero), 300m);
        await Procesar();
        var usuario = Guid.NewGuid();
        var exportacion = await Solicitar(_api.ClienteDe("AdministradorFinanciero", usuario),
            new { programaId = programa, desde = "2026-09-01", hasta = "2026-09-30" });
        await GenerarPendientes();

        await using var alcance = _api.Services.CreateAsyncScope();
        var registros = await alcance.ServiceProvider.GetRequiredService<ReporteriaDbContext>().RegistrosDeBitacora.AsNoTracking()
            .Where(r => r.EntidadId == exportacion.Id.ToString()).OrderBy(r => r.Secuencia).ToListAsync();
        registros.Select(r => r.Accion).Should().Equal("ExportacionParaAuditoriaSolicitada", "ExportacionParaAuditoriaGenerada");
        (registros[0].ActorUsuarioId, registros[0].ActorRol).Should().Be((usuario, "AdministradorFinanciero"));
        registros[1].Datos.Should().Contain(usuario.ToString()).And.Contain(programa.ToString()).And.Contain("2026-09-01");
    }

    [Fact]
    public async Task UnCoordinadorNoPuedeExportarParaAuditoria()
    {
        var coordinador = _api.ClienteDe("Coordinador", Guid.NewGuid());
        var solicitud = new { periodo = "2026-2" };

        (await coordinador.PostAsJsonAsync("api/reporteria/auditoria/exportaciones/vista-previa", solicitud)).StatusCode
            .Should().Be(HttpStatusCode.Forbidden);
        (await coordinador.PostAsJsonAsync("api/reporteria/auditoria/exportaciones", solicitud)).StatusCode
            .Should().Be(HttpStatusCode.Forbidden);
    }

    [Fact]
    public async Task OtraPersonaNoVeNiDescargaUnaExportacionAjena()
    {
        var programa = Guid.NewGuid();
        var beca = await Beca(programa, new DateTimeOffset(2026, 9, 1, 14, 0, 0, TimeSpan.Zero));
        await Pago(beca, new DateTimeOffset(2026, 9, 20, 14, 0, 0, TimeSpan.Zero), 300m);
        await Procesar();
        var exportacion = await Solicitar(_api.ClienteDe("AdministradorFinanciero", Guid.NewGuid()),
            new { programaId = programa, desde = "2026-09-01", hasta = "2026-09-30" });
        await GenerarPendientes();
        var otra = _api.ClienteDe("Direccion", Guid.NewGuid());

        (await otra.GetAsync($"api/reporteria/auditoria/exportaciones/{exportacion.Id}")).StatusCode.Should().Be(HttpStatusCode.NotFound);
        (await otra.GetAsync($"api/reporteria/auditoria/exportaciones/{exportacion.Id}/paquete")).StatusCode.Should().Be(HttpStatusCode.NotFound);
    }

    [Theory]
    [InlineData("{\"periodo\":\"2026-2\",\"desde\":\"2026-07-01\",\"hasta\":\"2026-07-31\"}")]
    [InlineData("{\"desde\":\"2026-07-01\"}")]
    [InlineData("{\"periodo\":\"2026-9\"}")]
    public async Task FiltrosIncompletosOAmbiguosSeRechazan(string cuerpo)
    {
        var respuesta = await _api.ClienteDe("Direccion", Guid.NewGuid()).PostAsync("api/reporteria/auditoria/exportaciones/vista-previa",
            new StringContent(cuerpo, Encoding.UTF8, "application/json"));

        respuesta.StatusCode.Should().Be(HttpStatusCode.BadRequest);
    }

    [Fact]
    public async Task ElPaqueteSeGuardaEnElAlmacenYPurgarVencidosEliminaElObjeto()
    {
        var administrador = _api.ClienteDe("AdministradorFinanciero", Guid.NewGuid());
        var programa = Guid.NewGuid();
        var beca = await Beca(programa, new DateTimeOffset(2026, 9, 1, 14, 0, 0, TimeSpan.Zero));
        await Pago(beca, new DateTimeOffset(2026, 9, 20, 14, 0, 0, TimeSpan.Zero), 300m);
        await Procesar();
        var exportacion = await Solicitar(administrador, new { programaId = programa, desde = "2026-09-01", hasta = "2026-09-30" });
        await GenerarPendientes();
        var clave = $"reporteria/auditoria/{exportacion.Id:D}.zip";

        _api.Almacen.Rutas.Should().Contain(clave);
        (await _api.Almacen.LeerAsync(clave)).Valor.Should().NotBeNull();
        await Sql($"UPDATE reporteria.exportacion_para_auditoria SET vence_en = now() - interval '2 days' WHERE id = '{exportacion.Id}'");

        await GenerarPendientes();

        (await _api.Almacen.LeerAsync(clave)).Valor.Should().BeNull();
        _api.Almacen.Eliminadas.Should().Contain(clave);
    }

    [Fact]
    public async Task SiElAlmacenFallaAlGuardarElPaqueteLaExportacionQuedaFallida()
    {
        var administrador = _api.ClienteDe("AdministradorFinanciero", Guid.NewGuid());
        var programa = Guid.NewGuid();
        var beca = await Beca(programa, new DateTimeOffset(2026, 9, 1, 14, 0, 0, TimeSpan.Zero));
        await Pago(beca, new DateTimeOffset(2026, 9, 20, 14, 0, 0, TimeSpan.Zero), 300m);
        await Procesar();
        var exportacion = await Solicitar(administrador, new { programaId = programa, desde = "2026-09-01", hasta = "2026-09-30" });
        _api.Almacen.FallarGuardar = true;
        try
        {
            await GenerarPendientes();
        }
        finally
        {
            _api.Almacen.FallarGuardar = false;
        }

        var estado = await Estado(administrador, exportacion.Id);
        estado.Estado.Should().Be("Fallida");
        _api.Almacen.Rutas.Should().NotContain($"reporteria/auditoria/{exportacion.Id:D}.zip");
    }

    [Fact]
    public async Task SiFallaLaLecturaDelPaqueteResponde503YObjetoAusente410()
    {
        var administrador = _api.ClienteDe("AdministradorFinanciero", Guid.NewGuid());
        var programa = Guid.NewGuid();
        var beca = await Beca(programa, new DateTimeOffset(2026, 9, 1, 14, 0, 0, TimeSpan.Zero));
        await Pago(beca, new DateTimeOffset(2026, 9, 20, 14, 0, 0, TimeSpan.Zero), 300m);
        await Procesar();
        var exportacion = await Solicitar(administrador, new { programaId = programa, desde = "2026-09-01", hasta = "2026-09-30" });
        await GenerarPendientes();
        var url = $"api/reporteria/auditoria/exportaciones/{exportacion.Id}/paquete";

        _api.Almacen.FallarLeer = true;
        try
        {
            var fallo = await administrador.GetAsync(url);
            fallo.StatusCode.Should().Be(HttpStatusCode.ServiceUnavailable);
            (await fallo.Content.ReadFromJsonAsync<ProblemDetails>())!.Title
                .Should().Be("Integracion.AlmacenDeArchivosNoDisponible");
        }
        finally
        {
            _api.Almacen.FallarLeer = false;
        }

        (await _api.Almacen.EliminarAsync($"reporteria/auditoria/{exportacion.Id:D}.zip")).EsExito.Should().BeTrue();
        var ausente = await administrador.GetAsync(url);
        ausente.StatusCode.Should().Be(HttpStatusCode.Gone);
    }

    [Fact]
    public async Task PurgarVencidosNoAbortaSiUnaEliminacionFallaYReintentaDeFormaIdempotente()
    {
        var administrador = _api.ClienteDe("AdministradorFinanciero", Guid.NewGuid());
        var programa = Guid.NewGuid();
        var beca = await Beca(programa, new DateTimeOffset(2026, 9, 1, 14, 0, 0, TimeSpan.Zero));
        await Pago(beca, new DateTimeOffset(2026, 9, 20, 14, 0, 0, TimeSpan.Zero), 300m);
        await Procesar();
        var primera = await Solicitar(administrador, new { programaId = programa, desde = "2026-09-01", hasta = "2026-09-30" });
        await GenerarPendientes();
        var segunda = await Solicitar(administrador, new { programaId = programa, desde = "2026-09-01", hasta = "2026-09-30" });
        await GenerarPendientes();
        var claves = new[]
        {
            $"reporteria/auditoria/{primera.Id:D}.zip", $"reporteria/auditoria/{segunda.Id:D}.zip"
        };
        await Sql($"UPDATE reporteria.exportacion_para_auditoria SET vence_en = now() - interval '2 days' WHERE id IN ('{primera.Id}', '{segunda.Id}')");

        _api.Almacen.FallarEliminar = true;
        try
        {
            await GenerarPendientes();
        }
        finally
        {
            _api.Almacen.FallarEliminar = false;
        }
        foreach (var clave in claves) (await _api.Almacen.LeerAsync(clave)).Valor.Should().NotBeNull();

        await GenerarPendientes();

        foreach (var clave in claves) (await _api.Almacen.LeerAsync(clave)).Valor.Should().BeNull();
    }

    // ── Apoyo ─────────────────────────────────────────────────────────────────────────────────────────────────

    private async Task<Guid> Beca(Guid programa, DateTimeOffset cuando)
    {
        var beca = Guid.NewGuid();
        await Publicar("OfertaAceptada", "Ascenso.Programas", new
        {
            ofertaId = Guid.NewGuid(), programaId = programa, becaId = beca, becarioId = Guid.NewGuid(), postulanteId = Guid.NewGuid()
        }, cuando);
        return beca;
    }

    private async Task<Guid> Pago(Guid beca, DateTimeOffset cuando, decimal monto, Guid? destinatario = null)
    {
        var desembolso = Guid.NewGuid();
        await Publicar("DesembolsoPagado", "Ascenso.Desembolsos", new
        {
            becaId = beca, becarioId = Guid.NewGuid(), desembolsoId = desembolso, monto, moneda = "USD", referencia = $"REF-{desembolso:N}"[..12],
            destinatarioTipo = "Becario", destinatarioId = destinatario ?? Guid.NewGuid(), cuentaDestinoEnmascarada = CuentaCompleta,
            confirmadoPor = Guid.NewGuid(), ocurridoEn = cuando
        }, cuando);
        return desembolso;
    }

    private Task Aporte(Guid programa, DateTimeOffset cuando, decimal monto) => Publicar("AporteRegistrado", "Ascenso.Programas", new
    {
        programaId = programa, aporteId = Guid.NewGuid(), donanteId = Guid.NewGuid(), periodoAcademicoId = Guid.NewGuid(), monto,
        presupuestoTotal = monto
    }, cuando);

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

    private Task GenerarPendientes() => _api.Services.GetRequiredService<TrabajoGenerarPaquetesDeAuditoria>().Ejecutar();

    private static async Task<ExportacionDto> Solicitar(HttpClient cliente, object solicitud)
    {
        var respuesta = await cliente.PostAsJsonAsync("api/reporteria/auditoria/exportaciones", solicitud);
        respuesta.StatusCode.Should().Be(HttpStatusCode.Accepted, await respuesta.Content.ReadAsStringAsync());
        return (await respuesta.Content.ReadFromJsonAsync<ExportacionDto>(Web))!;
    }

    private static async Task<ExportacionDto> Estado(HttpClient cliente, Guid id) =>
        (await cliente.GetFromJsonAsync<ExportacionDto>($"api/reporteria/auditoria/exportaciones/{id}", Web))!;

    private static async Task<ZipArchive> Paquete(HttpClient cliente, Guid id)
    {
        var respuesta = await cliente.GetAsync($"api/reporteria/auditoria/exportaciones/{id}/paquete");
        respuesta.StatusCode.Should().Be(HttpStatusCode.OK, await respuesta.Content.ReadAsStringAsync());
        respuesta.Content.Headers.ContentType!.MediaType.Should().Be("application/zip");
        return new ZipArchive(new MemoryStream(await respuesta.Content.ReadAsByteArrayAsync()));
    }

    private static byte[] Bytes(ZipArchiveEntry entrada)
    {
        using var flujo = entrada.Open();
        using var copia = new MemoryStream();
        flujo.CopyTo(copia);
        return copia.ToArray();
    }

    private static string Texto(ZipArchive zip, string nombre) => Encoding.UTF8.GetString(Bytes(zip.GetEntry(nombre)!)).TrimStart('﻿');

    private static List<string> Lineas(ZipArchive zip, string nombre) =>
        Texto(zip, nombre).Split("\r\n", StringSplitOptions.RemoveEmptyEntries).ToList();

    private async Task<int> Exportaciones(Guid programa)
    {
        await using var alcance = _api.Services.CreateAsyncScope();
        return await alcance.ServiceProvider.GetRequiredService<ReporteriaDbContext>().Exportaciones.CountAsync(e => e.ProgramaId == programa);
    }

    private async Task<string> Outbox(string tipo, Guid exportacion)
    {
        await using var alcance = _api.Services.CreateAsyncScope();
        var mensajes = await alcance.ServiceProvider.GetRequiredService<ReporteriaDbContext>().Outbox.AsNoTracking()
            .Where(m => m.Tipo == tipo).Select(m => m.Contenido).ToListAsync();
        return mensajes.Single(m => m.Contains(exportacion.ToString())).Replace(" ", string.Empty);
    }

    private async Task Sql(string sql)
    {
        await using var conexion = new NpgsqlConnection(_api.CadenaDeConexion);
        await conexion.OpenAsync();
        await new NpgsqlCommand(sql, conexion).ExecuteNonQueryAsync();
    }
}
