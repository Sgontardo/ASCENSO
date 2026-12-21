using System.Text.Json;
using Ascenso.Comunicaciones.Application.Abstracciones;
using Ascenso.Comunicaciones.Application.Consultas;
using Ascenso.Comunicaciones.Application.Notificaciones;
using Ascenso.Comunicaciones.Application.Recordatorios;
using Ascenso.Comunicaciones.Domain.Comun;
using Ascenso.Comunicaciones.Domain.Consultas;
using Ascenso.Comunicaciones.Domain.Recordatorios;
using NSubstitute;

namespace Ascenso.Comunicaciones.Application.Tests.Consultas;

/// <summary>
/// HU-76 / HU-77 (I-T4): los casos de uso deciden por permiso, tipo, alcance y conflictos/alternos consultando
/// IAutorizacion en cada operación, sin caché local ni roles estáticos.
/// </summary>
public sealed class AccesoAConsultasTests
{
    private static readonly Guid Programa = Guid.NewGuid();

    private readonly IDirectorioDeDestinatarios _directorio = Substitute.For<IDirectorioDeDestinatarios>();
    private readonly IConflictosConocidos _conflictos = Substitute.For<IConflictosConocidos>();
    private readonly IAutorizacion _autorizacion = Substitute.For<IAutorizacion>();
    private readonly AccesoAConsultas _acceso;
    private readonly UsuarioId _usuario = new(Guid.NewGuid());
    private readonly Guid _persona = Guid.NewGuid();

    public AccesoAConsultasTests()
    {
        _conflictos.AlternosAsync(Arg.Any<Guid>(), Arg.Any<CancellationToken>())
            .Returns(Task.FromResult<IReadOnlyList<UsuarioId>>(Array.Empty<UsuarioId>()));
        _conflictos.TieneConflictoAsync(Arg.Any<UsuarioId>(), Arg.Any<Guid>(), Arg.Any<CancellationToken>())
            .Returns(Task.FromResult(false));
        _acceso = new AccesoAConsultas(_directorio, _conflictos, _autorizacion);
    }

    private void Autorizar(ContextoDeAcceso contexto) =>
        _autorizacion.ObtenerAsync(Arg.Any<UsuarioId>(), Arg.Any<string>(), Arg.Any<CancellationToken>())
            .Returns(Task.FromResult(Result.Exito(contexto)));

    private Task<Result<string>> AtenderAsync(string rol = "PersonalInterno", string? derivadaA = null) =>
        _acceso.RolParaAtenderAsync(Programa, _persona, derivadaA, _usuario, rol, default);

    private static ContextoDeAcceso Contexto(string? tipo = "Coordinador", bool todos = false, Guid[]? programas = null,
        string[]? permisos = null, Guid[]? conflictos = null, Guid[]? alternos = null) =>
        new(true, tipo, new HashSet<string>(permisos ?? new[] { PermisosDeComunicaciones.ResponderConsultas }),
            todos, programas ?? Array.Empty<Guid>(), (conflictos ?? Array.Empty<Guid>()).ToHashSet(),
            (alternos ?? Array.Empty<Guid>()).ToHashSet());

    [Fact]
    public async Task SinPermisoResponderConsultas_Deniega()
    {
        Autorizar(Contexto(permisos: Array.Empty<string>(), todos: true));

        (await AtenderAsync()).Error.Should().Be(Error.AccesoDenegado);
    }

