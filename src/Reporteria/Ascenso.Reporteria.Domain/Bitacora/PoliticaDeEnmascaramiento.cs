using System.Globalization;
using System.Text;
using System.Text.Json;
using System.Text.Json.Nodes;

namespace Ascenso.Reporteria.Domain.Bitacora;

/// <summary>
/// Limpia los datos de un registro antes de guardarlos (HU-70 paso 2, RD-25): quita ingreso y composición familiar,
/// contraseñas, secretos del segundo factor, códigos de un solo uso y tokens, y deja los números de cuenta con sus
/// últimos 4 dígitos. Recorre objetos y listas anidados. Los nombres se comparan sin mayúsculas, tildes ni separadores.
/// </summary>
public static class PoliticaDeEnmascaramiento
{
    private static readonly string[] Prohibidos =
    {
        "ingreso", "composicionfamiliar", "grupofamiliar", "miembrosdelhogar",
        "contrasena", "password", "passwd", "secreto", "secret", "totp", "token",
        "codigodeverificacion", "codigootp", "codigodeunsolouso"
    };

    private static readonly string[] DeCuenta = { "cuenta", "iban" };

    public static string Enmascarar(JsonElement? datos)
    {
        if (datos is null || datos.Value.ValueKind is JsonValueKind.Undefined or JsonValueKind.Null)
            return "{}";
        var nodo = JsonNode.Parse(datos.Value.GetRawText());
        Limpiar(nodo);
        return nodo?.ToJsonString() ?? "{}";
    }

    public static string Enmascarar(string? json) =>
        string.IsNullOrWhiteSpace(json) ? "{}" : Enmascarar(JsonDocument.Parse(json).RootElement.Clone());

    /// <summary>"****4821": solo los últimos 4 dígitos del número.</summary>
    public static string EnmascararCuenta(string numero)
    {
        var digitos = new string(numero.Where(char.IsDigit).ToArray());
        return digitos.Length <= 4 ? "****" : "****" + digitos[^4..];
    }

    private static void Limpiar(JsonNode? nodo)
    {
        switch (nodo)
        {
            case JsonObject objeto:
                foreach (var (clave, valor) in objeto.ToList())
                {
                    var normal = Normalizar(clave);
                    if (EsProhibido(normal))
                        objeto.Remove(clave);
                    else if (DeCuenta.Any(normal.Contains) && valor is JsonValue v && v.TryGetValue(out string? texto)
                             && texto.Count(char.IsDigit) >= 4)
                        objeto[clave] = EnmascararCuenta(texto);
                    else
                        Limpiar(valor);
                }
                break;
            case JsonArray lista:
                foreach (var elemento in lista)
                    Limpiar(elemento);
                break;
        }
    }

    private static bool EsProhibido(string normal) =>
        Prohibidos.Any(normal.Contains) || normal is "otp" || normal.StartsWith("otp", StringComparison.Ordinal)
        || normal.EndsWith("otp", StringComparison.Ordinal);

    private static string Normalizar(string clave)
    {
        var sinTildes = clave.Normalize(NormalizationForm.FormD)
            .Where(c => CharUnicodeInfo.GetUnicodeCategory(c) != UnicodeCategory.NonSpacingMark);
        return new string(sinTildes.Where(char.IsLetterOrDigit).Select(char.ToLowerInvariant).ToArray());
    }
}
