using System.Reflection;
using Ascenso.Evaluacion.Domain.Comun;
using NetArchTest.Rules;

namespace Ascenso.Evaluacion.ArchitectureTests;

/// <summary>
/// Protege la regla de la arquitectura hexagonal: las dependencias apuntan hacia el dominio
/// (docs/ddd/area-2/17-arquitectura-hexagonal-y-antipatrones.md, Clase 09).
/// </summary>
public class DependenciasEntreCapasTests
{
    private const string Application = "Ascenso.Evaluacion.Application";
    private const string Infrastructure = "Ascenso.Evaluacion.Infrastructure";
    private const string Api = "Ascenso.Evaluacion.Api";

    private static readonly Assembly Dominio = typeof(RaizDeAgregado).Assembly;
    private static readonly Assembly Aplicacion = Assembly.Load(Application);

    [Fact]
    public void Domain_No_Depende_De_Nada_De_Afuera()
    {
        var resultado = Types.InAssembly(Dominio)
            .ShouldNot()
            .HaveDependencyOnAny(
                Application, Infrastructure, Api,
                "Microsoft.EntityFrameworkCore", "Microsoft.AspNetCore", "MediatR", "FluentValidation")
            .GetResult();

        resultado.IsSuccessful.Should().BeTrue(
            "el dominio no debe depender de otras capas ni de librerías externas: {0}",
            string.Join(", ", resultado.FailingTypeNames ?? Array.Empty<string>()));
    }

    [Fact]
    public void Application_No_Depende_De_Infraestructura_Ni_De_Api()
    {
        var resultado = Types.InAssembly(Aplicacion)
            .ShouldNot()
            .HaveDependencyOnAny(Infrastructure, Api, "Microsoft.EntityFrameworkCore", "Microsoft.AspNetCore")
            .GetResult();

        resultado.IsSuccessful.Should().BeTrue(
            "la aplicación solo conoce puertos, no adaptadores: {0}",
            string.Join(", ", resultado.FailingTypeNames ?? Array.Empty<string>()));
    }
}
