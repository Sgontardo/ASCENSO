using Ascenso.GestionDeBecas.Domain.Seguimiento;
using Ascenso.GestionDeBecas.Domain.Comun;
using Xunit;

public class CertificacionTests
{
    [Theory]
    [InlineData(8.4, 10, false)]
    [InlineData(16.8, 20, false)]
    [InlineData(15, 20, true)]
    public void Prevalece_y_compara_normalizado(decimal nota, decimal escala, bool diferencia)
    {
        var id = Guid.NewGuid();
        var d = ContextoDeDecision.Crear(id, "Universidad", DateTimeOffset.UtcNow, "Certificación").Valor;
        var datos = new DatosAcademicos(16.8m, 3, 0, "Inscrito", new());
        var previo = new ReporteAcademico(id, 1, "Recibido", datos, new(), false, d.Instante, null, 0, 20);
        var s = new SeguimientoAcademico(id, id, id, "2026-2", default, [previo]);
        var e = new EstatusAcademicoNormalizado(new(1, datos with { Promedio = nota }, escala, "ref"));
        var c = new ConfiguracionAcademica(0, escala, [new("Horas", 1, true)], id);
        s.RecibirReporteCertificado(e, c, d, id, id, id, id);
        s.RecibirReporteCertificado(e, c, d, id, id, id, id);
        Assert.Equal(2, s.Reportes.Count);
        Assert.Equal(diferencia, s.Discrepancia);
        Assert.Equal(diferencia ? 15m : 16.8m, s.Vigente!.Datos.Promedio);
        s.Evaluar(c with { Condiciones = [new("Nota",1,true,true,15)] }, id,id,id,d.Instante);
        Assert.Empty(s.Evaluaciones);
        Assert.Equal("Pendiente", s.Vigente.Estado);
        Assert.Equal("Reemplazado", s.Reportes[0].Estado);
        var completar = new DatosAcademicos(null, null, null, null, new() { { "Horas", "4" } });
        Assert.False(s.Recibir(completar, c, new(), s.Vigente.Id, e.Original, default, d, id, id, id).EsFallo);
        Assert.Equal("Recibido", s.Vigente!.Estado);
        Assert.Equal(e.Nota, s.Vigente.Datos.Promedio);
        Assert.Equal("Universidad", s.Vigente.Origen);
        Assert.Equal(escala, s.Vigente.Certificacion!.EscalaMaxima);
    }

    [Theory]
    [InlineData(-1)]
    [InlineData(11)]
    public void Rechaza_fuera_de_rango(decimal nota) =>
        Assert.False(new EstatusAcademicoNormalizado(new(1, new(nota, 1, 0, "Inscrito", new()), 10, "ref")).Valido);
}
