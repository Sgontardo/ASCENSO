using System.Text.Json;
using Ascenso.Comunicaciones.Application.Abstracciones;
using Ascenso.Comunicaciones.Application.Notificaciones;
using Ascenso.Comunicaciones.Application.Recordatorios;
using Ascenso.Comunicaciones.Domain.Comun;
using Ascenso.Comunicaciones.Domain.Notificaciones;
using Ascenso.Comunicaciones.Domain.Recordatorios;
using Moq;

namespace Ascenso.Comunicaciones.Application.Tests.Recordatorios;

public class CatalogoDePlazosUsuarioDesactivadoTests
{
    private static JsonElement Json(object valor) =>
        JsonSerializer.SerializeToElement(valor, new JsonSerializerOptions(JsonSerializerDefaults.Web));

    [Fact]
    public void UsuarioDesactivado_AnulaLosPlazosDelComiteDelResponsable()
    {
        var usuario = Guid.NewGuid();

        var accion = new CatalogoDePlazos().Traducir("UsuarioDesactivado", Json(new { usuarioId = usuario }))
            .Should().ContainSingle().Subject;

        accion.Should().BeEquivalentTo(new
        {
            Operacion = OperacionSobrePlazo.AnularPorResponsable,
            Tipo = TipoDePlazo.RevisionDelComite,
            ResponsableId = usuario
        });
    }

    [Fact]
    public void UsuarioDesactivado_SinUsuarioId_EsIlegible() =>
        FluentActions.Invoking(() => new CatalogoDePlazos().Traducir("UsuarioDesactivado",
                Json(new { tipo = "EvaluadorExterno", motivo = "Fin de contrato" })))
            .Should().Throw<FormatException>();
}

public class DesactivacionDeEvaluadorTests
{
    private static readonly DateTimeOffset Ahora = new(2026, 12, 1, 12, 0, 0, TimeSpan.Zero);
    private static readonly Guid Programa = Guid.NewGuid();

    private readonly List<Plazo> _plazos = new();
    private readonly Mock<IPlazosRepository> _repo = new();
    private readonly Mock<IPoliticasDeComunicacionRepository> _politicas = new();
    private readonly Mock<INotificacionesRepository> _notificaciones = new();
    private readonly ManejadoresDeRecordatorios _manejadores;
    private DateTimeOffset _ahora = Ahora;

    public DesactivacionDeEvaluadorTests()
    {
        _repo.Setup(r => r.Agregar(It.IsAny<Plazo>())).Callback<Plazo>(p => _plazos.Add(p));
        _repo.Setup(r => r.PendientesDelComiteDelResponsableAsync(It.IsAny<Guid>(), It.IsAny<CancellationToken>()))
            .Returns((Guid responsable, CancellationToken _) => Task.FromResult<IReadOnlyList<Plazo>>(
                _plazos.Where(p => p.Tipo == TipoDePlazo.RevisionDelComite && p.ResponsableId == responsable
                                   && p.Estado == EstadoDePlazo.Pendiente).ToList()));
        _repo.Setup(r => r.PendientesDeAsync(It.IsAny<TipoDePlazo>(), It.IsAny<Guid>(), It.IsAny<CancellationToken>()))
            .Returns((TipoDePlazo tipo, Guid referencia, CancellationToken _) => Task.FromResult<IReadOnlyList<Plazo>>(
                _plazos.Where(p => p.Tipo == tipo && p.ReferenciaId == referencia && p.Estado == EstadoDePlazo.Pendiente).ToList()));
        _repo.Setup(r => r.ObtenerAsync(It.IsAny<PlazoId>(), It.IsAny<CancellationToken>()))
            .Returns((PlazoId id, CancellationToken _) => Task.FromResult(_plazos.SingleOrDefault(p => p.Id == id)));

        _politicas.Setup(p => p.ObtenerAsync(It.IsAny<Guid>(), It.IsAny<CancellationToken>()))
            .Returns(Task.FromResult<PoliticaDeComunicacion?>(null));

        var directorio = new Mock<IDirectorioDeDestinatarios>();
        directorio.Setup(d => d.ResolverAsync(It.IsAny<DestinatarioSolicitado>(), It.IsAny<CancellationToken>()))
            .Returns(Task.FromResult(Result.Exito<IReadOnlyList<DestinatarioResuelto>>(Array.Empty<DestinatarioResuelto>())));
        var canales = new Mock<ICanalesDelPrograma>();
        canales.Setup(c => c.AdicionalesAsync(It.IsAny<Guid?>(), It.IsAny<CancellationToken>()))
            .Returns(Task.FromResult<IReadOnlyList<Canal>>(Array.Empty<Canal>()));
        var horario = new Mock<IHorarioDeLaFundacion>();
        horario.Setup(h => h.Hoy).Returns(DateOnly.FromDateTime(Ahora.UtcDateTime));
        horario.Setup(h => h.ALaHoraLocal(It.IsAny<DateTimeOffset>())).Returns((DateTimeOffset momento) => momento);
        var usuario = new Mock<IUsuarioActual>();
        usuario.Setup(u => u.Id).Returns(new UsuarioId(Guid.NewGuid()));
        usuario.Setup(u => u.Rol).Returns("Sistema");
        var reloj = new Mock<IReloj>();
        reloj.Setup(r => r.Ahora).Returns(() => _ahora);

        _manejadores = new ManejadoresDeRecordatorios(new CatalogoDePlazos(), _repo.Object, _politicas.Object,
            _notificaciones.Object, directorio.Object, canales.Object, horario.Object, usuario.Object, reloj.Object,
            new Mock<IAutorizacion>().Object);
    }

