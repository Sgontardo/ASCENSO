using Ascenso.Evaluacion.Domain.Ciclos;
using Ascenso.Evaluacion.Domain.Comun;
using Ascenso.Evaluacion.Domain.ListasDeEspera;
using Ascenso.Evaluacion.Domain.Rankings;
using static Ascenso.Evaluacion.Domain.Tests.Ciclos.CicloDePrueba;

namespace Ascenso.Evaluacion.Domain.Tests.ListasDeEspera;

/// <summary>
/// HU-24: agregado ListaDeEspera (Conformar, ProponerSiguiente y RegistrarOfertaEmitida; CA-24.1 a CA-24.6,
/// FA-1 a FA-3, FA-5, RD-102 a RD-105).
/// </summary>
public class ListaDeEsperaTests
{
    private static readonly UsuarioId Coordinador = UsuarioId.Nuevo();
    private static readonly DateOnly Hoy = DateOnly.FromDateTime(Ahora.UtcDateTime);
    private static readonly VigenciaDeListaDeEspera Vigencia = VigenciaDeListaDeEspera.Crear(Hoy.AddDays(30), Hoy).Valor;
    private readonly ServicioDeConsolidacion _consolidacion = new();
    private readonly PoliticaDeLineaDeCorte _corte = new();

    private static CicloDeEvaluacion CicloCerrado(decimal? minimo = null)
    {
        var ciclo = Nuevo();
        ciclo.GuardarRubrica(Valida(20m, minimo), Ahora).EsExito.Should().BeTrue();
        ciclo.RegistrarAsignacion(Limite, Ahora).EsExito.Should().BeTrue();
        ciclo.CerrarPeriodoDeRevision(AvanceDeRevision.Vacio, Coordinador, Ahora.AddDays(1)).EsExito.Should().BeTrue();
        ciclo.LimpiarEventos();
        return ciclo;
    }

    private static PostulacionAConsolidar Post(string nombre, decimal monto, decimal puntaje) =>
        new(PostulacionId.Nuevo(), PostulanteId.Nuevo(), nombre, Ahora, Dinero.Crear(monto).Valor,
            [Puntaje.Crear(puntaje).Valor]);

    /// <summary>Ranking consolidado y emitido con la vigencia de la prueba; sin eventos pendientes del ranking.</summary>
    private Ranking RankingEmitido(int cupo, decimal? minimo, params (string Nombre, decimal Monto, decimal Puntaje)[] datos)
    {
        var posts = datos.Select(d => Post(d.Nombre, d.Monto, d.Puntaje)).ToList();
        var presupuesto = Dinero.Sumar(posts.Select(p => p.MontoEstimado)).Sumar(Dinero.Crear(1000m).Valor);
        var ranking = Ranking.Consolidar(
            CicloCerrado(minimo), posts,
            new CondicionesDeOtorgamiento(cupo, presupuesto), _consolidacion, _corte, Ahora).Valor;
        ranking.Emitir(Vigencia, Coordinador, Ahora.AddHours(1)).EsExito.Should().BeTrue();
        ranking.LimpiarEventos();
        return ranking;
    }

    private static ListaDeEspera Conformada(Ranking ranking)
    {
        var lista = ListaDeEspera.Conformar(ranking, Ahora.AddHours(2));
        lista.EsExito.Should().BeTrue();
        lista.Valor.LimpiarEventos();
        return lista.Valor;
    }

    [Fact]
    public void CA_24_1_Y_CA_24_6_Conformar_NumeraLasEntradasBajoElCorteYRegistraElEventoConVigencia()
    {
        var ranking = RankingEmitido(10, null, Enumerable.Range(0, 16)
            .Select(i => ($"P{i + 1}", 1000m, 90m - i))
            .ToArray());

        var resultado = ListaDeEspera.Conformar(ranking, Ahora.AddHours(2));

        resultado.EsExito.Should().BeTrue();
        var lista = resultado.Valor;
        lista.CicloId.Should().Be(ranking.CicloId);
        lista.ProgramaId.Should().Be(ranking.ProgramaId);
        lista.Vigencia.Hasta.Should().Be(Vigencia.Hasta);
        lista.EstaCerrada.Should().BeFalse();
        lista.ConformadaEn.Should().Be(Ahora.AddHours(2));
        lista.Entradas.Should().HaveCount(6);
        lista.Entradas.Select(e => e.Posicion).Should().Equal(1, 2, 3, 4, 5, 6);
        lista.Entradas.Should().OnlyContain(e => e.Estado == EstadoDeEntradaEnListaDeEspera.EnEspera);

        var conformada = lista.EventosPendientes.OfType<ListaDeEsperaConformada>().Should().ContainSingle().Subject;
        conformada.CicloId.Should().Be(ranking.CicloId);
        conformada.ProgramaId.Should().Be(ranking.ProgramaId);
        conformada.VigenciaHasta.Should().Be(Vigencia.Hasta);
        conformada.Entradas.Should().HaveCount(6);
        conformada.Entradas.Select(e => e.Posicion).Should().Equal(1, 2, 3, 4, 5, 6);
        conformada.Entradas.Should().OnlyContain(e =>
            !string.IsNullOrWhiteSpace(e.NombreDelPostulante) && e.MontoEstimado == 1000m && e.PuntajeConsolidado > 0m);
    }

