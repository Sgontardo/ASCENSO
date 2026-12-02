using Ascenso.Postulaciones.Application.Abstracciones;
using Ascenso.Postulaciones.Application.Documentos;
using Ascenso.Postulaciones.Domain.Ciclos;
using Ascenso.Postulaciones.Domain.Postulaciones;

namespace Ascenso.Postulaciones.Application.Postulaciones;

public sealed record PostulacionResumenDto(Guid Id, string? Numero, Guid ProgramaId, string? Programa,
    Guid CicloId, string Periodo, string EstadoVisible, DateTimeOffset? UltimoCambio, DateTimeOffset Cierre, bool PuedeContinuar);

public sealed record EtapaDePostulacion(string EstadoVisible, DateTimeOffset Fecha);

public sealed record HistorialDePostulacion(DateTimeOffset? CreadaEn, IReadOnlyList<EtapaDePostulacion> Etapas);
public sealed record DetalleDeSeguimiento(Postulacion Postulacion, CicloPostulacion Ciclo,
    ExpedienteDocumental Expediente, HistorialDePostulacion Historial);

public interface ISeguimientoDePostulaciones
{
    Task<IReadOnlyList<PostulacionResumenDto>> ListarAsync(Guid postulante, DateTimeOffset ahora, CancellationToken ct);
    Task<DetalleDeSeguimiento?> ObtenerPropiaAsync(Guid id, Guid postulante, string cuenta, CancellationToken ct);
}

public sealed record MisPostulacionesQuery : IConsulta<IReadOnlyList<PostulacionResumenDto>>;

public sealed class EnlaceDeOferta
{
    private readonly string _base;

    public EnlaceDeOferta(string? baseWeb)
    {
        _base = Uri.TryCreate(baseWeb, UriKind.Absolute, out var url)
            && (url.Scheme == "http" || url.Scheme == "https") && url.UserInfo.Length == 0
            && url.Query.Length == 0 && url.Fragment.Length == 0
            ? url.AbsoluteUri.TrimEnd('/') : "/programas/mi-oferta";
    }

    public string Para(Guid oferta) => $"{_base}/{oferta:D}";
}
