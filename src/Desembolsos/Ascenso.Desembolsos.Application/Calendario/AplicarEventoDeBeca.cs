using Ascenso.Desembolsos.Application.Abstracciones;

namespace Ascenso.Desembolsos.Application.Calendario;

public enum TipoDeEventoDeBeca
{
    Otorgada = 1,
    Activada,
    Renovada
}

/// <summary>
/// Evento del Área 5 ya traducido por BecaEventosAdapter. Alimenta la réplica becas_para_pagos.
/// BecarioId y ProgramaId solo son obligatorios en Otorgada.
/// </summary>
public sealed record AplicarEventoDeBeca(
    Guid EventoId,
    TipoDeEventoDeBeca Tipo,
    Guid BecaId,
    Guid? BecarioId,
    Guid? ProgramaId,
    Guid? UniversidadId,
    string Periodo,
    decimal MontoAprobadoDelPeriodo,
    string Moneda,
    bool CompromisoExigido,
    long VersionDeEstado) : IComando;
