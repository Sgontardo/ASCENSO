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
/// Tareas 1.3 y 1.4: los casos de consultas propagan el fallo del almacén de archivos (503) sin confirmar
/// cambios, respetan los feriados configurados al contar días hábiles y devuelven 404 si el adjunto no existe.
/// </summary>
public sealed class CasosDeConsultasAdjuntosYFeriadosTests
{
    private static readonly DateTimeOffset Ahora = new(2026, 12, 14, 16, 0, 0, TimeSpan.Zero);
    private static readonly Guid Programa = Guid.NewGuid();
    private static readonly Guid Postulacion = Guid.NewGuid();
    private static readonly byte[] Pdf = "%PDF-1.7 contenido"u8.ToArray();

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

    public CasosDeConsultasAdjuntosYFeriadosTests()
    {
        _usuario.Id.Returns(_idUsuario);
        _usuario.Rol.Returns("Postulante");
        _reloj.Ahora.Returns(Ahora);
        _horario.Hoy.Returns(DateOnly.FromDateTime(Ahora.UtcDateTime));
        _horario.ALaHoraLocal(Arg.Any<DateTimeOffset>()).Returns(ci => ci.Arg<DateTimeOffset>());
        _horario.Feriados.Returns(new HashSet<DateOnly>());
        _politicaDeAdjuntos.TamanoMaximoEnBytes.Returns(10 * 1024 * 1024);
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
        _consultas.AbiertaConIdClienteAsync(Arg.Any<UsuarioId>(), Arg.Any<Guid>(), Arg.Any<CancellationToken>())
            .Returns(Task.FromResult<Consulta?>(null));
        _casos = new CasosDeConsultas(_consultas, _expedientes, _conflictos, _adjuntos, _politicaDeAdjuntos, _lectura,
            _emisor, _politicas, _horario, _directorio, _usuario, _reloj, _autorizacion);
    }

    private Consulta ConsultaDe(DateTimeOffset desde, AdjuntoDeMensaje? adjunto = null) =>
        Consulta.Abrir(new Solicitante(_idUsuario, TipoDeSolicitante.Postulante, Guid.NewGuid(), null),
            new ReferenciaDeExpediente(TipoDeExpediente.Postulacion, Postulacion, Programa), "Asunto de prueba", "Hola", adjunto, null, desde).Valor;

    private void ExpedientePropio()
    {
        _expedientes.DelSolicitanteAsync(Arg.Any<UsuarioId>(), Arg.Any<TipoDeExpediente>(), Arg.Any<Guid>(), Arg.Any<CancellationToken>())
            .Returns(Task.FromResult<(Solicitante, ReferenciaDeExpediente)?>((
                new Solicitante(_idUsuario, TipoDeSolicitante.Postulante, Guid.NewGuid(), null),
                new ReferenciaDeExpediente(TipoDeExpediente.Postulacion, Postulacion, Programa))));
    }

    [Fact]
    public async Task AbrirConsulta_SiElAlmacenFalla_DevuelveErrorYNoAgregaLaConsulta()
    {
        ExpedientePropio();
        _adjuntos.GuardarAsync(Arg.Any<Guid>(), Arg.Any<Guid>(), Arg.Any<string>(), Arg.Any<byte[]>(), Arg.Any<CancellationToken>())
            .Returns(Result.Fallo(AlmacenDeArchivosErrors.NoDisponible));

        var resultado = await _casos.Handle(new AbrirConsulta("Postulacion", Postulacion, "Asunto", "Hola", null,
            new ArchivoSubido("constancia.pdf", Pdf)), default);

        resultado.Error.Should().Be(AlmacenDeArchivosErrors.NoDisponible);
        await _adjuntos.Received(1).GuardarAsync(Arg.Any<Guid>(), Arg.Any<Guid>(), "application/pdf", Pdf, Arg.Any<CancellationToken>());
        _consultas.DidNotReceive().Agregar(Arg.Any<Consulta>());
    }

