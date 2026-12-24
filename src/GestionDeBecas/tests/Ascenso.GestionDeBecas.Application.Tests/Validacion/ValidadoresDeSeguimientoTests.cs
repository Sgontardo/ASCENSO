using Ascenso.GestionDeBecas.Application.Seguimiento;
using NSubstitute;

namespace Ascenso.GestionDeBecas.Application.Tests.Validacion;

public class ValidadoresDeSeguimientoTests
{
    [Fact]
    public void ProcesarPeriodoDeReporteAbierto_conserva_el_mensaje_de_entrada_invalida()
    {
        // Arrange
        var id = Guid.NewGuid();
        var validador = new ProcesarPeriodoDeReporteAbiertoValidator();
        var solicitud = new ProcesarPeriodoDeReporteAbierto(id, id, "2026-1", default, null);

        // Act
        var resultado = validador.Validate(solicitud);

        // Assert
        resultado.Errors.Should().ContainSingle().Which.ErrorMessage.Should().Be("Apertura inválida.");
    }

    [Fact]
    public void ObtenerFormulario_conserva_el_mensaje_de_entrada_invalida()
    {
        // Arrange
        var id = Guid.NewGuid();
        var usuario = Substitute.For<IUsuarioActual>();
        usuario.PersonaId.Returns(id);
        var validador = new ObtenerFormularioValidator(usuario);
        var solicitud = new ObtenerFormulario("inválido", null);

        // Act
        var resultado = validador.Validate(solicitud);

        // Assert
        resultado.Errors.Should().ContainSingle().Which.ErrorMessage.Should().Be("Periodo inválido.");
    }

    [Fact]
    public void ObtenerMiPermanencia_conserva_el_mensaje_de_entrada_invalida()
    {
        // Arrange
        var id = Guid.NewGuid();
        var usuario = Substitute.For<IUsuarioActual>();
        usuario.PersonaId.Returns(id);
        var validador = new ObtenerMiPermanenciaValidator(usuario);
        var solicitud = new ObtenerMiPermanencia("inválido", null);

        // Act
        var resultado = validador.Validate(solicitud);

        // Assert
        resultado.Errors.Should().ContainSingle().Which.ErrorMessage.Should().Be("Periodo inválido.");
    }

    [Fact]
    public void EntregarReporteAcademico_conserva_el_mensaje_de_entrada_invalida()
    {
        // Arrange
        var id = Guid.NewGuid();
        var usuario = Substitute.For<IUsuarioActual>();
        usuario.PersonaId.Returns(id);
        var validador = new EntregarReporteAcademicoValidator(usuario);
        var solicitud = new EntregarReporteAcademico("inválido", null, null!, []);

        // Act
        var resultado = validador.Validate(solicitud);

        // Assert
        resultado.Errors.Should().ContainSingle().Which.ErrorMessage.Should().Be("Periodo inválido.");
    }

    [Fact]
    public void AjustarConsecuencia_conserva_el_mensaje_de_entrada_invalida()
    {
        // Arrange
        var id = Guid.NewGuid();
        var validador = new AjustarConsecuenciaValidator();
        var solicitud = new AjustarConsecuencia(new(id, id, null));

        // Act
        var resultado = validador.Validate(solicitud);

        // Assert
        resultado.Errors.Should().ContainSingle().Which.ErrorMessage.Should().Be("Indique la nueva consecuencia.");
    }
}
