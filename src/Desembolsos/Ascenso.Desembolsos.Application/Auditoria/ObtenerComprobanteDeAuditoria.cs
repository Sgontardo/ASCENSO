using Ascenso.Desembolsos.Application.Abstracciones;
using Ascenso.Desembolsos.Domain.Comun;
using MediatR;

namespace Ascenso.Desembolsos.Application.Auditoria;

public sealed record ArchivoDeAuditoriaDto(byte[] Contenido, string NombreArchivo, string ContentType);

public interface IComprobanteDeAuditoriaQueries
{
    Task<ArchivoDeAuditoriaDto?> ObtenerAsync(Guid desembolsoId, CancellationToken ct = default);
}

/// <summary>
/// RD-25 / CA-72.4: documento de auditoría de un pago confirmado (Tarea 5.3, §7.1 y §7.2).
/// Solo se sirve el comprobante de pagos confirmados y con la cuenta destino enmascarada.
/// </summary>
public sealed record ObtenerComprobanteDeAuditoria(Guid DocumentoId) : IConsulta<ArchivoDeAuditoriaDto>;

public sealed class ObtenerComprobanteDeAuditoriaHandler
    : IRequestHandler<ObtenerComprobanteDeAuditoria, Result<ArchivoDeAuditoriaDto>>
{
    private readonly IComprobanteDeAuditoriaQueries _queries;

    public ObtenerComprobanteDeAuditoriaHandler(IComprobanteDeAuditoriaQueries queries) => _queries = queries;

    public async Task<Result<ArchivoDeAuditoriaDto>> Handle(
        ObtenerComprobanteDeAuditoria consulta, CancellationToken ct)
    {
        var archivo = await _queries.ObtenerAsync(consulta.DocumentoId, ct);
        return archivo is null
            ? Result.Fallo<ArchivoDeAuditoriaDto>(new Error(
                "Auditoria.DocumentoNoEncontrado",
                "No existe un comprobante confirmado para el documento solicitado."))
            : Result.Exito(archivo);
    }
}
