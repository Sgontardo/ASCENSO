using Ascenso.GestionDeBecas.Domain.Seguimiento;
using Ascenso.GestionDeBecas.Domain.Comun;
using C = Ascenso.GestionDeBecas.Domain.CicloDeVida.Becas.ConsecuenciaDePermanencia;
using Xunit;

public class DecisionesDeConsecuenciaTests
{
    [Theory]
    [InlineData("Confirmada", C.Suspension)]
    [InlineData("Ajustada", C.LlamadoDeAtencion)]
    [InlineData("Descartada", null)]
    [InlineData("NoAplicable", null)]
    public void Decide_una_sola_vez(string estado, C? elegida)
    {
        var id = Guid.NewGuid();
        var s = new SeguimientoAcademico(id, id, id, "2026-2", default, []);
        var p = new ConsecuenciaPropuesta(id, id, "ReporteNoEntregado", id, C.Suspension, "Pendiente");
        var d = ContextoDeDecision.Crear(id, "Coordinador", DateTimeOffset.UtcNow, "Caso revisado").Valor;
        var caso = new CasoDeConsecuencia(id, id, id);
        Assert.True(s.AjustarConsecuencia(p, C.Suspension, [C.Suspension], d, caso).EsFallo);
        Assert.True(s.AjustarConsecuencia(p, C.Revocacion, [], d, caso).EsFallo);
        Assert.True(s.DescartarConsecuencia(p, null!, caso).EsFallo);
        var resultado = estado switch
        {
            "Confirmada" => s.ConfirmarConsecuencia(p, d, caso),
            "Ajustada" => s.AjustarConsecuencia(p, elegida!.Value, [C.LlamadoDeAtencion], d, caso),
            "Descartada" => s.DescartarConsecuencia(p, d, caso),
            _ => s.CerrarConsecuenciaNoAplicable(p, d)
        };
        Assert.True(resultado.EsExito);
        Assert.Equal(estado, s.Decidida!.Estado);
        Assert.Equal(C.Suspension, s.Decidida.Consecuencia);
        Assert.Equal(elegida, s.Decidida.ConsecuenciaElegida);
        Assert.Equal(id, s.Decidida.DecididaPor);
        Assert.True(s.DescartarConsecuencia(p, d, caso).EsFallo);
        Assert.Equal(estado == "Ajustada" ? 2 : estado == "NoAplicable" ? 0 : 1, s.EventosPendientes.Count);
    }
}