    private static JsonElement Json(object valor) =>
        JsonSerializer.SerializeToElement(valor, new JsonSerializerOptions(JsonSerializerDefaults.Web));

    private static Plazo Comite(Guid responsable, Guid? programa = null, Guid? ciclo = null, DateTimeOffset? limite = null)
    {
        var fecha = limite ?? Ahora.AddDays(5);
        var plazo = Plazo.Abrir(TipoDePlazo.RevisionDelComite, TipoDeDestinatario.Interno, responsable,
            CatalogoDePlazos.ReferenciaDelComite(ciclo ?? Guid.NewGuid(), responsable), programa ?? Programa,
            fecha, Ahora).Valor;
        plazo.AgregarEvaluacion(Guid.NewGuid(), fecha, avisar: true, Ahora);
        plazo.LimpiarEventos();
        return plazo;
    }

    private Task<Result<int>> Desactivar(Guid usuario, Guid? eventoId = null) =>
        _manejadores.Handle(new AplicarEventoDePlazos(eventoId ?? Guid.NewGuid(), "UsuarioDesactivado",
            Json(new
            {
                usuarioId = usuario, tipo = "EvaluadorExterno", clase = "Evaluador", motivo = "Fin de contrato",
                ocurridoEn = Ahora
            })), default);

    [Fact]
    public async Task EvaluadorDesactivado_AnulaSuPlazoDelComite()
    {
        var evaluador = Guid.NewGuid();
        var plazo = Comite(evaluador);
        _plazos.Add(plazo);

        var resultado = await Desactivar(evaluador);

        resultado.EsExito.Should().BeTrue();
        plazo.Estado.Should().Be(EstadoDePlazo.Anulado);
        plazo.CerradoEn.Should().Be(Ahora);
        plazo.EventosPendientes.OfType<PlazoAnulado>().Should().ContainSingle(e =>
            e.PlazoId == plazo.Id && e.Tipo == TipoDePlazo.RevisionDelComite);
        _repo.Verify(r => r.PendientesDelComiteDelResponsableAsync(evaluador, It.IsAny<CancellationToken>()), Times.Once);
    }

    [Fact]
    public async Task VariosPlazosEnDistintosProgramasYCiclos_QuedanAnulados()
    {
        var evaluador = Guid.NewGuid();
        var plazos = new[]
        {
            Comite(evaluador, Guid.NewGuid(), Guid.NewGuid()),
            Comite(evaluador, Guid.NewGuid(), Guid.NewGuid()),
            Comite(evaluador, Guid.NewGuid(), Guid.NewGuid())
        };
        _plazos.AddRange(plazos);

        var resultado = await Desactivar(evaluador);

        resultado.EsExito.Should().BeTrue();
        plazos.Should().OnlyContain(p => p.Estado == EstadoDePlazo.Anulado);
        plazos.Should().OnlyContain(p => p.EventosPendientes.OfType<PlazoAnulado>().Count() == 1);
    }

