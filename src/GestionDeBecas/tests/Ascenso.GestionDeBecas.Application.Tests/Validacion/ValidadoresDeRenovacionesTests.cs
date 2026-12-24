using Ascenso.GestionDeBecas.Application.Renovaciones;

namespace Ascenso.GestionDeBecas.Application.Tests.Validacion;

public class ValidadoresDeRenovacionesTests
{
    [Fact]
    public void SolicitarRenovacion_conserva_el_mensaje_de_entrada_invalida()
    {
        // Arrange
        var id = Guid.NewGuid();
        var validador = new SolicitarRenovacionValidator();
        var solicitud = new SolicitarRenovacion(default, id);

        // Act
        var resultado = validador.Validate(solicitud);

        // Assert
        resultado.Errors.Should().ContainSingle().Which.ErrorMessage.Should().Be("La beca y el titular son obligatorios.");
    }

    [Fact]
    public void AprobarRenovacion_conserva_el_mensaje_de_entrada_invalida()
    {
        // Arrange
        var id = Guid.NewGuid();
        var validador = new AprobarRenovacionValidator();
        var solicitud = new AprobarRenovacion(id, default, id);

        // Act
        var resultado = validador.Validate(solicitud);

        // Assert
        resultado.Errors.Should().ContainSingle().Which.ErrorMessage.Should().Be("Faltan datos de la decisión.");
    }

    [Fact]
    public void RechazarRenovacion_conserva_el_mensaje_de_entrada_invalida()
    {
        // Arrange
        var id = Guid.NewGuid();
        var validador = new RechazarRenovacionValidator();
        var solicitud = new RechazarRenovacion(id, default, id, "Motivo");

        // Act
        var resultado = validador.Validate(solicitud);

        // Assert
        resultado.Errors.Should().ContainSingle().Which.ErrorMessage.Should().Be("Faltan datos de la decisión.");
    }

    [Fact]
    public void RegistrarVentanaDeRenovacion_conserva_el_mensaje_de_entrada_invalida()
    {
        // Arrange
        var id = Guid.NewGuid();
        var validador = new RegistrarVentanaDeRenovacionValidator();
        var solicitud = new RegistrarVentanaDeRenovacion(id, id, id, "2026-1", default, default);

        // Act
        var resultado = validador.Validate(solicitud);

        // Assert
        resultado.Errors.Should().ContainSingle().Which.ErrorMessage.Should().Be("Ventana de renovación inválida.");
    }
}
