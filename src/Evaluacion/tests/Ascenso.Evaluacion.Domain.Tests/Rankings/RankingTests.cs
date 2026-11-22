using Ascenso.Evaluacion.Domain.Ciclos;
using Ascenso.Evaluacion.Domain.Comun;
using Ascenso.Evaluacion.Domain.Rankings;
using static Ascenso.Evaluacion.Domain.Tests.Ciclos.CicloDePrueba;

namespace Ascenso.Evaluacion.Domain.Tests.Rankings;

/// <summary>HU-20: Agregado Ranking (Consolidar, Recalcular, Emitir; CA-20.5 a CA-20.7, FA-1 a FA-6, RD-84, RD-85).</summary>
public class RankingTests
{
    private static readonly UsuarioId Coordinador = UsuarioId.Nuevo();
    private static readonly DateOnly Hoy = DateOnly.FromDateTime(Ahora.UtcDateTime);
    private static readonly VigenciaDeListaDeEspera Vigencia = VigenciaDeListaDeEspera.Crear(Hoy.AddDays(30), Hoy).Valor;
    private readonly ServicioDeConsolidacion _consolidacion = new();
    private readonly PoliticaDeLineaDeCorte _corte = new();

    private static CicloDeEvaluacion CicloCerrado(decimal umbral = 20m, decimal? minimo = null)
    {
        var ciclo = Nuevo();
        ciclo.GuardarRubrica(Valida(umbral, minimo), Ahora).EsExito.Should().BeTrue();
        ciclo.RegistrarAsignacion(Limite, Ahora).EsExito.Should().BeTrue();
        ciclo.CerrarPeriodoDeRevision(AvanceDeRevision.Vacio, Coordinador, Ahora.AddDays(1)).EsExito.Should().BeTrue();
        ciclo.LimpiarEventos();
        return ciclo;
    }

    private static PostulacionAConsolidar Post(string nombre, decimal monto, params decimal[] puntajes) =>
        new(PostulacionId.Nuevo(), PostulanteId.Nuevo(), nombre, Ahora, Dinero.Crear(monto).Valor,
            puntajes.Select(p => Puntaje.Crear(p).Valor).ToList());

    [Fact]
    public void FA_1_ConPeriodoAbierto_RechazaConsolidar()
    {
        var ciclo = ConRubricaCongelada();

        var res = Ranking.Consolidar(ciclo, [Post("P1", 1000m, 80m, 82m)],
            new CondicionesDeOtorgamiento(2, Dinero.Crear(5000m).Valor), _consolidacion, _corte, Ahora);

        res.Error.Should().Be(RankingErrors.RevisionNoCerrada);
    }

    [Fact]
    public void ConsolidarConDiscrepancia_CreaPreliminarYRegistraEventos_YBloqueaEmitir_CA_20_5()
    {
        var ciclo = CicloCerrado(umbral: 20m);
        var conDiscrepancia = Post("María", 1000m, 85m, 60m);

        var res = Ranking.Consolidar(ciclo, [conDiscrepancia],
            new CondicionesDeOtorgamiento(2, Dinero.Crear(5000m).Valor), _consolidacion, _corte, Ahora);

        res.EsExito.Should().BeTrue();
        var ranking = res.Valor;
        ranking.Estado.Should().Be(EstadoRanking.Preliminar);
        ranking.PuedeEmitirse.Should().BeFalse();
        ranking.EventosPendientes.Should().ContainSingle(e => e is RankingConsolidado);
        ranking.EventosPendientes.Should().ContainSingle(e => e is DiscrepanciaDetectada);
        ranking.LimpiarEventos();

        var emision = ranking.Emitir(Vigencia, Coordinador, Ahora.AddHours(1));

        emision.Error.Codigo.Should().Be(RankingErrors.CodigoDiscrepanciasPendientes);
        emision.Error.Descripcion.Should().Contain("María");
        ranking.Estado.Should().Be(EstadoRanking.Preliminar);
        ranking.EventosPendientes.Should().BeEmpty();
    }

    [Fact]
    public void FA_3_EmitirConEmpateSinResolver_BloqueaEmision()
    {
        var ciclo = CicloCerrado();
        var ranking = Ranking.Consolidar(ciclo, [
            Post("Ana", 1000m, 80m),
            Post("Luis", 1000m, 80m)
        ], new CondicionesDeOtorgamiento(1, Dinero.Crear(5000m).Valor), _consolidacion, _corte, Ahora).Valor;
        ranking.LimpiarEventos();

        var emision = ranking.Emitir(Vigencia, Coordinador, Ahora.AddHours(1));

        emision.Error.Codigo.Should().Be(RankingErrors.CodigoEmpatesEnLineaDeCorte);
        ranking.Estado.Should().Be(EstadoRanking.Preliminar);
        ranking.EventosPendientes.Should().BeEmpty();
    }

