using Ascenso.Evaluacion.Domain.Comun;
using Ascenso.Evaluacion.Domain.Evaluaciones;

namespace Ascenso.Evaluacion.Application.Abstracciones;

/// <summary>Un dato del perfil de la postulación tal como lo muestra el expediente (Área 1).</summary>
public sealed record DatoDelExpediente(string Nombre, string Valor);

/// <summary>Un documento de la postulación; el enlace apunta al almacenamiento (Firebase) y no se descarga aquí.</summary>
public sealed record DocumentoDelExpediente(string Nombre, string Tipo, string Enlace);

/// <summary>Expediente de la postulación para el evaluador: datos y documentos, solo lectura (02-lenguaje-ubicuo).</summary>
public sealed record ExpedienteDeEvaluacion(
    PostulacionId PostulacionId,
    IReadOnlyList<DatoDelExpediente> Datos,
    IReadOnlyList<DocumentoDelExpediente> Documentos);

/// <summary>
/// Puerto de salida hacia Postulaciones y Documentación (Área 1), con capa anticorrupción (D-A2-08, decisión 47 de 18).
/// Solo se consulta cuando el evaluador puede ver el expediente (CA-17.1).
/// </summary>
public interface IConsultaDeExpediente
{
    /// <summary>El expediente de la postulación, o null si el Área 1 no lo encuentra.</summary>
    Task<ExpedienteDeEvaluacion?> Obtener(PostulacionId postulacionId, CancellationToken ct = default);
}

/// <summary>Fila de lectura de una evaluación del evaluador, con el estado del periodo de revisión de su ciclo.</summary>
public sealed record EvaluacionDelEvaluador(
    EvaluacionId EvaluacionId,
    ProgramaId ProgramaId,
    CicloId CicloId,
    PostulacionId PostulacionId,
    EstadoEvaluacion Estado,
    bool? TieneConflicto,
    DateTimeOffset? DeclaradaEn,
    DateTimeOffset? FechaLimiteDeRevision,
    bool RevisionCerrada,
    bool EsAdicional = false,
    DateTimeOffset? FechaLimiteAdicional = null)
{
    /// <summary>La fecha que aplica a la evaluación: la propia de una adicional o la de revisión del ciclo (RD-91).</summary>
    public DateTimeOffset? FechaLimiteAplicable => FechaLimiteAdicional ?? FechaLimiteDeRevision;

    /// <summary>
    /// Aún admite declarar, guardar o enviar: no está Anulada ni Enviada y, si es adicional, no venció su fecha
    /// propia (RD-91, RD-94).
    /// </summary>
    public bool PuedeActuar(DateTimeOffset ahora) =>
        Estado is EstadoEvaluacion.Asignada or EstadoEvaluacion.EnBorrador
        && (FechaLimiteAdicional is not { } fechaLimite || fechaLimite > ahora);
}