    [Fact]
    public void Conformar_ConRankingPreliminar_SeRechazaSinCrearLista()
    {
        var ciclo = CicloCerrado();
        var ranking = Ranking.Consolidar(ciclo, [Post("Ana", 1000m, 80m)],
            new CondicionesDeOtorgamiento(1, Dinero.Crear(5000m).Valor), _consolidacion, _corte, Ahora).Valor;
        ranking.LimpiarEventos();

        var resultado = ListaDeEspera.Conformar(ranking, Ahora);

        resultado.Error.Should().Be(ListaDeEsperaErrors.RankingNoEmitido);
    }

    [Fact]
    public void Conformar_SinPostulacionesBajoElCorte_CreaLaListaVaciaConSuVigencia()
    {
        var ranking = RankingEmitido(2, null, ("Ana", 1000m, 90m), ("Luis", 1000m, 80m));

        var resultado = ListaDeEspera.Conformar(ranking, Ahora.AddHours(2));

        resultado.EsExito.Should().BeTrue();
        resultado.Valor.Entradas.Should().BeEmpty();
        resultado.Valor.EventosPendientes.OfType<ListaDeEsperaConformada>()
            .Should().ContainSingle().Which.Entradas.Should().BeEmpty();
    }

    [Fact]
    public void CA_24_3_ProponerSiguiente_ProponeLaPrimeraYMarcaPropuesta()
    {
        var lista = Conformada(RankingEmitido(1, null, ("Ana", 1000m, 90m), ("Luis", 1000m, 80m)));
        var primera = lista.Entradas.Single();

        var (resultado, entrada) = lista.ProponerSiguiente(
            Dinero.Crear(1000m).Valor, MotivoDeLiberacionDeCupo.OfertaExpirada, Ahora.AddHours(3));

        resultado.Should().Be(ResultadoDePropuesta.PropuestaEmitida);
        entrada.Should().BeSameAs(primera);
        primera.Estado.Should().Be(EstadoDeEntradaEnListaDeEspera.Propuesta);
        primera.PropuestaEn.Should().Be(Ahora.AddHours(3));
        primera.MontoLiberadoPropuesta.Should().Be(Dinero.Crear(1000m).Valor);

        var propuesto = lista.EventosPendientes
            .OfType<PostulanteDeListaDeEsperaPropuesto>().Should().ContainSingle().Subject;
        propuesto.PostulacionId.Should().Be(primera.PostulacionId);
        propuesto.PostulanteId.Should().Be(primera.PostulanteId);
        propuesto.Posicion.Should().Be(1);
        propuesto.MontoEstimado.Should().Be(1000m);
        propuesto.MontoLiberado.Should().Be(1000m);
        propuesto.Motivo.Should().Be(MotivoDeLiberacionDeCupo.OfertaExpirada);
    }

    [Fact]
    public void CA_24_4_ProponerSiguiente_SaltaLaQueNoCabeYProponeLaSiguienteEnEspera()
    {
        var lista = Conformada(RankingEmitido(1, null,
            ("Ana", 1000m, 95m),
            ("Luis", 1000m, 85m),
            ("Carla", 700m, 75m)));
        var primera = lista.Entradas.Single(e => e.Posicion == 1);
        var segunda = lista.Entradas.Single(e => e.Posicion == 2);

        var (resultado, entrada) = lista.ProponerSiguiente(
            Dinero.Crear(800m).Valor, MotivoDeLiberacionDeCupo.OfertaRechazada, Ahora.AddHours(3));

        resultado.Should().Be(ResultadoDePropuesta.PropuestaEmitida);
        entrada.Should().BeSameAs(segunda);
        primera.Estado.Should().Be(EstadoDeEntradaEnListaDeEspera.EnEspera);
        segunda.Estado.Should().Be(EstadoDeEntradaEnListaDeEspera.Propuesta);
        lista.EventosPendientes.OfType<PostulanteDeListaDeEsperaPropuesto>()
            .Should().ContainSingle().Which.Posicion.Should().Be(2);
    }

