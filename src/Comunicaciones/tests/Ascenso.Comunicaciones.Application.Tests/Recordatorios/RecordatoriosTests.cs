using System.Text.Json;
using Ascenso.Comunicaciones.Application.Abstracciones;
using Ascenso.Comunicaciones.Application.Notificaciones;
using Ascenso.Comunicaciones.Application.Recordatorios;
using Ascenso.Comunicaciones.Domain.Comun;
using Ascenso.Comunicaciones.Domain.Notificaciones;
using Ascenso.Comunicaciones.Domain.Recordatorios;
using NSubstitute;

namespace Ascenso.Comunicaciones.Application.Tests.Recordatorios;

public class CatalogoDePlazosTests
{
    private static readonly CatalogoDePlazos Catalogo = new();

    private static JsonElement Json(object valor) => JsonSerializer.SerializeToElement(valor, new JsonSerializerOptions(JsonSerializerDefaults.Web));

    [Fact]
    public void DocumentoRechazado_AbreLaSubsanacionDelPostulanteConSuFechaLimite()
    {
        var documento = Guid.NewGuid();
        var persona = Guid.NewGuid();
        var limite = new DateTimeOffset(2026, 12, 15, 23, 59, 0, TimeSpan.Zero);

        var accion = Catalogo.Traducir("DocumentoRechazado", Json(new
        {
            postulacionId = Guid.NewGuid(), documentoId = documento, programaId = Guid.NewGuid(), personaId = persona,
            fechaLimiteSubsanacion = limite
        })).Should().ContainSingle().Subject;

        accion.Should().BeEquivalentTo(new { Operacion = OperacionSobrePlazo.Abrir, Tipo = TipoDePlazo.Subsanacion,
            ReferenciaId = documento, ResponsableId = persona, FechaLimite = limite });
    }

    [Theory]
    [InlineData("OfertaAceptada", OperacionSobrePlazo.Cumplir)]
    [InlineData("OfertaRechazada", OperacionSobrePlazo.Cumplir)]
    [InlineData("OfertaExpirada", OperacionSobrePlazo.Anular)]
    public void LaRespuestaALaOferta_CumpleOAnulaElPlazo(string evento, OperacionSobrePlazo operacion)
    {
        var oferta = Guid.NewGuid();
        Catalogo.Traducir(evento, Json(new { ofertaId = oferta })).Should().ContainSingle()
            .Which.Should().BeEquivalentTo(new { Operacion = operacion, Tipo = TipoDePlazo.RespuestaAOferta, ReferenciaId = oferta });
    }

    [Fact]
    public void CompromisoRequerido_AbreElPlazoDelBecario() =>
        Catalogo.Traducir("CompromisoRequerido", Json(new
        {
            compromisoId = Guid.NewGuid(), becarioId = Guid.NewGuid(), programaId = Guid.NewGuid(),
            fechaLimiteDeEntrega = DateTimeOffset.UtcNow
        })).Single().TipoDeResponsable.Should().Be(TipoDeDestinatario.Becario);

    [Fact]
    public void SinLaFechaLimite_ElEventoEsIlegible() =>
        FluentActions.Invoking(() => Catalogo.Traducir("OfertaEmitida",
                Json(new { ofertaId = Guid.NewGuid(), postulanteId = Guid.NewGuid(), programaId = Guid.NewGuid() })))
            .Should().Throw<FormatException>();

    [Fact]
    public void UnEventoQueNoTocaPlazos_NoSeConoce() => Catalogo.Conoce("DesembolsoPagado").Should().BeFalse();
}

public class ManejadoresDeRecordatoriosTests
{
    private static readonly DateTimeOffset Ahora = new(2026, 12, 1, 12, 0, 0, TimeSpan.Zero);
    private static readonly Guid Programa = Guid.NewGuid();

    private readonly List<Plazo> _plazos = new();
    private readonly List<Notificacion> _notificaciones = new();
    private readonly IPoliticasDeComunicacionRepository _politicas = Substitute.For<IPoliticasDeComunicacionRepository>();
    private readonly IDirectorioDeDestinatarios _directorio = Substitute.For<IDirectorioDeDestinatarios>();
    private readonly IUsuarioActual _usuario = Substitute.For<IUsuarioActual>();
    private readonly ManejadoresDeRecordatorios _manejadores;

