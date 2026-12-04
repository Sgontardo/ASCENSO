namespace Ascenso.Desembolsos.Domain.Comun;

internal static class Identificacion
{
    public static string Normalizar(string identificacion) =>
        new string(identificacion.Where(char.IsLetterOrDigit).ToArray()).ToUpperInvariant();
}
