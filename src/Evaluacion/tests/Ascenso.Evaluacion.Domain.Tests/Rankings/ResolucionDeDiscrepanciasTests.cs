using Ascenso.Evaluacion.Domain.Ciclos;
using Ascenso.Evaluacion.Domain.Comun;
using Ascenso.Evaluacion.Domain.Evaluaciones;
using Ascenso.Evaluacion.Domain.Rankings;
using Ascenso.Evaluacion.Domain.Tests.Ciclos;
using static Ascenso.Evaluacion.Domain.Tests.Ciclos.CicloDePrueba;

namespace Ascenso.Evaluacion.Domain.Tests.Rankings;

using Evaluacion = Ascenso.Evaluacion.Domain.Evaluaciones.Evaluacion;

/// <summary>
/// HU-22: resolución de la discrepancia por decisión justificada (CA-22.2, CA-22.3, FA-1, FA-2, RD-93) y por
/// evaluación adicional (CA-22.1, RD-92, RD-95).
/// </summary>
public class ResolucionDeDiscrepanciasTests
{
    private static readonly DateTimeOffset Ahora = CicloDePrueba.Ahora;
    private static readonly UsuarioId Coordinador = UsuarioId.Nuevo();
    private static readonly Decisor ElCoordinador = new(Coordinador, RolDecisor.Coordinador);
    private static readonly ConflictosDelDecisor SinConflictos = new();

    private readonly ServicioDeConsolidacion _consolidacion = new();
    private readonly PoliticaDeLineaDeCorte _corte = new();

    // ── CA-22.2 y CA-22.3: decisión justificada ──

    [Fact]
    public void CA_22_2_DecisionJustificada_QuitaLaMarcaSinCambiarConsolidadoNiEvaluacionesYRegistraElEvento()
    {
        var ranking = RankingConCasoMarcado(out var caso);
        ranking.LimpiarEventos();
        var evaluaciones = new[] { Enviada(caso) };

        var resultado = ranking.ResolverDiscrepanciaPorDecision(
            caso.Id, "Los comentarios explican la diferencia de criterio", evaluaciones, ElCoordinador, SinConflictos, Ahora);

        resultado.EsExito.Should().BeTrue();

        var posicion = Posicion(ranking, caso);
        posicion.TieneDiscrepanciaSinResolver.Should().BeFalse();
        posicion.PuntajeConsolidado.Valor.Should().Be(72.50m, "la decisión no cambia el consolidado");
        posicion.Discrepancia!.Resuelta.Should().BeTrue();
        posicion.Discrepancia.FormaDeResolucion.Should().Be(Discrepancia.FormaDecisionJustificada);
        posicion.Discrepancia.Justificacion.Should().Be("Los comentarios explican la diferencia de criterio");
        posicion.Discrepancia.Diferencia.Should().Be(25.00m);

        evaluaciones.Should().OnlyContain(e =>
            e.Estado == EstadoEvaluacion.Enviada && e.Puntaje!.Valor == 85.00m && e.Notas.Count == 0);

        var evento = ranking.EventosPendientes.OfType<DiscrepanciaResuelta>().Should().ContainSingle().Subject;
        evento.CicloId.Should().Be(ranking.CicloId);
        evento.ProgramaId.Should().Be(ranking.ProgramaId);
        evento.PostulacionId.Should().Be(caso.Id);
        evento.Forma.Should().Be(Discrepancia.FormaDecisionJustificada);
        evento.Justificacion.Should().Be("Los comentarios explican la diferencia de criterio");
        evento.EvaluacionAdicionalId.Should().BeNull();
        evento.ActorId.Should().Be(Coordinador);
        evento.OcurridoEn.Should().Be(Ahora);
    }

    [Fact]
    public void CA_22_2_DecisionJustificada_NoEmiteRankingConsolidadoNiDeteccion()
    {
        var ranking = RankingConCasoMarcado(out var caso);
        ranking.LimpiarEventos();

        ranking.ResolverDiscrepanciaPorDecision(
            caso.Id, "Acta del comité", new[] { Enviada(caso) }, ElCoordinador, SinConflictos, Ahora)
            .EsExito.Should().BeTrue();

        ranking.EventosPendientes.OfType<RankingConsolidado>().Should().BeEmpty();
        ranking.EventosPendientes.OfType<DiscrepanciaDetectada>().Should().BeEmpty();
    }

