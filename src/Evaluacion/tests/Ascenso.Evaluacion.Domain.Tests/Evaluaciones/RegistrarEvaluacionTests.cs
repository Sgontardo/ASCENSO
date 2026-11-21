using Ascenso.Evaluacion.Domain.Ciclos;
using Ascenso.Evaluacion.Domain.Comun;
using Ascenso.Evaluacion.Domain.Evaluaciones;
using Ascenso.Evaluacion.Domain.Tests.Ciclos;

namespace Ascenso.Evaluacion.Domain.Tests.Evaluaciones;

using Evaluacion = Ascenso.Evaluacion.Domain.Evaluaciones.Evaluacion;

/// <summary>
/// HU-18: guardar el borrador y enviar la evaluación (CA-18.1, CA-18.2, CA-18.5, FA-1, FA-2, FA-4 a FA-6;
/// RD-63, RD-65, RD-66, RD-68).
/// </summary>
public class RegistrarEvaluacionTests
{
    private static readonly DateTimeOffset Ahora = CicloDePrueba.Ahora;
    private readonly CicloDeEvaluacion _ciclo = CicloDePrueba.ConRubricaCongelada();

    private Rubrica Rubrica => _ciclo.Rubrica;
    private PeriodoDeRevision Abierto => _ciclo.Periodo;
    private PeriodoDeRevision Cerrado => _ciclo.Periodo.Cerrar(Ahora.AddDays(-1));

    private static PeriodoDeRevision AbiertoConLimiteVencido() =>
        PeriodoDeRevision.NoIniciado().Abrir(FechaLimite.Crear(Ahora.AddDays(-1), Ahora.AddDays(-30)).Valor);

    private Evaluacion EnEstado(
        EstadoEvaluacion estado, bool declarada = true, MotivoDeAnulacion? motivo = null,
        IReadOnlyList<NotaDeCriterio>? notas = null) =>
        Evaluacion.Restaurar(EvaluacionId.Nuevo(), _ciclo.Id, _ciclo.ProgramaId, PostulacionId.Nuevo(),
            UsuarioId.Nuevo(), estado, PostulanteId.Nuevo(), motivo,
            declarada ? DeclaracionDeConflicto.SinConflicto(Ahora.AddDays(-1)) : null, notas);

    private IReadOnlyList<NotaDeCriterio> Completas(params decimal[] p) =>
        NotasYPuntajeTests.NotasDe(Rubrica, p.Length == 0 ? new[] { 8m, 6m, 10m } : p);

    private NotaDeCriterio Parcial(int indice, decimal? puntuacion, string? comentario = null) =>
        new(Rubrica.Criterios.OrderBy(c => c.Orden).ElementAt(indice).Id, puntuacion,
            comentario is null ? null : Comentario.Crear(comentario).Valor);

    // ── Borrador (FA-1) ──

    [Fact]
    public void FA_1_GuardarBorradorIncompleto_DejaLaEvaluacionEnBorradorSinEventos()
    {
        var evaluacion = EnEstado(EstadoEvaluacion.Asignada);

        var resultado = evaluacion.GuardarBorrador(new[] { Parcial(0, 8m) }, Rubrica, Abierto, Ahora);

        resultado.EsExito.Should().BeTrue();
        evaluacion.Estado.Should().Be(EstadoEvaluacion.EnBorrador);
        evaluacion.Notas.Should().ContainSingle().Which.Puntuacion.Should().Be(8m);
        evaluacion.BorradorGuardadoEn.Should().Be(Ahora);
        evaluacion.Puntaje.Should().BeNull();
        evaluacion.EventosPendientes.Should().BeEmpty(); // RD-65
    }

    [Fact]
    public void RD_65_GuardarOtraVez_ReemplazaElBorrador()
    {
        var evaluacion = EnEstado(EstadoEvaluacion.Asignada);
        evaluacion.GuardarBorrador(new[] { Parcial(0, 8m, "a"), Parcial(1, 6m, "b") }, Rubrica, Abierto, Ahora);

        evaluacion.GuardarBorrador(new[] { Parcial(2, 9m) }, Rubrica, Abierto, Ahora.AddMinutes(5)).EsExito.Should().BeTrue();

        evaluacion.Notas.Should().ContainSingle().Which.Puntuacion.Should().Be(9m);
        evaluacion.BorradorGuardadoEn.Should().Be(Ahora.AddMinutes(5));
    }

