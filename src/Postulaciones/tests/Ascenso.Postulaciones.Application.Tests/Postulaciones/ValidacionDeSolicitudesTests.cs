using Ascenso.Postulaciones.Application.Comportamientos;
using Ascenso.Postulaciones.Application.Documentos;
using Ascenso.Postulaciones.Application.Postulaciones;
using Ascenso.Postulaciones.Domain.Comun;
using Ascenso.Postulaciones.Domain.Postulaciones;
using FluentValidation;

namespace Ascenso.Postulaciones.Application.Tests.Postulaciones;

public sealed class ValidacionDeSolicitudesTests
{
    [Fact]
    public async Task Enviar_IdVacio_RechazaAntesDelHandler()
    {
        var behavior = new ValidacionBehavior<EnviarPostulacionCommand, Result<PostulacionDto>>(
            [new EnviarPostulacionCommandValidator()]);
        var resultado = await behavior.Handle(new(Guid.Empty),
            () => throw new InvalidOperationException("No debe ejecutar el handler"), default);

        resultado.EsFallido.Should().BeTrue();
        resultado.Error.Codigo.Should().Be("Validacion.CamposInvalidos");
    }

    [Fact]
    public async Task Retirar_IdVacio_RechazaAntesDelHandler()
    {
        var behavior = new ValidacionBehavior<RetirarPostulacionCommand, Result<RetiroConfirmado>>(
            [new RetirarPostulacionCommandValidator()]);
        var resultado = await behavior.Handle(new(Guid.Empty, "Recibida", null),
            () => throw new InvalidOperationException("No debe ejecutar el handler"), default);

        resultado.EsFallido.Should().BeTrue();
        resultado.Error.Codigo.Should().Be("Validacion.CamposInvalidos");
    }

    [Fact]
    public async Task Subsanar_SinTipoDeDocumento_RechazaAntesDelHandler()
    {
        var behavior = new ValidacionBehavior<CargarDocumentoCommand, Result<VersionDocumento>>(
            [new CargarDocumentoCommandValidator()]);
        using var flujo = new MemoryStream();
        var resultado = await behavior.Handle(new(Guid.NewGuid(), "", "cuenta", flujo, "archivo.pdf", "application/pdf", true),
            () => throw new InvalidOperationException("No debe ejecutar el handler"), default);

        resultado.EsFallido.Should().BeTrue();
        resultado.Error.Codigo.Should().Be("Validacion.CamposInvalidos");
    }

    [Fact]
    public void Enviar_IdValido_PermiteEvaluarReglasDeNegocio()
    {
        new EnviarPostulacionCommandValidator().Validate(new EnviarPostulacionCommand(Guid.NewGuid()))
            .IsValid.Should().BeTrue();
    }

    [Fact]
    public void Retirar_MotivoOpcional_PermiteEvaluarReglasDeNegocio()
    {
        new RetirarPostulacionCommandValidator().Validate(new RetirarPostulacionCommand(Guid.NewGuid(), "Recibida", null))
            .IsValid.Should().BeTrue();
    }

    [Fact]
    public void Subsanar_DatosPresentes_PermiteEvaluarReglasDeNegocio()
    {
        using var flujo = new MemoryStream("%PDF-"u8.ToArray());
        new CargarDocumentoCommandValidator().Validate(new CargarDocumentoCommand(Guid.NewGuid(), "Identidad", "cuenta", flujo, "archivo.pdf", "application/pdf", true))
            .IsValid.Should().BeTrue();
    }
}
