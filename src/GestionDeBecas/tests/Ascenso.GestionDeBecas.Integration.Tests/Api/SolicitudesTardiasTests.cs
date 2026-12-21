using System.Net.Http.Json;
namespace Ascenso.GestionDeBecas.Integration.Tests.Api;

public partial class GestionDeBecasApiTests
{
    [Theory]
    [InlineData(null, false, 401)]
    [InlineData("Becario", true, 403)]
    [InlineData("Coordinador", false, 403)]
    [InlineData("Coordinador", true, 404)]
    public async Task Solicitud_tardia_exige_segundo_factor(string? rol, bool otp, int esperado)
    {
        await using var host = await CrearHostAsync();
        using var cliente = host.CreateClient();
        if (rol != null) cliente.DefaultRequestHeaders.Authorization = new("Bearer", EmitirJwt(rol, sujeto: Guid.NewGuid(), otp: otp));
        var respuesta = await cliente.PostAsJsonAsync($"/api/seguimiento/becas/{Guid.NewGuid()}/solicitud-tardia",
            new { plazo = DateTimeOffset.UtcNow.AddYears(2), justificacion = "Excepción" });
        Assert.Equal(esperado, (int)respuesta.StatusCode);
    }
}
