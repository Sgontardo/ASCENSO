using System.IO.Compression;
using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text;
using Ascenso.Reporteria.Application.Abstracciones;
using Ascenso.Reporteria.Application.Exportaciones;
using Ascenso.Reporteria.Domain.Comun;
using Ascenso.Reporteria.Domain.Exportaciones;
using Ascenso.Reporteria.Infrastructure.AuditoriaExterna;
using Ascenso.Reporteria.Infrastructure.Seguridad;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.FileProviders;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging.Abstractions;
using NSubstitute;

namespace Ascenso.Reporteria.Integration.Tests.AuditoriaExterna;

/// <summary>
/// Tarea 5.3 / HU-72: RecuperadorDeDocumentosHttp enruta los 5 tipos hacia Áreas 2, 3 y 4 con JWT M2M,
/// sanea Content-Disposition, reintenta una vez en 5xx/red y mantiene la política fail-soft hacia faltantes.csv.
/// </summary>
public sealed class RecuperadorDeDocumentosHttpTests
{
    [Theory]
    [InlineData(TiposDeDocumento.Comprobante, "desembolsos.prueba")]
    [InlineData(TiposDeDocumento.CartaDeOtorgamiento, "programas.prueba")]
    [InlineData(TiposDeDocumento.Convenio, "programas.prueba")]
    [InlineData(TiposDeDocumento.ActaDelComite, "evaluacion.prueba")]
    [InlineData(TiposDeDocumento.CasoLimite, "evaluacion.prueba")]
    public async Task Obtener_TipoDeDocumento_EnrutaAlAreaConBearer(string tipo, string hostEsperado)
    {
        using var escenario = new Escenario();
        var documento = Documento(tipo);
        var recuperador = escenario.Crear((solicitud, _) =>
        {
            solicitud.RequestUri!.Host.Should().Be(hostEsperado);
            solicitud.RequestUri!.AbsolutePath.Should().Be($"/internos/auditoria/documentos/{documento.ReferenciaId:D}");
            return Task.FromResult(Archivo(HttpStatusCode.OK, "%PDF-1.4", "application/pdf", "comprobante.pdf"));
        });

        var resultado = await recuperador.ObtenerAsync(documento);

        resultado.EsExito.Should().BeTrue(resultado.EsFallo ? resultado.Error.Descripcion : null);
        Encoding.UTF8.GetString(resultado.Valor.Contenido).Should().Be("%PDF-1.4");
        resultado.Valor.Nombre.Should().Be("comprobante.pdf");
        escenario.LlamadasDeToken.Should().Be(1);
        escenario.Autorizaciones.Should().ContainSingle().Which.Should().Be("Bearer token-1");
        escenario.FormulariosDeToken.Should().ContainSingle()
            .Which.Should().Contain("client_id=reporteria-auditoria")
            .And.Contain("client_secret=secreto-auditoria");
    }

    [Fact]
    public async Task Obtener_ContentDispositionFileNameStar_SaneaElNombre()
    {
        using var escenario = new Escenario();
        var recuperador = escenario.Crear((_, _) => Task.FromResult(Archivo(HttpStatusCode.OK, "pdf", "application/pdf", "../../mi-archivo.pdf")));

        var resultado = await recuperador.ObtenerAsync(Documento(TiposDeDocumento.Comprobante));

        resultado.EsExito.Should().BeTrue();
        resultado.Valor.Nombre.Should().Be("mi-archivo.pdf");
    }

    [Fact]
    public async Task Obtener_SinContentDisposition_UsaRespaldoTipoYExtension()
    {
        using var escenario = new Escenario();
        var documento = Documento(TiposDeDocumento.ActaDelComite);
        var recuperador = escenario.Crear((_, _) =>
        {
            var respuesta = new HttpResponseMessage(HttpStatusCode.OK)
            {
                Content = new ByteArrayContent(Encoding.UTF8.GetBytes("imagen"))
            };
            respuesta.Content.Headers.ContentType = new MediaTypeHeaderValue("image/jpeg");
            return Task.FromResult(respuesta);
        });

        var resultado = await recuperador.ObtenerAsync(documento);

        resultado.EsExito.Should().BeTrue();
        resultado.Valor.Nombre.Should().Be($"{documento.Tipo}.jpg");
    }

