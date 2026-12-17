using Ascenso.GestionDeBecas.Domain.Comun;

namespace Ascenso.GestionDeBecas.Domain.CicloDeVida.Becas;

public enum TipoDeSuspension
{
    PorIncumplimientoORevision,
    PausaSolicitada
}

public sealed class Suspension
{
    internal Suspension(Guid id, TipoDeSuspension tipo, string motivo, string accionEsperada,
        DateOnly? fechaDeRevision, ContextoDeDecision decision, DateOnly? finDePausa = null)
    {
        Id = id;
        Tipo = tipo;
        Motivo = motivo;
        AccionEsperada = accionEsperada;
        FechaDeRevision = fechaDeRevision;
        FinDePausa = tipo == TipoDeSuspension.PausaSolicitada ? finDePausa ?? fechaDeRevision : null;
        Decision = decision;
    }

    public Guid Id { get; }
    public TipoDeSuspension Tipo { get; }
    public string Motivo { get; }
    public string AccionEsperada { get; }
    public DateOnly? FechaDeRevision { get; private set; }
    public DateOnly? FinDePausa { get; }
    public bool RevisionIndefinida => FechaDeRevision is null;
    public ContextoDeDecision Decision { get; }

    internal void PosponerRevision(DateOnly nuevaFecha) => FechaDeRevision = nuevaFecha;
}
