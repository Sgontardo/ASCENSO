using Ascenso.Administracion.Application.Abstracciones;
using Ascenso.Administracion.Application.Autorizacion;
using Ascenso.Administracion.Application.Comportamientos;
using Ascenso.Administracion.Application.Usuarios;
using Ascenso.Administracion.Domain.Autorizacion;
using Ascenso.Administracion.Domain.Comun;
using Ascenso.Administracion.Domain.Usuarios;
using MediatR;
using NSubstitute;

namespace Ascenso.Administracion.Application.Tests.Autorizacion;

public class AutorizacionBehaviorTests
{
    private readonly IUsuarioActual _usuario = Substitute.For<IUsuarioActual>();
    private readonly IFuenteDeContextoDeAutorizacion _fuente = Substitute.For<IFuenteDeContextoDeAutorizacion>();
    private readonly ISender _sender = Substitute.For<ISender>();
    private readonly UsuarioId _id = UsuarioId.Nuevo();

    public AutorizacionBehaviorTests()
    {
        _usuario.Id.Returns(_id);
        _usuario.Tiene2FA.Returns(true);
    }

    private void ConTipo(string tipo) =>
        _fuente.ObtenerAsync(_id, Arg.Any<IReadOnlyCollection<string>>()).Returns(new ContextoDeAutorizacion(_id.Valor,
            ClaseDeSujeto.Interno, true, tipo, TipoDeUsuario.Base.Single(t => t.Codigo == tipo).Permisos, TipoDeAlcance.Todos,
            new HashSet<Guid>(), new HashSet<Guid>(), new HashSet<Guid>()));

    private Task<Result> Ejecutar(DesactivarUsuario comando, Func<Task<Result>> siguiente) =>
        new AutorizacionBehavior<DesactivarUsuario, Result>(_usuario, _fuente, _sender).Handle(comando, () => siguiente(), default);

    [Fact]
    public async Task ConElPermisoSeEjecuta()
    {
        ConTipo(TipoDeUsuario.Direccion);

        (await Ejecutar(new DesactivarUsuario(Guid.NewGuid(), "x"), () => Task.FromResult(Result.Exito()))).EsExito.Should().BeTrue();
        await _sender.DidNotReceiveWithAnyArgs().Send(default(RegistrarAccesoDenegado)!);
    }

    [Fact]
    public async Task CA_77_2_SinElPermisoNoSeEjecutaYSeRegistra()
    {
        ConTipo(TipoDeUsuario.Coordinador);
        var ejecutado = false;

        var resultado = await Ejecutar(new DesactivarUsuario(Guid.NewGuid(), "x"), () => { ejecutado = true; return Task.FromResult(Result.Exito()); });

        resultado.Error.Should().Be(Error.AccesoDenegado);
        ejecutado.Should().BeFalse();
        await _sender.Received(1).Send(Arg.Is<RegistrarAccesoDenegado>(r =>
            r.UsuarioId == _id.Valor && r.Operacion == Permisos.GestionarUsuarios && r.Motivo == MotivoDeDenegacion.SinPermiso));
    }

    [Fact]
    public async Task UnRequestSinPermisoMarcadoNoSeRevisa()
    {
        var resultado = await new AutorizacionBehavior<ConsultarContactoDeUsuario, Result<ContactoDelUsuarioDto>>(_usuario, _fuente, _sender)
            .Handle(new ConsultarContactoDeUsuario(Guid.NewGuid()), () => Task.FromResult(Result.Fallo<ContactoDelUsuarioDto>(UsuariosErrors.UsuarioNoEncontrado)), default);

        resultado.Error.Should().Be(UsuariosErrors.UsuarioNoEncontrado);
        await _fuente.DidNotReceiveWithAnyArgs().ObtenerAsync(default, default!);
    }
}