    [Fact]
    public async Task Obtener_Respuesta502YReintentoExitoso_ReintentaUnaSolaVez()
    {
        using var escenario = new Escenario();
        var intentos = 0;
        var recuperador = escenario.Crear((_, _) => Task.FromResult(Interlocked.Increment(ref intentos) == 1
            ? new HttpResponseMessage(HttpStatusCode.BadGateway)
            : Archivo(HttpStatusCode.OK, "pdf", "application/pdf", "recuperado.pdf")));

        var resultado = await recuperador.ObtenerAsync(Documento(TiposDeDocumento.Comprobante));

        resultado.EsExito.Should().BeTrue();
        resultado.Valor.Nombre.Should().Be("recuperado.pdf");
        escenario.LlamadasDeDocumento.Should().Be(2);
    }

    [Fact]
    public async Task Obtener_Respuesta500DosVeces_ReintentaSoloUnaVezYFalla()
    {
        using var escenario = new Escenario();
        var recuperador = escenario.Crear((_, _) => Task.FromResult(new HttpResponseMessage(HttpStatusCode.InternalServerError)));

        var resultado = await recuperador.ObtenerAsync(Documento(TiposDeDocumento.Comprobante));

        resultado.EsFallo.Should().BeTrue();
        resultado.Error.Codigo.Should().Be("Integracion.DocumentoNoDisponible");
        escenario.LlamadasDeDocumento.Should().Be(2);
    }

    [Fact]
    public async Task Obtener_ErrorDeRedTransitorio_ReintentaUnaVez()
    {
        using var escenario = new Escenario();
        var intentos = 0;
        var recuperador = escenario.Crear((_, _) => Interlocked.Increment(ref intentos) == 1
            ? throw new HttpRequestException("red caída")
            : Task.FromResult(Archivo(HttpStatusCode.OK, "pdf", "application/pdf", "ok.pdf")));

        var resultado = await recuperador.ObtenerAsync(Documento(TiposDeDocumento.Comprobante));

        resultado.EsExito.Should().BeTrue();
        escenario.LlamadasDeDocumento.Should().Be(2);
    }

    [Theory]
    [InlineData(HttpStatusCode.NotFound, "Integracion.DocumentoNoEncontrado", 1)]
    [InlineData(HttpStatusCode.Unauthorized, "Integracion.DocumentoNoAutorizado", 1)]
    [InlineData(HttpStatusCode.Forbidden, "Integracion.DocumentoNoAutorizado", 1)]
    public async Task Obtener_ErrorNoReintentable_DevuelveCodigoDistinguibleSinReintentar(
        HttpStatusCode estado, string codigo, int llamadas)
    {
        using var escenario = new Escenario();
        var recuperador = escenario.Crear((_, _) => Task.FromResult(new HttpResponseMessage(estado)));

        var resultado = await recuperador.ObtenerAsync(Documento(TiposDeDocumento.Comprobante));

        resultado.EsFallo.Should().BeTrue();
        resultado.Error.Codigo.Should().Be(codigo);
        escenario.LlamadasDeDocumento.Should().Be(llamadas);
    }

    [Fact]
    public async Task Obtener_CuerpoVacio_DevuelveNoDisponible()
    {
        using var escenario = new Escenario();
        var recuperador = escenario.Crear((_, _) => Task.FromResult(new HttpResponseMessage(HttpStatusCode.OK)
        {
            Content = new ByteArrayContent(Array.Empty<byte>())
        }));

        var resultado = await recuperador.ObtenerAsync(Documento(TiposDeDocumento.Comprobante));

        resultado.EsFallo.Should().BeTrue();
        resultado.Error.Codigo.Should().Be("Integracion.DocumentoNoDisponible");
    }

    [Fact]
    public async Task Obtener_Timeout_DevuelveNoDisponible()
    {
        using var escenario = new Escenario();
        var recuperador = escenario.Crear(async (_, ct) =>
        {
            await Task.Delay(Timeout.Infinite, ct);
            return Archivo(HttpStatusCode.OK, "pdf", "application/pdf", "tarde.pdf");
        }, timeout: TimeSpan.FromMilliseconds(80));

        var resultado = await recuperador.ObtenerAsync(Documento(TiposDeDocumento.Comprobante));

        resultado.EsFallo.Should().BeTrue();
        resultado.Error.Codigo.Should().Be("Integracion.DocumentoNoDisponible");
    }

    [Fact]
    public async Task Obtener_TipoSinUrlConfigurada_DevuelveNoDisponibleSinLlamarHttp()
    {
        using var escenario = new Escenario(urls: new() { ["AREA2_EVALUACION_URL"] = "http://evaluacion.prueba" });
        var recuperador = escenario.Crear((_, _) => Task.FromResult(Archivo(HttpStatusCode.OK, "pdf", "application/pdf", "no.pdf")));

        var resultado = await recuperador.ObtenerAsync(Documento(TiposDeDocumento.Comprobante));

        resultado.EsFallo.Should().BeTrue();
        resultado.Error.Codigo.Should().Be("Integracion.DocumentoNoConfigurado");
        escenario.LlamadasDeDocumento.Should().Be(0);
    }

