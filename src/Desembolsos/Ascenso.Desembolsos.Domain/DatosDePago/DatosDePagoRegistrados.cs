using Ascenso.Desembolsos.Domain.Comun;

namespace Ascenso.Desembolsos.Domain.DatosDePago;

/// <summary>Solo lleva los últimos 4 dígitos: el número completo nunca viaja en eventos.</summary>
public sealed record DatosDePagoRegistrados(
    BecarioId BecarioId,
    string UltimosCuatro,
    bool TitularTerceroConfirmado,
    DateTimeOffset OcurridoEn) : EventoDeDominio(OcurridoEn), IEventoDeBecario;