    [Fact]
    public async Task PersonalInterno_ConPermiso_DentroDeSuPrograma_Atiende()
    {
        Autorizar(Contexto(tipo: "AuditorDeComunicaciones", programas: new[] { Programa }));

        var resultado = await AtenderAsync("PersonalInterno");

        resultado.EsExito.Should().BeTrue();
        resultado.Valor.Should().Be("PersonalInterno");
        await _autorizacion.Received(1).ObtenerAsync(_usuario, "PersonalInterno", Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task PersonalInterno_FueraDeSuPrograma_Deniega()
    {
        Autorizar(Contexto(tipo: "AuditorDeComunicaciones", programas: new[] { Guid.NewGuid() }));

        (await AtenderAsync("PersonalInterno")).Error.Should().Be(Error.AccesoDenegado);
    }

    [Fact]
    public async Task Coordinador_ConConflictoLocal_Deniega()
    {
        _conflictos.TieneConflictoAsync(_usuario, _persona, Arg.Any<CancellationToken>()).Returns(Task.FromResult(true));
        Autorizar(Contexto(todos: true));

        (await AtenderAsync("Coordinador")).Error.Should().Be(Error.AccesoDenegado);
    }

    [Fact]
    public async Task ConflictoRemoto_CombinaConLosLocalesYDeniega()
    {
        Autorizar(Contexto(todos: true, conflictos: new[] { _persona }));

        (await AtenderAsync("Coordinador")).Error.Should().Be(Error.AccesoDenegado);
    }

    [Fact]
    public async Task AlternoRemoto_AtiendeAunqueElProgramaNoEsteEnSuAlcance()
    {
        Autorizar(Contexto(programas: Array.Empty<Guid>(), alternos: new[] { _persona }));

        (await AtenderAsync("Coordinador")).EsExito.Should().BeTrue();
    }

    [Fact]
    public async Task AlternoLocal_AtiendeAunqueElProgramaNoEsteEnSuAlcance()
    {
        _conflictos.AlternosAsync(_persona, Arg.Any<CancellationToken>())
            .Returns(Task.FromResult<IReadOnlyList<UsuarioId>>(new[] { _usuario }));
        Autorizar(Contexto(programas: Array.Empty<Guid>()));

        (await AtenderAsync("Coordinador")).EsExito.Should().BeTrue();
    }

    [Fact]
    public async Task AdministradorFinanciero_SoloAtiendeConsultasDerivadasASuRol()
    {
        Autorizar(Contexto(tipo: Consulta.RolAdministradorFinanciero, todos: true));

        (await AtenderAsync(Consulta.RolAdministradorFinanciero, derivadaA: null))
            .Error.Should().Be(Error.AccesoDenegado);
        (await AtenderAsync(Consulta.RolAdministradorFinanciero, derivadaA: Consulta.RolAdministradorFinanciero))
            .EsExito.Should().BeTrue();
    }

    [Fact]
    public async Task AutorizacionNoDisponible_Propaga503()
    {
        _autorizacion.ObtenerAsync(Arg.Any<UsuarioId>(), Arg.Any<string>(), Arg.Any<CancellationToken>())
            .Returns(Task.FromResult(Result.Fallo<ContextoDeAcceso>(AutorizacionErrors.NoDisponible)));

        var resultado = await AtenderAsync("Coordinador");

        resultado.Error.Should().Be(AutorizacionErrors.NoDisponible);
        resultado.Error.Codigo.Should().Be("Integracion.AutorizacionNoDisponible");
    }

    [Fact]
    public async Task RevocacionDePermiso_AplicaEnLaSiguienteOperacion()
    {
        var permitido = true;
        _autorizacion.ObtenerAsync(Arg.Any<UsuarioId>(), Arg.Any<string>(), Arg.Any<CancellationToken>())
            .Returns(_ => Task.FromResult(Result.Exito(permitido ? Contexto(todos: true) : ContextoDeAcceso.SinAcceso)));

        (await AtenderAsync("Coordinador")).EsExito.Should().BeTrue();

        permitido = false;

        (await AtenderAsync("Coordinador")).Error.Should().Be(Error.AccesoDenegado);
    }
}

public sealed class CasosDeConsultasAutorizacionTests
{
    private static readonly DateTimeOffset Ahora = new(2026, 12, 1, 12, 0, 0, TimeSpan.Zero);

    private readonly IConsultasRepository _consultas = Substitute.For<IConsultasRepository>();
    private readonly IExpedientesConocidos _expedientes = Substitute.For<IExpedientesConocidos>();
    private readonly IConflictosConocidos _conflictos = Substitute.For<IConflictosConocidos>();
    private readonly IAdjuntosDeConsultas _adjuntos = Substitute.For<IAdjuntosDeConsultas>();
    private readonly IPoliticaDeAdjuntos _politicaDeAdjuntos = Substitute.For<IPoliticaDeAdjuntos>();
    private readonly ILecturaDeConsultas _lectura = Substitute.For<ILecturaDeConsultas>();
    private readonly IEmisorDeConsultas _emisor = Substitute.For<IEmisorDeConsultas>();
    private readonly IPoliticasDeComunicacionRepository _politicas = Substitute.For<IPoliticasDeComunicacionRepository>();
    private readonly IHorarioDeLaFundacion _horario = Substitute.For<IHorarioDeLaFundacion>();
    private readonly IDirectorioDeDestinatarios _directorio = Substitute.For<IDirectorioDeDestinatarios>();
    private readonly IUsuarioActual _usuario = Substitute.For<IUsuarioActual>();
    private readonly IReloj _reloj = Substitute.For<IReloj>();
    private readonly IAutorizacion _autorizacion = Substitute.For<IAutorizacion>();
    private readonly CasosDeConsultas _casos;
    private readonly UsuarioId _idUsuario = new(Guid.NewGuid());

    public CasosDeConsultasAutorizacionTests()
    {
        _usuario.Id.Returns(_idUsuario);
        _usuario.Rol.Returns("PersonalInterno");
        _reloj.Ahora.Returns(Ahora);
        _horario.Hoy.Returns(DateOnly.FromDateTime(Ahora.UtcDateTime));
        _horario.ALaHoraLocal(Arg.Any<DateTimeOffset>()).Returns(ci => ci.Arg<DateTimeOffset>());
        _politicas.ObtenerAsync(Arg.Any<Guid>(), Arg.Any<CancellationToken>())
            .Returns(Task.FromResult<PoliticaDeComunicacion?>(null));
        _conflictos.AlternosAsync(Arg.Any<Guid>(), Arg.Any<CancellationToken>())
            .Returns(Task.FromResult<IReadOnlyList<UsuarioId>>(Array.Empty<UsuarioId>()));
        _conflictos.TieneConflictoAsync(Arg.Any<UsuarioId>(), Arg.Any<Guid>(), Arg.Any<CancellationToken>())
            .Returns(Task.FromResult(false));
        _conflictos.PersonasConConflictoAsync(Arg.Any<UsuarioId>(), Arg.Any<CancellationToken>())
            .Returns(Task.FromResult<IReadOnlyList<Guid>>(Array.Empty<Guid>()));
        _conflictos.PersonasComoAlternoAsync(Arg.Any<UsuarioId>(), Arg.Any<CancellationToken>())
            .Returns(Task.FromResult<IReadOnlyList<Guid>>(Array.Empty<Guid>()));
        _casos = new CasosDeConsultas(_consultas, _expedientes, _conflictos, _adjuntos, _politicaDeAdjuntos, _lectura,
            _emisor, _politicas, _horario, _directorio, _usuario, _reloj, _autorizacion);
    }

    private static ResumenDeConsulta Fila(Guid programa, Guid persona, string? derivadaA = null) =>
        new(Guid.NewGuid(), "Asunto", EstadoDeConsulta.Abierta, TipoDeExpediente.Postulacion, Guid.NewGuid(), programa,
            persona, derivadaA, "Último", Ahora, Ahora);

    private static ContextoDeAcceso Contexto(string? tipo = "Auditor", bool todos = false, Guid[]? programas = null,
        string[]? permisos = null, Guid[]? conflictos = null, Guid[]? alternos = null) =>
        new(true, tipo, new HashSet<string>(permisos ?? new[] { PermisosDeComunicaciones.ResponderConsultas }),
            todos, programas ?? Array.Empty<Guid>(), (conflictos ?? Array.Empty<Guid>()).ToHashSet(),
            (alternos ?? Array.Empty<Guid>()).ToHashSet());

    [Fact]
    public async Task Bandeja_CombinaConflictosYAlternosLocalesYRemotosYAlcancePorPrograma()
    {
        var programaA = Guid.NewGuid();
        var programaB = Guid.NewGuid();
        var localAlterno = Guid.NewGuid();
        var remotoAlterno = Guid.NewGuid();
        var localConflicto = Guid.NewGuid();
        var remotoConflicto = Guid.NewGuid();
        var sinRelacion = Guid.NewGuid();

        var visibleA = Fila(programaA, sinRelacion);
        var visibleBAlternoRemoto = Fila(programaB, remotoAlterno);
        var visibleBAlternoLocal = Fila(programaB, localAlterno);
        var ocultaRemotoConflicto = Fila(programaA, remotoConflicto);
        var ocultaLocalConflicto = Fila(programaA, localConflicto);
        var ocultaOtroPrograma = Fila(programaB, sinRelacion);
        _lectura.CandidatasDeBandejaAsync(null, null, Arg.Any<CancellationToken>())
            .Returns(Task.FromResult<IReadOnlyList<ResumenDeConsulta>>(new[]
            {
                visibleA, visibleBAlternoRemoto, visibleBAlternoLocal, ocultaRemotoConflicto, ocultaLocalConflicto, ocultaOtroPrograma
            }));
        _conflictos.PersonasConConflictoAsync(_idUsuario, Arg.Any<CancellationToken>())
            .Returns(Task.FromResult<IReadOnlyList<Guid>>(new[] { localConflicto }));
        _conflictos.PersonasComoAlternoAsync(_idUsuario, Arg.Any<CancellationToken>())
            .Returns(Task.FromResult<IReadOnlyList<Guid>>(new[] { localAlterno }));
        _autorizacion.ObtenerAsync(_idUsuario, "PersonalInterno", Arg.Any<CancellationToken>())
            .Returns(Task.FromResult(Result.Exito(Contexto(programas: new[] { programaA },
                conflictos: new[] { remotoConflicto }, alternos: new[] { remotoAlterno }))));

        var resultado = await _casos.Handle(new BandejaDeConsultas(null, null), default);

        resultado.EsExito.Should().BeTrue();
        resultado.Valor.Select(c => c.Id).Should().BeEquivalentTo(new[]
        {
            visibleA.Id, visibleBAlternoRemoto.Id, visibleBAlternoLocal.Id
        });
    }

    [Fact]
    public async Task Bandeja_AdministradorFinancieroSoloVeDerivadasAEl()
    {
        _usuario.Rol.Returns(Consulta.RolAdministradorFinanciero);
        var noDerivada = Fila(Guid.NewGuid(), Guid.NewGuid());
        var derivada = Fila(Guid.NewGuid(), Guid.NewGuid(), Consulta.RolAdministradorFinanciero);
        _lectura.CandidatasDeBandejaAsync(null, null, Arg.Any<CancellationToken>())
            .Returns(Task.FromResult<IReadOnlyList<ResumenDeConsulta>>(new[] { noDerivada, derivada }));
        _autorizacion.ObtenerAsync(_idUsuario, Consulta.RolAdministradorFinanciero, Arg.Any<CancellationToken>())
            .Returns(Task.FromResult(Result.Exito(Contexto(tipo: Consulta.RolAdministradorFinanciero, todos: true))));

        var resultado = await _casos.Handle(new BandejaDeConsultas(null, null), default);

        resultado.Valor.Should().ContainSingle(c => c.Id == derivada.Id);
    }

    [Fact]
    public async Task Bandeja_SinPermiso_Deniega()
    {
        _autorizacion.ObtenerAsync(Arg.Any<UsuarioId>(), Arg.Any<string>(), Arg.Any<CancellationToken>())
            .Returns(Task.FromResult(Result.Exito(ContextoDeAcceso.SinAcceso)));

        (await _casos.Handle(new BandejaDeConsultas(null, null), default)).Error.Should().Be(Error.AccesoDenegado);
    }

    [Fact]
    public async Task Bandeja_AutorizacionNoDisponible_Propaga503()
    {
        _autorizacion.ObtenerAsync(Arg.Any<UsuarioId>(), Arg.Any<string>(), Arg.Any<CancellationToken>())
            .Returns(Task.FromResult(Result.Fallo<ContextoDeAcceso>(AutorizacionErrors.NoDisponible)));

        (await _casos.Handle(new BandejaDeConsultas(null, null), default)).Error.Should().Be(AutorizacionErrors.NoDisponible);
    }

    [Fact]
    public async Task Bandeja_RevocacionDePermiso_AplicaEnLaSiguienteOperacion()
    {
        var permitido = true;
        _autorizacion.ObtenerAsync(Arg.Any<UsuarioId>(), Arg.Any<string>(), Arg.Any<CancellationToken>())
            .Returns(_ => Task.FromResult(Result.Exito(permitido ? Contexto(todos: true) : ContextoDeAcceso.SinAcceso)));
        _lectura.CandidatasDeBandejaAsync(null, null, Arg.Any<CancellationToken>())
            .Returns(Task.FromResult<IReadOnlyList<ResumenDeConsulta>>(Array.Empty<ResumenDeConsulta>()));

        (await _casos.Handle(new BandejaDeConsultas(null, null), default)).EsExito.Should().BeTrue();

        permitido = false;

        (await _casos.Handle(new BandejaDeConsultas(null, null), default)).Error.Should().Be(Error.AccesoDenegado);
    }

    private Consulta ConsultaDe(Guid? dueno = null, string? derivadaA = null, Guid? programa = null)
    {
        var solicitante = new Solicitante(new UsuarioId(dueno ?? Guid.NewGuid()), TipoDeSolicitante.Postulante, Guid.NewGuid(), null);
        var expediente = new ReferenciaDeExpediente(TipoDeExpediente.Postulacion, Guid.NewGuid(), programa ?? Guid.NewGuid());
        var consulta = Consulta.Abrir(solicitante, expediente, "Asunto de prueba", "Hola", null, null, Ahora).Valor;
        if (derivadaA is not null)
            consulta.Derivar(derivadaA, new UsuarioId(Guid.NewGuid()), Ahora).EsExito.Should().BeTrue();
        return consulta;
    }

    [Theory]
    [InlineData("Postulante")]
    [InlineData("Becario")]
    [InlineData("BecarioA")]
    public async Task Externo_ConsultaAjena_DevuelveNoEncontradaSinConsultarAutorizacion(string rol)
    {
        _usuario.Rol.Returns(rol);
        var consulta = ConsultaDe();
        _consultas.ObtenerAsync(consulta.Id, Arg.Any<CancellationToken>()).Returns(Task.FromResult<Consulta?>(consulta));

        var vista = await _casos.Handle(new ObtenerConsulta(consulta.Id), default);
        var adjunto = await _casos.Handle(new DescargarAdjuntoDeConsulta(consulta.Id, consulta.Mensajes[0].Id), default);

        vista.Error.Should().Be(ConsultasErrors.NoEncontrada);
        adjunto.Error.Should().Be(ConsultasErrors.NoEncontrada);
        await _autorizacion.DidNotReceive().ObtenerAsync(Arg.Any<UsuarioId>(), Arg.Any<string>(), Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Personal_SinPermisoFueraDeAlcance_RecibeAccesoDenegado()
    {
        var consulta = ConsultaDe();
        _consultas.ObtenerAsync(consulta.Id, Arg.Any<CancellationToken>()).Returns(Task.FromResult<Consulta?>(consulta));
        _autorizacion.ObtenerAsync(Arg.Any<UsuarioId>(), Arg.Any<string>(), Arg.Any<CancellationToken>())
            .Returns(Task.FromResult(Result.Exito(Contexto(programas: new[] { Guid.NewGuid() }))));

        (await _casos.Handle(new ObtenerConsulta(consulta.Id), default)).Error.Should().Be(Error.AccesoDenegado);
    }

    [Fact]
    public async Task Personal_AutorizacionNoDisponible_Propaga503()
    {
        var consulta = ConsultaDe();
        _consultas.ObtenerAsync(consulta.Id, Arg.Any<CancellationToken>()).Returns(Task.FromResult<Consulta?>(consulta));
        _autorizacion.ObtenerAsync(Arg.Any<UsuarioId>(), Arg.Any<string>(), Arg.Any<CancellationToken>())
            .Returns(Task.FromResult(Result.Fallo<ContextoDeAcceso>(AutorizacionErrors.NoDisponible)));

        (await _casos.Handle(new ObtenerConsulta(consulta.Id), default)).Error.Should().Be(AutorizacionErrors.NoDisponible);
    }

    [Fact]
    public async Task AdministradorFinanciero_SoloAtiendeDerivadasYNoPuedeRederivar()
    {
        _usuario.Rol.Returns(Consulta.RolAdministradorFinanciero);
        var noDerivada = ConsultaDe();
        var derivada = ConsultaDe(derivadaA: Consulta.RolAdministradorFinanciero);
        _consultas.ObtenerAsync(noDerivada.Id, Arg.Any<CancellationToken>()).Returns(Task.FromResult<Consulta?>(noDerivada));
        _consultas.ObtenerAsync(derivada.Id, Arg.Any<CancellationToken>()).Returns(Task.FromResult<Consulta?>(derivada));
        _autorizacion.ObtenerAsync(Arg.Any<UsuarioId>(), Consulta.RolAdministradorFinanciero, Arg.Any<CancellationToken>())
            .Returns(Task.FromResult(Result.Exito(Contexto(tipo: Consulta.RolAdministradorFinanciero, todos: true))));

        (await _casos.Handle(new ObtenerConsulta(noDerivada.Id), default)).Error.Should().Be(Error.AccesoDenegado);
        (await _casos.Handle(new ObtenerConsulta(derivada.Id), default)).EsExito.Should().BeTrue();
        (await _casos.Handle(new DerivarConsulta(derivada.Id, Consulta.RolAdministradorFinanciero), default))
            .Error.Should().Be(Error.AccesoDenegado);
    }
}

public sealed class RecordatoriosAutorizacionTests
{
    private static readonly DateTimeOffset Ahora = new(2026, 12, 1, 12, 0, 0, TimeSpan.Zero);
    private static readonly Guid Programa = Guid.NewGuid();

    private readonly IPoliticasDeComunicacionRepository _politicas = Substitute.For<IPoliticasDeComunicacionRepository>();
    private readonly IHorarioDeLaFundacion _horario = Substitute.For<IHorarioDeLaFundacion>();
    private readonly IAutorizacion _autorizacion = Substitute.For<IAutorizacion>();
    private readonly IUsuarioActual _usuario = Substitute.For<IUsuarioActual>();
    private readonly ManejadorDeConsultaDePolitica _consulta;

    public RecordatoriosAutorizacionTests()
    {
        _usuario.Id.Returns(new UsuarioId(Guid.NewGuid()));
        _usuario.Rol.Returns("PersonalInterno");
        _horario.Hoy.Returns(DateOnly.FromDateTime(Ahora.UtcDateTime));
        _horario.ALaHoraLocal(Arg.Any<DateTimeOffset>()).Returns(ci => ci.Arg<DateTimeOffset>());
        _politicas.ObtenerAsync(Arg.Any<Guid>(), Arg.Any<CancellationToken>())
            .Returns(Task.FromResult<PoliticaDeComunicacion?>(null));
        _consulta = new ManejadorDeConsultaDePolitica(_politicas, _horario, _usuario, _autorizacion);
    }

    private static ContextoDeAcceso Contexto(bool todos = false, Guid[]? programas = null, string[]? permisos = null) =>
        new(true, "Auditor", new HashSet<string>(permisos ?? new[] { PermisosDeComunicaciones.ConfigurarComunicacionesDelPrograma }),
            todos, programas ?? Array.Empty<Guid>());

    private void Autorizar(ContextoDeAcceso contexto) =>
        _autorizacion.ObtenerAsync(Arg.Any<UsuarioId>(), Arg.Any<string>(), Arg.Any<CancellationToken>())
            .Returns(Task.FromResult(Result.Exito(contexto)));

    [Fact]
    public async Task ConsultaDePolitica_SinPermiso_Deniega()
    {
        Autorizar(Contexto(todos: true, permisos: Array.Empty<string>()));

        (await _consulta.Handle(new ObtenerPoliticaDeComunicacion(Programa), default)).Error.Should().Be(Error.AccesoDenegado);
    }

    [Fact]
    public async Task ConsultaDePolitica_FueraDeAlcance_Deniega()
    {
        Autorizar(Contexto(programas: new[] { Guid.NewGuid() }));

        (await _consulta.Handle(new ObtenerPoliticaDeComunicacion(Programa), default)).Error.Should().Be(Error.AccesoDenegado);
    }

    [Fact]
    public async Task ConsultaDePolitica_ConPermisoYAlcance_DevuelveLaPolitica()
    {
        Autorizar(Contexto(programas: new[] { Programa }));

        var resultado = await _consulta.Handle(new ObtenerPoliticaDeComunicacion(Programa), default);

        resultado.EsExito.Should().BeTrue();
        resultado.Valor.ProgramaId.Should().Be(Programa);
        await _autorizacion.Received(1).ObtenerAsync(_usuario.Id, "PersonalInterno", Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task ConsultaDePolitica_AutorizacionNoDisponible_Propaga503()
    {
        _autorizacion.ObtenerAsync(Arg.Any<UsuarioId>(), Arg.Any<string>(), Arg.Any<CancellationToken>())
            .Returns(Task.FromResult(Result.Fallo<ContextoDeAcceso>(AutorizacionErrors.NoDisponible)));

        (await _consulta.Handle(new ObtenerPoliticaDeComunicacion(Programa), default)).Error
            .Should().Be(AutorizacionErrors.NoDisponible);
    }

    [Fact]
    public async Task ConsultaDePolitica_RevocacionDePermiso_AplicaEnLaSiguienteOperacion()
    {
        var permitido = false;
        _autorizacion.ObtenerAsync(Arg.Any<UsuarioId>(), Arg.Any<string>(), Arg.Any<CancellationToken>())
            .Returns(_ => Task.FromResult(Result.Exito(permitido ? Contexto(programas: new[] { Programa }) : ContextoDeAcceso.SinAcceso)));

        (await _consulta.Handle(new ObtenerPoliticaDeComunicacion(Programa), default)).Error.Should().Be(Error.AccesoDenegado);

        permitido = true;
        (await _consulta.Handle(new ObtenerPoliticaDeComunicacion(Programa), default)).EsExito.Should().BeTrue();

        permitido = false;
        (await _consulta.Handle(new ObtenerPoliticaDeComunicacion(Programa), default)).Error.Should().Be(Error.AccesoDenegado);
    }

    [Fact]
    public async Task CambiarAntelaciones_ValidaConfigurarComunicacionesDelProgramaYAlcance()
    {
        var plazos = Substitute.For<IPlazosRepository>();
        var notificaciones = Substitute.For<INotificacionesRepository>();
        var directorio = Substitute.For<IDirectorioDeDestinatarios>();
        var canales = Substitute.For<ICanalesDelPrograma>();
        var reloj = Substitute.For<IReloj>();
        reloj.Ahora.Returns(Ahora);
        var politicas = Substitute.For<IPoliticasDeComunicacionRepository>();
        politicas.ObtenerAsync(Arg.Any<Guid>(), Arg.Any<CancellationToken>())
            .Returns(Task.FromResult<PoliticaDeComunicacion?>(null));
        var manejadores = new ManejadoresDeRecordatorios(new CatalogoDePlazos(), plazos, politicas, notificaciones,
            directorio, canales, _horario, _usuario, reloj, _autorizacion);

        Autorizar(Contexto(todos: true, permisos: Array.Empty<string>()));
        (await manejadores.Handle(new CambiarAntelacionesDelPrograma(Programa, new[] { 3 }), default))
            .Error.Should().Be(Error.AccesoDenegado);

        Autorizar(Contexto(programas: new[] { Guid.NewGuid() }));
        (await manejadores.Handle(new CambiarAntelacionesDelPrograma(Programa, new[] { 3 }), default))
            .Error.Should().Be(Error.AccesoDenegado);

        Autorizar(Contexto(programas: new[] { Programa }));
        var resultado = await manejadores.Handle(new CambiarAntelacionesDelPrograma(Programa, new[] { 3 }), default);
        resultado.EsExito.Should().BeTrue();
        resultado.Valor.Antelaciones.Should().Equal(3);
        politicas.Received(1).Agregar(Arg.Any<PoliticaDeComunicacion>());
    }
}
