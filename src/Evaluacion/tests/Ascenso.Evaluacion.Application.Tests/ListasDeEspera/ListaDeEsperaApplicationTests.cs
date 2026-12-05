using System.Text.Json;
using System.Text.Json.Serialization;
using Ascenso.Evaluacion.Application.Abstracciones;
using Ascenso.Evaluacion.Application.ListasDeEspera;
using Ascenso.Evaluacion.Application.ListasDeEspera.Consultas;
using Ascenso.Evaluacion.Application.ListasDeEspera.Integracion;
using Ascenso.Evaluacion.Application.ListasDeEspera.Vencimiento;
using Ascenso.Evaluacion.Application.Rankings.Emitir;
using Ascenso.Evaluacion.Application.Tests.Apoyo;
using Ascenso.Evaluacion.Domain.Ciclos;
using Ascenso.Evaluacion.Domain.Comun;
using Ascenso.Evaluacion.Domain.ListasDeEspera;
using Ascenso.Evaluacion.Domain.Rankings;
using NSubstitute;
using NSubstitute.ExceptionExtensions;

namespace Ascenso.Evaluacion.Application.Tests.ListasDeEspera;

/// <summary>
/// HU-24: conformación atómica al emitir, consulta del Coordinador y eventos de integración idempotentes
/// (CA-24.1 a CA-24.6, FA-1 a FA-4, RD-102 a RD-107).
/// </summary>
public class ListaDeEsperaApplicationTests
{
    private static readonly DateTimeOffset Ahora = RelojFijo.Momento;
    private static readonly DateOnly Hoy = DateOnly.FromDateTime(Ahora.UtcDateTime);
    private static readonly VigenciaDeListaDeEspera Vigencia = VigenciaDeListaDeEspera.Crear(Hoy.AddDays(30), Hoy).Valor;

    private readonly ProgramaId _programa = ProgramaId.Nuevo();
    private readonly CicloId _cicloId = CicloId.Nuevo();
    private readonly UsuarioId _coordinador = UsuarioId.Nuevo();

    private readonly ICatalogoDeCiclos _catalogoDeCiclos = Substitute.For<ICatalogoDeCiclos>();
    private readonly ICicloDeEvaluacionRepository _ciclos = Substitute.For<ICicloDeEvaluacionRepository>();
    private readonly IRankingRepository _rankings = Substitute.For<IRankingRepository>();
    private readonly IListaDeEsperaRepository _listas = Substitute.For<IListaDeEsperaRepository>();
    private readonly ILecturaDeListaDeEspera _lectura = Substitute.For<ILecturaDeListaDeEspera>();
    private readonly IEjecutorDeCierreDeListaDeEspera _ejecutor = Substitute.For<IEjecutorDeCierreDeListaDeEspera>();
    private readonly IRegistroDeEventosProcesados _procesados = Substitute.For<IRegistroDeEventosProcesados>();
    private readonly IUsuarioActual _usuario = Substitute.For<IUsuarioActual>();
    private readonly ICoordinacionDeEmision _coordinacion = Substitute.For<ICoordinacionDeEmision>();

    private readonly ServicioDeConsolidacion _consolidacion = new();
    private readonly PoliticaDeLineaDeCorte _corte = new();

    public ListaDeEsperaApplicationTests()
    {
        _coordinacion.ReservarAsync(_programa.Valor, _cicloId.Valor, Arg.Any<IReadOnlyList<Guid>>(), Arg.Any<CancellationToken>())
            .Returns(Result.Exito());
        _usuario.Id.Returns(_coordinador);
        _usuario.Rol.Returns("Coordinador");
        _usuario.ProgramasACargo.Returns(new HashSet<ProgramaId> { _programa });
        _catalogoDeCiclos.Obtener(_cicloId, Arg.Any<CancellationToken>())
            .Returns(new CicloDePostulacion(_cicloId, _programa, Ahora.AddDays(-10)));
    }

    private sealed class RelojEn(DateTimeOffset momento) : IReloj
    {
        public DateTimeOffset Ahora => momento;
    }

    private static PostulacionAConsolidar Post(string nombre, decimal monto, decimal puntaje) =>
        new(PostulacionId.Nuevo(), PostulanteId.Nuevo(), nombre, Ahora, Dinero.Crear(monto).Valor,
            [Puntaje.Crear(puntaje).Valor]);