    [Theory]
    [InlineData("")]
    [InlineData("   ")]
    public void CA_22_3_SinJustificacion_NoMutaNiRegistra(string justificacion)
    {
        var ranking = RankingConCasoMarcado(out var caso);
        var diferenciaPrevia = Posicion(ranking, caso).Discrepancia!.Diferencia;
        ranking.LimpiarEventos();

        var resultado = ranking.ResolverDiscrepanciaPorDecision(
            caso.Id, justificacion, new[] { Enviada(caso) }, ElCoordinador, SinConflictos, Ahora);

        resultado.Error.Should().Be(RankingErrors.JustificacionDeDiscrepanciaRequerida);
        Posicion(ranking, caso).TieneDiscrepanciaSinResolver.Should().BeTrue();
        Posicion(ranking, caso).Discrepancia!.Diferencia.Should().Be(diferenciaPrevia);
        ranking.EventosPendientes.OfType<DiscrepanciaResuelta>().Should().BeEmpty();
    }

    [Fact]
    public void RankingEmitido_SeRechazaSinMutar()
    {
        var ranking = RankingConCasoMarcado(out var caso);
        ranking.ResolverDiscrepanciaPorDecision(
            caso.Id, "Acta", new[] { Enviada(caso) }, ElCoordinador, SinConflictos, Ahora).EsExito.Should().BeTrue();
        ranking.Emitir(VigenciaDeListaDeEspera.Crear(DateOnly.FromDateTime(Ahora.UtcDateTime).AddDays(30),
            DateOnly.FromDateTime(Ahora.UtcDateTime)).Valor, Coordinador, Ahora).EsExito.Should().BeTrue();
        ranking.LimpiarEventos();

        var resultado = ranking.ResolverDiscrepanciaPorDecision(
            caso.Id, "Otra decisión", new[] { Enviada(caso) }, ElCoordinador, SinConflictos, Ahora);

        resultado.Error.Should().Be(RankingErrors.YaEmitido);
        ranking.EventosPendientes.OfType<DiscrepanciaResuelta>().Should().BeEmpty();
    }

    [Fact]
    public void PosicionSinMarca_SeRechaza()
    {
        var ranking = RankingConCasoMarcado(out var marcado);
        var sinMarca = NuevoCaso("Luis", 95m, 80m);
        ranking = Reconsolidar(ranking, marcado, sinMarca);
        ranking.LimpiarEventos();

        var resultado = ranking.ResolverDiscrepanciaPorDecision(
            sinMarca.Id, "Acta", new[] { Enviada(sinMarca) }, ElCoordinador, SinConflictos, Ahora);

        resultado.Error.Should().Be(RankingErrors.SinDiscrepanciaPendiente);
        ranking.EventosPendientes.OfType<DiscrepanciaResuelta>().Should().BeEmpty();
    }

    [Fact]
    public void RD_93_AdicionalVigente_ImpideLaDecisionJustificada()
    {
        var ranking = RankingConCasoMarcado(out var caso);
        ranking.LimpiarEventos();
        var evaluaciones = new[] { Enviada(caso), Adicional(caso, EstadoEvaluacion.Asignada, Ahora.AddDays(3)) };

        var resultado = ranking.ResolverDiscrepanciaPorDecision(
            caso.Id, "Acta", evaluaciones, ElCoordinador, SinConflictos, Ahora);

        resultado.Error.Should().Be(RankingErrors.EvaluacionAdicionalVigente);
        Posicion(ranking, caso).TieneDiscrepanciaSinResolver.Should().BeTrue();
        ranking.EventosPendientes.OfType<DiscrepanciaResuelta>().Should().BeEmpty();
    }

    [Theory]
    [InlineData(EstadoEvaluacion.Asignada)]
    [InlineData(EstadoEvaluacion.EnBorrador)]
    public void RD_93_AdicionalVencida_RehabilitaLaDecisionJustificada(EstadoEvaluacion estado)
    {
        var ranking = RankingConCasoMarcado(out var caso);
        var evaluaciones = new[] { Enviada(caso), Adicional(caso, estado, Ahora.AddDays(-1)) };

        var resultado = ranking.ResolverDiscrepanciaPorDecision(
            caso.Id, "Acta", evaluaciones, ElCoordinador, SinConflictos, Ahora);

        resultado.EsExito.Should().BeTrue();
        Posicion(ranking, caso).TieneDiscrepanciaSinResolver.Should().BeFalse();
    }

