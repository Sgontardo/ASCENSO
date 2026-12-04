namespace Ascenso.Postulaciones.Domain.Postulaciones;

public sealed record EstadoDeObligatorio(string Tipo, EstadoDocumento? Estado);
public sealed record MotivoNoElegible(string Motivo, IReadOnlyList<string> Documentos);
public sealed record ResultadoDeCompletitud(MotivoNoElegible? Motivo, IReadOnlyList<string> DocumentosSinRevisar);

public static class PoliticaCompletitudDocumental
{
    public static ResultadoDeCompletitud Evaluar(IEnumerable<EstadoDeObligatorio> obligatorios)
    {
        var documentos = obligatorios.ToArray();
        var faltantes = documentos.Where(d => d.Estado is not (EstadoDocumento.Cargado or EstadoDocumento.Aprobado))
            .Select(d => d.Tipo).ToArray();
        return faltantes.Length > 0
            ? new(new MotivoNoElegible("Documentación incompleta", faltantes), [])
            : new(null, documentos.Where(d => d.Estado == EstadoDocumento.Cargado).Select(d => d.Tipo).ToArray());
    }
}
