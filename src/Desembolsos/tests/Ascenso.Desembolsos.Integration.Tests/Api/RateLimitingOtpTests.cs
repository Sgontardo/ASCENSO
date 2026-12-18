using System.Net;
using Ascenso.Desembolsos.Domain.Comun;
using Ascenso.Desembolsos.Integration.Tests.Infraestructura;

namespace Ascenso.Desembolsos.Integration.Tests.Api;

[Collection(PostgresCollection.Nombre)]
public sealed class RateLimitingOtpTests(PostgresFixture pg)
{
    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task Cuotas_independientes_por_sujeto_y_operacion(bool activo)
    {
        await using var api = new ApiDePrueba(pg) { LimitarOtp = activo };
        const string ruta = "/api/desembolsos/mi-beca/datos-de-pago/modificacion/";
        HttpClient Cliente(string rol) => api.ConToken(ApiDePrueba.Token(
            UsuarioId.Nuevo(), [rol], new BecarioId(Guid.NewGuid())));
        using var uno = Cliente("Becario");
        using var otro = Cliente("Becario");
        using var ajeno = Cliente("Integracion");
        using var anonimo = api.CreateClient();
        foreach (var accion in new[] { "solicitud", "confirmacion" })
        {
            var url = ruta + accion;
            (await anonimo.PostAsync(url, null)).StatusCode.Should().Be(HttpStatusCode.Unauthorized);
            (await ajeno.PostAsync(url, null)).StatusCode.Should().Be(HttpStatusCode.Forbidden);
            (await uno.PostAsync(url, null)).StatusCode.Should().Be(HttpStatusCode.BadRequest);
            var respuesta = await uno.PostAsync(url, null);
            respuesta.StatusCode.Should().Be(activo ? HttpStatusCode.TooManyRequests : HttpStatusCode.BadRequest);
            if (activo)
            {
                respuesta.Headers.RetryAfter.Should().NotBeNull();
                (await respuesta.Content.ReadAsStringAsync()).Should().Contain("Otp.DemasiadasSolicitudes");
            }
            (await otro.PostAsync(url, null)).StatusCode.Should().Be(HttpStatusCode.BadRequest);
        }
    }
}
