namespace Ascenso.Postulaciones.Domain.Postulaciones;

public sealed record DocumentoParaSeguimiento(string Tipo, bool Obligatorio, EstadoDocumento? Estado);
public sealed record ProximaAccion(string Tipo, DateTimeOffset? FechaLimite, string? Documento = null,
    IReadOnlyList<string>? ObligatoriosFaltantes = null);

public static class EstadoVisibleDePostulacion
{
    public static string Nombre(EstadoPostulacion estado) => estado switch
    {
        EstadoPostulacion.EnPreparacion or EstadoPostulacion.SinEfecto => "No enviada",
        EstadoPostulacion.EnVerificacion => "En verificación",
        EstadoPostulacion.EnEvaluacion => "En evaluación",
        EstadoPostulacion.NoElegible => "No elegible",
        _ => estado.ToString()
    };
}

public static class PoliticaDeProximaAccion
{
    public static IReadOnlyList<ProximaAccion> Evaluar(EstadoPostulacion estado, bool admiteEnvio, bool reabierta,
        DateTimeOffset cierre, DateTimeOffset limite, DateTimeOffset ahora, IReadOnlyList<DocumentoParaSeguimiento> documentos)
    {
        if (estado == EstadoPostulacion.EnPreparacion && admiteEnvio && ahora < cierre)
            return [new("CompletarYEnviar", cierre, ObligatoriosFaltantes: documentos
                .Where(d => d.Obligatorio && d.Estado is null).Select(d => d.Tipo).ToArray())];
        if (estado == EstadoPostulacion.Otorgada) return [new("ResponderOferta", null)];
        if (estado != EstadoPostulacion.EnVerificacion || ahora >= limite) return [];

        return documentos.Where(d => PoliticaDeCargaDocumental.ValidarSubsanacion(estado, limite, ahora,
                reabierta, d.Obligatorio, d.Estado.HasValue, d.Estado).EsExitoso)
            .Select(d => new ProximaAccion(d.Estado is null ? "Cargar" : "Reemplazar", limite, d.Tipo)).ToArray();
    }
}
