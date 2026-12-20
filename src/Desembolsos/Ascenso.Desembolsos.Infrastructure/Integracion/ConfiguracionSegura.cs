using Microsoft.Extensions.Configuration;

namespace Ascenso.Desembolsos.Infrastructure.Integracion;

/// <summary>
/// Lectura tolerante a variables de entorno vacías (ej. CLAVE= en .env): trata null y espacios como valor por defecto
/// en lugar de fallar con InvalidOperationException al convertir "" a bool.
/// </summary>
public static class ConfiguracionSegura
{
    public static bool LeerBooleano(this IConfiguration configuracion, string clave, bool porDefecto = false)
    {
        var valor = configuracion[clave];
        if (string.IsNullOrWhiteSpace(valor))
            return porDefecto;
        if (bool.TryParse(valor.Trim(), out var resultado))
            return resultado;
        throw new InvalidOperationException($"El valor de configuración '{clave}' ('{valor}') no es un booleano válido.");
    }
}