    [Fact]
    public void RD_84_EmitirConPresupuestoInsuficienteInformativo_SePermite()
    {
        var ciclo = CicloCerrado();
        var ranking = Ranking.Consolidar(ciclo, [
            Post("Ana", 1000m, 90m),
            Post("Luis", 800m, 80m)
        ], new CondicionesDeOtorgamiento(2, Dinero.Crear(1500m).Valor), _consolidacion, _corte, Ahora).Valor;
        ranking.LimpiarEventos();

        ranking.PuedeEmitirse.Should().BeTrue();
        var emision = ranking.Emitir(Vigencia, Coordinador, Ahora.AddHours(1));

        emision.EsExito.Should().BeTrue();
        ranking.Estado.Should().Be(EstadoRanking.Emitido);
    }

    [Fact]
    public void CA_20_6_EmisionValida_RegistraRankingEmitidoYPostulacionRechazada()
    {
        var ciclo = CicloCerrado(minimo: 60m);
        var pSel = Post("Ana", 1000m, 85m, 85m);
        var pEsp = Post("Luis", 1000m, 70m, 70m);
        var pRech = Post("Carla", 1000m, 50m, 60m);

        var ranking = Ranking.Consolidar(ciclo, [pSel, pEsp, pRech],
            new CondicionesDeOtorgamiento(1, Dinero.Crear(5000m).Valor), _consolidacion, _corte, Ahora).Valor;
        ranking.LimpiarEventos();

        var emision = ranking.Emitir(Vigencia, Coordinador, Ahora.AddHours(1));

        emision.EsExito.Should().BeTrue();
        ranking.Estado.Should().Be(EstadoRanking.Emitido);
        ranking.VigenciaListaDeEspera.Should().Be(Vigencia);
        var emitido = ranking.EventosPendientes.OfType<RankingEmitido>().Should().ContainSingle().Subject;
        emitido.Seleccionadas.Should().Equal(pSel.PostulacionId);
        emitido.ListaDeEspera.Should().Equal(pEsp.PostulacionId);
        emitido.RechazadasPorMinimo.Should().Equal(pRech.PostulacionId);
        emitido.VigenciaListaDeEspera.Should().Be(Vigencia.Hasta);

        var rechazada = ranking.EventosPendientes.OfType<PostulacionRechazada>().Should().ContainSingle().Subject;
        rechazada.PostulacionId.Should().Be(pRech.PostulacionId);
        rechazada.PuntajeConsolidado.Should().Be(55.00m);
        rechazada.PuntajeMinimo.Should().Be(60.00m);
    }

    [Fact]
    public void FA_6_Y_CA_20_7_RecalcularEnPreliminarFunciona_YEnEmitidoSeRechaza()
    {
        var ciclo = CicloCerrado();
        var ranking = Ranking.Consolidar(ciclo, [Post("Ana", 1000m, 80m, 80m)],
            new CondicionesDeOtorgamiento(1, Dinero.Crear(5000m).Valor), _consolidacion, _corte, Ahora).Valor;
        ranking.LimpiarEventos();

        var recalculo = ranking.Recalcular(ciclo, [Post("Ana", 1000m, 90m, 90m)],
            new CondicionesDeOtorgamiento(1, Dinero.Crear(5000m).Valor), _consolidacion, _corte, Ahora.AddMinutes(10));

        recalculo.EsExito.Should().BeTrue();
        ranking.Posiciones.Single().PuntajeConsolidado.Valor.Should().Be(90.00m);
        ranking.EventosPendientes.Should().ContainSingle(e => e is RankingConsolidado);

        ranking.Emitir(Vigencia, Coordinador, Ahora.AddHours(1)).EsExito.Should().BeTrue();
        ranking.LimpiarEventos();

        ranking.Recalcular(ciclo, [Post("Ana", 1000m, 95m, 95m)],
            new CondicionesDeOtorgamiento(1, Dinero.Crear(5000m).Valor), _consolidacion, _corte, Ahora.AddHours(2))
            .Error.Should().Be(RankingErrors.YaEmitido);
        ranking.Emitir(Vigencia, Coordinador, Ahora.AddHours(2)).Error.Should().Be(RankingErrors.YaEmitido);
        ranking.EventosPendientes.Should().BeEmpty();
    }
}
