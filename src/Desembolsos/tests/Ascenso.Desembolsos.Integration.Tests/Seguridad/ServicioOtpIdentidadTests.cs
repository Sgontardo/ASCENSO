using System.Net;
using System.Net.Http.Json;
using Ascenso.Desembolsos.Application.Abstracciones;
using Ascenso.Desembolsos.Domain.Comun;
using Ascenso.Desembolsos.Infrastructure.Seguridad;
using Ascenso.Desembolsos.Integration.Tests.Apoyo;
using Microsoft.Extensions.Logging.Abstractions;

namespace Ascenso.Desembolsos.Integration.Tests.Seguridad;

public class ServicioOtpIdentidadTests
{
    private sealed class ManejadorHttpFalso : HttpMessageHandler
    {
        private readonly Func<HttpRequestMessage, HttpResponseMessage> _responder;
        public ManejadorHttpFalso(Func<HttpRequestMessage, HttpResponseMessage> responder) => _responder = responder;
        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken ct) =>
            Task.FromResult(_responder(request));
    }

    private static ServicioOtpIdentidad Crear(Func<HttpRequestMessage, HttpResponseMessage> responder)
    {
        var http = new HttpClient(new ManejadorHttpFalso(responder)) { BaseAddress = new Uri("http://identidad.test/") };
        return new(http, new RelojManual(ApoyoDePersistencia.Ahora), NullLogger<ServicioOtpIdentidad>.Instance);
    }

    [Fact]
    public async Task Emitir_y_validar_exitosos_devuelven_emision_y_comprobante()
    {
        var vence = ApoyoDePersistencia.Ahora.AddMinutes(5);
        var svc = Crear(req => req.RequestUri!.AbsolutePath.EndsWith("/emitir")
            ? new HttpResponseMessage(HttpStatusCode.OK) { Content = JsonContent.Create(new { venceEn = vence }) }
            : new HttpResponseMessage(HttpStatusCode.OK) { Content = JsonContent.Create(new { validadoEn = ApoyoDePersistencia.Ahora }) });

        var actor = Guid.NewGuid();
        var emision = await svc.EmitirAsync(actor, OperacionesSensibles.ModificarDatosDePago, "H1", default);
        var comp = await svc.ValidarAsync(actor, OperacionesSensibles.ModificarDatosDePago, "H1", "123456", default);

        emision.EsExito.Should().BeTrue();
        emision.Valor.VenceEn.Should().Be(vence);
        comp.EsExito.Should().BeTrue();
        comp.Valor.ActorId.Should().Be(actor);
    }

    [Fact]
    public async Task Error_de_negocio_y_5xx_se_mapean_a_OtpErrors()
    {
        var svcIncorrecto = Crear(_ => new HttpResponseMessage(HttpStatusCode.UnprocessableEntity)
        {
            Content = JsonContent.Create(new { codigo = "Otp.Incorrecto", intentosRestantes = 2 })
        });
        var r1 = await svcIncorrecto.ValidarAsync(Guid.NewGuid(), "Op", "H", "000000", default);
        r1.Error.Should().Be(OtpErrors.Incorrecto(2));

        var svcCaido = Crear(_ => new HttpResponseMessage(HttpStatusCode.ServiceUnavailable));
        var r2 = await svcCaido.ValidarAsync(Guid.NewGuid(), "Op", "H", "000000", default);
        r2.Error.Codigo.Should().Be(OtpErrors.CodigoServicioNoDisponible);
    }

    [Fact]
    public async Task Falla_de_red_devuelve_ServicioNoDisponible()
    {
        var svc = Crear(_ => throw new HttpRequestException("red caída"));
        var r = await svc.EmitirAsync(Guid.NewGuid(), "Op", "H", default);
        r.Error.Codigo.Should().Be(OtpErrors.CodigoServicioNoDisponible);
    }
}
