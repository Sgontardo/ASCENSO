using Ascenso.GestionDeBecas.Application.LineaDeTiempo;
using Ascenso.GestionDeBecas.Domain.Comun;
using NSubstitute;
namespace Ascenso.GestionDeBecas.Application.Tests;

public class AccesoLineaDeTiempoTests
{
    [Theory]
    [InlineData("Direccion","Todos",false,true)]
    [InlineData("AdministradorFinanciero","Todos",false,true)]
    [InlineData("Coordinador","Todos",false,true)]
    [InlineData("Coordinador","Programas",false,false)]
    [InlineData("Coordinador","Todos",true,false)]
    public async Task Alcance_y_conflicto_antes_de_cargar_hitos(string rol, string alcance, bool conflicto, bool permite)
    {
        var actor = Guid.NewGuid();
        var id = Guid.NewGuid();
        var fuente = Substitute.For<IFuenteDeLineaDeTiempo>();
        var remoto = Substitute.For<IReporteriaDeBecas>();
        var acceso = Substitute.For<IContextoDePersonal>();
        fuente.Becas(null, id, default).Returns(new[] { new FichaBeca(id,id,id,id,"Activa","2026-1",false,false) });
        fuente.Hitos(Arg.Any<FichaBeca>(), default).Returns(Array.Empty<Hecho>());
        remoto.Leer(id, default).Returns(new FuenteExterna([],true));
        acceso.Obtener(actor, rol, default).Returns(Result.Exito(new ContextoPersonal(actor,"Interno",true,rol,
            alcance, [], conflicto ? [id] : [], [])));
        var handler = new ConsultarLineaDeTiempo(fuente, remoto, acceso);
        var r = await handler.Handle(new ConsultarHistoria(new(actor,rol), id), default);
        Assert.Equal(permite, r.EsExito);
        await remoto.Received(permite ? 1 : 0).Leer(id, default);
    }

    [Theory]
    [InlineData(true, true, true)]
    [InlineData(false, true, false)]
    [InlineData(true, false, false)]
    public async Task Alterno_usuario_inactivo_e_indisponibilidad_de_area7(bool activo, bool esAlterno, bool permite)
    {
        var actor = Guid.NewGuid();
        var id = Guid.NewGuid();
        var fuente = Substitute.For<IFuenteDeLineaDeTiempo>();
        var remoto = Substitute.For<IReporteriaDeBecas>();
        var acceso = Substitute.For<IContextoDePersonal>();
        fuente.Becas(null, id, default).Returns(new[] { new FichaBeca(id, id, Guid.NewGuid(), id, "Activa", "2026-1", false, false) });
        fuente.Hitos(Arg.Any<FichaBeca>(), default).Returns(Array.Empty<Hecho>());
        remoto.Leer(id, default).Returns(new FuenteExterna([], true));
        acceso.Obtener(actor, "Coordinador", default).Returns(Result.Exito(new ContextoPersonal(
            actor, "Interno", activo, "Coordinador", "Programas", [], [], esAlterno ? [id] : [])));
        var handler = new ConsultarLineaDeTiempo(fuente, remoto, acceso);
        var r = await handler.Handle(new ConsultarHistoria(new(actor, "Coordinador"), id), default);
        Assert.Equal(permite, r.EsExito);
        await remoto.Received(permite ? 1 : 0).Leer(id, default);
    }

    [Fact]
    public async Task Token_con_varios_roles_de_fundacion_resuelve_contra_tipo_en_area7()
    {
        var actor = Guid.NewGuid();
        var id = Guid.NewGuid();
        var fuente = Substitute.For<IFuenteDeLineaDeTiempo>();
        var remoto = Substitute.For<IReporteriaDeBecas>();
        var acceso = Substitute.For<IContextoDePersonal>();
        fuente.Becas(null, id, default).Returns(new[] { new FichaBeca(id, id, Guid.NewGuid(), id, "Activa", "2026-1", false, false) });
        fuente.Hitos(Arg.Any<FichaBeca>(), default).Returns(Array.Empty<Hecho>());
        remoto.Leer(id, default).Returns(new FuenteExterna([], true));
        acceso.Obtener(actor, "Coordinador,Direccion", default).Returns(Result.Exito(new ContextoPersonal(
            actor, "Interno", true, "Direccion", "Todos", [], [], [])));
        var handler = new ConsultarLineaDeTiempo(fuente, remoto, acceso);
        var r = await handler.Handle(new ConsultarHistoria(new(actor, "Coordinador", ["Coordinador", "Direccion"]), id), default);
        Assert.True(r.EsExito);
        await remoto.Received(1).Leer(id, default);
    }
}
