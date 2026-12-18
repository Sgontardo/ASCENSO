using Ascenso.GestionDeBecas.Application.Seguimiento;
using Ascenso.GestionDeBecas.Application.Abstracciones;
using Ascenso.GestionDeBecas.Domain.Comun;
using Ascenso.GestionDeBecas.Domain.Seguimiento;
using NSubstitute;
using Xunit;
public class ObtenerMiPermanenciaTests
{
    [Fact]
    public async Task Revalida_titular_sin_escritura()
    {
        var repo = Substitute.For<ISeguimientos>();
        var usuario = Substitute.For<IUsuarioActual>();
        var id = Guid.NewGuid();
        usuario.PersonaId.Returns(id);
        var s = SeguimientoAcademico.Abrir(id,id,"2026-2",new(2027,2,1)).Valor;
        repo.Buscar(id,"2026-2",id,null,false,default).Returns(Result.Exito(new ContextoReporte(id,id,Guid.NewGuid(),id,id,id,s,null)));
        var r = await new ConsultarPermanencia(repo,usuario).Handle(new ObtenerMiPermanencia("2026-2",id),default);
        Assert.Equal(Error.AccesoDenegado,r.Error);
        await repo.DidNotReceive().Guardar(s,default);
    }
}
