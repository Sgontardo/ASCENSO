using Ascenso.GestionDeBecas.Application.CicloDeVida;

namespace Ascenso.GestionDeBecas.Application.Tests.Validacion;

public class ValidadoresDeCicloDeVidaTests
{
    [Fact]
    public void SuspenderBeca_conserva_el_mensaje_de_entrada_invalida()
    {
        // Arrange
        var id = Guid.NewGuid();
        var validador = new SuspenderBecaValidator();
        var solicitud = new SuspenderBeca(default, id, null, null, null, false);

        // Act
        var resultado = validador.Validate(solicitud);

        // Assert
        resultado.Errors.Should().ContainSingle().Which.ErrorMessage.Should().Be("El identificador de la beca es obligatorio.");
    }

    [Fact]
    public void PosponerRevisionDeSuspension_conserva_el_mensaje_de_entrada_invalida()
    {
        // Arrange
        var id = Guid.NewGuid();
        var validador = new PosponerRevisionDeSuspensionValidator();
        var solicitud = new PosponerRevisionDeSuspension(default, id, default, null);

        // Act
        var resultado = validador.Validate(solicitud);

        // Assert
        resultado.Errors.Should().ContainSingle().Which.ErrorMessage.Should().Be("El identificador de la beca es obligatorio.");
    }

    [Fact]
    public void ReactivarBeca_conserva_el_mensaje_de_entrada_invalida()
    {
        // Arrange
        var id = Guid.NewGuid();
        var validador = new ReactivarBecaValidator();
        var solicitud = new ReactivarBeca(id, id, null, "Constancia", " ");

        // Act
        var resultado = validador.Validate(solicitud);

        // Assert
        resultado.Errors.Should().ContainSingle().Which.ErrorMessage.Should().Be("Indique beca, origen de verificación y, si aplica, referencia de constancia.");
    }
}
