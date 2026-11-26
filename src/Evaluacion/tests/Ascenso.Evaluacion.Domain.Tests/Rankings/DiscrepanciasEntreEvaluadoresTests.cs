using Ascenso.Evaluacion.Domain.Ciclos;
using Ascenso.Evaluacion.Domain.Comun;
using Ascenso.Evaluacion.Domain.Rankings;
using static Ascenso.Evaluacion.Domain.Tests.Ciclos.CicloDePrueba;

namespace Ascenso.Evaluacion.Domain.Tests.Rankings;

/// <summary>
/// HU-21: detección de discrepancias entre evaluadores (CA-21.1 a CA-21.5, FA-1 a FA-3, RD-07, RD-87 a RD-90).
/// </summary>
public class DiscrepanciasEntreEvaluadoresTests
{
    private static readonly UsuarioId Coordinador = UsuarioId.Nuevo();
    private readonly ServicioDeConsolidacion _consolidacion = new();
    private readonly PoliticaDeLineaDeCorte _corte = new();

    private static PostulacionAConsolidar Post(string nombre, params decimal[] puntajesEnviados) =>
        new(
            PostulacionId.Nuevo(),
            PostulanteId.Nuevo(),
            nombre,
            Ahora,
            Dinero.Crear(1000m).Valor,
            puntajesEnviados.Select(p => Puntaje.Crear(p).Valor).ToList());

    private static Rubrica RubricaCon(decimal umbral = 20m)
    {
        var ciclo = Nuevo();
        ciclo.GuardarRubrica(Valida(umbral), Ahora).EsExito.Should().BeTrue();
        return ciclo.Rubrica;
    }

    private static CicloDeEvaluacion CicloCerrado(decimal umbral = 20m)
    {
        var ciclo = Nuevo();
        ciclo.GuardarRubrica(Valida(umbral), Ahora).EsExito.Should().BeTrue();
        ciclo.RegistrarAsignacion(Limite, Ahora).EsExito.Should().BeTrue();
        ciclo.CerrarPeriodoDeRevision(AvanceDeRevision.Vacio, Coordinador, Ahora.AddDays(1)).EsExito.Should().BeTrue();
        ciclo.LimpiarEventos();
        return ciclo;
    }

    private Ranking Consolidar(CicloDeEvaluacion ciclo, params PostulacionAConsolidar[] postulaciones) =>
        Ranking.Consolidar(
            ciclo,
            postulaciones,
            new CondicionesDeOtorgamiento(2, Dinero.Crear(5000m).Valor),
            _consolidacion,
            _corte,
            Ahora).Valor;

    [Fact]
    public void CA_21_1_SuperaElUmbral_MarcaConDiscrepancia25()
    {
        var rubrica = RubricaCon(umbral: 20m);

        var resultado = _consolidacion.Consolidar([Post("María", 85m, 60m)], rubrica).Valor.Single();

        resultado.Discrepancia.Should().NotBeNull();
        resultado.Discrepancia!.Diferencia.Should().Be(25.00m);
        resultado.Discrepancia.Resuelta.Should().BeFalse();
        resultado.Discrepancia.FormaDeResolucion.Should().BeNull();
    }

    [Fact]
    public void CA_21_2_IgualAlUmbral_NoProduceMarca()
    {
        var rubrica = RubricaCon(umbral: 20m);

        var resultado = _consolidacion.Consolidar([Post("Pedro", 80m, 60m)], rubrica).Valor.Single();

        resultado.Discrepancia.Should().BeNull();
    }

    [Fact]
    public void CA_21_3_TresEvaluaciones_UsaElRangoCompleto()
    {
        var rubrica = RubricaCon(umbral: 20m);

        var resultado = _consolidacion.Consolidar([Post("Carla", 70m, 75m, 95m)], rubrica).Valor.Single();

        resultado.Discrepancia.Should().NotBeNull();
        resultado.Discrepancia!.Diferencia.Should().Be(25.00m);
        resultado.Discrepancia.Resuelta.Should().BeFalse();
    }

    [Fact]
    public void FA_1_DiferenciaMenorAlUmbral_NoProduceMarca()
    {
        var rubrica = RubricaCon(umbral: 20m);

        var resultado = _consolidacion.Consolidar([Post("Ana", 85m, 70m)], rubrica).Valor.Single();

        resultado.Discrepancia.Should().BeNull();
    }

