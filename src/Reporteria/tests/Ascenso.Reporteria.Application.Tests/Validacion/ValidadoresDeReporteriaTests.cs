using Ascenso.Reporteria.Application.Bitacora;
using Ascenso.Reporteria.Application.Comportamientos;
using Ascenso.Reporteria.Application.Consentimientos;
using Ascenso.Reporteria.Application.Exportaciones;
using Ascenso.Reporteria.Application.Impacto;
using Ascenso.Reporteria.Application.Indicadores;
using Ascenso.Reporteria.Application.Institucional;
using Ascenso.Reporteria.Domain.Comun;
using FluentValidation;
using MediatR;

namespace Ascenso.Reporteria.Application.Tests.Validacion;

/// <summary>
/// Auditoría al 100 % (§6, validación de entrada desigual): validadores de forma de Reportería. Cada regla conserva el
/// código Validacion.* que el servicio ya devolvía.
/// </summary>
public sealed class ValidadoresDeReporteriaTests
{
    private static readonly DateOnly Hoy = new(2026, 12, 22);

    [Fact]
    public void BuscarEnBitacora_RangoInvertido_DevuelveRangoInvalido()
    {
        var resultado = new ValidadorDeBusquedaEnBitacora()
            .Validate(new BuscarEnBitacora(new FiltrosDeBitacora(Desde: Hoy, Hasta: Hoy.AddDays(-1))));

        resultado.Errors.Should().ContainSingle(e => e.ErrorCode == ConsultaErrors.RangoInvalido.Codigo);
    }

    [Fact]
    public void BuscarEnBitacora_SinFiltros_EsValida()
    {
        new ValidadorDeBusquedaEnBitacora().Validate(new BuscarEnBitacora(new FiltrosDeBitacora())).IsValid.Should().BeTrue();
    }

    [Theory]
    [InlineData("xlsx")]
    [InlineData(null)]
    public void ExportarBitacora_FormatoDesconocido_DevuelveFormatoInvalido(string? formato)
    {
        var resultado = new ValidadorDeExportacionDeBitacora().Validate(new ExportarBitacora(new FiltrosDeBitacora(), formato));

        resultado.Errors.Should().ContainSingle(e => e.ErrorCode == ConsultaErrors.FormatoInvalido.Codigo);
    }

    [Theory]
    [InlineData("csv")]
    [InlineData(" PDF ")]
    public void ExportarBitacora_CsvOPdf_EsValida(string formato)
    {
        new ValidadorDeExportacionDeBitacora().Validate(new ExportarBitacora(new FiltrosDeBitacora(), formato)).IsValid.Should().BeTrue();
    }

    [Fact]
    public void ConsultarLineaDeTiempo_BecaVacia_DevuelveBecaIdInvalido()
    {
        new ValidadorDeLineaDeTiempo().Validate(new ConsultarLineaDeTiempoDeBeca(Guid.Empty))
            .Errors.Should().ContainSingle(e => e.ErrorCode == ConsultaDeLineaDeTiempoDeBecaHandler.BecaIdInvalido.Codigo);
    }

    [Fact]
    public void OtorgarConsentimiento_SinBecaNiDatos_DevuelveDosErrores()
    {
        new ValidadorDeOtorgamiento().Validate(new OtorgarConsentimiento(Guid.Empty, null!, null)).Errors.Should().HaveCount(2);
    }

    [Theory]
    [InlineData("2026-2", true, true)]
    [InlineData(null, false, false)]
    [InlineData(null, true, false)]
    public void SolicitarExportacionParaAuditoria_FiltrosMalFormados_DevuelveFiltrosInvalidos(string? periodo, bool conDesde, bool conHasta)
    {
        var solicitud = new SolicitudDeAuditoria(null, periodo, conDesde ? Hoy : null, conHasta ? Hoy : null);

        new ValidadorDeSolicitudDeAuditoria().Validate(new SolicitarExportacionParaAuditoria(solicitud))
            .Errors.Should().ContainSingle(e => e.ErrorCode == "Validacion.FiltrosDeAuditoriaInvalidos");
    }