    [Fact]
    public void CA_24_5_Y_FA_5_UnaEntradaPropuestaNoSeVuelveAProponerNiSeSalta()
    {
        var lista = Conformada(RankingEmitido(1, null,
            ("Ana", 1000m, 95m),
            ("Luis", 1000m, 85m),
            ("Carla", 1000m, 75m)));

        lista.ProponerSiguiente(Dinero.Crear(1000m).Valor, MotivoDeLiberacionDeCupo.OfertaExpirada, Ahora.AddHours(3));
        lista.LimpiarEventos();

        var (resultado, entrada) = lista.ProponerSiguiente(
            Dinero.Crear(1000m).Valor, MotivoDeLiberacionDeCupo.BecaRevocada, Ahora.AddHours(4));

        resultado.Should().Be(ResultadoDePropuesta.PropuestaEmitida);
        entrada!.Posicion.Should().Be(2);
        lista.Entradas.Single(e => e.Posicion == 1).Estado.Should().Be(EstadoDeEntradaEnListaDeEspera.Propuesta);
        lista.Entradas.Single(e => e.Posicion == 2).Estado.Should().Be(EstadoDeEntradaEnListaDeEspera.Propuesta);
        lista.EventosPendientes.OfType<PostulanteDeListaDeEsperaPropuesto>()
            .Should().ContainSingle().Which.Posicion.Should().Be(2);
    }

    [Fact]
    public void FA_1_SinEntradasEnEspera_ReintegraElCupoYRegistraElEvento()
    {
        var lista = Conformada(RankingEmitido(2, null, ("Ana", 1000m, 90m), ("Luis", 1000m, 80m)));
        lista.Entradas.Should().BeEmpty();

        var (resultado, entrada) = lista.ProponerSiguiente(
            Dinero.Crear(1000m).Valor, MotivoDeLiberacionDeCupo.OfertaExpirada, Ahora.AddHours(3));

        resultado.Should().Be(ResultadoDePropuesta.ListaVacia);
        entrada.Should().BeNull();
        var evento = lista.EventosPendientes.OfType<CupoReintegradoPorListaVacia>().Should().ContainSingle().Subject;
        evento.CicloId.Should().Be(lista.CicloId);
        evento.MontoLiberado.Should().Be(1000m);
        evento.Motivo.Should().Be(MotivoDeLiberacionDeCupo.OfertaExpirada);
    }

    [Fact]
    public void FA_1_TodasPasaronAPropuesta_ReintegraElCupo()
    {
        var lista = Conformada(RankingEmitido(1, null, ("Ana", 1000m, 90m), ("Luis", 1000m, 80m)));
        lista.ProponerSiguiente(Dinero.Crear(1000m).Valor, MotivoDeLiberacionDeCupo.OfertaExpirada, Ahora.AddHours(3));
        lista.LimpiarEventos();

        var (resultado, entrada) = lista.ProponerSiguiente(
            Dinero.Crear(1000m).Valor, MotivoDeLiberacionDeCupo.BecaRevocada, Ahora.AddHours(4));

        resultado.Should().Be(ResultadoDePropuesta.ListaVacia);
        entrada.Should().BeNull();
        lista.EventosPendientes.Should().ContainSingle(e => e is CupoReintegradoPorListaVacia);
    }

