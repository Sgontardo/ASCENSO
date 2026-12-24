using Ascenso.GestionDeBecas.Application.Pausas;

namespace Ascenso.GestionDeBecas.Application.Tests.Validacion;

public class ValidadoresDePausasTests
{
    [Fact]
    public void SolicitarPausa_conserva_el_mensaje_de_entrada_invalida()
    {
        // Arrange
        var validador = new SolicitarPausaValidator();
        var solicitud = new SolicitarPausa(null, "Pausa", default, default, new("archivo", "a.pdf", "application/pdf", []));

        // Act
        var resultado = validador.Validate(solicitud);

        // Assert
        resultado.Errors.Should().ContainSingle().Which.ErrorMessage.Should().Be("Adjunte un justificante PDF, JPEG o PNG de hasta 10 MiB.");
    }
}
