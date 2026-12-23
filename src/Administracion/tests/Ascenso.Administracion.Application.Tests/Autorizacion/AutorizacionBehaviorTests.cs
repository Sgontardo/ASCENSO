using Ascenso.Administracion.Application.Abstracciones;
using Ascenso.Administracion.Application.Autorizacion;
using Ascenso.Administracion.Application.Comportamientos;
using Ascenso.Administracion.Application.Conflictos;
using Ascenso.Administracion.Application.Usuarios;
using Ascenso.Administracion.Domain.Autorizacion;
using Ascenso.Administracion.Domain.Comun;
using Ascenso.Administracion.Domain.Conflictos;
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

    private void ConPermisos(string? tipo, params string[] permisos) =>
        _fuente.ObtenerAsync(_id, Arg.Any<IReadOnlyCollection<string>>()).Returns(new ContextoDeAutorizacion(_id.Valor,
            ClaseDeSujeto.Interno, true, tipo, permisos.ToHashSet(StringComparer.Ordinal), TipoDeAlcance.Todos,
            new HashSet<Guid>(), new HashSet<Guid>(), new HashSet<Guid>()));

    private Task<Result> Ejecutar(DesactivarUsuario comando, Func<Task<Result>> siguiente) =>
        new AutorizacionBehavior<DesactivarUsuario, Result>(_usuario, _fuente, _sender).Handle(comando, () => siguiente(), default);

    [Fact]
    public async Task Handle_ConElPermiso_SeEjecuta()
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
    public async Task Handle_RequestSinPermisoMarcado_NoSeRevisa()
    {
        var resultado = await new AutorizacionBehavior<ConsultarContactoDeUsuario, Result<ContactoDelUsuarioDto>>(_usuario, _fuente, _sender)
            .Handle(new ConsultarContactoDeUsuario(Guid.NewGuid()), () => Task.FromResult(Result.Fallo<ContactoDelUsuarioDto>(UsuariosErrors.UsuarioNoEncontrado)), default);

        resultado.Error.Should().Be(UsuariosErrors.UsuarioNoEncontrado);
        await _fuente.DidNotReceiveWithAnyArgs().ObtenerAsync(default, default!);
    }

    [Fact]
    public async Task HU_79_PersonalInternoConDeclararConflictoY2FA_PuedeDeclararYConsultarSusConflictos()
    {
        ConPermisos(TipoDeUsuario.RolPersonalInterno, Permisos.DeclararConflictoDeInteres);
        var declarado = new ConflictoDeclaradoDto(Guid.NewGuid(), Guid.NewGuid());
        var ejecutado = false;

        var resultado = await new AutorizacionBehavior<DeclararConflictoDeInteres, Result<ConflictoDeclaradoDto>>(
                _usuario, _fuente, _sender)
            .Handle(new DeclararConflictoDeInteres(Guid.NewGuid(), CausaDeConflicto.Parentesco, "Es mi prima.", true, null),
                () => { ejecutado = true; return Task.FromResult(Result.Exito(declarado)); }, default);

        resultado.EsExito.Should().BeTrue();
        resultado.Valor.Should().Be(declarado);
        ejecutado.Should().BeTrue();

        var consultaEjecutada = false;
        var consulta = await new AutorizacionBehavior<ListarMisConflictos, Result<IReadOnlyList<ConflictoDto>>>(
                _usuario, _fuente, _sender)
            .Handle(new ListarMisConflictos(),
                () => { consultaEjecutada = true; return Task.FromResult(Result.Exito<IReadOnlyList<ConflictoDto>>(Array.Empty<ConflictoDto>())); },
                default);
        consulta.EsExito.Should().BeTrue();
        consultaEjecutada.Should().BeTrue();
        await _sender.DidNotReceiveWithAnyArgs().Send(default(RegistrarAccesoDenegado)!);
    }

    [Fact]
    public async Task HU_76_SinDeclararConflictoDeInteres_SeDeniegaYSeRegistraAccesoDenegado()
    {
        ConPermisos(TipoDeUsuario.Coordinador, Permisos.ConsultarBitacora);
        var ejecutado = false;

        var resultado = await new AutorizacionBehavior<DeclararConflictoDeInteres, Result<ConflictoDeclaradoDto>>(
                _usuario, _fuente, _sender)
            .Handle(new DeclararConflictoDeInteres(Guid.NewGuid(), CausaDeConflicto.Parentesco, "Es mi prima.", true, null),
                () => { ejecutado = true; return Task.FromResult(Result.Exito(new ConflictoDeclaradoDto(Guid.NewGuid(), null))); }, default);

        resultado.Error.Should().Be(Error.AccesoDenegado);
        ejecutado.Should().BeFalse();
        await _sender.Received(1).Send(Arg.Is<RegistrarAccesoDenegado>(r =>
            r.UsuarioId == _id.Valor && r.Operacion == Permisos.DeclararConflictoDeInteres && r.Motivo == MotivoDeDenegacion.SinPermiso));
    }

    [Fact]
    public async Task RN_12_PersonalInternoConPermisoPeroSin2FA_SeDeniegaPorSegundoFactor()
    {
        ConPermisos(TipoDeUsuario.RolPersonalInterno, Permisos.DeclararConflictoDeInteres);
        _usuario.Tiene2FA.Returns(false);

        var resultado = await new AutorizacionBehavior<DeclararConflictoDeInteres, Result<ConflictoDeclaradoDto>>(
                _usuario, _fuente, _sender)
            .Handle(new DeclararConflictoDeInteres(Guid.NewGuid(), CausaDeConflicto.Parentesco, "Es mi prima.", true, null),
                () => Task.FromResult(Result.Exito(new ConflictoDeclaradoDto(Guid.NewGuid(), null))), default);

        resultado.Error.Should().Be(Error.AccesoDenegado);
        await _sender.Received(1).Send(Arg.Is<RegistrarAccesoDenegado>(r =>
            r.UsuarioId == _id.Valor && r.Operacion == Permisos.DeclararConflictoDeInteres
            && r.Motivo == MotivoDeDenegacion.SegundoFactorRequerido));
    }

    [Fact]
    public async Task HU_77_PersonalInternoConGestionarUsuariosY2FA_PuedeListarYAsignarReasignaciones()
    {
        ConPermisos(TipoDeUsuario.RolPersonalInterno, Permisos.GestionarUsuarios);

        var lista = await new AutorizacionBehavior<ListarReasignaciones, Result<IReadOnlyList<ResponsableAlternoDto>>>(
                _usuario, _fuente, _sender)
            .Handle(new ListarReasignaciones(null),
                () => Task.FromResult(Result.Exito<IReadOnlyList<ResponsableAlternoDto>>(Array.Empty<ResponsableAlternoDto>())), default);
        lista.EsExito.Should().BeTrue();

        var asignar = await new AutorizacionBehavior<AsignarResponsableAlterno, Result>(_usuario, _fuente, _sender)
            .Handle(new AsignarResponsableAlterno(Guid.NewGuid(), Guid.NewGuid()), () => Task.FromResult(Result.Exito()), default);
        asignar.EsExito.Should().BeTrue();
        await _sender.DidNotReceiveWithAnyArgs().Send(default(RegistrarAccesoDenegado)!);
    }

    [Fact]
    public async Task HU_77_SinGestionarUsuarios_ReasignacionesSeDenieganYRegistranAccesoDenegado()
    {
        ConPermisos(TipoDeUsuario.Coordinador, Permisos.DeclararConflictoDeInteres);
        var ejecutado = false;

        var lista = await new AutorizacionBehavior<ListarReasignaciones, Result<IReadOnlyList<ResponsableAlternoDto>>>(
                _usuario, _fuente, _sender)
            .Handle(new ListarReasignaciones(null),
                () => { ejecutado = true; return Task.FromResult(Result.Exito<IReadOnlyList<ResponsableAlternoDto>>(Array.Empty<ResponsableAlternoDto>())); },
                default);
        lista.Error.Should().Be(Error.AccesoDenegado);
        ejecutado.Should().BeFalse();

        var asignar = await new AutorizacionBehavior<AsignarResponsableAlterno, Result>(_usuario, _fuente, _sender)
            .Handle(new AsignarResponsableAlterno(Guid.NewGuid(), Guid.NewGuid()),
                () => { ejecutado = true; return Task.FromResult(Result.Exito()); }, default);
        asignar.Error.Should().Be(Error.AccesoDenegado);
        ejecutado.Should().BeFalse();
        await _sender.Received(2).Send(Arg.Is<RegistrarAccesoDenegado>(r =>
            r.UsuarioId == _id.Valor && r.Operacion == Permisos.GestionarUsuarios && r.Motivo == MotivoDeDenegacion.SinPermiso));
    }
}
