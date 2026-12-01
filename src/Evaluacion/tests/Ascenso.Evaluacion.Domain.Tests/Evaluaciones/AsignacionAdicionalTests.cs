using Ascenso.Evaluacion.Domain.Ciclos;
using Ascenso.Evaluacion.Domain.Comites;
using Ascenso.Evaluacion.Domain.Comun;
using Ascenso.Evaluacion.Domain.Evaluaciones;
using Ascenso.Evaluacion.Domain.Tests.Ciclos;

namespace Ascenso.Evaluacion.Domain.Tests.Evaluaciones;

using Evaluacion = Ascenso.Evaluacion.Domain.Evaluaciones.Evaluacion;

/// <summary>
/// HU-22: solicitud de una evaluación adicional (pasos 2 y 3, RD-91, RD-93). La adicional nace Asignada con
/// fecha propia, sin reabrir el periodo de revisión ni registrarse como asignación de HU-16.
/// </summary>
public class AsignacionAdicionalTests
{
    private static readonly DateTimeOffset Ahora = CicloDePrueba.Ahora;
    private static readonly DateTimeOffset FechaLimitePropia = Ahora.AddDays(7);

    private readonly EscenarioDeAdicional _e = new();

    [Fact]
    public void AsignarAdicional_NaceAsignadaConFechaPropiaYElEventoCompleto()
    {
        var resultado = _e.Pedir(_e.Marta, FechaLimitePropia);

        var adicional = resultado.Valor;
        adicional.Estado.Should().Be(EstadoEvaluacion.Asignada);
        adicional.EsAdicional.Should().BeTrue();
        adicional.FechaLimiteAdicional!.Valor.Should().Be(FechaLimitePropia);
        adicional.VencimientoNotificadoEn.Should().BeNull();
        adicional.AsignadaEn.Should().Be(Ahora);
        adicional.EvaluadorId.Should().Be(_e.Marta.UsuarioId);

        var evento = adicional.EventosPendientes.OfType<EvaluacionAdicionalSolicitada>().Should().ContainSingle().Subject;
        evento.EvaluacionId.Should().Be(adicional.Id);
        evento.ProgramaId.Should().Be(_e.Ciclo.ProgramaId);
        evento.CicloId.Should().Be(_e.Ciclo.Id);
        evento.PostulacionId.Should().Be(_e.Postulacion);
        evento.EvaluadorId.Should().Be(_e.Marta.UsuarioId);
        evento.FechaLimite.Should().Be(FechaLimitePropia);
        evento.OcurridoEn.Should().Be(Ahora);
        adicional.EventosPendientes.OfType<EvaluadorAsignado>().Should().BeEmpty(
            "la adicional no es una asignación de HU-16");
    }

    [Fact]
    public void AsignacionOrdinaria_ConservaEsAdicionalFalsoYSinFechaPropia()
    {
        var resultado = _e.AsignarOrdinaria(_e.Marta);

        var ordinaria = resultado.Valor.Single();
        ordinaria.EsAdicional.Should().BeFalse();
        ordinaria.FechaLimiteAdicional.Should().BeNull();
        ordinaria.EventosPendientes.OfType<EvaluacionAdicionalSolicitada>().Should().BeEmpty();
    }

    [Theory]
    [InlineData(-1)]
    [InlineData(0)]
    public void FechaLimiteNoFutura_SeRechaza(int desplazamientoEnDias)
    {
        var resultado = _e.Pedir(_e.Marta, Ahora.AddDays(desplazamientoEnDias));

        resultado.EsFallo.Should().BeTrue();
        resultado.Error.Should().Be(CicloErrors.FechaLimiteNoFutura);
        _e.NoSeCreoNinguna();
    }

    [Fact]
    public void EvaluadorInactivo_SeRechaza()
    {
        _e.Desactivar(_e.Marta);

        var resultado = _e.Pedir(_e.Marta, FechaLimitePropia);

        resultado.EsFallo.Should().BeTrue();
        resultado.Error.Should().Be(AsignacionErrors.EvaluadorNoDisponible(_e.Marta.UsuarioId));
        _e.NoSeCreoNinguna();
    }

    [Fact]
    public void EvaluadorConConflicto_SeRechaza()
    {
        _e.Conflictos.Add(_e.Marta.UsuarioId);

        var resultado = _e.Pedir(_e.Marta, FechaLimitePropia);

        resultado.EsFallo.Should().BeTrue();
        resultado.Error.Should().Be(AsignacionErrors.EvaluadorNoDisponible(_e.Marta.UsuarioId));
        _e.NoSeCreoNinguna();
    }

    [Fact]
    public void EvaluadorConEvaluacionPreviaAunqueEsteAnulada_SeRechaza()
    {
        _e.TuvoEvaluacionPrevia(_e.Marta, EstadoEvaluacion.Anulada, MotivoDeAnulacion.Conflicto);

        var resultado = _e.Pedir(_e.Marta, FechaLimitePropia);

        resultado.EsFallo.Should().BeTrue();
        resultado.Error.Should().Be(AsignacionErrors.EvaluadorNoDisponible(_e.Marta.UsuarioId));
        _e.NoSeCreoNinguna();
    }

