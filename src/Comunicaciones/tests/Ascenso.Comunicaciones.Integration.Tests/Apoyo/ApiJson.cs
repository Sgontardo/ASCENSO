using System.Text.Json;
using System.Text.Json.Serialization;

namespace Ascenso.Comunicaciones.Integration.Tests.Apoyo;

/// <summary>Opciones JSON de la API (enums como texto).</summary>
internal static class ApiJson
{
    public static readonly JsonSerializerOptions Opciones = new(JsonSerializerDefaults.Web)
    {
        Converters = { new JsonStringEnumConverter() }
    };
}
