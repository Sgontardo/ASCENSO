using Ascenso.Desembolsos.Application.Abstracciones;
using Ascenso.Desembolsos.Domain.Calendario;
using Ascenso.Desembolsos.Domain.Comun;

namespace Ascenso.Desembolsos.Application.Calendario;

/// <summary>Réplica local de la beca (tabla becas_para_pagos), alimentada por eventos del Área 5.</summary>
public sealed record BecaParaPagos(
    BecaId BecaId,
    BecarioId BecarioId,
    Guid ProgramaId,
    UniversidadId? UniversidadId,
    EstadoDeLaBeca Estado,
    Dinero MontoAprobadoDelPeriodo,
    PeriodoAcademico Periodo,
    bool CompromisoExigido,
    bool CompromisoAprobado,
    long VersionDeEstado,
    DateTimeOffset ActualizadaEn,
    long? VersionFinanciera = null,
    SuspensionParaPagos? Suspension = null)
{
    /// <summary>Se ignora un evento con versión menor o igual a la de la réplica (idempotencia y orden).</summary>
    public bool DebeAplicar(long versionDelEvento) => versionDelEvento > VersionDeEstado;
}

public static class EstadoDeLaBecaExtensions
{
    public static EstadoDeBecaParaCalendario ACalendario(this EstadoDeLaBeca estado) => estado switch
    {
        EstadoDeLaBeca.Otorgada => EstadoDeBecaParaCalendario.Otorgada,
        EstadoDeLaBeca.Activa => EstadoDeBecaParaCalendario.Activa,
        EstadoDeLaBeca.Renovada => EstadoDeBecaParaCalendario.Renovada,
        EstadoDeLaBeca.Suspendida => EstadoDeBecaParaCalendario.Suspendida,
        EstadoDeLaBeca.Concluida => EstadoDeBecaParaCalendario.Concluida,
        EstadoDeLaBeca.Revocada => EstadoDeBecaParaCalendario.Revocada,
        _ => throw new ArgumentOutOfRangeException(nameof(estado), estado, "Estado de beca desconocido.")
    };
}

/// <summary>Fila de la bandeja "Becas por programar". Solo ids: los nombres no viven en la réplica.</summary>
public sealed record BecaPorProgramarDto(
    Guid BecaId,
    Guid BecarioId,
    Guid ProgramaId,
    decimal MontoAprobadoDelPeriodo,
    string Moneda,
    string Periodo,
    bool TieneDatosDePago);
