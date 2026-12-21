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

    [Fact]
    public void HU_64_EvaluadorAsignado_LeeLoteIdOpcional()
    {
        var lote = Guid.NewGuid();
        object Evento(Guid? loteId) => new
        {
            evaluacionId = new { valor = Guid.NewGuid() }, programaId = new { valor = Guid.NewGuid() },
            cicloId = new { valor = Guid.NewGuid() }, postulacionId = new { valor = Guid.NewGuid() },
            evaluadorId = new { valor = Guid.NewGuid() }, fechaLimite = DateTimeOffset.UtcNow, loteId
        };

        Catalogo.Traducir("EvaluadorAsignado", Json(Evento(lote))).Should().ContainSingle()
            .Which.LoteId.Should().Be(lote);
        Catalogo.Traducir("EvaluadorAsignado", Json(Evento(null))).Should().ContainSingle()
            .Which.LoteId.Should().BeNull();
    }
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
    private readonly IAutorizacion _autorizacion = Substitute.For<IAutorizacion>();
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

        _politicas.ObtenerAsync(Arg.Any<Guid>(), Arg.Any<CancellationToken>())
            .Returns(Task.FromResult<PoliticaDeComunicacion?>(null));
        _autorizacion.ObtenerAsync(Arg.Any<UsuarioId>(), Arg.Any<string>(), Arg.Any<CancellationToken>())
            .Returns(ci => Task.FromResult(Result.Exito(ci.ArgAt<string>(1) == "Direccion"
                ? new ContextoDeAcceso(true, "Direccion",
                    new HashSet<string> { PermisosDeComunicaciones.ConfigurarComunicacionesDelPrograma }, true, Array.Empty<Guid>())
                : ContextoDeAcceso.SinAcceso)));

        _manejadores = new ManejadoresDeRecordatorios(new CatalogoDePlazos(), plazos, _politicas, notificaciones, _directorio,
            canales, horario, _usuario, reloj, _autorizacion);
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
        _autorizacion.ObtenerAsync(new UsuarioId(coordinador), "Coordinador", Arg.Any<CancellationToken>())
            .Returns(Task.FromResult(Result.Exito(new ContextoDeAcceso(true, "Coordinador",
                new HashSet<string> { PermisosDeComunicaciones.ConfigurarComunicacionesDelPrograma }, false, new[] { Programa }))));

        (await _manejadores.Handle(new CambiarAntelacionesDelPrograma(Programa, new[] { 3 }), default)).EsExito.Should().BeTrue();
    }
}

public class ComiteTests
{
    private static readonly DateTimeOffset Ahora = new(2026, 12, 1, 12, 0, 0, TimeSpan.Zero);
    private static readonly Guid Programa = Guid.NewGuid();
    private static readonly Guid Ciclo = Guid.NewGuid();

    private readonly List<Plazo> _plazos = new();
    private readonly List<Notificacion> _notificaciones = new();
    private readonly IReloj _reloj = Substitute.For<IReloj>();
    private readonly ManejadoresDeRecordatorios _manejadores;

