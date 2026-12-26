using Ascenso.Postulaciones.Domain.Postulaciones;

namespace Ascenso.Postulaciones.Domain.Tests.Postulaciones;

public sealed class DocumentosDeSoporteTests
{
    [Theory]
    [InlineData(EstadoDocumento.Rechazado, false, false, true)]
    [InlineData(EstadoDocumento.Aprobado, true, true, false)]
    [InlineData(EstadoDocumento.Cargado, true, true, false)]
    [InlineData(null, true, true, true)]
    [InlineData(null, true, false, false)]
    [InlineData(null, false, true, false)]
    public void ValidarSubsanacion_RechazoOFaltanteEnReapertura_PermiteCarga(
        EstadoDocumento? vigente, bool obligatorio, bool reabierta, bool permitido)
    {
        var limite = DateTimeOffset.UnixEpoch.AddDays(1);
        Assert.Equal(permitido, PoliticaDeCargaDocumental.ValidarSubsanacion(EstadoPostulacion.EnVerificacion,
            limite, limite.AddSeconds(-1), reabierta, obligatorio, vigente.HasValue, vigente).EsExitoso);
        Assert.Equal("Subsanacion.PlazoVencido", PoliticaDeCargaDocumental.ValidarSubsanacion(
            EstadoPostulacion.EnVerificacion, limite, limite, reabierta, obligatorio, vigente.HasValue, vigente).Error.Codigo);
    }
    [Theory]
    [InlineData("archivo.pdf", "application/pdf", "255044462D")]
    [InlineData("archivo.JPG", "image/jpeg", "FFD8FF00")]
    [InlineData("archivo.png", "image/png", "89504E470D0A1A0A")]
    public async Task ValidarArchivo_FirmasValidas_RestablecePosicion(string nombre, string mime, string firma)
    {
        using var flujo = new MemoryStream(Convert.FromHexString(firma));
        var resultado = await ValidadorArchivo.ValidarAsync(flujo, nombre, mime, 5, default);
        Assert.True(resultado.EsExitoso);
        Assert.Equal(mime, resultado.Valor.TipoMime);
        Assert.Equal(64, resultado.Valor.Sha256.Length);
        Assert.Equal(0, flujo.Position);
    }

    [Theory]
    [InlineData("contenido.docx", "application/pdf", "255044462D")]
    [InlineData("contenido.pdf", "application/pdf", "4D5A0090")]
    [InlineData("contenido.jpg", "image/png", "FFD8FF00")]
    public async Task ValidarArchivo_FirmasOMetadatosContradictorios_Rechaza(string nombre, string mime, string firma)
    {
        using var flujo = new MemoryStream(Convert.FromHexString(firma));
        Assert.Equal("Documento.FormatoNoPermitido", (await ValidadorArchivo.ValidarAsync(flujo, nombre, mime, 5, default)).Error.Codigo);
    }

    [Fact]
    public async Task ValidarArchivo_TamanoLimite_AceptaExactoYRechazaExceso()
    {
        using var justo = new MemoryStream(new byte[1024 * 1024]);
        justo.Write("%PDF-"u8);
        Assert.True((await ValidadorArchivo.ValidarAsync(justo, "archivo.pdf", "application/pdf", 1, default)).EsExitoso);
        using var excedido = new MemoryStream(new byte[1024 * 1024 + 1]);
        Assert.Equal("Documento.TamanoNoPermitido", (await ValidadorArchivo.ValidarAsync(excedido, "archivo.pdf",
            "application/pdf", 1, default)).Error.Codigo);
    }
}
