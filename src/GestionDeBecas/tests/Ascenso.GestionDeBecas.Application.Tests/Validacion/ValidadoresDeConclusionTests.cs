using Ascenso.GestionDeBecas.Application.Conclusion;
using Ascenso.GestionDeBecas.Application.Abstracciones;
using NSubstitute;

namespace Ascenso.GestionDeBecas.Application.Tests.Validacion;

public class ValidadoresDeConclusionTests
{
    [Fact]
    public void AutorizarSolicitudTardia_conserva_el_mensaje_de_entrada_invalida()
    {
        // Arrange
        var id = Guid.NewGuid();
        var validador = new AutorizarSolicitudTardiaValidator(Substitute.For<IReloj>());
        var solicitud = new AutorizarSolicitudTardia(id, id, default, "Motivo");

        // Act
        var resultado = validador.Validate(solicitud);

        // Assert
        resultado.Errors.Should().ContainSingle().Which.ErrorMessage.Should().Be("Indique beca, plazo futuro y justificación.");
    }
}
