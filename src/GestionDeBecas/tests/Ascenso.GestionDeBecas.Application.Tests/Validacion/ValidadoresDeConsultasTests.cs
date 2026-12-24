using Ascenso.GestionDeBecas.Application.Consultas;

namespace Ascenso.GestionDeBecas.Application.Tests.Validacion;

public class ValidadoresDeConsultasTests
{
    [Fact]
    public void ObtenerRenovacionesDelTitular_conserva_el_mensaje_de_entrada_invalida()
    {
        // Arrange
        var id = Guid.NewGuid();
        var validador = new ObtenerRenovacionesDelTitularValidator();
        var solicitud = new ObtenerRenovacionesDelTitular(id, default);

        // Act
        var resultado = validador.Validate(solicitud);

        // Assert
        resultado.Errors.Should().ContainSingle().Which.ErrorMessage.Should().Be("El identificador de beca y el titular son obligatorios.");
    }
}