    public ComiteTests()
    {
        var plazos = Substitute.For<IPlazosRepository>();
        plazos.When(r => r.Agregar(Arg.Any<Plazo>())).Do(c => _plazos.Add(c.Arg<Plazo>()));
        plazos.PendientesDeAsync(Arg.Any<TipoDePlazo>(), Arg.Any<Guid>(), Arg.Any<CancellationToken>())
            .Returns(c => _plazos.Where(p => p.Tipo == c.Arg<TipoDePlazo>() && p.ReferenciaId == c.Arg<Guid>()
                                             && p.Estado == EstadoDePlazo.Pendiente).ToList());
        plazos.PendientesConEvaluacionAsync(Arg.Any<Guid>(), Arg.Any<CancellationToken>())
            .Returns(c => _plazos.Where(p => p.Estado == EstadoDePlazo.Pendiente && p.Evaluaciones.Contains(c.Arg<Guid>())).ToList());
        plazos.ObtenerAsync(Arg.Any<PlazoId>(), Arg.Any<CancellationToken>()).Returns(c => _plazos.SingleOrDefault(p => p.Id == c.Arg<PlazoId>()));
        var notificaciones = Substitute.For<INotificacionesRepository>();
        notificaciones.When(r => r.Agregar(Arg.Any<Notificacion>())).Do(c => _notificaciones.Add(c.Arg<Notificacion>()));
        var directorio = Substitute.For<IDirectorioDeDestinatarios>();
        directorio.ResolverAsync(Arg.Any<DestinatarioSolicitado>(), Arg.Any<CancellationToken>()).Returns(c =>
            Result.Exito<IReadOnlyList<DestinatarioResuelto>>(new[]
            {
                new DestinatarioResuelto(new UsuarioId(c.Arg<DestinatarioSolicitado>().Id!.Value), TipoDeDestinatario.Interno, "Marta", "marta@prueba.test")
            }));
        var canales = Substitute.For<ICanalesDelPrograma>();
        canales.AdicionalesAsync(Arg.Any<Guid?>(), Arg.Any<CancellationToken>()).Returns(Array.Empty<Canal>());
        var horario = Substitute.For<IHorarioDeLaFundacion>();
        horario.ALaHoraLocal(Arg.Any<DateTimeOffset>()).Returns(c => c.Arg<DateTimeOffset>());
        _reloj.Ahora.Returns(Ahora);
        _manejadores = new ManejadoresDeRecordatorios(new CatalogoDePlazos(), plazos, Substitute.For<IPoliticasDeComunicacionRepository>(),
            notificaciones, directorio, canales, horario, Substitute.For<IUsuarioActual>(), _reloj, Substitute.For<IAutorizacion>());
    }

    private Task Asignar(Guid evaluador, Guid evaluacion, Guid postulacion, Guid? loteId = null) => _manejadores.Handle(new AplicarEventoDePlazos(Guid.NewGuid(),
        "EvaluadorAsignado", JsonSerializer.SerializeToElement(new
        {
            evaluacionId = new { valor = evaluacion }, programaId = new { valor = Programa }, cicloId = new { valor = Ciclo },
            postulacionId = new { valor = postulacion }, evaluadorId = new { valor = evaluador }, fechaLimite = Ahora.AddDays(5),
            loteId
        })), default);

    [Fact]
    public async Task CA_64_1_UnLoteConDosEvaluadores_UnAvisoPorEvaluadorSinDatosDelPostulante()
    {
        var marta = Guid.NewGuid();
        var luis = Guid.NewGuid();
        var postulaciones = Enumerable.Range(0, 9).Select(_ => Guid.NewGuid()).ToList();
        for (var i = 0; i < 8; i++)
            await Asignar(marta, Guid.NewGuid(), postulaciones[i]);
        await Asignar(luis, Guid.NewGuid(), postulaciones[8]);
        _plazos.Should().HaveCount(2);

        _reloj.Ahora.Returns(Ahora.AddMinutes(2));
        foreach (var plazo in _plazos.ToList())
            (await _manejadores.Handle(new AvisarAsignacionesAlComite(plazo.Id.Valor), default)).Valor.Should().BeTrue();

        _notificaciones.Should().HaveCount(2).And.OnlyContain(n => n.Tipo == ContenidoDeRecordatorios.TipoAvisoDeAsignaciones);
        _notificaciones.Single(n => n.Destinatario.CuentaId.Valor == marta).Contenido.QueOcurrio.Should().Contain("8 postulaciones");
        _notificaciones.Should().OnlyContain(n => postulaciones.All(p => !n.Contenido.QueOcurrio.Contains(p.ToString())));
    }

    [Fact]
    public async Task EvaluacionEnviada_RestaPendientesYAl24HorasRecuerdaConUrgenciaYCopiaAlCoordinador()
    {
        var marta = Guid.NewGuid();
        var enviada = Guid.NewGuid();
        await Asignar(marta, enviada, Guid.NewGuid());
        await Asignar(marta, Guid.NewGuid(), Guid.NewGuid());
        await _manejadores.Handle(new AplicarEventoDePlazos(Guid.NewGuid(), "EvaluacionEnviada",
            JsonSerializer.SerializeToElement(new { evaluacionId = new { valor = enviada } })), default);
        var plazo = _plazos.Single();
        plazo.Pendientes.Should().Be(1);

        _reloj.Ahora.Returns(Ahora.AddDays(5).AddHours(-23));
        (await _manejadores.Handle(new RecordarAlComite(plazo.Id.Valor), default)).Valor.Should().BeTrue();

        _notificaciones.Should().Contain(n => n.Tipo == ContenidoDeRecordatorios.TipoRecordatorioUrgenteDelComite
                                              && n.Contenido.QueOcurrio.Contains("1 evaluación sin enviar"));
        _notificaciones.Should().Contain(n => n.Tipo == ContenidoDeRecordatorios.TipoCopiaAlCoordinador
                                              && n.Destinatario.CuentaId.Valor == Programa);
        (await _manejadores.Handle(new RecordarAlComite(plazo.Id.Valor), default)).Valor.Should().BeFalse();
    }

