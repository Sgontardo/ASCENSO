using Ascenso.Administracion.Application.Abstracciones;
using Ascenso.Administracion.Application.Conflictos;
using Ascenso.Administracion.Domain.Comun;
using Ascenso.Administracion.Domain.Conflictos;
using Ascenso.Administracion.Domain.Usuarios;
using NSubstitute;

namespace Ascenso.Administracion.Application.Tests.Conflictos;

public class ManejadoresDeConflictosTests
{
    private static readonly DateTimeOffset Ahora = new(2026, 9, 10, 14, 0, 0, TimeSpan.Zero);

    private readonly IConflictosDeInteresRepository _conflictos = Substitute.For<IConflictosDeInteresRepository>();
    private readonly IResponsablesAlternosRepository _reasignaciones = Substitute.For<IResponsablesAlternosRepository>();
    private readonly IDirectorioDePersonal _directorio = Substitute.For<IDirectorioDePersonal>();
    private readonly IUsuarioActual _usuario = Substitute.For<IUsuarioActual>();
    private readonly ManejadoresDeConflictos _manejadores;

    public ManejadoresDeConflictosTests()
    {
        var reloj = Substitute.For<IReloj>();
        reloj.Ahora.Returns(Ahora);
        _usuario.Id.Returns(UsuarioId.Nuevo());
        _usuario.Rol.Returns("Coordinador");
        _manejadores = new ManejadoresDeConflictos(_conflictos, _reasignaciones, _directorio, _usuario, reloj);
    }

    private static DeclararConflictoDeInteres Declaracion(Guid? postulante = null) =>
        new(postulante ?? Guid.NewGuid(), CausaDeConflicto.Parentesco, "Es mi prima.", Confirmado: true, OrigenId: null);

    [Fact]
    public async Task Declarar_RegistraElConflictoYUnaReasignacionPendiente()
    {
        var resultado = await _manejadores.Handle(Declaracion(), default);

        resultado.EsExito.Should().BeTrue();
        _conflictos.Received(1).Agregar(Arg.Is<ConflictoDeInteres>(c => c.Id.Valor == resultado.Valor.ConflictoId));
        _reasignaciones.Received(1).Agregar(Arg.Is<ResponsableAlterno>(r =>
            r.Id.Valor == resultado.Valor.ResponsableAlternoId && r.Estado == EstadoDeReasignacion.PendienteDeAsignacion));
    }

    [Fact]
    public async Task HU_79_FA_4_SiYaDeclaroConEsePostulante_InformaQueExiste()
    {
        _conflictos.ExisteAsync(_usuario.Id, Arg.Any<PersonaId>(), Arg.Any<CancellationToken>()).Returns(true);

        var resultado = await _manejadores.Handle(Declaracion(), default);

        resultado.Error.Should().Be(ConflictosErrors.YaDeclarado);
        _conflictos.DidNotReceive().Agregar(Arg.Any<ConflictoDeInteres>());
    }

    [Fact]
    public async Task Declarar_ConTipoPersonalizadoPersonalInterno_RegistraComoCoordinador()
    {
        _usuario.Rol.Returns(TipoDeUsuario.RolPersonalInterno);

        var resultado = await _manejadores.Handle(Declaracion(), default);

        resultado.EsExito.Should().BeTrue();
        _conflictos.Received(1).Agregar(Arg.Is<ConflictoDeInteres>(c => c.RolDelDeclarante == RolDelPersonal.Coordinador));
        _reasignaciones.Received(1).Agregar(Arg.Is<ResponsableAlterno>(r =>
            r.RolDelOriginal == RolDelPersonal.Coordinador && r.Estado == EstadoDeReasignacion.PendienteDeAsignacion));
    }

