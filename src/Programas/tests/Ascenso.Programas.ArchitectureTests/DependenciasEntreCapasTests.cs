using System.Reflection;
using Ascenso.Programas.Application.Autorizacion;
using Ascenso.Programas.Application.Programas.Registrar;
using Ascenso.Programas.Domain.Programas;
using Ascenso.Programas.Infrastructure.Persistence;
using NetArchTest.Rules;

namespace Ascenso.Programas.ArchitectureTests;

/// <summary>
/// Reglas de arquitectura del microservicio de Programas (Hexagonal; plan de microservicios criterio 8;
/// cambio técnico tarea 3.2). Dirección de dependencias: Dominio ← Aplicación ← Infraestructura ← API.
/// </summary>
public class DependenciasEntreCapasTests
{
    private const string Aplicacion = "Ascenso.Programas.Application";
    private const string Infraestructura = "Ascenso.Programas.Infrastructure";
    private const string Api = "Ascenso.Programas.Api";

    private static readonly Assembly Dominio = typeof(ProgramaDeBeca).Assembly;
    private static readonly Assembly CapaDeAplicacion = typeof(RegistrarProgramaCommand).Assembly;
    private static readonly Assembly CapaDeInfraestructura = typeof(BecasDbContext).Assembly;
    private static readonly Assembly CapaDeApi = typeof(Program).Assembly;

    private static void SinDependencia(Assembly ensamblado, string[] prohibidos, string motivo)
    {
        var resultado = Types.InAssembly(ensamblado).ShouldNot().HaveDependencyOnAny(prohibidos).GetResult();
        resultado.IsSuccessful.Should().BeTrue("{0}. Tipos que fallan: {1}", motivo,
            string.Join(", ", resultado.FailingTypeNames ?? []));
    }

    [Fact]
    public void Dominio_NoDependeDeAplicacionInfraestructuraNiApi()
        => SinDependencia(Dominio, [Aplicacion, Infraestructura, Api], "el Dominio no conoce las otras capas");

    [Fact]
    public void Dominio_NoDependeDeLibreriasExternas()
        => SinDependencia(Dominio,
            ["Microsoft.EntityFrameworkCore", "MediatR", "Microsoft.AspNetCore", "Npgsql", "FluentValidation", "Hangfire"],
            "el Dominio no depende de EF Core, MediatR, ASP.NET ni otras librerías de infraestructura");

    [Fact]
    public void Aplicacion_NoDependeDeInfraestructuraNiApi()
        => SinDependencia(CapaDeAplicacion, [Infraestructura, Api], "la Aplicación solo conoce puertos");

    [Fact]
    public void Infraestructura_NoDependeDeLaApi()
        => SinDependencia(CapaDeInfraestructura, [Api], "la Infraestructura no conoce los controladores");

    [Fact]
    public void NingunaCapa_ReferenciaOtrasAreas()
    {
        string[] otrasAreas = ["Ascenso.Evaluacion", "Ascenso.Postulaciones", "Ascenso.Desembolsos",
            "Ascenso.Seguimiento", "Ascenso.Comunicaciones", "Ascenso.Identidad"];

        foreach (var capa in new[] { Dominio, CapaDeAplicacion, CapaDeInfraestructura, CapaDeApi })
            SinDependencia(capa, otrasAreas, $"{capa.GetName().Name} no referencia código de otra área (se integra por HTTP y eventos)");
    }

    [Fact]
    public void HU27_TodoRequestDeAplicacion_DeclaraSuTipoDeUsuario()
    {
        // Seguro por defecto (design HU-27, decisión 5): un request sin atributo nunca se ejecuta.
        var sinAtributo = CapaDeAplicacion.GetTypes()
            .Where(t => t is { IsClass: true, IsAbstract: false })
            .Where(t => t.GetInterfaces().Any(i => i == typeof(MediatR.IRequest) ||
                (i.IsGenericType && i.GetGenericTypeDefinition() == typeof(MediatR.IRequest<>))))
            .Where(t => !t.IsDefined(typeof(RequiereTipoDeUsuarioAttribute), inherit: true))
            .Select(t => t.FullName)
            .ToList();

        sinAtributo.Should().BeEmpty("todo comando y consulta debe declarar [RequiereTipoDeUsuario]");
    }
}