    [Fact]
    public void EstimarPaqueteDeAuditoria_SoloPeriodo_EsValida()
    {
        new ValidadorDeEstimacionDeAuditoria().Validate(new EstimarPaqueteDeAuditoria(new SolicitudDeAuditoria(null, "2026-2", null, null)))
            .IsValid.Should().BeTrue();
    }

    [Fact]
    public void GenerarReporteDeImpacto_SinDonanteNiPeriodo_DevuelveAmbosCodigos()
    {
        var errores = new ValidadorDeGeneracionDeImpacto().Validate(new GenerarReporteDeImpacto(Guid.Empty, null, " ")).Errors;

        errores.Select(e => e.ErrorCode).Should().BeEquivalentTo("Validacion.DonanteRequerido", "Validacion.PeriodoRequerido");
    }

    [Fact]
    public void ProgramarReporteDeImpacto_SinDonante_DevuelveDonanteRequerido()
    {
        new ValidadorDeProgramacionDeImpacto().Validate(new ProgramarReporteDeImpacto(Guid.Empty, null))
            .Errors.Should().ContainSingle(e => e.ErrorCode == "Validacion.DonanteRequerido");
    }

    [Fact]
    public void ConsultarPanel_ProgramaVacio_DevuelveFiltrosInvalidos()
    {
        new ValidadorDelPanel().Validate(new ConsultarPanelDeIndicadores(new ConsultaDelPanel(null, Guid.Empty, null)))
            .Errors.Should().ContainSingle(e => e.ErrorCode == PanelErrors.FiltrosInvalidos.Codigo);
    }

    [Theory]
    [InlineData("felicidad", false)]
    [InlineData("becarios-en-riesgo", true)]
    [InlineData("TasaDeAprobacion", true)]
    public void VerDetalleDeIndicador_Indicador_ValidaSoloLosConocidos(string indicador, bool valido)
    {
        new ValidadorDelDetalleDeIndicador().Validate(new VerDetalleDeIndicador(indicador, new ConsultaDelPanel(null, null, null)))
            .IsValid.Should().Be(valido);
    }

    [Fact]
    public void ConsultarConsolidado_AgrupacionDesconocida_DevuelveFiltrosInvalidos()
    {
        var consulta = new ConsultaDelConsolidado(null, null, null, null, "planeta");

        new ValidadorDelConsolidado().Validate(new ConsultarConsolidadoInstitucional(consulta))
            .Errors.Should().ContainSingle(e => e.ErrorCode == "Validacion.FiltrosInstitucionales");
    }

    [Fact]
    public void ExportarConsolidado_FormatoDesconocido_DevuelveFormatoDeReporte()
    {
        var consulta = new ConsultaDelConsolidado(null, null, null, null, null);

        new ValidadorDeExportacionDelConsolidado().Validate(new ExportarConsolidadoInstitucional(consulta, "docx"))
            .Errors.Should().ContainSingle(e => e.ErrorCode == "Validacion.FormatoDeReporte");
    }

    [Fact]
    public async Task ValidacionBehavior_ValidadorConCodigoPropio_ConservaElCodigo()
    {
        var behavior = new ValidacionBehavior<ExportarBitacora, Result<ArchivoExportado>>(
            new IValidator<ExportarBitacora>[] { new ValidadorDeExportacionDeBitacora() });

        var resultado = await behavior.Handle(new ExportarBitacora(new FiltrosDeBitacora(), "xlsx"),
            () => throw new InvalidOperationException("No debe llegar al handler."), CancellationToken.None);

        resultado.Error.Codigo.Should().Be(ConsultaErrors.FormatoInvalido.Codigo);
    }

    [Fact]
    public async Task ValidacionBehavior_ValidadorSinCodigo_UsaValidacionDatos()
    {
        var behavior = new ValidacionBehavior<RetirarConsentimiento, Result<PrivacidadDeLaBecaDto>>(
            new IValidator<RetirarConsentimiento>[] { new ValidadorDeRetiro() });

        var resultado = await behavior.Handle(new RetirarConsentimiento(Guid.Empty),
            () => throw new InvalidOperationException("No debe llegar al handler."), CancellationToken.None);

        resultado.Error.Codigo.Should().Be("Validacion.Datos");
    }
}