    [Fact]
    public async Task ArmarPaquete_RecuperadorDevuelveErrores_AnotaFaltantesEnZip()
    {
        using var escenario = new Escenario();
        var fallidos = new[]
        {
            (Documento(TiposDeDocumento.Comprobante), HttpStatusCode.NotFound),
            (Documento(TiposDeDocumento.CartaDeOtorgamiento), HttpStatusCode.Unauthorized),
            (Documento(TiposDeDocumento.Convenio), HttpStatusCode.Forbidden),
            (Documento(TiposDeDocumento.ActaDelComite), HttpStatusCode.InternalServerError)
        };
        var incluido = Documento(TiposDeDocumento.CasoLimite);
        var recuperador = escenario.Crear((solicitud, _) =>
        {
            var referencia = solicitud.RequestUri!.Segments[^1];
            if (referencia.Equals($"{incluido.ReferenciaId:D}", StringComparison.OrdinalIgnoreCase))
                return Task.FromResult(Archivo(HttpStatusCode.OK, "pdf", "application/pdf", "incluido.pdf"));
            var estado = fallidos.Single(f => referencia.Equals($"{f.Item1.ReferenciaId:D}", StringComparison.OrdinalIgnoreCase)).Item2;
            return Task.FromResult(new HttpResponseMessage(estado));
        });

        var filtros = FiltrosDeAuditoria.PorRango(null, new DateOnly(2026, 1, 1), new DateOnly(2026, 1, 31)).Valor;
        var exportacion = ExportacionParaAuditoria.Solicitar(filtros, new UsuarioId(Guid.NewGuid()), "AdministradorFinanciero",
            new DateTimeOffset(2026, 2, 1, 12, 0, 0, TimeSpan.Zero));
        var repositorio = Substitute.For<IExportacionesRepository>();
        repositorio.ObtenerAsync(exportacion.Id, Arg.Any<CancellationToken>()).Returns(exportacion);
        var datos = Substitute.For<IDatosDeAuditoria>();
        datos.LeerAsync(Arg.Any<FiltrosDeAuditoria>(), Arg.Any<CancellationToken>()).Returns(new DatosDelPaquete(
            Array.Empty<ResumenDePrograma>(), Array.Empty<DesembolsoDeAuditoria>(),
            new[] { new AporteDeAuditoria(Guid.NewGuid(), Guid.NewGuid(), null, DateTimeOffset.UtcNow, 100m, null, null) },
            fallidos.Select(f => f.Item1).Append(incluido).ToArray()));
        var reloj = Substitute.For<IReloj>();
        reloj.Ahora.Returns(new DateTimeOffset(2026, 2, 1, 12, 0, 0, TimeSpan.Zero));
        var generacion = new GeneracionDePaquetes(repositorio, datos, recuperador, new GeneradorDePaqueteZip(),
            Substitute.For<IAlmacenDePaquetes>(), Substitute.For<IPoliticaDeExportacion>(), reloj);

        var resultado = await generacion.Handle(new ArmarPaqueteDeAuditoria(exportacion.Id), default);

        resultado.EsExito.Should().BeTrue();
        resultado.Valor.Manifiesto!.Faltantes.Should().HaveCount(4);
        using var zip = new ZipArchive(new MemoryStream(resultado.Valor.Contenido!));
        var faltantes = zip.GetEntry("faltantes.csv");
        faltantes.Should().NotBeNull();
        using var lector = new StreamReader(faltantes!.Open(), Encoding.UTF8);
        var csv = await lector.ReadToEndAsync();
        foreach (var (documento, _) in fallidos)
            csv.Should().Contain(documento.ReferenciaId.ToString());
        csv.Should().Contain("no se encontró").And.Contain("rechazó");
        resultado.Valor.Manifiesto.DocumentosIncluidos.Should().Be(1);
    }

    private static DocumentoDeSoporte Documento(string tipo) =>
        new(tipo, Guid.NewGuid(), null, DateTimeOffset.UtcNow, "Documento de prueba");

    private static HttpResponseMessage Archivo(HttpStatusCode estado, string contenido, string tipoContenido, string nombre)
    {
        var respuesta = new HttpResponseMessage(estado)
        {
            Content = new ByteArrayContent(Encoding.UTF8.GetBytes(contenido))
        };
        respuesta.Content.Headers.ContentType = new MediaTypeHeaderValue(tipoContenido);
        respuesta.Content.Headers.ContentDisposition = new ContentDispositionHeaderValue("attachment")
        {
            FileNameStar = nombre
        };
        return respuesta;
    }