    public ManejadoresDeRecordatoriosTests()
    {
        var plazos = Substitute.For<IPlazosRepository>();
        plazos.When(r => r.Agregar(Arg.Any<Plazo>())).Do(c => _plazos.Add(c.Arg<Plazo>()));
        plazos.PendientesDeAsync(Arg.Any<TipoDePlazo>(), Arg.Any<Guid>(), Arg.Any<CancellationToken>())
            .Returns(c => _plazos.Where(p => p.Tipo == c.Arg<TipoDePlazo>() && p.ReferenciaId == c.Arg<Guid>()
                                             && p.Estado == EstadoDePlazo.Pendiente).ToList());
        plazos.ObtenerAsync(Arg.Any<PlazoId>(), Arg.Any<CancellationToken>()).Returns(c => _plazos.SingleOrDefault(p => p.Id == c.Arg<PlazoId>()));

        var notificaciones = Substitute.For<INotificacionesRepository>();
        notificaciones.When(r => r.Agregar(Arg.Any<Notificacion>())).Do(c => _notificaciones.Add(c.Arg<Notificacion>()));
        _directorio.ResolverAsync(Arg.Any<DestinatarioSolicitado>(), Arg.Any<CancellationToken>()).Returns(c =>
            Result.Exito<IReadOnlyList<DestinatarioResuelto>>(new[]
            {
                new DestinatarioResuelto(new UsuarioId(c.Arg<DestinatarioSolicitado>().Id!.Value), TipoDeDestinatario.Postulante, "Ana", "ana@prueba.test")
            }));
        var canales = Substitute.For<ICanalesDelPrograma>();
        canales.AdicionalesAsync(Arg.Any<Guid?>(), Arg.Any<CancellationToken>()).Returns(Array.Empty<Canal>());
        var horario = Substitute.For<IHorarioDeLaFundacion>();
        horario.Hoy.Returns(DateOnly.FromDateTime(Ahora.UtcDateTime));
        horario.ALaHoraLocal(Arg.Any<DateTimeOffset>()).Returns(c => c.Arg<DateTimeOffset>());
        var reloj = Substitute.For<IReloj>();
        reloj.Ahora.Returns(Ahora);

        _manejadores = new ManejadoresDeRecordatorios(new CatalogoDePlazos(), plazos, _politicas, notificaciones, _directorio,
            canales, horario, _usuario, reloj);
    }

    private static JsonElement Oferta(Guid oferta, DateTimeOffset limite) => JsonSerializer.SerializeToElement(new
    {
        ofertaId = oferta, postulanteId = Guid.NewGuid(), programaId = Programa, fechaLimiteDeRespuesta = limite
    }, new JsonSerializerOptions(JsonSerializerDefaults.Web));

    private async Task<Plazo> AbrirOferta(DateTimeOffset limite)
    {
        var oferta = Guid.NewGuid();
        (await _manejadores.Handle(new AplicarEventoDePlazos(Guid.NewGuid(), "OfertaEmitida", Oferta(oferta, limite)), default))
            .Valor.Should().Be(1);
        return _plazos.Single(p => p.ReferenciaId == oferta);
    }

    [Fact]
    public async Task ElMismoEventoDosVeces_AbreUnSoloPlazo()
    {
        var oferta = Guid.NewGuid();
        await _manejadores.Handle(new AplicarEventoDePlazos(Guid.NewGuid(), "OfertaEmitida", Oferta(oferta, Ahora.AddDays(7))), default);
        await _manejadores.Handle(new AplicarEventoDePlazos(Guid.NewGuid(), "OfertaEmitida", Oferta(oferta, Ahora.AddDays(7))), default);

        _plazos.Should().ContainSingle();
    }

