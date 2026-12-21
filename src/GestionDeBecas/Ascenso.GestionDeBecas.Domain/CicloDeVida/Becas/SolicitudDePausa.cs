namespace Ascenso.GestionDeBecas.Domain.CicloDeVida.Becas;

public enum EstadoSolicitudDePausa { Pendiente, Aprobada, Rechazada, Retirada }

public sealed record SolicitudDePausa(Guid Id, Guid BecaId, Guid PeriodoAcademicoId, string Motivo,
    DateOnly Inicio, DateOnly Fin, string Justificante, int DuracionMaximaAplicadaEnDias,
    Guid CoordinadorId, bool Urgente, Guid SolicitadaPor, DateTimeOffset SolicitadaEn,
    EstadoSolicitudDePausa Estado = EstadoSolicitudDePausa.Pendiente,
    Guid? RetiradaPor = null, DateTimeOffset? RetiradaEn = null);
