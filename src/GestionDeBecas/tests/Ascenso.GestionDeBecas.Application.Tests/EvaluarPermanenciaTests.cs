using Ascenso.GestionDeBecas.Application.Seguimiento;
using Ascenso.GestionDeBecas.Application.Abstracciones;
using Ascenso.GestionDeBecas.Domain.Comun;
using Ascenso.GestionDeBecas.Domain.Seguimiento;
using NSubstitute;
using Xunit;
public class EvaluarPermanenciaTests
{
    [Fact]
    public void Solo_coordinador_del_programa_corrige_y_reevalua()
    {
        var id = Guid.NewGuid();
        var datos = new DatosAcademicos(12,2,0,"Inscrito",new());
        var ahora = DateTimeOffset.UtcNow;
        var s = new SeguimientoAcademico(id,id,id,"2026-2",default,[new(id,1,"Recibido",datos,new(),false,ahora,null,0,20)]);
        var c = new ConfiguracionAcademica(0,20,[new("Nota",1,true,true,15)],id);
        s.Evaluar(c,id,id,id,ahora);
        var b = new ContextoReporte(id,id,id,id,id,id,s,null);
        foreach (var rol in new[]{"Becario","Coordinador"})
        {
            var d = ContextoDeDecision.Crear(id,rol,ahora,"Corrección autorizada").Valor;
            var resultado = EvaluarPermanencia.Corregir(b,c,id,datos with { Promedio=16 },
                new() { ["notas"]="a",["inscripcion"]="b" },d);
            Assert.Equal(rol=="Coordinador",resultado.EsExito);
        }
        Assert.Equal("Cumple",s.EvaluacionVigente!.Resultado);
        Assert.Equal(2,s.Evaluaciones.Count);
    }
}