    [Fact]
    public async Task CA_63_1_SieteDiasAntes_CreaElRecordatorioYLoAnota()
    {
        var plazo = await AbrirOferta(Ahora.AddDays(7));

        (await _manejadores.Handle(new RecordarPlazo(plazo.Id.Valor), default)).Valor.Should().BeTrue();

        var notificacion = _notificaciones.Should().ContainSingle().Subject;
        notificacion.Tipo.Should().Be("RecordatorioRespuestaAOferta");
        notificacion.Contenido.QueOcurrio.Should().Contain("Faltan 7 días");
        notificacion.Contenido.Accion.FechaLimite.Should().Be(Ahora.AddDays(7));
        plazo.RecordatoriosEnviados.Should().Equal(7);
        (await _manejadores.Handle(new RecordarPlazo(plazo.Id.Valor), default)).Valor.Should().BeFalse();
    }

    [Fact]
    public async Task FA_1_UnPlazoCumplido_NoSeRecuerda()
    {
        var plazo = await AbrirOferta(Ahora.AddDays(2));
        await _manejadores.Handle(new AplicarEventoDePlazos(Guid.NewGuid(), "OfertaAceptada",
            JsonSerializer.SerializeToElement(new { ofertaId = plazo.ReferenciaId })), default);

        (await _manejadores.Handle(new RecordarPlazo(plazo.Id.Valor), default)).Valor.Should().BeFalse();
        _notificaciones.Should().BeEmpty();
    }

    [Fact]
    public async Task UsaLasAntelacionesDelPrograma()
    {
        var politica = PoliticaDeComunicacion.PorDefecto(Programa, Ahora.AddDays(-10));
        politica.CambiarAntelaciones(new[] { 5 }, DateOnly.FromDateTime(Ahora.AddDays(-5).UtcDateTime), Ahora.AddDays(-5));
        _politicas.ObtenerAsync(Programa, Arg.Any<CancellationToken>()).Returns(politica);

        var sieteDias = await AbrirOferta(Ahora.AddDays(7));
        var cincoDias = await AbrirOferta(Ahora.AddDays(5));

        (await _manejadores.Handle(new RecordarPlazo(sieteDias.Id.Valor), default)).Valor.Should().BeFalse();
        (await _manejadores.Handle(new RecordarPlazo(cincoDias.Id.Valor), default)).Valor.Should().BeTrue();
    }

    [Fact]
    public async Task CambiarAntelaciones_LaDireccionPuede()
    {
        _usuario.Rol.Returns("Direccion");

        var resultado = await _manejadores.Handle(new CambiarAntelacionesDelPrograma(Programa, new[] { 3 }), default);

        resultado.Valor.Antelaciones.Should().Equal(3);
        resultado.Valor.AntelacionesDeHoy.Should().Equal(7, 2);
        resultado.Valor.VigenteDesde.Should().Be(DateOnly.FromDateTime(Ahora.AddDays(1).UtcDateTime));
        _politicas.Received(1).Agregar(Arg.Any<PoliticaDeComunicacion>());
    }

    [Fact]
    public async Task CambiarAntelaciones_UnCoordinadorDeOtroPrograma_NoPuede()
    {
        _usuario.Rol.Returns("Coordinador");
        _usuario.Id.Returns(UsuarioId.Nuevo());

        (await _manejadores.Handle(new CambiarAntelacionesDelPrograma(Programa, new[] { 3 }), default))
            .Error.Should().Be(Error.AccesoDenegado);
    }

    [Fact]
    public async Task CambiarAntelaciones_ElCoordinadorDelPrograma_Puede()
    {
        var coordinador = Guid.NewGuid();
        _usuario.Rol.Returns("Coordinador");
        _usuario.Id.Returns(new UsuarioId(coordinador));
        _directorio.ResolverAsync(DestinatarioSolicitado.CoordinadorDe(Programa), Arg.Any<CancellationToken>()).Returns(
            Result.Exito<IReadOnlyList<DestinatarioResuelto>>(new[]
            {
                new DestinatarioResuelto(new UsuarioId(coordinador), TipoDeDestinatario.Interno, "Coordinador", null)
            }));

        (await _manejadores.Handle(new CambiarAntelacionesDelPrograma(Programa, new[] { 3 }), default)).EsExito.Should().BeTrue();
    }
}