    [Fact]
    public async Task PlazosDeOtroResponsableYDeOtroTipo_NoCambian()
    {
        var evaluador = Guid.NewGuid();
        var otro = Guid.NewGuid();
        var delEvaluador = Comite(evaluador);
        var delOtro = Comite(otro);
        var otroTipo = Plazo.Abrir(TipoDePlazo.RespuestaAOferta, TipoDeDestinatario.Postulante, evaluador,
            Guid.NewGuid(), Programa, Ahora.AddDays(7), Ahora).Valor;
        otroTipo.LimpiarEventos();
        _plazos.AddRange(new[] { delEvaluador, delOtro, otroTipo });

        await Desactivar(evaluador);

        delEvaluador.Estado.Should().Be(EstadoDePlazo.Anulado);
        delOtro.Estado.Should().Be(EstadoDePlazo.Pendiente);
        delOtro.EventosPendientes.Should().BeEmpty();
        otroTipo.Estado.Should().Be(EstadoDePlazo.Pendiente);
        otroTipo.EventosPendientes.Should().BeEmpty();
    }

    [Fact]
    public async Task SinPlazos_NoFalla()
    {
        var resultado = await Desactivar(Guid.NewGuid());

        resultado.EsExito.Should().BeTrue();
        _repo.Verify(r => r.PendientesDelComiteDelResponsableAsync(It.IsAny<Guid>(), It.IsAny<CancellationToken>()), Times.Once);
    }

    [Fact]
    public async Task EventoDuplicado_NoDuplicaEventosPlazoAnulado()
    {
        var evaluador = Guid.NewGuid();
        var plazo = Comite(evaluador);
        _plazos.Add(plazo);
        var eventoId = Guid.NewGuid();

        (await Desactivar(evaluador, eventoId)).EsExito.Should().BeTrue();
        plazo.EventosPendientes.OfType<PlazoAnulado>().Should().ContainSingle();

        (await Desactivar(evaluador, eventoId)).EsExito.Should().BeTrue();
        (await Desactivar(evaluador)).EsExito.Should().BeTrue();

        plazo.Estado.Should().Be(EstadoDePlazo.Anulado);
        plazo.EventosPendientes.OfType<PlazoAnulado>().Should().ContainSingle();
    }

    [Fact]
    public async Task PayloadSinUsuarioId_DevuelveValidacion()
    {
        var resultado = await _manejadores.Handle(new AplicarEventoDePlazos(Guid.NewGuid(), "UsuarioDesactivado",
            Json(new { tipo = "EvaluadorExterno", motivo = "Fin de contrato" })), default);

        resultado.EsFallo.Should().BeTrue();
        resultado.Error.Codigo.Should().StartWith("Validacion.");
        _repo.Verify(r => r.PendientesDelComiteDelResponsableAsync(It.IsAny<Guid>(), It.IsAny<CancellationToken>()), Times.Never);
    }

    [Theory]
    [InlineData("no-es-un-guid")]
    [InlineData("00000000-0000-0000-0000-000000000000")]
    public async Task PayloadConUsuarioIdInvalido_DevuelveValidacion(string usuarioId)
    {
        var resultado = await _manejadores.Handle(new AplicarEventoDePlazos(Guid.NewGuid(), "UsuarioDesactivado",
            Json(new { usuarioId })), default);

        resultado.EsFallo.Should().BeTrue();
        resultado.Error.Codigo.Should().StartWith("Validacion.");
        _repo.Verify(r => r.PendientesDelComiteDelResponsableAsync(It.IsAny<Guid>(), It.IsAny<CancellationToken>()), Times.Never);
    }

    [Fact]
    public async Task EvaluadorDesactivado_ElPlazoAnuladoNoSeConsideraEnAvisosNiRecordatorios()
    {
        var evaluador = Guid.NewGuid();
        var plazo = Comite(evaluador);
        _plazos.Add(plazo);

        await Desactivar(evaluador);
        _ahora = Ahora.AddMinutes(2);

        (await _manejadores.Handle(new AvisarAsignacionesAlComite(plazo.Id.Valor), default)).Valor.Should().BeFalse();
        (await _manejadores.Handle(new RecordarAlComite(plazo.Id.Valor), default)).Valor.Should().BeFalse();
        _notificaciones.Verify(r => r.Agregar(It.IsAny<Notificacion>()), Times.Never);
        plazo.EventosPendientes.OfType<AsignacionesAvisadasAlComite>().Should().BeEmpty();
        plazo.EventosPendientes.OfType<RecordatorioAlComiteEnviado>().Should().BeEmpty();
    }
}
