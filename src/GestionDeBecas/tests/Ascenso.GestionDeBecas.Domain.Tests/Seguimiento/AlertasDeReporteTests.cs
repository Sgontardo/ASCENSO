using Ascenso.GestionDeBecas.Domain.Seguimiento;
using Ascenso.GestionDeBecas.Domain.CicloDeVida.Becas;
using Xunit;

public class AlertasDeReporteTests
{
    readonly DateOnly fin = new(2026, 6, 30);
    [Theory]
    [InlineData(null, true)]
    [InlineData("Pendiente", true)]
    [InlineData("Recibido", false)]
    [InlineData("Evaluado", false)]
    public void Solo_alerta_vencidos_incompletos(string? estado, bool esperado)
    {
        var s = new SeguimientoAcademico(Guid.NewGuid(), Guid.NewGuid(), Guid.NewGuid(), "2026-2", fin,
            estado == null ? [] : [new(Guid.NewGuid(), 1, estado, new(15, 2, 0, "Inscrito", new()), new(), true, DateTimeOffset.UtcNow, null, 0, 20)]);
        Assert.False(s.CorrespondeAviso(fin, 7));
        Assert.Equal(esperado, s.CorrespondeAviso(fin.AddDays(1), 7));
    }

    [Fact]
    public void Repite_en_1_8_15_y_propone_una_vez_sin_requerir_cambiar_beca()
    {
        var s = SeguimientoAcademico.Abrir(Guid.NewGuid(), Guid.NewGuid(), "2026-2", fin).Valor;
        foreach (var dia in new[] { 1, 8, 15, 22 })
        {
            var hoy = fin.AddDays(dia);
            Assert.False(s.CorrespondeAviso(hoy.AddDays(-1), 7));
            var aviso = s.Avisar(hoy, 7, DateTimeOffset.UtcNow, Guid.NewGuid(), Guid.NewGuid(), Guid.NewGuid(), null);
            Assert.Equal(1 + dia / 7, aviso.Contenido.NumeroDeAviso);
            Assert.False(s.CorrespondeAviso(hoy, 7));
            Assert.True(s.CorrespondeAviso(hoy.AddDays(3), 3));
            Assert.Null(s.Proponer(null));
            var p = s.Proponer(ConsecuenciaDePermanencia.Suspension);
            if (dia == 15)
            {
                Assert.Equal("Pendiente", p!.Estado);
                Assert.Equal("ReporteNoEntregado", p.Origen);
            }
            else Assert.Null(p);
        }
    }
}