    [Fact]
    public async Task ElProcesoDiarioNoRecuerdaPlazosDelComite()
    {
        await Asignar(Guid.NewGuid(), Guid.NewGuid(), Guid.NewGuid());

        (await _manejadores.Handle(new RecordarPlazo(_plazos.Single().Id.Valor), default)).Valor.Should().BeFalse();
    }

    [Fact]
    public async Task HU_64_DosLotesDistintos_GeneranAvisosSeparadosConClavesDeterministicas()
    {
        var marta = Guid.NewGuid();
        var loteA = Guid.NewGuid();
        var loteB = Guid.NewGuid();
        await Asignar(marta, Guid.NewGuid(), Guid.NewGuid(), loteA);
        await Asignar(marta, Guid.NewGuid(), Guid.NewGuid(), loteA);
        await Asignar(marta, Guid.NewGuid(), Guid.NewGuid(), loteB);
        var plazo = _plazos.Should().ContainSingle().Subject;

        _reloj.Ahora.Returns(Ahora.AddMinutes(2));
        (await _manejadores.Handle(new AvisarAsignacionesAlComite(plazo.Id.Valor), default)).Valor.Should().BeTrue();

        _notificaciones.Should().HaveCount(2)
            .And.OnlyContain(n => n.Tipo == ContenidoDeRecordatorios.TipoAvisoDeAsignaciones);
        var claveA = new Guid(System.Security.Cryptography.SHA256.HashData(
            System.Text.Encoding.UTF8.GetBytes($"{plazo.Id.Valor:N}|lote|{loteA:N}|1")).AsSpan(0, 16));
        var claveB = new Guid(System.Security.Cryptography.SHA256.HashData(
            System.Text.Encoding.UTF8.GetBytes($"{plazo.Id.Valor:N}|lote|{loteB:N}|2")).AsSpan(0, 16));
        _notificaciones.Select(n => n.EventoOrigen.Id).Should().BeEquivalentTo(new[] { claveA, claveB });
        _notificaciones.Single(n => n.EventoOrigen.Id == claveA).Contenido.QueOcurrio.Should().Contain("2 postulaciones");
        _notificaciones.Single(n => n.EventoOrigen.Id == claveB).Contenido.QueOcurrio.Should().Contain("1 postulación");
        plazo.AsignacionesSinAvisar.Should().Be(0);
        plazo.AvisosEnviados.Should().Be(2);
        plazo.EventosPendientes.OfType<AsignacionesAvisadasAlComite>()
            .Select(e => (e.Cantidad, e.LoteId)).Should().BeEquivalentTo(new (int, Guid?)[]
            {
                (2, loteA), (1, loteB)
            });
    }

    [Fact]
    public async Task HU_64_SinLoteId_UsaLaClaveDeterministicaDeAvisoDeVentana()
    {
        var marta = Guid.NewGuid();
        await Asignar(marta, Guid.NewGuid(), Guid.NewGuid());
        var plazo = _plazos.Should().ContainSingle().Subject;

        _reloj.Ahora.Returns(Ahora.AddMinutes(2));
        (await _manejadores.Handle(new AvisarAsignacionesAlComite(plazo.Id.Valor), default)).Valor.Should().BeTrue();

        var clave = new Guid(System.Security.Cryptography.SHA256.HashData(
            System.Text.Encoding.UTF8.GetBytes($"{plazo.Id.Valor:N}|aviso|1")).AsSpan(0, 16));
        _notificaciones.Should().ContainSingle().Which.EventoOrigen.Id.Should().Be(clave);
        plazo.EventosPendientes.OfType<AsignacionesAvisadasAlComite>()
            .Should().ContainSingle(e => e.Cantidad == 1 && e.LoteId == null);
    }
}
