using Ascenso.GestionDeBecas.Domain.Comun;
using Ascenso.GestionDeBecas.Domain.CicloDeVida.Becas.Eventos;

namespace Ascenso.GestionDeBecas.Domain.CicloDeVida.Becas;

public enum CausaDeConclusion { SinSolicitudDeRenovacion, RenovacionRechazada, DuracionCumplida }

public sealed record CierreDeRenovacion(Guid Siguiente, DateTimeOffset MarcadaEn,
    DateTimeOffset? Plazo = null, Guid? Coordinador = null, string? Justificacion = null);

public sealed partial class Beca
{
    public CierreDeRenovacion? Cierre { get; private set; }
    public bool SinSolicitud => Cierre is { Plazo: null };

    public VentanaDeRenovacion VentanaEfectiva(VentanaDeRenovacion ventana) =>
        Cierre is { Plazo: { } limite } c && c.Siguiente == ventana.PeriodoAcademicoId && limite > ventana.Hasta
            ? ventana with { Hasta = limite } : ventana;

    public Result MarcarSinSolicitud(Guid siguiente, ContextoDeDecision decision)
    {
        if (!PuedeRenovar() || siguiente == Guid.Empty || siguiente == PeriodoAcademicoId ||
            Cierre != null || _renovaciones.Any(r => r.Periodo > PeriodoActual || r.PeriodoAcademicoId == siguiente))
            return Error.Conflicto("No corresponde marcar esta beca sin solicitud.");
        Cierre = new(siguiente, decision.Instante);
        Registrar(new RenovacionNoSolicitada(Id.Valor, BecarioId.Valor, PersonaId.Valor, ProgramaId.Valor,
            PeriodoActual.Codigo, PeriodoAcademicoId, decision));
        return Result.Exito();
    }

    public Result AutorizarSolicitudTardia(DateTimeOffset plazo, ContextoDeDecision decision)
    {
        if (plazo <= decision.Instante || string.IsNullOrWhiteSpace(decision.Justificacion))
            return Error.Validacion("Indique plazo futuro y justificación.");
        if (!PuedeRenovar() || Cierre is not { Plazo: null } marca || BuscarRenovacionDelPeriodo(marca.Siguiente) != null)
            return Error.Conflicto("Se requiere una beca marcada sin solicitud.");
        Cierre = marca with { Plazo = plazo, Coordinador = decision.ActorId, Justificacion = decision.Justificacion };
        Registrar(new SolicitudTardiaAutorizada(Id.Valor, ProgramaId.Valor, plazo, decision));
        return Result.Exito();
    }

    public CausaDeConclusion? CausaPosible(DateTimeOffset ahora)
    {
        if (!Estado.PuedePasarA(EstadoBeca.Concluida) || Cierre?.Plazo >= ahora ||
            _renovaciones.Any(r => r.Estado == EstadoDeRenovacion.PendienteDeEvaluacion)) return null;
        if (PeriodosCubiertos >= DuracionEnPeriodos) return CausaDeConclusion.DuracionCumplida;
        if (_renovaciones.Any(r => r.Periodo > PeriodoActual && r.Estado == EstadoDeRenovacion.Rechazada))
            return CausaDeConclusion.RenovacionRechazada;
        return Cierre == null ? null : CausaDeConclusion.SinSolicitudDeRenovacion;
    }

    public Result Concluir(CausaDeConclusion causa, ContextoDeDecision decision)
    {
        if (CausaPosible(decision.Instante) != causa) return Error.Conflicto("La beca no admite esta conclusión.");
        if (VersionFinanciera is not long anterior || anterior < 1 || anterior > VersionDeEstado)
            return BecaErrors.BaseFinancieraAmbigua;
        Estado = EstadoBeca.Concluida;
        VersionFinanciera = ++VersionDeEstado;
        Registrar(new BecaConcluida(Id.Valor, BecarioId.Valor, PersonaId.Valor, ProgramaId.Valor,
            PeriodoActual.Codigo, PeriodoAcademicoId, causa, VersionDeEstado, anterior, decision));
        return Result.Exito();
    }
}
