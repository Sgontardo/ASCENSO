using System.Collections;
using Microsoft.Extensions.Configuration;

namespace Ascenso.Demo.Areas123;

public static class LectorDeEnv
{
    public static IReadOnlyDictionary<string, string?> Leer(string ruta)
    {
        if (string.IsNullOrWhiteSpace(ruta) || !File.Exists(ruta))
            return new Dictionary<string, string?>(StringComparer.OrdinalIgnoreCase);
        return Parsear(File.ReadLines(ruta));
    }

    public static IReadOnlyDictionary<string, string?> Parsear(IEnumerable<string> lineas)
    {
        var valores = new Dictionary<string, string?>(StringComparer.OrdinalIgnoreCase);
        foreach (var lineaOriginal in lineas)
        {
            var linea = lineaOriginal.Trim();
            if (linea.Length == 0 || linea.StartsWith('#')) continue;
            if (linea.StartsWith("export ", StringComparison.OrdinalIgnoreCase))
                linea = linea[7..].TrimStart();
            var separador = linea.IndexOf('=');
            if (separador <= 0) continue;
            var clave = linea[..separador].Trim();
            if (clave.Length == 0) continue;
            valores[clave] = LimpiarValor(linea[(separador + 1)..].Trim());
        }
        return valores;
    }

    public static IConfiguration ConstruirConfiguracion(IReadOnlyDictionary<string, string?> valores, bool incluirEntorno)
    {
        var builder = new ConfigurationBuilder().AddInMemoryCollection(valores);
        if (incluirEntorno) builder.AddEnvironmentVariables();
        return builder.Build();
    }

    public static Dictionary<string, string?> LeerEntornoSinSecretos()
    {
        var valores = new Dictionary<string, string?>(StringComparer.OrdinalIgnoreCase);
        foreach (DictionaryEntry entrada in Environment.GetEnvironmentVariables())
        {
            if (entrada.Key is string clave && entrada.Value is string valor)
                valores[clave] = valor;
        }
        return valores;
    }

    private static string LimpiarValor(string bruto)
    {
        if (bruto.Length > 0 && (bruto[0] == '"' || bruto[0] == '\''))
        {
            var comilla = bruto[0];
            var cierre = bruto.IndexOf(comilla, 1);
            if (cierre > 0) return bruto[1..cierre];
        }

        for (var i = 1; i < bruto.Length; i++)
        {
            if (bruto[i] == '#' && char.IsWhiteSpace(bruto[i - 1]))
                return bruto[..i].TrimEnd();
        }

        return bruto.Trim();
    }
}