    [Fact]
    public void RD_93_AdicionalAnulada_RehabilitaLaDecisionJustificada()
    {
        var ranking = RankingConCasoMarcado(out var caso);
        var evaluaciones = new[]
        {
            Enviada(caso), Adicional(caso, EstadoEvaluacion.Anulada, Ahora.AddDays(5), MotivoDeAnulacion.Conflicto)
        };

        var resultado = ranking.ResolverDiscrepanciaPorDecision(
            caso.Id, "Acta", evaluaciones, ElCoordinador, SinConflictos, Ahora);

        resultado.EsExito.Should().BeTrue();
    }

    [Fact]
    public void SegundaDecisionTrasResolver_SeRechaza()
    {
        var ranking = RankingConCasoMarcado(out var caso);
        ranking.ResolverDiscrepanciaPorDecision(
            caso.Id, "Acta", new[] { Enviada(caso) }, ElCoordinador, SinConflictos, Ahora).EsExito.Should().BeTrue();
        ranking.LimpiarEventos();

        var segunda = ranking.ResolverDiscrepanciaPorDecision(
            caso.Id, "Otra acta", new[] { Enviada(caso) }, ElCoordinador, SinConflictos, Ahora);

        segunda.Error.Should().Be(RankingErrors.SinDiscrepanciaPendiente);
        ranking.EventosPendientes.OfType<DiscrepanciaResuelta>().Should().BeEmpty();
    }

    [Fact]
    public void CoordinadorConConflicto_SeNiegaSinMutarNiRegistrar()
    {
        var ranking = RankingConCasoMarcado(out var caso);
        ranking.LimpiarEventos();
        var conflictos = new ConflictosDelDecisor(caso.Postulante);

        var resultado = ranking.ResolverDiscrepanciaPorDecision(
            caso.Id, "Acta", new[] { Enviada(caso) }, ElCoordinador, conflictos, Ahora);

        resultado.Error.Should().Be(Error.AccesoDenegado);
        Posicion(ranking, caso).TieneDiscrepanciaSinResolver.Should().BeTrue();
        ranking.EventosPendientes.OfType<DiscrepanciaResuelta>().Should().BeEmpty();
    }

    [Fact]
    public void JefaturaDelComite_NoQuedaAutorizada()
    {
        var ranking = RankingConCasoMarcado(out var caso);
        ranking.LimpiarEventos();
        var jefatura = new Decisor(UsuarioId.Nuevo(), RolDecisor.JefaturaDelComite);

        var resultado = ranking.ResolverDiscrepanciaPorDecision(
            caso.Id, "Acta", new[] { Enviada(caso) }, jefatura, SinConflictos, Ahora);

        resultado.Error.Should().Be(Error.AccesoDenegado);
        ranking.EventosPendientes.OfType<DiscrepanciaResuelta>().Should().BeEmpty();
    }

    // ── CA-22.1, RD-92 y RD-95: evaluación adicional ──

    [Fact]
    public void CA_22_1_Y_RD_92_Adicional_Consolidado7167MarcaResueltaConFormaEvaluacionAdicionalAunqueSiga25()
    {
        var ranking = RankingConCasoMarcado(out var caso);
        ranking.LimpiarEventos();
        var adicional = Adicional(caso, EstadoEvaluacion.Enviada, Ahora.AddDays(3));
        var postulaciones = new[] { ConPuntajes(caso, 85m, 60m, 70m) };

        var resultado = Recalcular(ranking, adicional, caso, postulaciones);

        resultado.EsExito.Should().BeTrue();
        var posicion = Posicion(ranking, caso);
        posicion.PuntajeConsolidado.Valor.Should().Be(71.67m);
        posicion.TieneDiscrepanciaSinResolver.Should().BeFalse();
        posicion.Discrepancia.Should().NotBeNull();
        posicion.Discrepancia!.Resuelta.Should().BeTrue();
        posicion.Discrepancia.FormaDeResolucion.Should().Be(Discrepancia.FormaEvaluacionAdicional);
        posicion.Discrepancia.Diferencia.Should().Be(25.00m, "el rango 85-60 sigue superando el umbral");
        posicion.Discrepancia.Justificacion.Should().BeNull();

        var evento = ranking.EventosPendientes.OfType<DiscrepanciaResuelta>().Should().ContainSingle().Subject;
        evento.PostulacionId.Should().Be(caso.Id);
        evento.Forma.Should().Be(Discrepancia.FormaEvaluacionAdicional);
        evento.EvaluacionAdicionalId.Should().Be(adicional.Id);
        evento.ActorId.Should().Be(adicional.EvaluadorId);
        evento.Justificacion.Should().BeNull();
    }