    [Fact]
    public void FA_2_NingunaCabeEnElMontoLiberado_RegistraLosDosMontos()
    {
        var lista = Conformada(RankingEmitido(1, null, ("Ana", 1000m, 90m), ("Luis", 1000m, 80m)));
        var primera = lista.Entradas.Single();

        var (resultado, entrada) = lista.ProponerSiguiente(
            Dinero.Crear(800m).Valor, MotivoDeLiberacionDeCupo.OfertaRechazada, Ahora.AddHours(3));

        resultado.Should().Be(ResultadoDePropuesta.PresupuestoInsuficiente);
        entrada.Should().BeNull();
        primera.Estado.Should().Be(EstadoDeEntradaEnListaDeEspera.EnEspera);

        var evento = lista.EventosPendientes
            .OfType<PresupuestoLiberadoInsuficienteParaListaDeEspera>().Should().ContainSingle().Subject;
        evento.MontoLiberado.Should().Be(800m);
        evento.PrimeraPostulacionId.Should().Be(primera.PostulacionId);
        evento.MontoDeLaPrimera.Should().Be(1000m);
        evento.Motivo.Should().Be(MotivoDeLiberacionDeCupo.OfertaRechazada);
    }

    [Fact]
    public void FA_3_ListaVencida_NoProponeNiEmiteEventos()
    {
        var lista = Conformada(RankingEmitido(1, null, ("Ana", 1000m, 90m), ("Luis", 1000m, 80m)));
        var primera = lista.Entradas.Single();

        var (resultado, entrada) = lista.ProponerSiguiente(
            Dinero.Crear(1000m).Valor, MotivoDeLiberacionDeCupo.OfertaExpirada, Ahora.AddDays(31));

        resultado.Should().Be(ResultadoDePropuesta.ListaVencidaOCerrada);
        entrada.Should().BeNull();
        primera.Estado.Should().Be(EstadoDeEntradaEnListaDeEspera.EnEspera);
        lista.EventosPendientes.Should().BeEmpty();
    }

    [Fact]
    public void RD_104_RegistrarOfertaEmitida_PasaAProximaYAPendienteALlamadaConservandoElOrden()
    {
        var lista = Conformada(RankingEmitido(1, null,
            ("Ana", 1000m, 95m),
            ("Luis", 1000m, 85m),
            ("Carla", 700m, 75m),
            ("Pedro", 500m, 65m)));
        lista.ProponerSiguiente(Dinero.Crear(800m).Valor, MotivoDeLiberacionDeCupo.OfertaExpirada, Ahora.AddHours(3));
        var propuesta = lista.Entradas.Single(e => e.Estado == EstadoDeEntradaEnListaDeEspera.Propuesta);

        var retirada = lista.RegistrarOfertaEmitida(propuesta.PostulacionId, Ahora.AddHours(4));

        retirada.Should().BeTrue();
        propuesta.Estado.Should().Be(EstadoDeEntradaEnListaDeEspera.Llamada);
        propuesta.LlamadaEn.Should().Be(Ahora.AddHours(4));
        lista.Entradas.Select(e => e.Posicion).Should().Equal(1, 2, 3);
        lista.Entradas.Single(e => e.Posicion == 1).Estado.Should().Be(EstadoDeEntradaEnListaDeEspera.EnEspera);
        lista.Entradas.Single(e => e.Posicion == 3).Estado.Should().Be(EstadoDeEntradaEnListaDeEspera.EnEspera);
    }

    [Fact]
    public void RD_104_RegistrarOfertaEmitida_TambienRetiraUnaEntradaEnEspera()
    {
        var lista = Conformada(RankingEmitido(1, null, ("Ana", 1000m, 90m), ("Luis", 1000m, 80m)));
        var primera = lista.Entradas.Single();

        lista.RegistrarOfertaEmitida(primera.PostulacionId, Ahora.AddHours(3)).Should().BeTrue();

        primera.Estado.Should().Be(EstadoDeEntradaEnListaDeEspera.Llamada);
    }

    [Fact]
    public void RD_104_RegistrarOfertaEmitida_EsIdempotenteSiNoExisteOYaEstabaLlamada()
    {
        var lista = Conformada(RankingEmitido(1, null, ("Ana", 1000m, 90m), ("Luis", 1000m, 80m)));
        var primera = lista.Entradas.Single();
        lista.RegistrarOfertaEmitida(primera.PostulacionId, Ahora.AddHours(3)).Should().BeTrue();

        lista.RegistrarOfertaEmitida(primera.PostulacionId, Ahora.AddHours(4)).Should().BeFalse();
        lista.RegistrarOfertaEmitida(PostulacionId.Nuevo(), Ahora.AddHours(4)).Should().BeFalse();
        primera.LlamadaEn.Should().Be(Ahora.AddHours(3));
        lista.EventosPendientes.Should().BeEmpty();
    }
}
