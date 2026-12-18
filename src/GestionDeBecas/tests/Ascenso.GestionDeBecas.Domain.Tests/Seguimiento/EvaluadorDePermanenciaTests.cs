using Ascenso.GestionDeBecas.Domain.Seguimiento;
using Ascenso.GestionDeBecas.Domain.CicloDeVida.Becas;
using Xunit;

public class EvaluadorDePermanenciaTests
{
    [Fact]
    public void Solo_considera_las_incumplidas_y_el_limite_es_inclusivo()
    {
        var datos = new DatosAcademicos(15,3,2,"Inscrito",new() { ["Horas"]="20", ["Texto"]="ok" });
        var r = new ReporteAcademico(Guid.NewGuid(),1,"Recibido",datos,new() { ["Informe"]="a/b" },false,default,null,0,20);
        var resultados = EvaluadorDePermanencia.Evaluar(r, [
            new("Nota",1,true,true,15,Consecuencia:ConsecuenciaDePermanencia.Revocacion),
            new("Reprobadas",1,true,Maximo:1,CampoAcademico:"Reprobadas",Consecuencia:ConsecuenciaDePermanencia.Suspension),
            new("Horas",1,true,Minimo:40,Consecuencia:ConsecuenciaDePermanencia.LlamadoDeAtencion),
            new("Informe",3,true), new("Texto",4,true), new("Opcional",4,false)]);
        var fallas = resultados.Where(x=>!x.Cumple).ToArray();
        Assert.Equal(2,fallas.Length);
        Assert.Equal(ConsecuenciaDePermanencia.Suspension,EvaluadorDePermanencia.MasSevera(fallas.Select(x=>x.Condicion.Consecuencia)));
    }

    [Theory]
    [InlineData(8.25,10)]
    [InlineData(16.5,20)]
    [InlineData(82.5,100)]
    public void Normaliza_y_evalua_todas(decimal nota, decimal escala)
    {
        var r = new ReporteAcademico(Guid.NewGuid(),1,"Recibido",new(nota,3,1,"Inscrito",
            new() { ["Horas"]="20", ["Acepta"]="false", ["Texto"]=" " }),new(),false,default,null,0,escala);
        var resultados = EvaluadorDePermanencia.Evaluar(r, [
            new("Nota",1,true,true,15), new("Reprobadas",1,true,Maximo:1,CampoAcademico:"Reprobadas"),
            new("Horas",1,true,Minimo:40), new("Acepta",2,true,ValorEsperado:false),
            new("Archivo",3,true), new("Texto",4,true)]);
        Assert.Equal(new[]{true,true,false,true,false,false}, resultados.Select(x=>x.Cumple));
        Assert.Equal(ConsecuenciaDePermanencia.Revocacion, EvaluadorDePermanencia.MasSevera(
            [null, ConsecuenciaDePermanencia.Suspension, ConsecuenciaDePermanencia.Revocacion]));
    }
}