    private CicloDeEvaluacion CicloCerrado()
    {
        var ciclo = CicloDeEvaluacion.Abrir(_cicloId, _programa, Ahora.AddDays(-10));
        ciclo.GuardarRubrica(new DefinicionDeRubrica(
            [new DefinicionDeCriterio("Mérito", "Desc", 100m, 0m, 10m)], 20m, null), Ahora.AddDays(-5));
        ciclo.RegistrarAsignacion(FechaLimite.Crear(Ahora.AddDays(5), Ahora.AddDays(-4)).Valor, Ahora.AddDays(-4));
        ciclo.CerrarPeriodoDeRevision(AvanceDeRevision.Vacio, _coordinador, Ahora.AddDays(-1)).EsExito.Should().BeTrue();
        ciclo.LimpiarEventos();
        return ciclo;
    }

    private (CicloDeEvaluacion Ciclo, ListaDeEspera Lista) PrepararLista(
        int cupo, params (string Nombre, decimal Monto, decimal Puntaje)[] datos) =>
        PrepararLista(cupo, Hoy.AddDays(30), datos);

    private (CicloDeEvaluacion Ciclo, ListaDeEspera Lista) PrepararLista(
        int cupo, DateOnly hasta, params (string Nombre, decimal Monto, decimal Puntaje)[] datos)
    {
        var ciclo = CicloCerrado();
        var posts = datos.Select(d => Post(d.Nombre, d.Monto, d.Puntaje)).ToList();
        var presupuesto = Dinero.Sumar(posts.Select(p => p.MontoEstimado)).Sumar(Dinero.Crear(1000m).Valor);
        var ranking = Ranking.Consolidar(ciclo, posts,
            new CondicionesDeOtorgamiento(cupo, presupuesto), _consolidacion, _corte, Ahora).Valor;
        var vigencia = VigenciaDeListaDeEspera.Crear(hasta, Hoy).Valor;
        ranking.Emitir(vigencia, _coordinador, Ahora.AddHours(1)).EsExito.Should().BeTrue();

        var lista = ListaDeEspera.Conformar(ranking, Ahora.AddHours(2));
        lista.EsExito.Should().BeTrue();
        lista.Valor.LimpiarEventos();
        return (ciclo, lista.Valor);
    }

    private EmitirRankingHandler EmitirHandler() =>
        new(_catalogoDeCiclos, _ciclos, _rankings, _listas, _usuario, new RelojFijo(), _coordinacion);

    private ObtenerListaDeEsperaHandler ObtenerHandler() =>
        new(_catalogoDeCiclos, _lectura, _usuario, new RelojFijo());

    private CerrarListaDeEsperaVencidaHandler CerrarHandler(IReloj? reloj = null) =>
        new(_ciclos, _listas, reloj ?? new RelojFijo());

    private CerrarListasDeEsperaVencidas Orquestador() =>
        new(_listas, _ejecutor, new RelojFijo(), new LoggerEnMemoria<CerrarListasDeEsperaVencidas>());

    private ProponerSiguienteAlLiberarseCupoHandler ProponerHandler(IReloj? reloj = null) =>
        new(_ciclos, _listas, _procesados, reloj ?? new RelojFijo());

    private RetirarDeListaDeEsperaAlEmitirOfertaHandler RetirarHandler() =>
        new(_ciclos, _listas, _procesados, new RelojFijo());

    // ── Emisión del ranking: conformación atómica (RD-102) ──