    private sealed class EntornoDePrueba(string ambiente) : IHostEnvironment
    {
        public string EnvironmentName { get; set; } = ambiente;
        public string ApplicationName { get; set; } = "Ascenso.Reporteria.Integration.Tests";
        public string ContentRootPath { get; set; } = AppContext.BaseDirectory;
        public IFileProvider ContentRootFileProvider { get; set; } = new NullFileProvider();
    }

    private sealed class Escenario : IDisposable
    {
        private readonly List<IDisposable> _desechables = new();
        private readonly Dictionary<string, string?> _urls;

        public List<string?> Autorizaciones { get; } = new();
        public List<string> FormulariosDeToken { get; } = new();
        public int LlamadasDeToken;
        public int LlamadasDeDocumento;

        public Escenario(Dictionary<string, string?>? urls = null) =>
            _urls = urls ?? new Dictionary<string, string?>
            {
                ["AREA2_EVALUACION_URL"] = "http://evaluacion.prueba",
                ["AREA3_PROGRAMAS_URL"] = "http://programas.prueba",
                ["AREA4_DESEMBOLSOS_URL"] = "http://desembolsos.prueba"
            };

        public RecuperadorDeDocumentosHttp Crear(
            Func<HttpRequestMessage, CancellationToken, Task<HttpResponseMessage>> responder,
            string? clientId = "reporteria-auditoria",
            string? clientSecret = "secreto-auditoria",
            string ambiente = "Development",
            TimeSpan? timeout = null)
        {
            var valores = new Dictionary<string, string?>
            {
                ["KEYCLOAK_URL"] = "http://keycloak.prueba",
                ["KEYCLOAK_REALM"] = "ascenso",
                ["REPORTERIA_AUDITORIA_CLIENT_ID"] = clientId,
                ["REPORTERIA_AUDITORIA_CLIENT_SECRET"] = clientSecret
            };
            foreach (var (clave, valor) in _urls) valores[clave] = valor;
            var configuracion = new ConfigurationBuilder().AddInMemoryCollection(valores).Build();

            var manejadorDeToken = new ManejadorFalso(async (solicitud, ct) =>
            {
                var numero = Interlocked.Increment(ref LlamadasDeToken);
                FormulariosDeToken.Add(await solicitud.Content!.ReadAsStringAsync(ct));
                return Json(HttpStatusCode.OK, new { access_token = $"token-{numero}", expires_in = 300 });
            });
            var fabrica = Substitute.For<IHttpClientFactory>();
            fabrica.CreateClient(ProveedorDeTokenDeServicio.NombreCliente)
                .Returns(_ => new HttpClient(manejadorDeToken, disposeHandler: false));
            var proveedor = new ProveedorDeTokenDeServicio(fabrica, configuracion);
            _desechables.Add(proveedor);
            _desechables.Add(manejadorDeToken);

            var entorno = Substitute.For<IHostEnvironment>();
            entorno.EnvironmentName.Returns(ambiente);

            var manejadorToken = new ManejadorTokenDeServicio(proveedor, configuracion,
                RecuperadorDeDocumentosHttp.ClaveClienteId, RecuperadorDeDocumentosHttp.ClaveClienteSecreto, entorno)
            {
                InnerHandler = new ManejadorFalso(async (solicitud, ct) =>
                {
                    Interlocked.Increment(ref LlamadasDeDocumento);
                    Autorizaciones.Add(solicitud.Headers.Authorization?.ToString());
                    return await responder(solicitud, ct);
                })
            };
            var http = new HttpClient(manejadorToken, disposeHandler: true)
            {
                Timeout = timeout ?? TimeSpan.FromSeconds(5)
            };
            _desechables.Add(http);

            return new RecuperadorDeDocumentosHttp(http, configuracion, NullLogger<RecuperadorDeDocumentosHttp>.Instance);
        }

        public void Dispose()
        {
            foreach (var desechable in _desechables) desechable.Dispose();
        }
    }

    private static HttpResponseMessage Json(HttpStatusCode estado, object cuerpo) =>
        new(estado) { Content = JsonContent.Create(cuerpo) };

    private sealed class ManejadorFalso(Func<HttpRequestMessage, CancellationToken, Task<HttpResponseMessage>> responder)
        : HttpMessageHandler
    {
        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken) =>
            responder(request, cancellationToken);
    }
}