    [Fact]
    public void FA_2_UnaSolaEvaluacionPorExcepcionDeEvaluadorUnico_NoProduceDiscrepancia()
    {
        var rubrica = RubricaCon(umbral: 20m);
        var unica = Post("Luis", 95m);

        var resultado = _consolidacion.Consolidar([unica], rubrica);

        resultado.EsExito.Should().BeTrue();
        resultado.Valor.Single().Discrepancia.Should().BeNull();
    }

    [Fact]
    public void RD_07_SoloSeConsideranLosPuntajesEnviadosRecibidosYLaDiferenciaSeRedondeaADosDecimales()
    {
        var rubrica = RubricaCon(umbral: 20m);
        var p85 = Puntaje.Crear(85.55m).Valor;
        var p60 = Puntaje.Crear(60.55m).Valor;

        Discrepancia.Entre([p85, p60]).Should().Be(25.00m);

        var resultado = _consolidacion.Consolidar([Post("Sofía", 85.55m, 60.55m)], rubrica).Valor.Single();

        resultado.Discrepancia!.Diferencia.Should().Be(25.00m);
        resultado.Discrepancia.Diferencia.Should().Be(decimal.Round(resultado.Discrepancia.Diferencia, 2));
        new Discrepancia(25.005m).Diferencia.Should().Be(25.01m);
    }

    [Fact]
    public void RD_87_Recalculo_ConservaLaResolucionDecisionJustificada()
    {
        var rubrica = RubricaCon(umbral: 20m);
        var postulacion = Post("María", 85m, 60m);
        var previa = new Discrepancia(
            25m, resuelta: true, formaDeResolucion: Discrepancia.FormaDecisionJustificada, justificacion: "Acta 12");

        var resultado = _consolidacion.Consolidar(
            [postulacion],
            rubrica,
            new Dictionary<PostulacionId, Discrepancia> { [postulacion.PostulacionId] = previa }).Valor.Single();

        resultado.Discrepancia.Should().NotBeNull();
        resultado.Discrepancia!.Resuelta.Should().BeTrue();
        resultado.Discrepancia.EsDecisionJustificada.Should().BeTrue();
        resultado.Discrepancia.FormaDeResolucion.Should().Be(Discrepancia.FormaDecisionJustificada);
        resultado.Discrepancia.Justificacion.Should().Be("Acta 12");
        resultado.Discrepancia.Diferencia.Should().Be(25.00m);
    }

    [Theory]
    [InlineData("EvaluacionAdicional")]
    [InlineData("OtraFormaDeResolucion")]
    public void RD_87_Recalculo_ReevaluaEvaluacionAdicionalYCualquierOtraForma(string forma)
    {
        var rubrica = RubricaCon(umbral: 20m);
        var postulacion = Post("María", 85m, 60m);
        var previa = new Discrepancia(25m, resuelta: true, formaDeResolucion: forma, justificacion: "Registro previo");

        var resultado = _consolidacion.Consolidar(
            [postulacion],
            rubrica,
            new Dictionary<PostulacionId, Discrepancia> { [postulacion.PostulacionId] = previa }).Valor.Single();

        resultado.Discrepancia.Should().NotBeNull();
        resultado.Discrepancia!.Resuelta.Should().BeFalse();
        resultado.Discrepancia.EsDecisionJustificada.Should().BeFalse();
        resultado.Discrepancia.FormaDeResolucion.Should().BeNull();
        resultado.Discrepancia.Justificacion.Should().BeNull();
        resultado.Discrepancia.Diferencia.Should().Be(25.00m);
    }

    [Fact]
    public void RD_87_Recalculo_ConservaLaDiferenciaPreviaDeLaDecisionJustificada()
    {
        var rubrica = RubricaCon(umbral: 20m);
        var postulacion = Post("María", 85m, 60m); // la diferencia vigente es 25
        var previa = new Discrepancia(
            35m, resuelta: true, formaDeResolucion: Discrepancia.FormaDecisionJustificada, justificacion: "Acta 12");

        var resultado = _consolidacion.Consolidar(
            [postulacion],
            rubrica,
            new Dictionary<PostulacionId, Discrepancia> { [postulacion.PostulacionId] = previa }).Valor.Single();

        resultado.Discrepancia!.Resuelta.Should().BeTrue();
        resultado.Discrepancia.Diferencia.Should().Be(35.00m, "una decisión justificada no se reevalúa");
        resultado.Discrepancia.Justificacion.Should().Be("Acta 12");
    }

