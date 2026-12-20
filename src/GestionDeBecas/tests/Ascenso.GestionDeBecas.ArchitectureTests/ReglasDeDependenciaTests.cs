using System.Reflection;
using NetArchTest.Rules;

namespace Ascenso.GestionDeBecas.ArchitectureTests;

/// <summary>Regla de dependencia hexagonal: Api → Application → Domain ← Infrastructure (docs/ddd/area-5/14).</summary>
public class ReglasDeDependenciaTests
{
    private static readonly Assembly Domain = typeof(Domain.ReferenciaDeEnsamblado).Assembly;
    private static readonly Assembly Application = typeof(Application.ReferenciaDeEnsamblado).Assembly;

    [Fact]
    public void Hu55_solo_la_aplicacion_local_de_la_decision_abre_transaccion()
    {
        var transaccional = Application.GetType("Ascenso.GestionDeBecas.Application.Abstracciones.IComandoTransaccional", true)!;
        foreach (var nombre in new[] { "ConfirmarConsecuencia", "AjustarConsecuencia", "DescartarConsecuencia",
            "SolicitarOtpDeConsecuencia", "IncumplimientosPorDecidir", "AplicarConsecuencia" })
        {
            var tipo = Application.GetType($"Ascenso.GestionDeBecas.Application.Seguimiento.{nombre}", true)!;
            transaccional.IsAssignableFrom(tipo).Should().Be(nombre == "AplicarConsecuencia");
        }
    }

    private const string NsApplication = "Ascenso.GestionDeBecas.Application";
    private const string NsInfrastructure = "Ascenso.GestionDeBecas.Infrastructure";
    private const string NsApi = "Ascenso.GestionDeBecas.Api";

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
                "FluentValidation",
                "Microsoft.AspNetCore",
                "Npgsql",
                "Hangfire",
                "System.Net.Mail")
            .GetResult();

        resultado.IsSuccessful.Should().BeTrue(Fallos(resultado));
    }

    [Fact]
    public void Domain_no_referencia_ensamblados_de_infraestructura()
    {
        var referencias = Domain.GetReferencedAssemblies().Select(a => a.Name ?? string.Empty).ToList();

        referencias.Should().NotContain(n =>
            n.StartsWith("Ascenso.GestionDeBecas.Application") ||
            n.StartsWith("Ascenso.GestionDeBecas.Infrastructure") ||
            n.StartsWith("Ascenso.GestionDeBecas.Api") ||
            n.StartsWith("Microsoft.EntityFrameworkCore") ||
            n.StartsWith("MediatR") ||
            n.StartsWith("Microsoft.AspNetCore"));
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

    [Fact]
    public void Application_no_depende_de_EF_Core_ni_ASP_NET()
    {
        var resultado = Types.InAssembly(Application)
            .ShouldNot()
            .HaveDependencyOnAny("Microsoft.EntityFrameworkCore", "Microsoft.AspNetCore", "Npgsql", "Hangfire")
            .GetResult();

        resultado.IsSuccessful.Should().BeTrue(Fallos(resultado));
    }

    [Fact]
    public void Dominio_y_aplicacion_desconocen_Firebase()
    {
        foreach (var capa in new[] { Domain, Application })
            capa.GetReferencedAssemblies().Should().NotContain(x => x.Name!.StartsWith("Google."));
    }

    private static string Fallos(TestResult r) =>
        r.FailingTypeNames is null ? "" : "Tipos que violan la regla: " + string.Join(", ", r.FailingTypeNames);
}
