using Ascenso.Programas.Application.Autorizacion;
using Ascenso.Programas.Application.Ofertas;
using Ascenso.Programas.Application.Universidades;
using Ascenso.Programas.Domain.Shared;
using MediatR;

namespace Ascenso.Programas.Application.Auditoria;

public sealed record DocumentoDeAuditoriaDto(byte[] Contenido, string TipoDeContenido, string NombreDeArchivo);

public static class AuditoriaErrors
{
    public static readonly Error DocumentoNoEncontrado = new("Auditoria.DocumentoNoEncontrado",
        "El documento de auditoría no existe o no está disponible.");

    public static readonly Error DocumentoInvalido = new("Auditoria.DocumentoInvalido",
        "Debe indicar el identificador del documento.");

    public static readonly Error AlmacenNoDisponible = new("Auditoria.AlmacenNoDisponible",
        "El almacenamiento de documentos no está disponible temporalmente.");
}

[RequiereTipoDeUsuario(TiposDeUsuario.Integracion)]
public sealed record ObtenerDocumentoDeAuditoriaQuery(Guid DocumentoId) : IRequest<Result<DocumentoDeAuditoriaDto>>;

public sealed class ObtenerDocumentoDeAuditoriaHandler(
    IOfertaRepository ofertas,
    IUniversidadAliadaRepository universidades,
    IAlmacenDeDocumentos almacen)
    : IRequestHandler<ObtenerDocumentoDeAuditoriaQuery, Result<DocumentoDeAuditoriaDto>>
{
    public async Task<Result<DocumentoDeAuditoriaDto>> Handle(ObtenerDocumentoDeAuditoriaQuery consulta, CancellationToken ct)
    {
        if (consulta.DocumentoId == Guid.Empty)
            return Result.Failure<DocumentoDeAuditoriaDto>(AuditoriaErrors.DocumentoInvalido);

        var oferta = await ofertas.ObtenerPorBecaAsync(consulta.DocumentoId, ct);
        if (oferta is not null)
        {
            var (contenido, fallo) = await LeerAsync(oferta.Carta.Ruta, ct);
            if (fallo) return Result.Failure<DocumentoDeAuditoriaDto>(AuditoriaErrors.AlmacenNoDisponible);
            if (contenido is null)
                return Result.Failure<DocumentoDeAuditoriaDto>(AuditoriaErrors.DocumentoNoEncontrado);
            return Result.Success(new DocumentoDeAuditoriaDto(contenido, "application/pdf",
                $"carta-otorgamiento-{consulta.DocumentoId:D}.pdf"));
        }

        var convenio = await universidades.ObtenerConvenioPorIdAsync(consulta.DocumentoId, ct);
        if (convenio is not null)
        {
            var (contenido, fallo) = await LeerAsync(convenio.Documento.Ruta, ct);
            if (fallo) return Result.Failure<DocumentoDeAuditoriaDto>(AuditoriaErrors.AlmacenNoDisponible);
            if (contenido is null)
                return Result.Failure<DocumentoDeAuditoriaDto>(AuditoriaErrors.DocumentoNoEncontrado);
            return Result.Success(new DocumentoDeAuditoriaDto(contenido, "application/pdf",
                $"convenio-{consulta.DocumentoId:D}.pdf"));
        }

        return Result.Failure<DocumentoDeAuditoriaDto>(AuditoriaErrors.DocumentoNoEncontrado);
    }

    private async Task<(byte[]? Contenido, bool FalloAlmacen)> LeerAsync(string ruta, CancellationToken ct)
    {
        try
        {
            return (await almacen.LeerAsync(ruta, ct), false);
        }
        catch (Exception) when (!ct.IsCancellationRequested)
        {
            return (null, true);
        }
    }
}
