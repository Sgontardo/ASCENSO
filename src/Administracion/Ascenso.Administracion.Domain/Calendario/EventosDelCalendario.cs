using Ascenso.Administracion.Domain.Comun;

namespace Ascenso.Administracion.Domain.Calendario;

// Eventos del calendario académico (docs/ddd/area-7/14-eventos-de-dominio.md). El código AAAA-N viaja como texto
// porque es el lenguaje publicado que entienden todas las áreas.

public sealed record PeriodoAcademicoCreado(
    PeriodoId PeriodoId, string Codigo, DateOnly FechaInicio, DateOnly FechaFin, EstadoDePeriodo Estado,
    DateTimeOffset OcurridoEn) : EventoDeDominio(OcurridoEn);

public sealed record PeriodoAcademicoModificado(
    PeriodoId PeriodoId, string Codigo, DateOnly FechaInicio, DateOnly FechaFin,
    DateTimeOffset OcurridoEn) : EventoDeDominio(OcurridoEn);

public sealed record PeriodoAcademicoEliminado(
    PeriodoId PeriodoId, string Codigo, DateTimeOffset OcurridoEn) : EventoDeDominio(OcurridoEn);

/// <summary>
/// El periodo actual cambió. Es solo un aviso: ningún consumidor puede cancelar ni mover trabajo en curso del
/// periodo anterior por este evento (RN-24, CA-78.4). <c>Justificacion</c> solo viene en el cambio anticipado.
/// </summary>
public sealed record PeriodoActualCambiado(
    string? Anterior, string Actual, PeriodoId PeriodoActualId, DateOnly FechaInicio, DateOnly FechaFin,
    bool Anticipado, string? Justificacion, DateTimeOffset OcurridoEn) : EventoDeDominio(OcurridoEn);

/// <summary>Faltan 30 días o menos para el fin del periodo actual y no hay periodo Futuro (HU-78 FA-6).</summary>
public sealed record PeriodoSiguienteFaltante(
    string Actual, DateOnly FechaFinDelActual, DateTimeOffset OcurridoEn) : EventoDeDominio(OcurridoEn);
