using Ascenso.Comunicaciones.Domain.Comun;
using Ascenso.Comunicaciones.Domain.Consultas;

namespace Ascenso.Comunicaciones.Application.Consultas;

// Consultas a la Fundación (HU-65 y HU-66).

public interface IConsultasRepository
{
    void Agregar(Consulta consulta);
    Task<Consulta?> ObtenerAsync(Guid id, CancellationToken ct = default);

    /// <summary>La consulta que el solicitante ya abrió con ese idCliente (reenvío tras una reconexión, FA-4).</summary>
    Task<Consulta?> AbiertaConIdClienteAsync(UsuarioId solicitante, Guid idCliente, CancellationToken ct = default);

    /// <summary>Consultas Abiertas a las que todavía no se avisó que están sin respuesta.</summary>
    Task<IReadOnlyList<Guid>> AbiertasSinAvisoAsync(CancellationToken ct = default);
}

/// <summary>
/// Postulaciones y becas conocidas por los eventos de las otras áreas (Cliente/Proveedor, D-A6: sin leer sus tablas):
/// a quién pertenecen y de qué programa son. Null si no existe o no es de esa cuenta (CA-65.5).
/// </summary>
public interface IExpedientesConocidos
{
    Task<(Solicitante Solicitante, ReferenciaDeExpediente Expediente)?> DelSolicitanteAsync(UsuarioId cuenta, TipoDeExpediente tipo, Guid id,
        CancellationToken ct = default);
}

/// <summary>Conflictos de interés declarados y responsables alternos (eventos del Área 7, HU-79; RN-02).</summary>
public interface IConflictosConocidos
{
    Task<bool> TieneConflictoAsync(UsuarioId personal, Guid personaId, CancellationToken ct = default);
    Task<IReadOnlyList<UsuarioId>> AlternosAsync(Guid personaId, CancellationToken ct = default);
    Task<IReadOnlyList<Guid>> PersonasConConflictoAsync(UsuarioId personal, CancellationToken ct = default);
    Task<IReadOnlyList<Guid>> PersonasComoAlternoAsync(UsuarioId personal, CancellationToken ct = default);
}

/// <summary>Contenido de los adjuntos de consultas, guardado en el almacén de archivos (Firebase Storage, RD-01 / RN-13).</summary>
public interface IAdjuntosDeConsultas
{
    /// <summary>Guarda el adjunto con una clave determinística del almacén, nunca con el nombre original.</summary>
    Task<Result> GuardarAsync(Guid consultaId, Guid adjuntoId, string tipoDeContenido, byte[] contenido, CancellationToken ct = default);

    /// <summary>Devuelve el contenido o null si ya no existe en el almacén.</summary>
    Task<Result<byte[]?>> LeerAsync(Guid consultaId, Guid adjuntoId, CancellationToken ct = default);
}

/// <summary>Tamaño máximo del adjunto (<c>Consultas:TamanoMaximoDelAdjuntoEnMb</c>, 10 por defecto).</summary>
public interface IPoliticaDeAdjuntos
{
    long TamanoMaximoEnBytes { get; }
}

/// <summary>Lado de lectura: listas de consultas.</summary>
public interface ILecturaDeConsultas
{
    Task<IReadOnlyList<ResumenDeConsultaDto>> DelSolicitanteAsync(UsuarioId solicitante, CancellationToken ct = default);
    Task<IReadOnlyList<ResumenDeConsulta>> CandidatasDeBandejaAsync(EstadoDeConsulta? estado, Guid? programaId, CancellationToken ct = default);
}

/// <summary>Empuja los cambios de una consulta a quienes la tienen en pantalla (CA-65.2, CA-66.1).</summary>
public interface IEmisorDeConsultas
{
    Task EmitirAsync(CambioDeConsultaDto cambio, IReadOnlyCollection<UsuarioId> usuarios, bool aLosDerivados, CancellationToken ct = default);
}

internal sealed class EmisorDeConsultasNulo : IEmisorDeConsultas
{
    public Task EmitirAsync(CambioDeConsultaDto cambio, IReadOnlyCollection<UsuarioId> usuarios, bool aLosDerivados, CancellationToken ct = default) =>
        Task.CompletedTask;
}

public sealed record ArchivoSubido(string Nombre, byte[] Contenido);

public sealed record AdjuntoDto(Guid Id, string Nombre, string TipoDeContenido);

public sealed record MensajeDto(Guid Id, string Autor, bool DeLaFundacion, string Texto, AdjuntoDto? Adjunto, DateTimeOffset EnviadoEn, Guid? IdCliente);

public sealed record ConsultaDto(
    Guid Id, string Asunto, string Estado, string TipoDeExpediente, Guid ExpedienteId, Guid ProgramaId, string? DerivadaA,
    DateTimeOffset CreadaEn, DateTimeOffset? CerradaEn, bool AdmiteMensajes, string? Aviso, IReadOnlyList<MensajeDto> Mensajes);

public sealed record ResumenDeConsultaDto(
    Guid Id, string Asunto, string Estado, string TipoDeExpediente, Guid ExpedienteId, Guid ProgramaId, string? DerivadaA,
    string UltimoMensaje, DateTimeOffset UltimoMensajeEn, DateTimeOffset? EsperandoDesde, int? DiasHabilesSinRespuesta, bool Resaltada);

/// <summary>Fila de la bandeja antes de aplicar el alcance (no sale de la aplicación).</summary>
public sealed record ResumenDeConsulta(
    Guid Id, string Asunto, EstadoDeConsulta Estado, TipoDeExpediente TipoDeExpediente, Guid ExpedienteId, Guid ProgramaId, Guid PersonaId,
    string? DerivadaA, string UltimoMensaje, DateTimeOffset UltimoMensajeEn, DateTimeOffset EsperandoDesde);

public sealed record CambioDeConsultaDto(Guid ConsultaId, Guid ProgramaId, string Estado, MensajeDto? Mensaje);