    [Fact]
    public async Task EscribirEnConsulta_ConAdjuntoSiElAlmacenFalla_DevuelveError()
    {
        var consulta = ConsultaDe(Ahora);
        _consultas.ObtenerAsync(consulta.Id, Arg.Any<CancellationToken>()).Returns(Task.FromResult<Consulta?>(consulta));
        _adjuntos.GuardarAsync(Arg.Any<Guid>(), Arg.Any<Guid>(), Arg.Any<string>(), Arg.Any<byte[]>(), Arg.Any<CancellationToken>())
            .Returns(Result.Fallo(AlmacenDeArchivosErrors.NoDisponible));

        var resultado = await _casos.Handle(new EscribirEnConsulta(consulta.Id, "Otro mensaje", null,
            new ArchivoSubido("constancia.pdf", Pdf)), default);

        resultado.Error.Should().Be(AlmacenDeArchivosErrors.NoDisponible);
        await _adjuntos.Received(1).GuardarAsync(consulta.Id, Arg.Any<Guid>(), "application/pdf", Pdf, Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task ResponderConsulta_ConAdjuntoSiElAlmacenFalla_DevuelveError()
    {
        var consulta = ConsultaDe(Ahora);
        _consultas.ObtenerAsync(consulta.Id, Arg.Any<CancellationToken>()).Returns(Task.FromResult<Consulta?>(consulta));
        _usuario.Rol.Returns("Coordinador");
        _autorizacion.ObtenerAsync(Arg.Any<UsuarioId>(), Arg.Any<string>(), Arg.Any<CancellationToken>())
            .Returns(Task.FromResult(Result.Exito(new ContextoDeAcceso(true, "Coordinador",
                new HashSet<string> { PermisosDeComunicaciones.ResponderConsultas }, true, Array.Empty<Guid>()))));
        _adjuntos.GuardarAsync(Arg.Any<Guid>(), Arg.Any<Guid>(), Arg.Any<string>(), Arg.Any<byte[]>(), Arg.Any<CancellationToken>())
            .Returns(Result.Fallo(AlmacenDeArchivosErrors.NoDisponible));

        var resultado = await _casos.Handle(new ResponderConsulta(consulta.Id, "Respuesta", null,
            new ArchivoSubido("constancia.pdf", Pdf)), default);

        resultado.Error.Should().Be(AlmacenDeArchivosErrors.NoDisponible);
        await _adjuntos.Received(1).GuardarAsync(consulta.Id, Arg.Any<Guid>(), "application/pdf", Pdf, Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task DescargarAdjunto_SiElAlmacenFalla_DevuelveErrorY_SiNoExisteDevuelveNoEncontrada()
    {
        var adjunto = AdjuntoDeMensaje.Crear("constancia.pdf", Pdf, 1024 * 1024).Valor;
        var solicitante = new Solicitante(_idUsuario, TipoDeSolicitante.Postulante, Guid.NewGuid(), null);
        var consulta = Consulta.Abrir(solicitante, new ReferenciaDeExpediente(TipoDeExpediente.Postulacion, Postulacion, Programa),
            "Asunto", "Hola", adjunto, null, Ahora).Valor;
        var mensajeId = consulta.Mensajes[0].Id;
        _consultas.ObtenerAsync(consulta.Id, Arg.Any<CancellationToken>()).Returns(Task.FromResult<Consulta?>(consulta));
        _adjuntos.LeerAsync(consulta.Id, adjunto.Id, Arg.Any<CancellationToken>())
            .Returns(Result.Fallo<byte[]?>(AlmacenDeArchivosErrors.NoDisponible));

        var fallo = await _casos.Handle(new DescargarAdjuntoDeConsulta(consulta.Id, mensajeId), default);

        fallo.Error.Should().Be(AlmacenDeArchivosErrors.NoDisponible);

        _adjuntos.LeerAsync(consulta.Id, adjunto.Id, Arg.Any<CancellationToken>())
            .Returns(Task.FromResult(Result.Exito<byte[]?>(null)));
        var noEncontrado = await _casos.Handle(new DescargarAdjuntoDeConsulta(consulta.Id, mensajeId), default);
        noEncontrado.Error.Should().Be(ConsultasErrors.NoEncontrada);

        _adjuntos.LeerAsync(consulta.Id, adjunto.Id, Arg.Any<CancellationToken>())
            .Returns(Task.FromResult(Result.Exito<byte[]?>(Pdf)));
        var descargado = await _casos.Handle(new DescargarAdjuntoDeConsulta(consulta.Id, mensajeId), default);
        descargado.EsExito.Should().BeTrue();
        descargado.Valor.Contenido.Should().Equal(Pdf);
        descargado.Valor.Nombre.Should().Be("constancia.pdf");
    }

    [Fact]
    public async Task DetectarConsultasSinRespuesta_ExcluyeLosFeriadosConfigurados()
    {
        var desde = new DateTimeOffset(2026, 12, 8, 16, 0, 0, TimeSpan.Zero);
        var hasta = new DateTimeOffset(2026, 12, 14, 16, 0, 0, TimeSpan.Zero);
        _reloj.Ahora.Returns(hasta);
        _horario.Feriados.Returns(new HashSet<DateOnly> { new(2026, 12, 9) });
        var consulta = Consulta.Abrir(new Solicitante(_idUsuario, TipoDeSolicitante.Postulante, Guid.NewGuid(), null),
            new ReferenciaDeExpediente(TipoDeExpediente.Postulacion, Postulacion, Programa), "Asunto", "Hola", null, null, desde).Valor;
        consulta.LimpiarEventos();
        _consultas.AbiertasSinAvisoAsync(Arg.Any<CancellationToken>())
            .Returns(Task.FromResult<IReadOnlyList<Guid>>(new[] { consulta.Id }));
        _consultas.ObtenerAsync(consulta.Id, Arg.Any<CancellationToken>()).Returns(Task.FromResult<Consulta?>(consulta));

        var resultado = await _casos.Handle(new DetectarConsultasSinRespuesta(), default);

        resultado.EsExito.Should().BeTrue();
        resultado.Valor.Should().Be(1);
        consulta.EventosPendientes.OfType<ConsultaSinRespuestaDetectada>().Should().ContainSingle()
            .Which.DiasHabiles.Should().Be(3);
    }
}
