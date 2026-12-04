using Ascenso.Desembolsos.Infrastructure.Seguridad;
using Microsoft.AspNetCore.DataProtection;

namespace Ascenso.Desembolsos.Integration.Tests.Infraestructura;

public class ProtectorDeDatosTests
{
    private readonly ProtectorDeDatos _protector = new(new EphemeralDataProtectionProvider());

    [Fact]
    public void Proteger_y_desproteger_devuelve_el_texto_original()
    {
        var cifrado = _protector.Proteger("01020000001234567891");

        _protector.Desproteger(cifrado).Should().Be("01020000001234567891");
    }

    [Fact]
    public void El_texto_cifrado_no_contiene_el_original()
    {
        var cifrado = _protector.Proteger("01020000001234567891");

        cifrado.Should().NotContain("01020000001234567891");
    }
}
