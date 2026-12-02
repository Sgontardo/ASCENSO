using Ascenso.Postulaciones.Domain.Comun;

namespace Ascenso.Postulaciones.Domain.Postulaciones;

public enum DestinoDeAnulacion { Admitir = 1, Reabrir }

public static class PoliticaAnulacionNoElegible
{
    public static readonly Error RankingEmitido = Error.ReglaDeNegocio("Anulacion.RankingEmitido", "El ranking del ciclo ya fue emitido.");
    public static readonly Error NoEsNoElegible = Error.ReglaDeNegocio("Anulacion.NoEsNoElegible", "La postulación debe estar No elegible.");

    public static Result<string> Validar(string? justificacion, DestinoDeAnulacion destino, DateTimeOffset? fecha, DateTimeOffset ahora)
    {
        var texto = justificacion?.Trim();
        if (string.IsNullOrEmpty(texto) || texto.Length > 1000)
            return Error.Validacion("Anulacion.JustificacionInvalida", "Indica una justificación de 1 a 1000 caracteres.");
        if (destino is not (DestinoDeAnulacion.Admitir or DestinoDeAnulacion.Reabrir))
            return Error.Validacion("Anulacion.DestinoInvalido", "Elige admitir a evaluación o reabrir la subsanación.");
        if (destino == DestinoDeAnulacion.Reabrir && (fecha is null || fecha <= ahora))
            return Error.Validacion("Anulacion.FechaInvalida", "La fecha límite de subsanación debe ser futura.");
        return texto;
    }
}
