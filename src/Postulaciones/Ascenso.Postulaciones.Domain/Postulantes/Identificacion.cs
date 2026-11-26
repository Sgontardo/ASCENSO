using System.Text.RegularExpressions;
using Ascenso.Postulaciones.Domain.Comun;

namespace Ascenso.Postulaciones.Domain.Postulantes;

public enum TipoIdentificacion
{
    V = 1,
    E = 2,
    P = 3
}

public sealed partial record Identificacion
{
    public TipoIdentificacion Tipo { get; }
    public string NumeroNormalizado { get; }

    private Identificacion(TipoIdentificacion tipo, string numeroNormalizado)
    {
        Tipo = tipo;
        NumeroNormalizado = numeroNormalizado;
    }

    public static Result<Identificacion> Crear(string? tipoTexto, string? numeroTexto)
    {
        if (string.IsNullOrWhiteSpace(tipoTexto) ||
            !Enum.TryParse<TipoIdentificacion>(tipoTexto.Trim(), ignoreCase: true, out var tipo) ||
            !Enum.IsDefined(tipo))
        {
            return PostulanteErrors.TipoIdentificacionInvalido;
        }

        if (string.IsNullOrWhiteSpace(numeroTexto))
        {
            return PostulanteErrors.NumeroIdentificacionRequerido;
        }

        var normalizado = LimpiarCaracteresRegex().Replace(numeroTexto, string.Empty).ToUpperInvariant();
        if (string.IsNullOrWhiteSpace(normalizado))
        {
            return PostulanteErrors.NumeroIdentificacionRequerido;
        }

        if (tipo != TipoIdentificacion.P && !SoloDigitosRegex().IsMatch(normalizado))
        {
            return PostulanteErrors.NumeroIdentificacionInvalido;
        }

        return new Identificacion(tipo, normalizado);
    }

    internal static Identificacion Restaurar(TipoIdentificacion tipo, string numeroNormalizado) =>
        new(tipo, numeroNormalizado);

    public override string ToString() => $"{Tipo}-{NumeroNormalizado}";

    [GeneratedRegex(@"[\s.\-]+")]
    private static partial Regex LimpiarCaracteresRegex();

    [GeneratedRegex(@"^\d+$")]
    private static partial Regex SoloDigitosRegex();
}
