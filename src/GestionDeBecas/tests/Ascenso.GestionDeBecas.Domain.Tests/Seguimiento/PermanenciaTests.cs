using Ascenso.GestionDeBecas.Domain.Seguimiento;
using Ascenso.GestionDeBecas.Domain.CicloDeVida.Becas;
using Ascenso.GestionDeBecas.Domain.Comun;
using Xunit;

public class PermanenciaTests
{
    [Theory]
    [InlineData(null)]
    [InlineData(ConsecuenciaDePermanencia.LlamadoDeAtencion)]
    [InlineData(ConsecuenciaDePermanencia.Suspension)]
    [InlineData(ConsecuenciaDePermanencia.Revocacion)]
    public void Evalua_una_vez_y_conserva_historial(ConsecuenciaDePermanencia? consecuencia)
    {
        var id = Guid.NewGuid();
        var ahora = DateTimeOffset.UtcNow;
        var datos = new DatosAcademicos(13,2,0,"Inscrito",new());
        var s = new SeguimientoAcademico(id,id,id,"2026-2",default,[new(id,1,"Recibido",datos,new(),false,ahora,null,0,20)]);
        var c = new ConfiguracionAcademica(0,20,[new("Nota",1,true,true,15,Consecuencia:consecuencia)],id);
        for(int n=0;n<2;n++) s.Evaluar(c,id,id,id,ahora);
        var e = Assert.Single(s.Evaluaciones);
        Assert.Equal("NoCumple",e.Resultado);
        Assert.Equal(consecuencia == null,e.Incidencia);
        Assert.Equal("Evaluado",s.Vigente!.Estado);
        Assert.Equal(consecuencia == ConsecuenciaDePermanencia.LlamadoDeAtencion,s.EventosPendientes.OfType<LlamadoDeAtencionRegistrado>().Any());
        var grave = consecuencia is ConsecuenciaDePermanencia.Suspension or ConsecuenciaDePermanencia.Revocacion;
        Assert.Equal(grave,s.PropuestaNueva != null);
        var d = ContextoDeDecision.Crear(id,"Universidad",ahora,"Certificado").Valor;
        Assert.True(s.RecibirReporteCertificado(new(new(1,datos with { Promedio=17 },20,"ref")),c,d,id,id,id,id).EsExito);
        s.Evaluar(c,id,id,id,ahora);
        Assert.True(s.Discrepancia);
        Assert.Equal("Cumple",s.Evaluaciones[1].Resultado);
        Assert.Equal(grave ? "NoAplicable" : null,s.PropuestaCerrada?.Estado);
    }
}
