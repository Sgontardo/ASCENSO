using System.Text.Json;
using Ascenso.Comunicaciones.Application.Abstracciones;
using Ascenso.Comunicaciones.Application.Notificaciones;
using Ascenso.Comunicaciones.Domain.Comun;
using Ascenso.Comunicaciones.Domain.Notificaciones;
using NSubstitute;

namespace Ascenso.Comunicaciones.Application.Tests.Notificaciones;

public class ManejadoresDeNotificacionesTests
{
    private static readonly DateTimeOffset Ahora = new(2026, 10, 1, 12, 0, 0, TimeSpan.Zero);

    private readonly List<Notificacion> _guardadas = new();
    private readonly INotificacionesRepository _repositorio = Substitute.For<INotificacionesRepository>();
    private readonly IDirectorioDeDestinatarios _directorio = Substitute.For<IDirectorioDeDestinatarios>();
    private readonly ICanalDeEnvio _correo = Substitute.For<ICanalDeEnvio>();
    private readonly IPoliticaDeReintentos _reintentos = Substitute.For<IPoliticaDeReintentos>();
    private readonly ManejadoresDeNotificaciones _manejadores;

    public ManejadoresDeNotificacionesTests()
    {
        _repositorio.When(r => r.Agregar(Arg.Any<Notificacion>())).Do(c => _guardadas.Add(c.Arg<Notificacion>()));
        _repositorio.ExisteAsync(Arg.Any<Guid>(), Arg.Any<UsuarioId>(), Arg.Any<string>(), Arg.Any<CancellationToken>())
            .Returns(c => _guardadas.Any(n => n.EventoOrigen.Id == c.ArgAt<Guid>(0) && n.Destinatario.CuentaId == c.ArgAt<UsuarioId>(1)
                                              && n.Tipo == c.ArgAt<string>(2)));
        _repositorio.ObtenerAsync(Arg.Any<NotificacionId>(), Arg.Any<CancellationToken>())
            .Returns(c => _guardadas.SingleOrDefault(n => n.Id == c.Arg<NotificacionId>()));
        var canales = Substitute.For<ICanalesDelPrograma>();
        canales.AdicionalesAsync(Arg.Any<Guid?>(), Arg.Any<CancellationToken>()).Returns(Array.Empty<Canal>());
        _correo.Canal.Returns(Canal.Correo);
        _reintentos.MaximoDeIntentos.Returns(3);
        var reloj = Substitute.For<IReloj>();
        reloj.Ahora.Returns(Ahora);
        _manejadores = new ManejadoresDeNotificaciones(new CatalogoDeNotificaciones(), _repositorio, _directorio, canales,
            new[] { _correo }, _reintentos, Substitute.For<IUsuarioActual>(), reloj);
    }

    private void Directorio(DestinatarioSolicitado solicitado, params DestinatarioResuelto[] resueltos) =>
        _directorio.ResolverAsync(solicitado, Arg.Any<CancellationToken>())
            .Returns(Result.Exito<IReadOnlyList<DestinatarioResuelto>>(resueltos));

    private static NotificarHito DesembolsoPagado(Guid eventoId, Guid becario, Guid? programa = null) =>
        new(eventoId, "DesembolsoPagado", Ahora, JsonSerializer.SerializeToElement(
            new { becarioId = becario, monto = 10m, moneda = "USD", programaId = programa }, new JsonSerializerOptions(JsonSerializerDefaults.Web)));

    [Fact]
    public async Task CA_62_5_ElMismoEventoDosVeces_UnaSolaNotificacion()
    {
        var becario = Guid.NewGuid();
        Directorio(DestinatarioSolicitado.Becario(becario), new DestinatarioResuelto(UsuarioId.Nuevo(), TipoDeDestinatario.Becario, "Ana", "ana@correo.com"));
        var evento = Guid.NewGuid();

        (await _manejadores.Handle(DesembolsoPagado(evento, becario), default)).Valor.Should().Be(1);
        (await _manejadores.Handle(DesembolsoPagado(evento, becario), default)).Valor.Should().Be(0);

        _guardadas.Should().ContainSingle();
    }

