using System.Text.RegularExpressions;

namespace Ascenso.Desembolsos.Domain.DatosDePago;

/// <summary>Longitud y formato que un banco exige para el número de cuenta.</summary>
public sealed record ReglaDeCuenta(int Longitud, string? Patron)
{
    public bool Cumple(string numero)
    {
        if (numero.Length != Longitud) return false;
        if (!numero.All(char.IsAsciiDigit)) return false;
        return string.IsNullOrWhiteSpace(Patron) || Regex.IsMatch(numero, Patron);
    }
}