    [Fact]
    public void CA_18_3_BorradorFueraDeRango_SeRechazaYConservaElAnterior()
    {
        var evaluacion = EnEstado(EstadoEvaluacion.Asignada);
        evaluacion.GuardarBorrador(new[] { Parcial(0, 8m) }, Rubrica, Abierto, Ahora);

        var resultado = evaluacion.GuardarBorrador(new[] { Parcial(0, 12m) }, Rubrica, Abierto, Ahora.AddMinutes(1));

        resultado.Error.Codigo.Should().Be(EvaluacionErrors.CodigoPuntuacionFueraDeRango);
        evaluacion.Notas.Should().ContainSingle().Which.Puntuacion.Should().Be(8m);
        evaluacion.BorradorGuardadoEn.Should().Be(Ahora);
    }

    // ── Envío ──

    [Fact]
    public void CA_18_1_EnvioValido_QuedaEnviadaConPuntaje76YEvento()
    {
        var evaluacion = EnEstado(EstadoEvaluacion.EnBorrador);

        var resultado = evaluacion.Enviar(Completas(8m, 6m, 10m), Rubrica, Abierto, Ahora);

        resultado.EsExito.Should().BeTrue();
        evaluacion.Estado.Should().Be(EstadoEvaluacion.Enviada);
        evaluacion.Puntaje!.Valor.Should().Be(76.00m);
        evaluacion.EnviadaEn.Should().Be(Ahora);
        evaluacion.Notas.Should().HaveCount(3);
        var evento = evaluacion.EventosPendientes.Should().ContainSingle()
            .Which.Should().BeOfType<EvaluacionEnviada>().Subject;
        evento.Should().BeEquivalentTo(new
        {
            EvaluacionId = evaluacion.Id,
            ProgramaId = evaluacion.ProgramaId,
            CicloId = evaluacion.CicloId,
            PostulacionId = evaluacion.PostulacionId,
            EvaluadorId = evaluacion.EvaluadorId,
            Puntaje = 76.00m,
            OcurridoEn = Ahora
        });
    }

    [Fact]
    public void RD_69_EvaluacionEnviada_NoLlevaLasNotas()
    {
        typeof(EvaluacionEnviada).GetProperties().Select(p => p.Name)
            .Should().NotContain(new[] { "Notas", "Comentarios", "Comentario" });
    }

    [Fact]
    public void RD_66_SePuedeEnviarDesdeAsignadaSinBorrador()
    {
        var evaluacion = EnEstado(EstadoEvaluacion.Asignada);

        evaluacion.Enviar(Completas(), Rubrica, Abierto, Ahora).EsExito.Should().BeTrue();
        evaluacion.Estado.Should().Be(EstadoEvaluacion.Enviada);
    }

    [Fact]
    public void CA_18_2_EnvioConCriterioSinPuntuar_SeRechazaYConservaElBorrador()
    {
        var evaluacion = EnEstado(EstadoEvaluacion.Asignada);
        evaluacion.GuardarBorrador(new[] { Parcial(0, 8m, "Bien") }, Rubrica, Abierto, Ahora);
        var incompletas = new[] { Parcial(0, 8m, "Bien"), Parcial(1, 6m, "Bien"), Parcial(2, null, "Sin nota") };

        var resultado = evaluacion.Enviar(incompletas, Rubrica, Abierto, Ahora.AddMinutes(1));

        resultado.Error.Codigo.Should().Be(EvaluacionErrors.CodigoNotasIncompletas);
        evaluacion.Estado.Should().Be(EstadoEvaluacion.EnBorrador);
        evaluacion.Notas.Should().ContainSingle();
        evaluacion.Puntaje.Should().BeNull();
        evaluacion.EventosPendientes.Should().BeEmpty();
    }

    [Fact]
    public void CA_18_2_DesdeAsignada_SigueAsignada()
    {
        var evaluacion = EnEstado(EstadoEvaluacion.Asignada);

        evaluacion.Enviar(new[] { Parcial(0, 8m, "Bien") }, Rubrica, Abierto, Ahora).EsFallo.Should().BeTrue();

        evaluacion.Estado.Should().Be(EstadoEvaluacion.Asignada);
        evaluacion.Notas.Should().BeEmpty();
    }