    [Fact]
    public async Task RD_102_EmitirRanking_ConformaLaListaEnLaMismaOperacionYRegistraElEvento()
    {
        var ciclo = CicloCerrado();
        var ranking = Ranking.Consolidar(ciclo, [Post("Ana", 1000m, 90m), Post("Luis", 1000m, 80m)],
            new CondicionesDeOtorgamiento(1, Dinero.Crear(5000m).Valor), _consolidacion, _corte, Ahora).Valor;
        ranking.LimpiarEventos();
        _ciclos.ObtenerParaModificar(_cicloId, Arg.Any<CancellationToken>()).Returns(ciclo);
        _rankings.ObtenerDelCiclo(_cicloId, Arg.Any<CancellationToken>()).Returns(ranking);
        ListaDeEspera? agregada = null;
        _listas.When(r => r.Agregar(Arg.Any<ListaDeEspera>())).Do(ci => agregada = ci.Arg<ListaDeEspera>());

        var resultado = await EmitirHandler().Handle(
            new EmitirRanking(_programa.Valor, _cicloId.Valor, Hoy.AddDays(30)), default);

        resultado.EsExito.Should().BeTrue();
        agregada.Should().NotBeNull();
        agregada!.CicloId.Should().Be(_cicloId);
        agregada.Entradas.Should().ContainSingle().Which.Posicion.Should().Be(1);
        agregada.Entradas.Single().NombreDelPostulante.Should().Be("Luis");

        var conformada = agregada.EventosPendientes
            .OfType<ListaDeEsperaConformada>().Should().ContainSingle().Subject;
        conformada.VigenciaHasta.Should().Be(Hoy.AddDays(30));
        conformada.Entradas.Should().ContainSingle().Which.Posicion.Should().Be(1);

        ranking.EventosPendientes.Should().ContainSingle(e => e is RankingEmitido);
        _listas.Received(1).Agregar(Arg.Any<ListaDeEspera>());
    }

    // ── Consulta del Coordinador (FA-4, RD-46) ──

    [Fact]
    public async Task FA_4_ObtenerLista_DevuelveLaProyeccionDelCiclo()
    {
        var lista = new ListaDeEsperaDto(
            _cicloId.Valor, _programa.Valor, Hoy.AddDays(30), "Vigente",
            [new EntradaDeListaDeEsperaDto(
                PostulacionId.Nuevo().Valor, PostulanteId.Nuevo().Valor, "Luis", 1,
                79.00m, 1000.00m, "EnEspera", null, null)],
            [],
            [new EntradaDeListaDeEsperaDto(
                PostulacionId.Nuevo().Valor, PostulanteId.Nuevo().Valor, "Carla", 2,
                70.00m, 800.00m, "Rechazada", null, null)]);
        _lectura.Obtener(_cicloId, Hoy, Arg.Any<CancellationToken>()).Returns(lista);

        var resultado = await ObtenerHandler().Handle(
            new ObtenerListaDeEspera(_programa.Valor, _cicloId.Valor), default);

        resultado.EsExito.Should().BeTrue();
        resultado.Valor.VigenciaHasta.Should().Be(Hoy.AddDays(30));
        resultado.Valor.Estado.Should().Be("Vigente");
        resultado.Valor.Entradas.Should().ContainSingle().Which.Should().BeEquivalentTo(lista.Entradas[0]);
        resultado.Valor.Llamadas.Should().BeEmpty();
        resultado.Valor.Rechazadas.Should().ContainSingle().Which.Should().BeEquivalentTo(lista.Rechazadas[0]);
    }

    [Fact]
    public async Task FA_4_SinListaConformada_DevuelveNoEncontrado()
    {
        _lectura.Obtener(_cicloId, Hoy, Arg.Any<CancellationToken>()).Returns((ListaDeEsperaDto?)null);

        var resultado = await ObtenerHandler().Handle(
            new ObtenerListaDeEspera(_programa.Valor, _cicloId.Valor), default);

        resultado.Error.Should().Be(ListaDeEsperaErrors.NoEncontrado);
    }

    [Fact]
    public async Task RD_46_CicloDeOtroProgramaOProgramaNoACargo_DevuelveNoEncontrado()
    {
        var ajeno = await ObtenerHandler().Handle(
            new ObtenerListaDeEspera(ProgramaId.Nuevo().Valor, _cicloId.Valor), default);
        ajeno.Error.Should().Be(CicloErrors.NoEncontrado);

        _usuario.ProgramasACargo.Returns(new HashSet<ProgramaId>());
        var sinAlcance = await ObtenerHandler().Handle(
            new ObtenerListaDeEspera(_programa.Valor, _cicloId.Valor), default);
        sinAlcance.Error.Should().Be(CicloErrors.NoEncontrado);
    }

    // ── Propuesta al liberarse cupo (CA-24.3 a CA-24.5, FA-1 a FA-3) ──