    [Fact]
    public async Task Asignar_ConTipoPersonalizadoPersonalInterno_AsignaElAlterno()
    {
        var conflicto = ConflictoDeInteres.Declarar(UsuarioId.Nuevo(), RolDelPersonal.Coordinador, new PersonaId(Guid.NewGuid()),
            CausaDeConflicto.Otra, "Motivo.", null, Ahora).Valor;
        var reasignacion = ResponsableAlterno.PendientePara(conflicto, Ahora);
        _reasignaciones.ObtenerAsync(reasignacion.Id, Arg.Any<CancellationToken>()).Returns(reasignacion);
        var alterno = UsuarioId.Nuevo();
        _directorio.RolActivoAsync(alterno, Arg.Any<CancellationToken>()).Returns(Result.Exito<RolDelPersonal?>(RolDelPersonal.Coordinador));
        _conflictos.ExisteAsync(alterno, conflicto.PostulanteId, Arg.Any<CancellationToken>()).Returns(false);
        _usuario.Rol.Returns(TipoDeUsuario.RolPersonalInterno);

        var resultado = await _manejadores.Handle(new AsignarResponsableAlterno(reasignacion.Id.Valor, alterno.Valor), default);

        resultado.EsExito.Should().BeTrue();
        reasignacion.Estado.Should().Be(EstadoDeReasignacion.Asignado);
        reasignacion.AlternoId.Should().Be(alterno);
    }

    [Fact]
    public async Task Asignar_ConsultaElDirectorioYLosConflictosDelAlterno()
    {
        var conflicto = ConflictoDeInteres.Declarar(UsuarioId.Nuevo(), RolDelPersonal.Coordinador, new PersonaId(Guid.NewGuid()),
            CausaDeConflicto.Otra, "Motivo.", null, Ahora).Valor;
        var reasignacion = ResponsableAlterno.PendientePara(conflicto, Ahora);
        _reasignaciones.ObtenerAsync(reasignacion.Id, Arg.Any<CancellationToken>()).Returns(reasignacion);
        var alterno = UsuarioId.Nuevo();
        _directorio.RolActivoAsync(alterno, Arg.Any<CancellationToken>()).Returns(Result.Exito<RolDelPersonal?>(RolDelPersonal.Coordinador));
        _conflictos.ExisteAsync(alterno, conflicto.PostulanteId, Arg.Any<CancellationToken>()).Returns(true);
        _usuario.Rol.Returns("Direccion");

        var resultado = await _manejadores.Handle(new AsignarResponsableAlterno(reasignacion.Id.Valor, alterno.Valor), default);

        resultado.Error.Should().Be(ConflictosErrors.AlternoConConflicto);
    }

    [Fact]
    public async Task Asignar_SinDirectorio_DevuelveErrorDeIntegracion()
    {
        var conflicto = ConflictoDeInteres.Declarar(UsuarioId.Nuevo(), RolDelPersonal.Coordinador, new PersonaId(Guid.NewGuid()),
            CausaDeConflicto.Otra, "Motivo.", null, Ahora).Valor;
        var reasignacion = ResponsableAlterno.PendientePara(conflicto, Ahora);
        _reasignaciones.ObtenerAsync(reasignacion.Id, Arg.Any<CancellationToken>()).Returns(reasignacion);
        _directorio.RolActivoAsync(Arg.Any<UsuarioId>(), Arg.Any<CancellationToken>())
            .Returns(Result.Fallo<RolDelPersonal?>(ErroresDeIntegracionDeConflictos.DirectorioNoDisponible));
        _usuario.Rol.Returns("Direccion");

        var resultado = await _manejadores.Handle(new AsignarResponsableAlterno(reasignacion.Id.Valor, Guid.NewGuid()), default);

        resultado.Error.Codigo.Should().StartWith("Integracion.");
        reasignacion.Estado.Should().Be(EstadoDeReasignacion.PendienteDeAsignacion);
    }

    [Fact]
    public async Task Asignar_ReasignacionInexistente_NoEncontrada()
    {
        _usuario.Rol.Returns("Direccion");

        var resultado = await _manejadores.Handle(new AsignarResponsableAlterno(Guid.NewGuid(), Guid.NewGuid()), default);

        resultado.Error.Should().Be(ConflictosErrors.ResponsableAlternoNoEncontrado);
    }

    [Fact]
    public async Task Consolidar_EsIdempotente()
    {
        var comando = new ConsolidarConflictoDelComite(Guid.NewGuid(), Guid.NewGuid(), CausaDeConflicto.RelacionAcademica,
            "Fue mi alumno.", Guid.NewGuid(), Ahora);
        _conflictos.ExisteAsync(new UsuarioId(comando.EvaluadorId), new PersonaId(comando.PostulanteId), Arg.Any<CancellationToken>())
            .Returns(false, true);

        (await _manejadores.Handle(comando, default)).Valor.Should().BeTrue();
        (await _manejadores.Handle(comando, default)).Valor.Should().BeFalse();
        _conflictos.Received(1).Agregar(Arg.Any<ConflictoDeInteres>());
    }
}
