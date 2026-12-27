using Ascenso.Postulaciones.Domain.Postulaciones;

namespace Ascenso.Postulaciones.Domain.Tests.Postulaciones;

public sealed class RevisionDocumentalTests
{
    [Fact]
    public void CrearMotivo_EspaciosYLongitud_RecortaYValidaLimite()
    {
        Assert.Equal("Falta el sello", MotivoRechazo.Crear("  Falta el sello  ").Valor.Valor);
        Assert.Equal("Documento.MotivoObligatorio", MotivoRechazo.Crear("   ").Error.Codigo);
        Assert.True(MotivoRechazo.Crear(new string('a', 500)).EsExitoso);
        Assert.Equal("Documento.MotivoDemasiadoLargo", MotivoRechazo.Crear(new string('a', 501)).Error.Codigo);
    }

    [Fact]
    public void Revisar_VersionCargadaVigenteAntesDelCierre_PermiteDecision()
    {
        var limite = new DateTimeOffset(2038, 3, 1, 12, 0, 0, TimeSpan.Zero);
        Assert.True(RevisionDocumental.ValidarPlazo(EstadoPostulacion.EnVerificacion, limite, limite.AddTicks(-1)).EsExitoso);
        Assert.Equal("Verificacion.PlazoVencido", RevisionDocumental.ValidarPlazo(EstadoPostulacion.EnVerificacion, limite, limite).Error.Codigo);
        Assert.Equal("Postulacion.NoEnVerificacion", RevisionDocumental.ValidarPlazo(EstadoPostulacion.Recibida, limite, limite.AddHours(-1)).Error.Codigo);
        Assert.Equal("Documento.VersionDesactualizada", RevisionDocumental.ValidarVersion(1, 2, EstadoDocumento.Cargado).Error.Codigo);
        Assert.Equal("Documento.YaDecidido", RevisionDocumental.ValidarVersion(2, 2, EstadoDocumento.Aprobado).Error.Codigo);
    }
}