    [Fact]
    public async Task CA_24_3_ProponerSiguiente_ProponeLaPrimeraYRegistraIdempotencia()
    {
        var (ciclo, lista) = PrepararLista(1, ("Ana", 1000m, 90m), ("Luis", 1000m, 80m));
        var eventoId = Guid.NewGuid();
        _ciclos.ObtenerParaModificar(_cicloId, Arg.Any<CancellationToken>()).Returns(ciclo);
        _listas.ObtenerDelCiclo(_cicloId, Arg.Any<CancellationToken>()).Returns(lista);

        var resultado = await ProponerHandler().Handle(new ProponerSiguienteAlLiberarseCupo(
            eventoId, _cicloId.Valor, 1000m, MotivoDeLiberacionDeCupo.OfertaExpirada), default);

        resultado.EsExito.Should().BeTrue();
        resultado.Valor.Resultado.Should().Be("PropuestaEmitida");
        resultado.Valor.Posicion.Should().Be(1);
        resultado.Valor.PostulacionId.Should().Be(lista.Entradas.Single().PostulacionId.Valor);
        lista.Entradas.Single().Estado.Should().Be(EstadoDeEntradaEnListaDeEspera.Propuesta);
        await _procesados.Received(1).MarcarProcesado(
            eventoId, ProponerSiguienteAlLiberarseCupoHandler.Nombre, Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task CA_24_4_ProponerSiguiente_SaltaLaQueNoCabeYProponeLaSiguiente()
    {
        var (ciclo, lista) = PrepararLista(1,
            ("Ana", 1000m, 95m), ("Luis", 1000m, 85m), ("Carla", 700m, 75m));
        _ciclos.ObtenerParaModificar(_cicloId, Arg.Any<CancellationToken>()).Returns(ciclo);
        _listas.ObtenerDelCiclo(_cicloId, Arg.Any<CancellationToken>()).Returns(lista);

        var resultado = await ProponerHandler().Handle(new ProponerSiguienteAlLiberarseCupo(
            Guid.NewGuid(), _cicloId.Valor, 800m, MotivoDeLiberacionDeCupo.OfertaRechazada), default);

        resultado.EsExito.Should().BeTrue();
        resultado.Valor.Posicion.Should().Be(2);
        lista.Entradas.Single(e => e.Posicion == 1).Estado.Should().Be(EstadoDeEntradaEnListaDeEspera.EnEspera);
        lista.Entradas.Single(e => e.Posicion == 2).Estado.Should().Be(EstadoDeEntradaEnListaDeEspera.Propuesta);
    }

    [Fact]
    public async Task FA_1_ProponerSiguiente_SinEnEspera_ReintegraElCupo()
    {
        var (ciclo, lista) = PrepararLista(2, ("Ana", 1000m, 90m), ("Luis", 1000m, 80m));
        _ciclos.ObtenerParaModificar(_cicloId, Arg.Any<CancellationToken>()).Returns(ciclo);
        _listas.ObtenerDelCiclo(_cicloId, Arg.Any<CancellationToken>()).Returns(lista);

        var resultado = await ProponerHandler().Handle(new ProponerSiguienteAlLiberarseCupo(
            Guid.NewGuid(), _cicloId.Valor, 1000m, MotivoDeLiberacionDeCupo.OfertaExpirada), default);

        resultado.EsExito.Should().BeTrue();
        resultado.Valor.Resultado.Should().Be("ListaVacia");
        lista.EventosPendientes.Should().ContainSingle(e => e is CupoReintegradoPorListaVacia);
    }

    [Fact]
    public async Task FA_2_ProponerSiguiente_SinEntradaQueQuede_InformaAmbosMontos()
    {
        var (ciclo, lista) = PrepararLista(1, ("Ana", 1000m, 90m), ("Luis", 1000m, 80m));
        _ciclos.ObtenerParaModificar(_cicloId, Arg.Any<CancellationToken>()).Returns(ciclo);
        _listas.ObtenerDelCiclo(_cicloId, Arg.Any<CancellationToken>()).Returns(lista);

        var resultado = await ProponerHandler().Handle(new ProponerSiguienteAlLiberarseCupo(
            Guid.NewGuid(), _cicloId.Valor, 800m, MotivoDeLiberacionDeCupo.OfertaRechazada), default);

        resultado.EsExito.Should().BeTrue();
        resultado.Valor.Resultado.Should().Be("PresupuestoInsuficiente");
        var evento = lista.EventosPendientes
            .OfType<PresupuestoLiberadoInsuficienteParaListaDeEspera>().Should().ContainSingle().Subject;
        evento.MontoLiberado.Should().Be(800m);
        evento.MontoDeLaPrimera.Should().Be(1000m);
    }

    [Fact]
    public async Task FA_3_ProponerSiguiente_ConListaVencida_NoProponeNiRegistraEventos()
    {
        var (ciclo, lista) = PrepararLista(1, Hoy.AddDays(1), ("Ana", 1000m, 90m), ("Luis", 1000m, 80m));
        _ciclos.ObtenerParaModificar(_cicloId, Arg.Any<CancellationToken>()).Returns(ciclo);
        _listas.ObtenerDelCiclo(_cicloId, Arg.Any<CancellationToken>()).Returns(lista);

        var resultado = await ProponerHandler(new RelojEn(Ahora.AddDays(2))).Handle(
            new ProponerSiguienteAlLiberarseCupo(
                Guid.NewGuid(), _cicloId.Valor, 1000m, MotivoDeLiberacionDeCupo.OfertaExpirada), default);

        resultado.EsExito.Should().BeTrue();
        resultado.Valor.Resultado.Should().Be("ListaVencidaOCerrada");
        lista.Entradas.Single().Estado.Should().Be(EstadoDeEntradaEnListaDeEspera.EnEspera);
        lista.EventosPendientes.Should().BeEmpty();
    }

    [Fact]
    public async Task RD_106_EventoYaProcesado_EsIdempotenteSinCargarNiMutarLaLista()
    {
        var eventoId = Guid.NewGuid();
        _procesados.YaFueProcesado(eventoId, ProponerSiguienteAlLiberarseCupoHandler.Nombre, Arg.Any<CancellationToken>())
            .Returns(true);

        var resultado = await ProponerHandler().Handle(new ProponerSiguienteAlLiberarseCupo(
            eventoId, _cicloId.Valor, 1000m, MotivoDeLiberacionDeCupo.OfertaExpirada), default);

        resultado.EsExito.Should().BeTrue();
        resultado.Valor.YaProcesado.Should().BeTrue();
        await _ciclos.DidNotReceiveWithAnyArgs().ObtenerParaModificar(default, default);
        await _listas.DidNotReceiveWithAnyArgs().ObtenerDelCiclo(default, default);
        await _procesados.DidNotReceiveWithAnyArgs().MarcarProcesado(default, default!, default);
    }

    [Fact]
    public async Task RD_106_TomaForUpdateSobreElCicloAntesDeCargarLaLista()
    {
        var (ciclo, lista) = PrepararLista(1, ("Ana", 1000m, 90m), ("Luis", 1000m, 80m));
        var orden = new List<string>();
        _ciclos.ObtenerParaModificar(_cicloId, Arg.Any<CancellationToken>())
            .Returns(_ => { orden.Add("bloqueo"); return ciclo; });
        _listas.ObtenerDelCiclo(_cicloId, Arg.Any<CancellationToken>())
            .Returns(_ => { orden.Add("lista"); return lista; });

        await ProponerHandler().Handle(new ProponerSiguienteAlLiberarseCupo(
            Guid.NewGuid(), _cicloId.Valor, 1000m, MotivoDeLiberacionDeCupo.OfertaExpirada), default);

        orden.Should().Equal("bloqueo", "lista");
    }

    [Fact]
    public async Task SinCiclo_DevuelveNoEncontrado_SinMarcarProcesado()
    {
        _ciclos.ObtenerParaModificar(_cicloId, Arg.Any<CancellationToken>()).Returns((CicloDeEvaluacion?)null);

        var resultado = await ProponerHandler().Handle(new ProponerSiguienteAlLiberarseCupo(
            Guid.NewGuid(), _cicloId.Valor, 1000m, MotivoDeLiberacionDeCupo.OfertaExpirada), default);

        resultado.Error.Should().Be(CicloErrors.NoEncontrado);
        await _procesados.DidNotReceiveWithAnyArgs().MarcarProcesado(default, default!, default);
    }

    [Fact]
    public async Task SinListaConformada_DevuelveNoEncontrado_SinMarcarProcesado()
    {
        var (ciclo, _) = PrepararLista(1, ("Ana", 1000m, 90m), ("Luis", 1000m, 80m));
        _ciclos.ObtenerParaModificar(_cicloId, Arg.Any<CancellationToken>()).Returns(ciclo);
        _listas.ObtenerDelCiclo(_cicloId, Arg.Any<CancellationToken>()).Returns((ListaDeEspera?)null);

        var resultado = await ProponerHandler().Handle(new ProponerSiguienteAlLiberarseCupo(
            Guid.NewGuid(), _cicloId.Valor, 1000m, MotivoDeLiberacionDeCupo.OfertaExpirada), default);

        resultado.Error.Should().Be(ListaDeEsperaErrors.NoEncontrado);
        await _procesados.DidNotReceiveWithAnyArgs().MarcarProcesado(default, default!, default);
    }

    // ── Retiro al emitirse la oferta (RD-104) ──

    [Fact]
    public async Task RD_104_OfertaEmitida_PasaLaEntradaALlamadaYRegistraIdempotencia()
    {
        var (ciclo, lista) = PrepararLista(1,
            ("Ana", 1000m, 95m), ("Luis", 1000m, 85m), ("Carla", 700m, 75m));
        lista.ProponerSiguiente(Dinero.Crear(800m).Valor, MotivoDeLiberacionDeCupo.OfertaExpirada, Ahora.AddHours(3));
        var propuesta = lista.Entradas.Single(e => e.Estado == EstadoDeEntradaEnListaDeEspera.Propuesta);
        var eventoId = Guid.NewGuid();
        _ciclos.ObtenerParaModificar(_cicloId, Arg.Any<CancellationToken>()).Returns(ciclo);
        _listas.ObtenerDelCiclo(_cicloId, Arg.Any<CancellationToken>()).Returns(lista);

        var resultado = await RetirarHandler().Handle(new RetirarDeListaDeEsperaAlEmitirOferta(
            eventoId, _cicloId.Valor, propuesta.PostulacionId.Valor), default);

        resultado.EsExito.Should().BeTrue();
        resultado.Valor.Procesado.Should().BeTrue();
        resultado.Valor.Retirada.Should().BeTrue();
        propuesta.Estado.Should().Be(EstadoDeEntradaEnListaDeEspera.Llamada);
        lista.Entradas.Select(e => e.Posicion).Should().Equal(1, 2);
        await _procesados.Received(1).MarcarProcesado(
            eventoId, RetirarDeListaDeEsperaAlEmitirOfertaHandler.Nombre, Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task RD_104_OfertaDePostulacionFueraDeLaLista_EsIdempotenteYMarcaProcesado()
    {
        var (ciclo, lista) = PrepararLista(1, ("Ana", 1000m, 90m), ("Luis", 1000m, 80m));
        _ciclos.ObtenerParaModificar(_cicloId, Arg.Any<CancellationToken>()).Returns(ciclo);
        _listas.ObtenerDelCiclo(_cicloId, Arg.Any<CancellationToken>()).Returns(lista);

        var resultado = await RetirarHandler().Handle(new RetirarDeListaDeEsperaAlEmitirOferta(
            Guid.NewGuid(), _cicloId.Valor, PostulacionId.Nuevo().Valor), default);

        resultado.EsExito.Should().BeTrue();
        resultado.Valor.Retirada.Should().BeFalse();
        lista.Entradas.Single().Estado.Should().Be(EstadoDeEntradaEnListaDeEspera.EnEspera);
        await _procesados.Received(1).MarcarProcesado(
            Arg.Any<Guid>(), RetirarDeListaDeEsperaAlEmitirOfertaHandler.Nombre, Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task RD_106_RetiroDuplicado_EsIdempotenteSinCargarLaLista()
    {
        var eventoId = Guid.NewGuid();
        _procesados.YaFueProcesado(eventoId, RetirarDeListaDeEsperaAlEmitirOfertaHandler.Nombre, Arg.Any<CancellationToken>())
            .Returns(true);

        var resultado = await RetirarHandler().Handle(new RetirarDeListaDeEsperaAlEmitirOferta(
            eventoId, _cicloId.Valor, PostulacionId.Nuevo().Valor), default);

        resultado.EsExito.Should().BeTrue();
        resultado.Valor.Procesado.Should().BeTrue();
        resultado.Valor.Retirada.Should().BeFalse();
        await _ciclos.DidNotReceiveWithAnyArgs().ObtenerParaModificar(default, default);
        await _listas.DidNotReceiveWithAnyArgs().ObtenerDelCiclo(default, default);
    }

    // ── Cierre automático de la lista vencida (HU-25) ──

    [Fact]
    public async Task CA_25_1_CerrarHandler_CierraLaListaVencidaYDevuelveLasRechazadas()
    {
        var (ciclo, lista) = PrepararLista(0, Hoy.AddDays(1),
            ("Ana", 1000m, 90m), ("Luis", 1000m, 80m));
        _ciclos.ObtenerParaModificar(_cicloId, Arg.Any<CancellationToken>()).Returns(ciclo);
        _listas.ObtenerDelCiclo(_cicloId, Arg.Any<CancellationToken>()).Returns(lista);

        var resultado = await CerrarHandler(new RelojEn(Ahora.AddDays(1))).Handle(
            new CerrarListaDeEsperaVencida(_cicloId.Valor), default);

        resultado.EsExito.Should().BeTrue();
        resultado.Valor.YaCerrada.Should().BeFalse();
        resultado.Valor.CantidadDeRechazadas.Should().Be(2);
        resultado.Valor.Rechazadas.Should().BeEquivalentTo(
            lista.Entradas.Select(e => e.PostulacionId.Valor));
        lista.EstaCerrada.Should().BeTrue();
        lista.Entradas.Should().OnlyContain(e => e.Estado == EstadoDeEntradaEnListaDeEspera.Rechazada);
        lista.EventosPendientes.Should().ContainSingle(e => e is ListaDeEsperaCerrada);
        lista.EventosPendientes.OfType<PostulacionRechazada>().Should().HaveCount(2);
    }

    [Fact]
    public async Task FA_3_CerrarHandler_ConListaYaCerrada_EsIdempotente()
    {
        var (ciclo, lista) = PrepararLista(0, Hoy.AddDays(1),
            ("Ana", 1000m, 90m), ("Luis", 1000m, 80m));
        lista.Cerrar(Ahora.AddDays(1)).EsExito.Should().BeTrue();
        lista.LimpiarEventos();
        _ciclos.ObtenerParaModificar(_cicloId, Arg.Any<CancellationToken>()).Returns(ciclo);
        _listas.ObtenerDelCiclo(_cicloId, Arg.Any<CancellationToken>()).Returns(lista);

        var resultado = await CerrarHandler(new RelojEn(Ahora.AddDays(2))).Handle(
            new CerrarListaDeEsperaVencida(_cicloId.Valor), default);

        resultado.EsExito.Should().BeTrue();
        resultado.Valor.YaCerrada.Should().BeTrue();
        resultado.Valor.CantidadDeRechazadas.Should().Be(0);
        resultado.Valor.Rechazadas.Should().BeEmpty();
        lista.EventosPendientes.Should().BeEmpty();
    }

    [Fact]
    public async Task CerrarHandler_AntesDeLaVigencia_DevuelveAunVigente()
    {
        var (ciclo, lista) = PrepararLista(0, Hoy.AddDays(2),
            ("Ana", 1000m, 90m), ("Luis", 1000m, 80m));
        _ciclos.ObtenerParaModificar(_cicloId, Arg.Any<CancellationToken>()).Returns(ciclo);
        _listas.ObtenerDelCiclo(_cicloId, Arg.Any<CancellationToken>()).Returns(lista);

        var resultado = await CerrarHandler(new RelojEn(Ahora.AddDays(1))).Handle(
            new CerrarListaDeEsperaVencida(_cicloId.Valor), default);

        resultado.EsFallo.Should().BeTrue();
        resultado.Error.Should().Be(ListaDeEsperaErrors.AunVigente);
        lista.EstaCerrada.Should().BeFalse();
    }

    [Fact]
    public async Task CerrarHandler_SinCiclo_DevuelveNoEncontrado()
    {
        _ciclos.ObtenerParaModificar(_cicloId, Arg.Any<CancellationToken>())
            .Returns((CicloDeEvaluacion?)null);

        var resultado = await CerrarHandler().Handle(
            new CerrarListaDeEsperaVencida(_cicloId.Valor), default);

        resultado.EsFallo.Should().BeTrue();
        resultado.Error.Should().Be(CicloErrors.NoEncontrado);
    }

    [Fact]
    public async Task CerrarHandler_SinListaConformada_DevuelveNoEncontrado()
    {
        var (ciclo, _) = PrepararLista(1, ("Ana", 1000m, 90m), ("Luis", 1000m, 80m));
        _ciclos.ObtenerParaModificar(_cicloId, Arg.Any<CancellationToken>()).Returns(ciclo);
        _listas.ObtenerDelCiclo(_cicloId, Arg.Any<CancellationToken>()).Returns((ListaDeEspera?)null);

        var resultado = await CerrarHandler().Handle(
            new CerrarListaDeEsperaVencida(_cicloId.Valor), default);

        resultado.EsFallo.Should().BeTrue();
        resultado.Error.Should().Be(ListaDeEsperaErrors.NoEncontrado);
    }

    [Fact]
    public async Task FA_3_Orquestador_CierraCadaCicloYUnaFallaNoImpideLosDemas()
    {
        var primero = CicloId.Nuevo();
        var segundo = CicloId.Nuevo();
        _listas.ObtenerCiclosConListaVencidaSinCerrar(Hoy, Arg.Any<CancellationToken>())
            .Returns(new[] { primero, segundo });
        _ejecutor.EjecutarAsync(primero.Valor, Arg.Any<CancellationToken>())
            .Returns(Result.Exito(new ResultadoDeCierreDeListaDto(false, 1, [Guid.NewGuid()])));
        _ejecutor.EjecutarAsync(segundo.Valor, Arg.Any<CancellationToken>())
            .ThrowsAsync(new HttpRequestException("fallo transitorio"));

        var resumen = await Orquestador().EjecutarAsync();

        resumen.Cerradas.Should().Be(1);
        resumen.Fallidas.Should().Be(1);
        await _ejecutor.Received(1).EjecutarAsync(primero.Valor, Arg.Any<CancellationToken>());
        await _ejecutor.Received(1).EjecutarAsync(segundo.Valor, Arg.Any<CancellationToken>());
    }

    // ── Serialización de los eventos nuevos ──

    private static readonly JsonSerializerOptions Opciones = new(JsonSerializerDefaults.Web)
    {
        Converters = { new JsonStringEnumConverter() }
    };

    [Fact]
    public void EventosNuevos_SerializanCompletosSinNotasNiSecretos()
    {
        var postulacion = PostulacionId.Nuevo();
        var postulante = PostulanteId.Nuevo();
        var eventos = new IEventoDeDominio[]
        {
            new ListaDeEsperaConformada(
                CicloId.Nuevo(), ProgramaId.Nuevo(), Hoy,
                [new ResumenDeEntradaDeListaDeEspera(postulacion, postulante, "Luis", 1, 79.00m, 1000.00m)],
                Ahora),
            new PostulanteDeListaDeEsperaPropuesto(
                CicloId.Nuevo(), ProgramaId.Nuevo(), postulacion, postulante, "Luis", 1, 79.00m, 1000.00m,
                800.00m, MotivoDeLiberacionDeCupo.OfertaExpirada, Ahora),
            new CupoReintegradoPorListaVacia(
                CicloId.Nuevo(), ProgramaId.Nuevo(), 1000.00m, MotivoDeLiberacionDeCupo.BecaRevocada, Ahora),
            new PresupuestoLiberadoInsuficienteParaListaDeEspera(
                CicloId.Nuevo(), ProgramaId.Nuevo(), 800.00m, postulacion, 1000.00m,
                MotivoDeLiberacionDeCupo.OfertaRechazada, Ahora)
        };

        foreach (var evento in eventos)
        {
            var json = JsonSerializer.Serialize(evento, evento.GetType(), Opciones);
            json.Should().NotContain("nota");
            json.Should().NotContain("comentario");
            json.Should().NotContain("secreto");
            json.Should().NotContain("password");
            json.Should().NotContain("token");

            var vuelta = (IEventoDeDominio)JsonSerializer.Deserialize(json, evento.GetType(), Opciones)!;
            vuelta.EventoId.Should().Be(evento.EventoId);
            vuelta.OcurridoEn.Should().Be(evento.OcurridoEn);
        }

        var conformada = JsonSerializer.Serialize(eventos[0], eventos[0].GetType(), Opciones);
        conformada.Should().Contain("\"vigenciaHasta\"").And.Contain("\"entradas\"")
            .And.Contain("\"posicion\":1").And.Contain("\"montoEstimado\":1000.00");

        var propuesto = JsonSerializer.Serialize(eventos[1], eventos[1].GetType(), Opciones);
        propuesto.Should().Contain("\"montoLiberado\":800.00").And.Contain("\"motivo\":\"OfertaExpirada\"");

        var insuficiente = JsonSerializer.Serialize(eventos[3], eventos[3].GetType(), Opciones);
        insuficiente.Should().Contain("\"montoDeLaPrimera\":1000.00");
    }
}
