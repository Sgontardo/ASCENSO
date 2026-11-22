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
    public void HU27_TodoRequestDeAplicacion_DeclaraSuTipoDeUsuario()
    {
        // Seguro por defecto (design HU-27, decisión 5): un request sin atributo nunca se ejecuta.
        var sinAtributo = typeof(RegistrarProgramaCommand).Assembly.GetTypes()
            .Where(t => t is { IsClass: true, IsAbstract: false })
            .Where(t => t.GetInterfaces().Any(i => i == typeof(MediatR.IRequest) ||
                (i.IsGenericType && i.GetGenericTypeDefinition() == typeof(MediatR.IRequest<>))))
            .Where(t => !System.Reflection.CustomAttributeExtensions
                .IsDefined(t, typeof(Becas.Application.Autorizacion.RequiereTipoDeUsuarioAttribute), inherit: true))
            .Select(t => t.FullName)
            .ToList();

        sinAtributo.Should().BeEmpty("todo comando y consulta debe declarar [RequiereTipoDeUsuario]");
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
