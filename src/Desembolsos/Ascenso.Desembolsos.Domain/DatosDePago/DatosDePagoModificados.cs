using Ascenso.Desembolsos.Domain.Comun;

namespace Ascenso.Desembolsos.Domain.DatosDePago;

/// <summary>
/// Solo transporta los últimos 4 dígitos (INV-PAG-05). ActorRol permite a Comunicaciones
/// distinguir si cambió el propio becario o Finanzas, sin datos personales.
/// </summary>
public sealed record DatosDePagoModificados(
    BecarioId BecarioId,
    string UltimosCuatroAnterior,
    string UltimosCuatroNuevo,
    UsuarioId ActorId,
    string ActorRol,
    DateTimeOffset OcurridoEn) : EventoDeDominio(OcurridoEn), IEventoDeBecario;
