using Ascenso.Comunicaciones.Application.Abstracciones;
using Ascenso.Comunicaciones.Application.Consultas;
using Ascenso.Comunicaciones.Domain.Comun;

namespace Ascenso.Comunicaciones.Infrastructure.Consultas;

/// <summary>
/// Adjuntos de consultas en <see cref="IAlmacenDeArchivos"/> (RD-01 / RN-13). La clave es determinística y sanitizada:
/// <c>comunicaciones/consultas/{consultaId:D}/{adjuntoId:D}</c>; nunca incluye el nombre original del archivo.
/// </summary>
internal sealed class AdjuntosDeConsultasEnAlmacen : IAdjuntosDeConsultas
{
    private readonly IAlmacenDeArchivos _almacen;

    public AdjuntosDeConsultasEnAlmacen(IAlmacenDeArchivos almacen) => _almacen = almacen;

    public static string Ruta(Guid consultaId, Guid adjuntoId) =>
        $"comunicaciones/consultas/{consultaId:D}/{adjuntoId:D}";

    public Task<Result> GuardarAsync(Guid consultaId, Guid adjuntoId, string tipoDeContenido, byte[] contenido,
        CancellationToken ct = default) =>
        _almacen.GuardarAsync(Ruta(consultaId, adjuntoId), contenido, tipoDeContenido, ct);

    public Task<Result<byte[]?>> LeerAsync(Guid consultaId, Guid adjuntoId, CancellationToken ct = default) =>
        _almacen.LeerAsync(Ruta(consultaId, adjuntoId), ct);
}