    [Fact]
    public void RD_91_NoRegistraAsignacionNiCambiaElPeriodoDeRevision()
    {
        _e.Ciclo.Periodo.Estado.Should().Be(EstadoPeriodo.Cerrado);

        _e.Pedir(_e.Marta, FechaLimitePropia).EsExito.Should().BeTrue();

        _e.Ciclo.Periodo.Estado.Should().Be(EstadoPeriodo.Cerrado);
        _e.Ciclo.Periodo.FechaLimite.Should().Be(CicloDePrueba.Limite);
        _e.Ciclo.EventosPendientes.Should().BeEmpty("la adicional no toca el ciclo");
    }

    /// <summary>
    /// Escenario de la adicional: ciclo con la revisión Cerrada, comité de tres activos, dos Enviadas de la
    /// postulación y un tercer miembro elegible.
    /// </summary>
    private sealed class EscenarioDeAdicional
    {
        public EscenarioDeAdicional()
        {
            Ciclo = CicloDePrueba.ConRubricaCongelada();
            Ciclo.CerrarPeriodoDeRevision(AvanceDeRevision.Vacio, UsuarioId.Nuevo(), Ahora.AddDays(1)).EsExito
                .Should().BeTrue();
            Ciclo.LimpiarEventos();

            Comite = ComiteEvaluador.Conformar(Ciclo.ProgramaId);
            foreach (var miembro in new[] { Ana, Luis, Marta })
                Comite.AgregarMiembro(miembro, Ahora);
            Comite.LimpiarEventos();

            TuvoEvaluacionPrevia(Ana, EstadoEvaluacion.Enviada);
            TuvoEvaluacionPrevia(Luis, EstadoEvaluacion.Enviada);
        }

        public MiembroCandidato Ana { get; } = new(UsuarioId.Nuevo(), "Ana Pérez", TipoDeMiembro.Interno);
        public MiembroCandidato Luis { get; } = new(UsuarioId.Nuevo(), "Luis Gómez", TipoDeMiembro.Externo);
        public MiembroCandidato Marta { get; } = new(UsuarioId.Nuevo(), "Marta Ruiz", TipoDeMiembro.Interno);

        public CicloDeEvaluacion Ciclo { get; }
        public ComiteEvaluador Comite { get; }
        public PostulacionId Postulacion { get; } = PostulacionId.Nuevo();
        public PostulanteId Postulante { get; } = PostulanteId.Nuevo();

        public List<Evaluacion> Existentes { get; } = new();
        public HashSet<UsuarioId> Conflictos { get; } = new();

        public ServicioDeAsignacion Servicio { get; } = new();

        public int EvaluacionesAntesDelPedido { get; private set; }

        public Result<Evaluacion> Pedir(MiembroCandidato evaluador, DateTimeOffset fechaLimite)
        {
            EvaluacionesAntesDelPedido = Existentes.Count;
            return Servicio.AsignarAdicional(
                new SolicitudDeEvaluacionAdicional(Postulacion, Postulante, evaluador.UsuarioId, fechaLimite),
                Comite, Ciclo, Existentes, Conflictos, Ahora);
        }

        public Result<IReadOnlyList<Evaluacion>> AsignarOrdinaria(params MiembroCandidato[] elegidos)
        {
            // La asignación ordinaria de HU-16 exige la revisión abierta; el escenario de la adicional está Cerrado.
            var cicloAbierto = CicloDePrueba.ConRubricaCongelada();
            return Servicio.Asignar(
                new SolicitudDeAsignacion(Postulacion, Postulante, elegidos.Select(e => e.UsuarioId).ToList(), null),
                Comite, cicloAbierto, Existentes, Conflictos, UsuarioId.Nuevo(), Ahora);
        }

        public void Desactivar(MiembroCandidato miembro)
        {
            Comite.DesactivarMiembro(miembro.UsuarioId, Ahora).EsExito.Should().BeTrue();
            Comite.LimpiarEventos();
        }

        public Evaluacion TuvoEvaluacionPrevia(
            MiembroCandidato evaluador, EstadoEvaluacion estado, MotivoDeAnulacion? motivo = null)
        {
            var evaluacion = Evaluacion.Restaurar(EvaluacionId.Nuevo(), Ciclo.Id, Ciclo.ProgramaId, Postulacion,
                evaluador.UsuarioId, estado, Postulante, motivo);
            Existentes.Add(evaluacion);
            return evaluacion;
        }

        /// <summary>Un rechazo no agrega evaluaciones a la lista de la postulación.</summary>
        public void NoSeCreoNinguna() => Existentes.Should().HaveCount(EvaluacionesAntesDelPedido);
    }
}
