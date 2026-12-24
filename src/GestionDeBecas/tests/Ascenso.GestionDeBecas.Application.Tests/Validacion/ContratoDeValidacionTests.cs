using Ascenso.GestionDeBecas.Application.Abstracciones;
using Ascenso.GestionDeBecas.Application.Behaviors;
using Ascenso.GestionDeBecas.Application.CicloDeVida;
using Ascenso.GestionDeBecas.Application.Renovaciones;
using Ascenso.GestionDeBecas.Application.Seguimiento;
using Ascenso.GestionDeBecas.Domain.Comun;
using FluentValidation;
using Microsoft.Extensions.DependencyInjection;
using NSubstitute;

namespace Ascenso.GestionDeBecas.Application.Tests.Validacion;

public class ContratoDeValidacionTests
{
    [Fact]
    public async Task Identidad_ausente_con_beca_invalida_conserva_la_denegacion_del_handler()
    {
        // Arrange
        var solicitud = new SuspenderBeca(default, default, null, null, null, false);
        var comportamiento = new ValidacionBehavior<SuspenderBeca, Result>([new SuspenderBecaValidator()]);

        // Act
        var respuesta = await comportamiento.Handle(solicitud,
            () => Task.FromResult(Result.Fallo(Error.AccesoDenegado)), default);

        // Assert
        respuesta.Error.Should().Be(Error.AccesoDenegado);
    }

    [Fact]
    public void Sin_persona_el_periodo_no_anticipa_el_error_de_acceso()
    {
        // Arrange
        var usuario = Substitute.For<IUsuarioActual>();
        var validador = new ObtenerFormularioValidator(usuario);

        // Act
        var resultado = validador.Validate(new ObtenerFormulario("", null));

        // Assert
        resultado.IsValid.Should().BeTrue();
    }

    [Fact]
    public void Rechazo_sin_motivo_tiene_prioridad_sobre_identificadores_invalidos()
    {
        // Arrange
        var solicitud = new RechazarRenovacion(default, default, default, " ");
        var validador = new RechazarRenovacionValidator();

        // Act
        var resultado = validador.Validate(solicitud);

        // Assert
        resultado.Errors.Should().ContainSingle().Which.ErrorMessage.Should().Be("El motivo es obligatorio.");
    }

    [Theory]
    [InlineData("2026-1")]
    [InlineData("2026-I")]
    public void Apertura_admite_programa_opcional_y_ambos_formatos(string periodo)
    {
        // Arrange
        var solicitud = new ProcesarPeriodoDeReporteAbierto(Guid.NewGuid(), Guid.NewGuid(),
            periodo, new DateOnly(2026, 3, 10), null);
        var validador = new ProcesarPeriodoDeReporteAbiertoValidator();

        // Act
        var resultado = validador.Validate(solicitud);

        // Assert
        resultado.IsValid.Should().BeTrue();
    }

    [Fact]
    public void El_contenedor_resuelve_cada_validador_una_sola_vez()
    {
        // Arrange
        var servicios = new ServiceCollection();
        servicios.AddSingleton(Substitute.For<IReloj>());
        servicios.AddSingleton(Substitute.For<IUsuarioActual>());
        servicios.AddGestionDeBecasApplication();
        using var proveedor = servicios.BuildServiceProvider();
        using var alcance = proveedor.CreateScope();

        // Act
        var tipos = servicios.Where(s => s.ServiceType.IsGenericType &&
            s.ServiceType.GetGenericTypeDefinition() == typeof(IValidator<>))
            .Select(s => s.ServiceType).Distinct().ToList();

        // Assert
        tipos.Count.Should().BeGreaterThanOrEqualTo(19);
        foreach (var tipo in tipos)
            alcance.ServiceProvider.GetServices(tipo).Should().ContainSingle();
    }
}
