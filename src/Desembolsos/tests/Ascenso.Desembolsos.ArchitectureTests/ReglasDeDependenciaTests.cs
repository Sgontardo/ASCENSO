using System.Reflection;
using NetArchTest.Rules;

namespace Ascenso.Desembolsos.ArchitectureTests;

public class ReglasDeDependenciaTests
{
    private static readonly Assembly Domain = typeof(Domain.AssemblyReference).Assembly;
    private static readonly Assembly Application = typeof(Application.AssemblyReference).Assembly;

    private const string NsApplication = "Ascenso.Desembolsos.Application";
    private const string NsInfrastructure = "Ascenso.Desembolsos.Infrastructure";
    private const string NsApi = "Ascenso.Desembolsos.Api";

    [Fact]
    public void Los_assemblies_a_validar_contienen_tipos()
    {
        Types.InAssembly(Domain).GetTypes().Should().NotBeEmpty();
        Types.InAssembly(Application).GetTypes().Should().NotBeEmpty();
    }

    [Fact]
    public void Domain_no_depende_de_otras_capas_del_servicio()
    {
        var resultado = Types.InAssembly(Domain)
            .ShouldNot()
            .HaveDependencyOnAny(NsApplication, NsInfrastructure, NsApi)
            .GetResult();

        resultado.IsSuccessful.Should().BeTrue(Fallos(resultado));
    }

    [Fact]
    public void Domain_no_depende_de_librerias_de_infraestructura()
    {
        var resultado = Types.InAssembly(Domain)
            .ShouldNot()
            .HaveDependencyOnAny(
                "Microsoft.EntityFrameworkCore",
                "MediatR",
                "Microsoft.AspNetCore",
                "Npgsql",
                "System.Net.Mail")
            .GetResult();

        resultado.IsSuccessful.Should().BeTrue(Fallos(resultado));
    }

    [Fact]
    public void Application_no_depende_de_Infrastructure_ni_Api()
    {
        var resultado = Types.InAssembly(Application)
            .ShouldNot()
            .HaveDependencyOnAny(NsInfrastructure, NsApi)
            .GetResult();

        resultado.IsSuccessful.Should().BeTrue(Fallos(resultado));
    }

    private static string Fallos(TestResult r) =>
        r.FailingTypeNames is null ? "" : "Tipos que violan la regla: " + string.Join(", ", r.FailingTypeNames);
}
