using Ascenso.Evaluacion.Application.Abstracciones;
using Ascenso.Evaluacion.Domain.Comun;
using MediatR;

namespace Ascenso.Evaluacion.Application.Auditoria;

/// <summary>Documento de auditoría listo para descargar (Tarea 5.3, §7.1).</summary>
public sealed record DocumentoDeAuditoriaDto(byte[] Contenido, string TipoDeContenido, string NombreDeArchivo);

public static class ErroresDeAuditoria
{
    public static readonly Error DocumentoNoEncontrado = new("Auditoria.DocumentoNoEncontrado",
        "El documento de auditoría no existe o no está disponible.");
}

/// <summary>
/// Obtiene el documento de auditoría por su id: acta del ranking Emitido (id = cicloId) o decisión de un caso
/// límite resuelto (id = casoLimiteId). Nunca expone identificación ni datos socioeconómicos (RD-25).
/// </summary>
public sealed record ObtenerDocumentoDeAuditoria(Guid DocumentoId)
    : IRequest<Result<DocumentoDeAuditoriaDto>>, IConsulta;

public sealed class ObtenerDocumentoDeAuditoriaHandler
    : IRequestHandler<ObtenerDocumentoDeAuditoria, Result<DocumentoDeAuditoriaDto>>
{
    private readonly ILecturaDeAuditoria _lectura;
    private readonly GeneradorPdfAuditoria _generador;

    public ObtenerDocumentoDeAuditoriaHandler(
        ILecturaDeAuditoria lectura, GeneradorPdfAuditoria? generador = null)
    {
        _lectura = lectura;
        _generador = generador ?? new GeneradorPdfAuditoria();
    }

    public async Task<Result<DocumentoDeAuditoriaDto>> Handle(
        ObtenerDocumentoDeAuditoria consulta, CancellationToken ct)
    {
        if (consulta.DocumentoId == Guid.Empty)
            return Error.Validacion("Debe indicar el identificador del documento.");

        var acta = await _lectura.ObtenerActaDelComite(consulta.DocumentoId, ct);
        if (acta is not null)
            return new DocumentoDeAuditoriaDto(
                _generador.GenerarActa(acta),
                "application/pdf",
                $"acta-comite-{consulta.DocumentoId:D}.pdf");

        var caso = await _lectura.ObtenerCasoLimiteResuelto(consulta.DocumentoId, ct);
        if (caso is not null)
            return new DocumentoDeAuditoriaDto(
                _generador.GenerarCasoLimite(caso),
                "application/pdf",
                $"caso-limite-{consulta.DocumentoId:D}.pdf");

        return ErroresDeAuditoria.DocumentoNoEncontrado;
    }
}