    [Fact]
    public void RD_95_LosEventosDelEstadoFinal_NoAlertanLaResueltaPeroSiOtrasPendientes()
    {
        var ranking = RankingConCasoMarcado(out var caso);
        var otra = NuevoCaso("Pedro", 95m, 60m);
        ranking = Reconsolidar(ranking, caso, otra);
        ranking.LimpiarEventos();
        var adicional = Adicional(caso, EstadoEvaluacion.Enviada, Ahora.AddDays(3));

        var resultado = Recalcular(ranking, adicional, caso,
            [ConPuntajes(caso, 85m, 60m, 70m), otra.Entrada]);

        resultado.EsExito.Should().BeTrue();

        var consolidado = ranking.EventosPendientes.OfType<RankingConsolidado>().Should().ContainSingle().Subject;
        consolidado.CantidadDeDiscrepancias.Should().Be(1);
        consolidado.Discrepancias.Should().ContainSingle()
            .Which.PostulacionId.Should().Be(otra.Id);
        consolidado.Discrepancias.Should().NotContain(d => d.PostulacionId == caso.Id);

        var detectadas = ranking.EventosPendientes.OfType<DiscrepanciaDetectada>().ToList();
        detectadas.Should().ContainSingle().Which.PostulacionId.Should().Be(otra.Id);
        detectadas.Should().NotContain(d => d.PostulacionId == caso.Id);
    }

    [Fact]
    public void NuevoRangoDentroDelUmbral_NoCreaMarcaArtificial()
    {
        var ranking = RankingConCasoMarcado(out var caso);
        ranking.LimpiarEventos();
        var adicional = Adicional(caso, EstadoEvaluacion.Enviada, Ahora.AddDays(3));

        var resultado = Recalcular(ranking, adicional, caso, [ConPuntajes(caso, 80m, 70m)]);

        resultado.EsExito.Should().BeTrue();
        var posicion = Posicion(ranking, caso);
        posicion.Discrepancia.Should().BeNull("el nuevo rango no supera el umbral");
        posicion.TieneDiscrepanciaSinResolver.Should().BeFalse();
        ranking.EventosPendientes.OfType<RankingConsolidado>().Should().ContainSingle()
            .Which.CantidadDeDiscrepancias.Should().Be(0);
        ranking.EventosPendientes.OfType<DiscrepanciaDetectada>().Should().BeEmpty();
    }

    [Fact]
    public void UnaConsolidacionPosterior_ReevaluaLaResolucionPorRd87()
    {
        var ranking = RankingConCasoMarcado(out var caso);
        var adicional = Adicional(caso, EstadoEvaluacion.Enviada, Ahora.AddDays(3));
        Recalcular(ranking, adicional, caso, [ConPuntajes(caso, 85m, 60m, 70m)]).EsExito.Should().BeTrue();
        Posicion(ranking, caso).TieneDiscrepanciaSinResolver.Should().BeFalse();

        var recalculado = ranking.Recalcular(
            Ciclo, [ConPuntajes(caso, 85m, 60m, 70m)], Condiciones(), _consolidacion, _corte, Ahora);

        recalculado.EsExito.Should().BeTrue();
        var posicion = Posicion(ranking, caso);
        posicion.Discrepancia!.Resuelta.Should().BeFalse();
        posicion.Discrepancia.FormaDeResolucion.Should().BeNull();
        posicion.TieneDiscrepanciaSinResolver.Should().BeTrue();
    }

    [Fact]
    public void Adicional_PosicionSinMarca_SeRechaza()
    {
        var ranking = RankingConCasoMarcado(out var marcado);
        var sinMarca = NuevoCaso("Luis", 95m, 80m);
        ranking = Reconsolidar(ranking, marcado, sinMarca);
        ranking.LimpiarEventos();
        var adicional = Adicional(sinMarca, EstadoEvaluacion.Enviada, Ahora.AddDays(3));

        var resultado = Recalcular(ranking, adicional, sinMarca, [sinMarca.Entrada]);

        resultado.Error.Should().Be(RankingErrors.SinDiscrepanciaPendiente);
        ranking.EventosPendientes.Should().BeEmpty();
    }

