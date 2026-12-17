using Ascenso.GestionDeBecas.Domain.Comun;
using System.Globalization;
namespace Ascenso.GestionDeBecas.Domain.Seguimiento;

public sealed record Promedio
{
    public decimal Valor { get; }
    public decimal Minimo { get; }
    public decimal Maximo { get; }
    private Promedio(decimal valor, decimal minimo, decimal maximo) => (Valor, Minimo, Maximo) = (valor, minimo, maximo);
    public decimal NormalizarA20() => (Valor - Minimo) * 20 / (Maximo - Minimo);
    public static Result<Promedio> Crear(decimal? valor, decimal minimo, decimal maximo)
    {
        if (minimo >= maximo || valor is null || valor < minimo || valor > maximo)
            return Error.Validacion($"Promedio esperado entre {minimo} y {maximo}.");
        return new Promedio(valor.Value, minimo, maximo);
    }
}
public static class ValorDeCondicion
{
    public static bool Valido(int tipo, string? valor, bool hayArchivo) => tipo switch
    {
        1 => decimal.TryParse(valor, NumberStyles.AllowLeadingSign | NumberStyles.AllowDecimalPoint, CultureInfo.InvariantCulture, out _),
        2 => bool.TryParse(valor, out _),
        3 => hayArchivo && valor is null,
        4 => !string.IsNullOrWhiteSpace(valor),
        _ => false
    };
}
public static class EstadoDeMatricula
{
    public static bool Valido(string? estado) => estado is "Inscrito" or "NoInscrito" or "Retirado";
}
public static class ReferenciaDeArchivo
{
    public static bool Valida(string ruta) => !string.IsNullOrWhiteSpace(ruta) && !ruta.Contains('\\') &&
        ruta.Split('/').All(segmento => segmento is not ("" or "." or ".."));
}
