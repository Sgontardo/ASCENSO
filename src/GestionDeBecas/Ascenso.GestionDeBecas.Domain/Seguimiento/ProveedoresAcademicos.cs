namespace Ascenso.GestionDeBecas.Domain.Seguimiento;

public enum EstadoConsulta { Omitida, Certificada, Fallo, Invalida, Desconocido, Retiro, Configuracion }
public record RespuestaAcademica(EstadoConsulta Estado, EstatusAcademicoNormalizado? Reporte = null, string? ParaRevision = null);
public interface IFabricaDeProveedores
{
    IProveedorEstatusAcademico? Obtener(Guid universidad);
}
public interface IProveedorEstatusAcademico
{
    Task<RespuestaAcademica> ObtenerReporte(Guid universidad, string identificacion, string periodo, CancellationToken ct);
    Task<RespuestaAcademica> ObtenerMatriculaVigente(Guid universidad, string identificacion, string periodo, CancellationToken ct);
}
