using System.Net;
using System.Net.Http.Json;
using Ascenso.GestionDeBecas.Application.Abstracciones;
using Ascenso.GestionDeBecas.Domain.Comun;
using Ascenso.GestionDeBecas.Infrastructure.Seguridad;
using Ascenso.GestionDeBecas.Domain.CicloDeVida.Becas;
using Microsoft.Extensions.Logging.Abstractions;

namespace Ascenso.GestionDeBecas.Integration.Tests.Infraestructura;

public class ServicioOtpRevocacionTests
{
    [Fact]
    public async Task ServicioOtpRevocacion_EnModoSimulado_ConsumeTresIntentosYVinculaContexto()
    {
        var almacen = new AlmacenDeOtpSimulado();
        var reloj = NSubstitute.Substitute.For<IReloj>();
        var svc = new ServicioOtpSimulado(almacen, reloj);
        var actor = Guid.NewGuid();
        const string op = Operacion.RevocarBeca;
        await svc.EmitirAsync(actor, op, "H1", default);
        var codigo = almacen.CodigoPendiente(actor, op, "H1")!;
        var distinto = codigo == "000000" ? "111111" : "000000";
        Assert.Equal("Otp.NoSolicitado", (await svc.ValidarAsync(actor, op, "H2", codigo, default)).Error.Codigo);
        for (var i = 1; i <= 3; i++)
            Assert.Equal(i == 3 ? "Otp.IntentosAgotados" : "Otp.Incorrecto",
                (await svc.ValidarAsync(actor, op, "H1", distinto, default)).Error.Codigo);
        Assert.Equal("Otp.IntentosAgotados", (await svc.ValidarAsync(actor, op, "H1", codigo, default)).Error.Codigo);
    }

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
        return new(http, NullLogger<ServicioOtpIdentidad>.Instance);
    }

    [Fact]
    public async Task Emitir_y_validar_exitosos_devuelven_emision_y_comprobante()
    {
        var vence = DateTimeOffset.UtcNow.AddMinutes(5);
        var svc = Crear(req => req.RequestUri!.AbsolutePath.EndsWith("/emitir")
            ? new HttpResponseMessage(HttpStatusCode.OK) { Content = JsonContent.Create(new { venceEn = vence }) }
            : new HttpResponseMessage(HttpStatusCode.OK) { Content = JsonContent.Create(new { validadoEn = DateTimeOffset.UtcNow }) });

        var actor = Guid.NewGuid();
        var emision = await svc.EmitirAsync(actor, Operacion.RevocarBeca, "H1", default);
        var comp = await svc.ValidarAsync(actor, Operacion.RevocarBeca, "H1", "123456", default);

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

    [Theory]
    [InlineData(429, "Otp.DemasiadasSolicitudes", "Otp.DemasiadasSolicitudes")]
    [InlineData(429, null, "Otp.DemasiadasSolicitudes")]
    [InlineData(400, "Validacion.Datos", "Validacion.Datos")]
    [InlineData(422, "Otp.SinCorreo", "Otp.SinCorreo")]
    [InlineData(422, "Otp.Vencido", "Otp.Vencido")]
    [InlineData(422, "Otp.IntentosAgotados", "Otp.IntentosAgotados")]
    [InlineData(422, "Otp.YaUsado", "Otp.YaUsado")]
    [InlineData(422, "Otp.NoSolicitado", "Otp.NoSolicitado")]
    [InlineData(422, "Otro", "Otp.ServicioNoDisponible")]
    [InlineData(503, "Integracion.DirectorioDeCuentasNoDisponible", "Otp.ServicioNoDisponible")]
    [InlineData(503, "Integracion.EnvioDeCodigoNoDisponible", "Otp.ServicioNoDisponible")]
    [InlineData(200, null, "Otp.ServicioNoDisponible")]
    [InlineData(200, "Incompleto", "Otp.ServicioNoDisponible")]
    public async Task Respeta_el_contrato_en_ambas_operaciones(int estado, string? codigo, string esperado)
    {
        var servicio = Crear(_ => new HttpResponseMessage((HttpStatusCode)estado)
        {
            Content = codigo is null ? new StringContent("") : JsonContent.Create(new { codigo })
        });
        var actor = Guid.NewGuid();
        (await servicio.EmitirAsync(actor, "Op", "H", default)).Error.Codigo.Should().Be(esperado);
        (await servicio.ValidarAsync(actor, "Op", "H", "123456", default)).Error.Codigo.Should().Be(esperado);
    }

    [Fact]
    public async Task Distingue_timeout_de_cancelacion()
    {
        var servicio = Crear(_ => throw new TaskCanceledException());
        var resultado = await servicio.EmitirAsync(Guid.NewGuid(), "Op", "H", default);
        resultado.Error.Codigo.Should().Be(OtpErrors.CodigoServicioNoDisponible);
        await Assert.ThrowsAnyAsync<OperationCanceledException>(() =>
            servicio.EmitirAsync(Guid.NewGuid(), "Op", "H", new CancellationToken(true)));
    }
}
