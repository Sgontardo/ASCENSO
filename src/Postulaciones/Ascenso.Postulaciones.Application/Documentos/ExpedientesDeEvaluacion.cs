using Ascenso.Postulaciones.Domain.Comun;

namespace Ascenso.Postulaciones.Application.Documentos;

public sealed record PostulacionParaEvaluacion(Guid Id, Guid PostulanteId, Guid CicloId, Guid ProgramaId,
    string NombreDelPostulante, DateTimeOffset RecibidaEn, string Universidad, string Carrera);
public sealed record DatoDeExpediente(string Nombre, string Valor);
public sealed record DocumentoDeExpediente(string Nombre, string Tipo, string Enlace);
public sealed record ExpedienteParaEvaluacion(IReadOnlyList<DatoDeExpediente> Datos, IReadOnlyList<DocumentoDeExpediente> Documentos);
public sealed record DatosDeSeleccion(Guid PostulacionId, Guid PostulanteId, Guid CicloId, Guid ProgramaId,
    Guid UniversidadId, Guid CarreraId, Guid PeriodoAcademicoId, string Identificacion);

public interface IExpedientesDeEvaluacion
{
    Task<IReadOnlyList<PostulacionParaEvaluacion>> ListarAsync(Guid ciclo, CancellationToken ct);
    Task<Result<ExpedienteParaEvaluacion>> ObtenerAsync(Guid postulacion, CancellationToken ct);
    Task<DatosDeSeleccion?> ObtenerDatosDeSeleccionAsync(Guid postulacion, CancellationToken ct);
}