    [Fact]
    public async Task EventosDistintosParaElMismoDestinatario_DosNotificaciones()
    {
        var becario = Guid.NewGuid();
        Directorio(DestinatarioSolicitado.Becario(becario), new DestinatarioResuelto(UsuarioId.Nuevo(), TipoDeDestinatario.Becario, "Ana", "ana@correo.com"));

        await _manejadores.Handle(DesembolsoPagado(Guid.NewGuid(), becario), default);
        await _manejadores.Handle(DesembolsoPagado(Guid.NewGuid(), becario), default);

        _guardadas.Should().HaveCount(2);
    }

    [Fact]
    public async Task FA_4_SinCorreo_SoloEnLaPlataformaYSeAvisaAlCoordinador()
    {
        var becario = Guid.NewGuid();
        var programa = Guid.NewGuid();
        var coordinador = new DestinatarioResuelto(UsuarioId.Nuevo(), TipoDeDestinatario.Interno, "Coord", "coord@ucab.edu.ve");
        Directorio(DestinatarioSolicitado.Becario(becario), new DestinatarioResuelto(UsuarioId.Nuevo(), TipoDeDestinatario.Becario, "Ana", null));
        Directorio(DestinatarioSolicitado.CoordinadorDe(programa), coordinador);

        (await _manejadores.Handle(DesembolsoPagado(Guid.NewGuid(), becario, programa), default)).Valor.Should().Be(2);

        _guardadas.Single(n => n.Tipo == "DesembolsoPagado").Entregas.Should().BeEmpty();
        _guardadas.Single(n => n.Tipo == CatalogoDeNotificaciones.TipoDestinatarioSinCorreo)
            .Destinatario.CuentaId.Should().Be(coordinador.CuentaId);
    }

    [Fact]
    public async Task SinDirectorio_ElEventoSeReintentaMasTarde()
    {
        _directorio.ResolverAsync(Arg.Any<DestinatarioSolicitado>(), Arg.Any<CancellationToken>())
            .Returns(Result.Fallo<IReadOnlyList<DestinatarioResuelto>>(new Error("Integracion.DirectorioNoDisponible", "caído")));

        var resultado = await _manejadores.Handle(DesembolsoPagado(Guid.NewGuid(), Guid.NewGuid()), default);

        resultado.Error.Codigo.Should().StartWith("Integracion.");
        _guardadas.Should().BeEmpty();
    }

    [Fact]
    public async Task Enviar_FallaDelProveedor_SumaUnIntentoSinExcepciones()
    {
        var becario = Guid.NewGuid();
        Directorio(DestinatarioSolicitado.Becario(becario), new DestinatarioResuelto(UsuarioId.Nuevo(), TipoDeDestinatario.Becario, "Ana", "ana@correo.com"));
        await _manejadores.Handle(DesembolsoPagado(Guid.NewGuid(), becario), default);
        _correo.EnviarAsync(Arg.Any<Notificacion>(), Arg.Any<string>(), Arg.Any<CancellationToken>())
            .Returns<Result>(_ => throw new InvalidOperationException("SMTP caído"));

        (await _manejadores.Handle(new EnviarNotificacion(_guardadas[0].Id.Valor), default)).EsExito.Should().BeTrue();

        var entrega = _guardadas[0].EntregaPor(Canal.Correo)!;
        entrega.Intentos.Should().Be(1);
        entrega.UltimoError.Should().Be("SMTP caído");
        entrega.Estado.Should().Be(EstadoDeEntrega.Pendiente);
    }

    [Fact]
    public async Task Enviar_Exitoso_QuedaEnviada()
    {
        var becario = Guid.NewGuid();
        Directorio(DestinatarioSolicitado.Becario(becario), new DestinatarioResuelto(UsuarioId.Nuevo(), TipoDeDestinatario.Becario, "Ana", "ana@correo.com"));
        await _manejadores.Handle(DesembolsoPagado(Guid.NewGuid(), becario), default);
        _correo.EnviarAsync(Arg.Any<Notificacion>(), Arg.Any<string>(), Arg.Any<CancellationToken>()).Returns(Result.Exito());

        await _manejadores.Handle(new EnviarNotificacion(_guardadas[0].Id.Valor), default);

        _guardadas[0].Estado.Should().Be(EstadoDeNotificacion.Enviada);
        await _correo.Received(1).EnviarAsync(_guardadas[0], "Desembolso pagado", Arg.Any<CancellationToken>());
    }
}