    [Fact]
    public void RD_87_Recalculo_ConservaLaDecisionJustificadaAunqueYaNoSupereElUmbral()
    {
        var rubrica = RubricaCon(umbral: 20m);
        var postulacion = Post("María", 80m, 60m); // la diferencia vigente es igual al umbral
        var previa = new Discrepancia(
            35m, resuelta: true, formaDeResolucion: Discrepancia.FormaDecisionJustificada, justificacion: "Acta 12");

        var resultado = _consolidacion.Consolidar(
            [postulacion],
            rubrica,
            new Dictionary<PostulacionId, Discrepancia> { [postulacion.PostulacionId] = previa }).Valor.Single();

        resultado.Discrepancia.Should().NotBeNull();
        resultado.Discrepancia!.Resuelta.Should().BeTrue();
        resultado.Discrepancia.EsDecisionJustificada.Should().BeTrue();
        resultado.Discrepancia.Diferencia.Should().Be(35.00m);
    }

    [Fact]
    public void RD_88_ConsolidacionConDosMarcadas_RegistraUnSoloRankingConsolidadoConAmbas()
    {
        var ciclo = CicloCerrado(umbral: 20m);
        var ana = Post("Ana", 85m, 60m);
        var luis = Post("Luis", 95m, 70m);
        var carla = Post("Carla", 80m, 70m);

        var ranking = Consolidar(ciclo, ana, luis, carla);

        var consolidado = ranking.EventosPendientes.OfType<RankingConsolidado>().Should().ContainSingle().Subject;
        consolidado.CantidadDeDiscrepancias.Should().Be(2);
        consolidado.Discrepancias.Should().HaveCount(2);
        consolidado.Discrepancias.Select(d => (d.PostulacionId, d.NombreDelPostulante, d.Diferencia, d.Umbral))
            .Should().BeEquivalentTo(new[]
            {
                (ana.PostulacionId, "Ana", 25.00m, 20.00m),
                (luis.PostulacionId, "Luis", 25.00m, 20.00m)
            });

        var detectadas = ranking.EventosPendientes.OfType<DiscrepanciaDetectada>().ToList();
        detectadas.Should().HaveCount(consolidado.CantidadDeDiscrepancias);
        detectadas.Select(d => d.PostulacionId)
            .Should().BeEquivalentTo(consolidado.Discrepancias.Select(d => d.PostulacionId));
    }

    [Fact]
    public void RD_88_ConsolidacionSinMarcadas_PublicaResumenVacioNoNulo()
    {
        var ciclo = CicloCerrado(umbral: 20m);

        var ranking = Consolidar(ciclo, Post("Ana", 80m, 70m));

        var consolidado = ranking.EventosPendientes.OfType<RankingConsolidado>().Should().ContainSingle().Subject;
        consolidado.CantidadDeDiscrepancias.Should().Be(0);
        consolidado.Discrepancias.Should().NotBeNull();
        consolidado.Discrepancias.Should().BeEmpty();
        ranking.EventosPendientes.OfType<DiscrepanciaDetectada>().Should().BeEmpty();
    }

    [Fact]
    public void CA_21_5_LaMarcaNoCambiaElEstadoDeLaPostulacion_YPendienteBloqueaEmitir()
    {
        var ciclo = CicloCerrado(umbral: 20m);
        var ranking = Consolidar(ciclo, Post("María", 85m, 60m));

        ranking.Estado.Should().Be(EstadoRanking.Preliminar);
        ranking.Posiciones.Single(p => p.NombreDelPostulante == "María").TieneDiscrepanciaSinResolver
            .Should().BeTrue();
        ranking.PuedeEmitirse.Should().BeFalse();
        ranking.Posiciones.Select(p => p.PostulacionId).Should().NotBeEmpty(
            "la postulación conserva su posición En evaluación");
    }
}
