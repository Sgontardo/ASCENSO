using Ascenso.Reporteria.Domain.Comun;
using Ascenso.Reporteria.Domain.Exportaciones;

namespace Ascenso.Reporteria.Domain.Tests.Exportaciones;

public class ExportacionParaAuditoriaTests
{
    private static readonly DateTimeOffset Ahora = new(2026, 12, 7, 12, 0, 0, TimeSpan.Zero);
    private static readonly UsuarioId Administrador = UsuarioId.Nuevo();

    private static ExportacionParaAuditoria Solicitada() => ExportacionParaAuditoria.Solicitar(
        FiltrosDeAuditoria.PorPeriodo(null, "2026-2", new DateOnly(2026, 7, 1), new DateOnly(2026, 12, 31)).Valor,
        Administrador, "AdministradorFinanciero", Ahora);

    private static ManifiestoDeAuditoria Manifiesto(params DocumentoFaltante[] faltantes) => new(20, 3, 25, faltantes, 2048);

    [Fact]
    public void Solicitar_QuedaEnColaYRegistraLaSolicitud()
    {
        var exportacion = Solicitada();

        exportacion.Estado.Should().Be(EstadoDeExportacion.Solicitada);
        exportacion.EventosPendientes.Should().ContainSingle().Which.Should().BeOfType<ExportacionParaAuditoriaSolicitada>()
            .Which.Periodo.Should().Be("2026-2");
    }

    [Theory]
    [InlineData(2026, 3, 1, 2026, 2, 1)]
    public void Solicitar_RangoInvertido_SeRechaza(int a1, int m1, int d1, int a2, int m2, int d2) =>
        FiltrosDeAuditoria.PorRango(null, new DateOnly(a1, m1, d1), new DateOnly(a2, m2, d2)).Error
            .Should().Be(ExportacionErrors.RangoInvalido);

    [Fact]
    public void Completar_ConFaltantes_GeneraIgualYRegistraCadaFaltante()
    {
        var exportacion = Solicitada();
        exportacion.LimpiarEventos();

        exportacion.Completar(Manifiesto(new DocumentoFaltante("ComprobanteDeDesembolso", "abc", "no se encontró")), Ahora,
            ExportacionParaAuditoria.VigenciaPorDefecto).EsExito.Should().BeTrue();

        exportacion.Estado.Should().Be(EstadoDeExportacion.Generada);
        exportacion.Faltantes.Should().ContainSingle();
        exportacion.EventosPendientes.Select(e => e.GetType().Name).Should()
            .Equal(nameof(DocumentoFaltanteEnExportacion), nameof(ExportacionParaAuditoriaGenerada));
        exportacion.EventosPendientes.OfType<ExportacionParaAuditoriaGenerada>().Single().DocumentosFaltantes.Should().Be(1);
    }

    [Fact]
    public void FA_4_ElEnlaceSirveSieteDiasYAlOctavoVence()
    {
        var exportacion = Solicitada();
        exportacion.Completar(Manifiesto(), Ahora, ExportacionParaAuditoria.VigenciaPorDefecto);

        exportacion.EnlaceVigente(Ahora.AddDays(7).AddMinutes(-1)).Should().BeTrue();
        exportacion.EnlaceVigente(Ahora.AddDays(8)).Should().BeFalse();
    }

    [Fact]
    public void FA_4_RegenerarCreaOtraConLosMismosFiltros()
    {
        var vieja = Solicitada();
        vieja.Completar(Manifiesto(), Ahora, ExportacionParaAuditoria.VigenciaPorDefecto);

        var nueva = vieja.Regenerar(Administrador, "AdministradorFinanciero", Ahora.AddDays(8)).Valor;

        nueva.Id.Should().NotBe(vieja.Id);
        nueva.Filtros.Should().Be(vieja.Filtros);
        nueva.RegeneradaDe.Should().Be(vieja.Id);
        vieja.Estado.Should().Be(EstadoDeExportacion.Generada);
    }

    [Fact]
    public void Regenerar_MientrasElEnlaceSigueVigenteOParaOtraPersona_SeRechaza()
    {
        var exportacion = Solicitada();
        exportacion.Completar(Manifiesto(), Ahora, ExportacionParaAuditoria.VigenciaPorDefecto);

        exportacion.Regenerar(Administrador, "AdministradorFinanciero", Ahora.AddDays(1)).Error.Should().Be(ExportacionErrors.TodaviaVigente);
        exportacion.Regenerar(UsuarioId.Nuevo(), "Direccion", Ahora.AddDays(9)).Error.Should().Be(ExportacionErrors.NoEncontrada);
    }

    [Fact]
    public void CA_72_3_SinDatosNoHayArchivoYQuedaElMotivo()
    {
        var exportacion = Solicitada();

        exportacion.MarcarSinDatos(Ahora);

        exportacion.Estado.Should().Be(EstadoDeExportacion.SinDatos);
        exportacion.Motivo.Should().Be("No existen registros para los filtros seleccionados");
        exportacion.EnlaceVigente(Ahora).Should().BeFalse();
        exportacion.Completar(Manifiesto(), Ahora, TimeSpan.FromDays(7)).Error.Should().Be(ExportacionErrors.YaTerminada);
    }
}
