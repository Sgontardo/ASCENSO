using System.Reflection;
using Ascenso.Postulaciones.Api.Http;
using Ascenso.Postulaciones.Application.Abstracciones;
using Ascenso.Postulaciones.Domain.Comun;
using Ascenso.Postulaciones.Infrastructure.Persistencia;
using NetArchTest.Rules;

namespace Ascenso.Postulaciones.ArchitectureTests;

public sealed class DependenciasEntreCapasTests
{
    private static readonly Assembly DomainAssembly = typeof(RaizDeAgregado<>).Assembly;
    private static readonly Assembly ApplicationAssembly = typeof(IUnidadDeTrabajo).Assembly;
    private static readonly Assembly InfrastructureAssembly = typeof(PostulacionesDbContext).Assembly;
    private static readonly Assembly ApiAssembly = typeof(ResultadoHttp).Assembly;

    [Fact]
    public void Dominio_no_debe_depender_de_capas_superiores_ni_de_infraestructura()
    {
        var resultado = Types.InAssembly(DomainAssembly)
            .ShouldNot()
            .HaveDependencyOnAny(
                "Ascenso.Postulaciones.Application",
                "Ascenso.Postulaciones.Infrastructure",
                "Ascenso.Postulaciones.Api",
                "Microsoft.EntityFrameworkCore",
                "MediatR",
                "Microsoft.AspNetCore")
            .GetResult();

        resultado.IsSuccessful.Should().BeTrue(
            string.Join(", ", resultado.FailingTypeNames ?? Array.Empty<string>()));
    }

    [Fact]
    public void Aplicacion_no_debe_depender_de_infraestructura_ni_api()
    {
        var resultado = Types.InAssembly(ApplicationAssembly)
            .ShouldNot()
            .HaveDependencyOnAny(
                "Ascenso.Postulaciones.Infrastructure",
                "Ascenso.Postulaciones.Api",
                "Microsoft.EntityFrameworkCore")
            .GetResult();

        resultado.IsSuccessful.Should().BeTrue(
            string.Join(", ", resultado.FailingTypeNames ?? Array.Empty<string>()));
    }

    [Fact]
    public void Infraestructura_no_debe_depender_de_api()
    {
        var resultado = Types.InAssembly(InfrastructureAssembly)
            .ShouldNot()
            .HaveDependencyOn("Ascenso.Postulaciones.Api")
            .GetResult();

        resultado.IsSuccessful.Should().BeTrue(
            string.Join(", ", resultado.FailingTypeNames ?? Array.Empty<string>()));
    }

    [Fact]
    public void Controladores_solo_deben_usar_MediatR_y_no_infraestructura()
    {
        var resultado = Types.InAssembly(ApiAssembly)
            .That()
            .ResideInNamespace("Ascenso.Postulaciones.Api.Controllers")
            .ShouldNot()
            .HaveDependencyOnAny(
                "Ascenso.Postulaciones.Infrastructure",
                "Microsoft.EntityFrameworkCore")
            .GetResult();

        resultado.IsSuccessful.Should().BeTrue(
            string.Join(", ", resultado.FailingTypeNames ?? Array.Empty<string>()));
    }

    [Fact]
    public void Eventos_de_dominio_no_deben_incluir_DatosSocioeconomicos()
    {
        var tiposEventos = DomainAssembly.GetTypes()
            .Where(t => typeof(IEventoDeDominio).IsAssignableFrom(t) && !t.IsInterface && !t.IsAbstract);

        foreach (var tipo in tiposEventos)
        {
            var propiedades = tipo.GetProperties(BindingFlags.Public | BindingFlags.Instance);
            propiedades.Should().NotContain(p =>
                p.PropertyType.Name.Contains("DatosSocioeconomicos", StringComparison.OrdinalIgnoreCase) ||
                p.Name.Contains("Ingreso", StringComparison.OrdinalIgnoreCase) ||
                p.Name.Contains("Integrantes", StringComparison.OrdinalIgnoreCase),
                $"el evento {tipo.Name} no debe exponer datos socioeconómicos (RD-103 / RD-104)");
        }
    }
}
