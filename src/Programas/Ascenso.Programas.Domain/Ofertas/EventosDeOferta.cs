using Ascenso.Programas.Domain.Shared;

namespace Ascenso.Programas.Domain.Ofertas.Events;

/// <summary>
/// HU-34 paso 8: oferta emitida con su carta. El Área 1 pasa la postulación a Otorgada (PostulacionOtorgada); el
/// Área 6 notifica al postulante con la carta y la fecha límite (RF-29).
/// </summary>
public sealed record OfertaEmitida(
    Guid OfertaId,
    Guid ProgramaId,
    Guid CicloId,
    Guid PostulacionId,
    Guid PostulanteId,
    Guid UniversidadId,
    Guid CarreraId,
    Guid PeriodoAcademicoId,
    decimal MontoPorPeriodo,
    int DuracionEnPeriodos,
    bool ExigeCompromiso,
    DateTimeOffset FechaLimiteDeRespuesta,
    string Carta,
    string Origen,
    DateTimeOffset OcurridoEn) : DomainEvent(OcurridoEn);

/// <summary>
/// HU-34 FA-1: la revalidación del no doble beneficio impide la oferta. El Área 1 registra la postulación como
/// Rechazada con el motivo "no doble beneficio"; el Área 2 propone al siguiente de la lista de espera.
/// </summary>
public sealed record PostulacionRechazadaPorDobleBeneficio(
    Guid PostulacionId,
    Guid PostulanteId,
    Guid ProgramaId,
    Guid CicloId,
    string Regla,
    Guid ProgramaDeLaBecaVigente,
    DateTimeOffset OcurridoEn) : DomainEvent(OcurridoEn);

/// <summary>HU-31 FA-3 (HU-34 FA-3): falta el costo de matrícula del periodo; la operación se bloquea y se alerta a la Dirección.</summary>
public sealed record CostoDeMatriculaFaltante(
    Guid UniversidadId,
    Guid CarreraId,
    Guid PeriodoAcademicoId,
    Guid ProgramaId,
    Guid PostulacionId,
    string OperacionBloqueada,
    DateTimeOffset OcurridoEn) : DomainEvent(OcurridoEn);
