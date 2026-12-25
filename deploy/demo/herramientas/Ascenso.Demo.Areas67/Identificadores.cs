using Microsoft.Extensions.Configuration;

namespace Ascenso.Demo.Areas67;

public static class Identificadores
{
    public const string PrefijoReservado = "67de0000-0000-4000-8000-";
    public const string ProgramaAislado = "8a2c5d10-3b4e-4f61-8c70-00000000c0a1";

    private static readonly char[] Separadores = [',', ';', ' ', '\t', '\r', '\n'];

    public static Guid Id(int numero)
    {
        if (numero < 0 || (long)numero > 999_999_999_999L)
            throw new ArgumentOutOfRangeException(nameof(numero), "El número reservado debe caber en 12 dígitos.");
        return Guid.Parse($"{PrefijoReservado}{numero:D12}");
    }

    public static Guid ProgramaPrincipal(IConfiguration configuracion, bool aislado = false) =>
        ProgramaPrincipal(configuracion["KEYCLOAK_DEMO_PROGRAMAS"], aislado);

    public static Guid ProgramaPrincipal(string? valor, bool aislado = false)
    {
        if (!string.IsNullOrWhiteSpace(valor))
        {
            foreach (var parte in valor.Split(Separadores, StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries))
                if (Guid.TryParse(parte, out var id) && id != Guid.Empty)
                    return id;
            throw new InvalidOperationException("KEYCLOAK_DEMO_PROGRAMAS no contiene un UUID válido.");
        }

        if (aislado) return Guid.Parse(ProgramaAislado);
        throw new InvalidOperationException("Falta KEYCLOAK_DEMO_PROGRAMAS con el primer UUID del programa principal.");
    }
}

/// <summary>Identificadores deterministas reservados para la semilla de Áreas 6 y 7 (prefijo 67de0000).</summary>
public static class Ids
{
    public static readonly Guid PeriodoActualId = Identificadores.Id(1);
    public static readonly Guid PeriodoFuturoId = Identificadores.Id(2);
}

/// <summary>Identificadores deterministas de las áreas 1 a 5 referenciados por las proyecciones y consultas.</summary>
public static class ReferenciasAreas
{
    public static Guid Areas123(int numero) => Guid.Parse($"123d0000-0000-4000-8000-{numero:D12}");
    public static Guid Areas45(int numero) => Guid.Parse($"45de0000-0000-4000-8000-{numero:D12}");

    // Identidades sintéticas del modo aislado de Áreas 1–3.
    public static readonly Guid CoordinadorAisladoId = Areas123(11);
    public static readonly Guid FinanzasAisladoId = Areas123(12);
    public static readonly Guid PostulanteCuentaAisladaId = Areas123(15);
    public static readonly Guid BecarioCuentaAisladaId = Areas123(16);
}