    [Fact]
    public void Adicional_ConRevisionAbierta_SeRechaza()
    {
        var cicloAbierto = CicloDePrueba.ConRubricaCongelada();
        var caso = NuevoCaso("María", 85m, 60m);
        var ranking = ReconsolidarCon(Ciclo, caso);
        var adicional = Adicional(caso, EstadoEvaluacion.Enviada, Ahora.AddDays(3));

        var resultado = ranking.RecalcularYResolverPorEvaluacionAdicional(
            cicloAbierto, caso.Id, adicional.Id, adicional.EvaluadorId,
            [caso.Entrada], Condiciones(), _consolidacion, _corte, Ahora);

        resultado.Error.Should().Be(RankingErrors.RevisionNoCerrada);
    }

    // ── Apoyo ──

    private CicloDeEvaluacion Ciclo { get; } = CicloCerrado();

    private static CicloDeEvaluacion CicloCerrado(decimal umbral = 20m)
    {
        var ciclo = Nuevo();
        ciclo.GuardarRubrica(Valida(umbral), Ahora).EsExito.Should().BeTrue();
        ciclo.RegistrarAsignacion(Limite, Ahora).EsExito.Should().BeTrue();
        ciclo.CerrarPeriodoDeRevision(AvanceDeRevision.Vacio, Coordinador, Ahora.AddDays(1)).EsExito.Should().BeTrue();
        ciclo.LimpiarEventos();
        return ciclo;
    }

    private static CondicionesDeOtorgamiento Condiciones() =>
        new(2, Dinero.Crear(5000m).Valor);

    private static Caso NuevoCaso(string nombre, params decimal[] puntajes)
    {
        var id = PostulacionId.Nuevo();
        var postulante = PostulanteId.Nuevo();
        return new Caso(id, postulante, new PostulacionAConsolidar(
            id, postulante, nombre, Ahora, Dinero.Crear(1000m).Valor,
            puntajes.Select(p => Puntaje.Crear(p).Valor).ToList()));
    }

    private static PostulacionAConsolidar ConPuntajes(Caso caso, params decimal[] puntajes) =>
        caso.Entrada with { PuntajesEnviados = puntajes.Select(p => Puntaje.Crear(p).Valor).ToList() };

    private Ranking RankingConCasoMarcado(out Caso caso)
    {
        caso = NuevoCaso("María", 85m, 60m);
        return ReconsolidarCon(Ciclo, caso);
    }

    private Ranking Reconsolidar(Ranking ranking, params Caso[] casos)
    {
        ranking.Recalcular(Ciclo, casos.Select(c => c.Entrada).ToList(), Condiciones(), _consolidacion, _corte, Ahora)
            .EsExito.Should().BeTrue();
        return ranking;
    }

    private Ranking ReconsolidarCon(CicloDeEvaluacion ciclo, params Caso[] casos)
    {
        var ranking = Ranking.Consolidar(
            ciclo, casos.Select(c => c.Entrada).ToList(), Condiciones(), _consolidacion, _corte, Ahora).Valor;
        return ranking;
    }

    private Result Recalcular(Ranking ranking, Evaluacion adicional, Caso caso,
        IReadOnlyList<PostulacionAConsolidar> postulaciones) =>
        ranking.RecalcularYResolverPorEvaluacionAdicional(
            Ciclo, caso.Id, adicional.Id, adicional.EvaluadorId, postulaciones, Condiciones(),
            _consolidacion, _corte, Ahora);

    private static PosicionEnRanking Posicion(Ranking ranking, Caso caso) =>
        ranking.Posiciones.Single(p => p.PostulacionId == caso.Id);

    private static Evaluacion Enviada(Caso caso, decimal puntaje = 85m) =>
        Evaluacion.Restaurar(EvaluacionId.Nuevo(), default, default, caso.Id,
            UsuarioId.Nuevo(), EstadoEvaluacion.Enviada, caso.Postulante,
            puntaje: puntaje);

    private static Evaluacion Adicional(
        Caso caso, EstadoEvaluacion estado, DateTimeOffset fechaLimite, MotivoDeAnulacion? motivo = null) =>
        Evaluacion.Restaurar(EvaluacionId.Nuevo(), default, default, caso.Id,
            UsuarioId.Nuevo(), estado, caso.Postulante, motivo,
            esAdicional: true, fechaLimiteAdicional: FechaLimite.Crear(fechaLimite, Ahora.AddDays(-30)).Valor);

    private sealed record Caso(PostulacionId Id, PostulanteId Postulante, PostulacionAConsolidar Entrada);
}
