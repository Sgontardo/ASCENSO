using Ascenso.Comunicaciones.Application.Comportamientos;
using Ascenso.Comunicaciones.Application.Consultas;
using Ascenso.Comunicaciones.Application.Notificaciones;
using Ascenso.Comunicaciones.Application.Recordatorios;
using Ascenso.Comunicaciones.Domain.Comun;
using Ascenso.Comunicaciones.Domain.Consultas;
using FluentValidation;

namespace Ascenso.Comunicaciones.Application.Tests.Validacion;

/// <summary>
/// Auditoría al 100 % (§6, validación de entrada desigual): validadores de forma de Comunicaciones (HU-62, HU-65, HU-66).
/// Cada regla responde con el código y el mensaje del error del dominio.
/// </summary>
public sealed class ValidadoresDeComunicacionesTests
{
    private static AbrirConsulta Apertura(string? tipo = "Postulacion", string? asunto = "Sobre mis documentos", string? texto = "Hola") =>
        new(tipo, Guid.NewGuid(), asunto, texto, null, null);

    [Fact]
    public void AbrirConsulta_DatosCompletos_EsValida()
    {
        new ValidadorDeApertura().Validate(Apertura()).IsValid.Should().BeTrue();
    }

    [Theory]
    [InlineData("Programa")]
    [InlineData(null)]
    public void AbrirConsulta_TipoDeExpedienteDesconocido_DevuelveTipoDeExpedienteInvalido(string? tipo)
    {
        new ValidadorDeApertura().Validate(Apertura(tipo: tipo))
            .Errors.Should().ContainSingle(e => e.ErrorCode == ConsultasErrors.TipoDeExpedienteInvalido.Codigo);
    }

    [Theory]
    [InlineData("ab")]
    [InlineData("   ")]
    public void AbrirConsulta_AsuntoFueraDeRango_DevuelveAsuntoInvalido(string asunto)
    {
        new ValidadorDeApertura().Validate(Apertura(asunto: asunto))
            .Errors.Should().ContainSingle(e => e.ErrorCode == ConsultasErrors.AsuntoInvalido.Codigo);
    }

    [Fact]
    public void AbrirConsulta_AsuntoDeMasDe120_DevuelveAsuntoInvalido()
    {
        new ValidadorDeApertura().Validate(Apertura(asunto: new string('a', Consulta.LongitudMaximaDelAsunto + 1)))
            .Errors.Should().ContainSingle(e => e.ErrorCode == ConsultasErrors.AsuntoInvalido.Codigo);
    }

    [Fact]
    public void EscribirEnConsulta_TextoVacio_DevuelveMensajeVacio()
    {
        new ValidadorDeMensajeDelSolicitante().Validate(new EscribirEnConsulta(Guid.NewGuid(), "  ", null, null))
            .Errors.Should().ContainSingle(e => e.ErrorCode == ConsultasErrors.MensajeVacio.Codigo);
    }

    [Fact]
    public void ResponderConsulta_TextoDemasiadoLargo_DevuelveMensajeMuyLargo()
    {
        var texto = new string('x', MensajeDeConsulta.LongitudMaxima + 1);

        new ValidadorDeRespuesta().Validate(new ResponderConsulta(Guid.NewGuid(), texto, null, null))
            .Errors.Should().ContainSingle(e => e.ErrorCode == ConsultasErrors.MensajeMuyLargo.Codigo);
    }

    [Fact]
    public void DerivarConsulta_RolDistintoDelFinanciero_DevuelveDerivacionInvalida()
    {
        new ValidadorDeDerivacion().Validate(new DerivarConsulta(Guid.NewGuid(), "Direccion"))
            .Errors.Should().ContainSingle(e => e.ErrorCode == ConsultasErrors.DerivacionInvalida.Codigo);
    }

    [Theory]
    [InlineData(0, 20)]
    [InlineData(1, 0)]
    [InlineData(1, 101)]
    public void ObtenerMisNotificaciones_PaginacionFueraDeRango_EsInvalida(int pagina, int tamano)
    {
        new ValidadorDeMisNotificaciones().Validate(new ObtenerMisNotificaciones(pagina, tamano)).IsValid.Should().BeFalse();
    }

    [Theory]
    [InlineData(0)]
    [InlineData(31)]
    public void CambiarDiasSinRespuesta_FueraDeRango_DevuelveDiasSinRespuesta(int dias)
    {
        new ValidadorDeDiasSinRespuesta().Validate(new CambiarDiasSinRespuestaDelPrograma(Guid.NewGuid(), dias))
            .Errors.Should().ContainSingle(e => e.ErrorCode == "Validacion.DiasSinRespuesta");
    }

    [Fact]
    public void CambiarAntelacionesDelComite_SinHoras_EsInvalida()
    {
        new ValidadorDeCambioDeAntelacionesDelComite().Validate(new CambiarAntelacionesDelComite(Guid.NewGuid(), null))
            .IsValid.Should().BeFalse();
    }

    [Fact]
    public async Task ValidacionBehavior_AsuntoInvalido_ConservaElCodigoDelDominio()
    {
        var behavior = new ValidacionBehavior<AbrirConsulta, Result<ConsultaDto>>(new IValidator<AbrirConsulta>[] { new ValidadorDeApertura() });

        var resultado = await behavior.Handle(Apertura(asunto: "x"),
            () => throw new InvalidOperationException("No debe llegar al handler."), CancellationToken.None);

        resultado.Error.Codigo.Should().Be(ConsultasErrors.AsuntoInvalido.Codigo);
    }
}
