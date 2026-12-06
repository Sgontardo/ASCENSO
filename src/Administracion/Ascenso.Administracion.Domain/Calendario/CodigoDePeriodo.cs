using System.Text.RegularExpressions;
using Ascenso.Administracion.Domain.Comun;

namespace Ascenso.Administracion.Domain.Calendario;

/// <summary>
/// Código del periodo académico con formato <c>AAAA-N</c> (N = 1, 2 o 3 si hay intensivo). Es el identificador
/// del periodo en todos los contextos (lenguaje publicado del Área 7).
/// </summary>
public sealed partial record CodigoDePeriodo
{
    private CodigoDePeriodo(string valor) => Valor = valor;

    public string Valor { get; }

    public int Anio => int.Parse(Valor[..4]);
    public int Numero => Valor[5] - '0';

    public static Result<CodigoDePeriodo> Crear(string? valor)
    {
        var limpio = valor?.Trim() ?? string.Empty;
        if (!Formato().IsMatch(limpio))
            return CalendarioErrors.CodigoInvalido(limpio);
        return new CodigoDePeriodo(limpio);
    }

    public override string ToString() => Valor;

    [GeneratedRegex(@"^\d{4}-[1-3]$")]
    private static partial Regex Formato();
}