    // ── Inmodificable, anulada, declaración, periodo ──

    [Fact]
    public void CA_18_5_EnviadaNoAdmiteBorradorNiOtroEnvio()
    {
        var evaluacion = EnEstado(EstadoEvaluacion.Asignada);
        evaluacion.Enviar(Completas(8m, 6m, 10m), Rubrica, Abierto, Ahora);
        evaluacion.LimpiarEventos();

        evaluacion.GuardarBorrador(new[] { Parcial(0, 2m) }, Rubrica, Abierto, Ahora).Error
            .Should().Be(EvaluacionErrors.YaEnviada);
        evaluacion.Enviar(Completas(1m, 1m, 1m), Rubrica, Abierto, Ahora).Error
            .Should().Be(EvaluacionErrors.YaEnviada);

        evaluacion.Puntaje!.Valor.Should().Be(76.00m);
        evaluacion.Notas.Select(n => n.Puntuacion).Should().Equal(8m, 6m, 10m);
        evaluacion.EventosPendientes.Should().BeEmpty();
    }

    [Theory]
    [InlineData(MotivoDeAnulacion.MiembroDesactivado)]
    [InlineData(MotivoDeAnulacion.Conflicto)]
    public void FA_6_Anulada_RechazaGuardarYEnviar(MotivoDeAnulacion motivo)
    {
        var evaluacion = EnEstado(EstadoEvaluacion.Anulada, motivo: motivo);

        evaluacion.Enviar(Completas(), Rubrica, Abierto, Ahora).Error.Should().Be(EvaluacionErrors.Anulada);
        evaluacion.GuardarBorrador(Completas(), Rubrica, Abierto, Ahora).Error.Should().Be(EvaluacionErrors.Anulada);
        evaluacion.Estado.Should().Be(EstadoEvaluacion.Anulada);
    }

    [Fact]
    public void RD_63_SinDeclaracion_NoSeGuardaNiSeEnvia()
    {
        var evaluacion = EnEstado(EstadoEvaluacion.Asignada, declarada: false);

        evaluacion.GuardarBorrador(Completas(), Rubrica, Abierto, Ahora).Error
            .Should().Be(EvaluacionErrors.DeclaracionPendienteParaEvaluar);
        evaluacion.Enviar(Completas(), Rubrica, Abierto, Ahora).Error
            .Should().Be(EvaluacionErrors.DeclaracionPendienteParaEvaluar);
        evaluacion.Estado.Should().Be(EstadoEvaluacion.Asignada);
    }

    [Fact]
    public void FA_4_PeriodoCerrado_NoSeGuardaNiSeEnvia()
    {
        var evaluacion = EnEstado(EstadoEvaluacion.EnBorrador);

        var envio = evaluacion.Enviar(Completas(), Rubrica, Cerrado, Ahora);
        var borrador = evaluacion.GuardarBorrador(Completas(), Rubrica, Cerrado, Ahora);

        envio.Error.Should().Be(EvaluacionErrors.RevisionCerradaParaEvaluar);
        envio.Error.Codigo.Should().Be(EvaluacionErrors.RevisionCerrada.Codigo);
        envio.Error.Descripcion.Should().Contain("La revisión del ciclo terminó");
        borrador.Error.Should().Be(EvaluacionErrors.RevisionCerradaParaEvaluar);
        evaluacion.Estado.Should().Be(EstadoEvaluacion.EnBorrador);
    }

    [Fact]
    public void RD_68_FechaLimiteVencidaConElPeriodoAbierto_SeEnvia()
    {
        var evaluacion = EnEstado(EstadoEvaluacion.EnBorrador);

        evaluacion.Enviar(Completas(), Rubrica, AbiertoConLimiteVencido(), Ahora).EsExito.Should().BeTrue();
    }

    [Fact]
    public void FA_5_ElSegundoEnvio_InformaQueYaFueEnviada()
    {
        var evaluacion = EnEstado(EstadoEvaluacion.EnBorrador);
        evaluacion.Enviar(Completas(), Rubrica, Abierto, Ahora);

        evaluacion.Enviar(Completas(), Rubrica, Abierto, Ahora).Error.Should().Be(EvaluacionErrors.YaEnviada);
        evaluacion.EventosPendientes.OfType<EvaluacionEnviada>().Should().ContainSingle();
    }
}
