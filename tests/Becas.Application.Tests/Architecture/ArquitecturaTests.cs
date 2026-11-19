using NetArchTest.Rules;

namespace Becas.Application.Tests.Architecture;

/// <summary>
/// Pruebas de reglas de arquitectura (2.7.1, design.md §2.1).
/// Garantiza la dirección limpia de dependencias: Dominio <- Aplicación <- Infraestructura.
/// </summary>
public class ArquitecturaTests
{
    private const string DomainNamespace = "Becas.Domain";
    private const string ApplicationNamespace = "Becas.Application";
    private const string InfrastructureNamespace = "Becas.Infrastructure";

    [Fact]
    public void Dominio_NoDebeTenerDependenciaHacia_Aplicacion()
    {
        var result = Types.InAssembly(typeof(ProgramaDeBeca).Assembly)
            .ShouldNot()
            .HaveDependencyOn(ApplicationNamespace)
            .GetResult();

        result.IsSuccessful.Should().BeTrue("El Dominio no debe referenciar ni depender de la Capa de Aplicación.");
    }

    [Fact]
    public void Dominio_NoDebeTenerDependenciaHacia_Infraestructura()
    {
        var result = Types.InAssembly(typeof(ProgramaDeBeca).Assembly)
            .ShouldNot()
            .HaveDependencyOn(InfrastructureNamespace)
            .GetResult();

        result.IsSuccessful.Should().BeTrue("El Dominio no debe referenciar ni depender de Infraestructura.");
    }

    [Fact]
    public void Aplicacion_NoDebeTenerDependenciaHacia_Infraestructura()
    {
        var result = Types.InAssembly(typeof(RegistrarProgramaCommand).Assembly)
            .ShouldNot()
            .HaveDependencyOn(InfrastructureNamespace)
            .GetResult();

        result.IsSuccessful.Should().BeTrue("La Capa de Aplicación no debe depender de Infraestructura.");
    }
}
