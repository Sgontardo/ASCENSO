using Ascenso.Comunicaciones.Domain.Comun;

namespace Ascenso.Comunicaciones.Domain.Recordatorios;

public sealed record PlazoAbierto(PlazoId PlazoId, TipoDePlazo Tipo, Guid ReferenciaId, Guid ProgramaId,
    DateTimeOffset FechaLimite, DateTimeOffset OcurridoEn) : EventoDeDominio(OcurridoEn);

public sealed record PlazoReprogramado(PlazoId PlazoId, TipoDePlazo Tipo, Guid ReferenciaId,
    DateTimeOffset FechaLimite, DateTimeOffset OcurridoEn) : EventoDeDominio(OcurridoEn);

public sealed record PlazoCumplido(PlazoId PlazoId, TipoDePlazo Tipo, Guid ReferenciaId, DateTimeOffset OcurridoEn)
    : EventoDeDominio(OcurridoEn);

public sealed record PlazoAnulado(PlazoId PlazoId, TipoDePlazo Tipo, Guid ReferenciaId, DateTimeOffset OcurridoEn)
    : EventoDeDominio(OcurridoEn);

/// <summary>Registro técnico de la HU-63: se recordó un plazo con esa antelación.</summary>
public sealed record RecordatorioEnviado(PlazoId PlazoId, TipoDePlazo Tipo, Guid ResponsableId, int AntelacionEnDias,
    DateTimeOffset FechaLimite, DateTimeOffset OcurridoEn) : EventoDeDominio(OcurridoEn);

public sealed record AntelacionesDelProgramaCambiadas(Guid ProgramaId, IReadOnlyList<int> Dias, DateOnly VigenteDesde,
    DateTimeOffset OcurridoEn) : EventoDeDominio(OcurridoEn);
