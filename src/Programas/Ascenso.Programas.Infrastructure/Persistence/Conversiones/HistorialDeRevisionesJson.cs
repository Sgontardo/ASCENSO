using System.Text.Json;
using Ascenso.Programas.Domain.Programas;
using Microsoft.EntityFrameworkCore.ChangeTracking;
using Microsoft.EntityFrameworkCore.Storage.ValueConversion;

namespace Ascenso.Programas.Infrastructure.Persistence.Conversiones;

/// <summary>
/// HU-28 (tarea 4.2): historial de revisiones de la Dirección como documento JSON en una columna del programa,
/// con el mismo enfoque que <see cref="ConfiguracionDelProgramaJson"/> (design HU-28, decisión 8).
/// El comparador compara por contenido y toma una copia, porque el agregado agrega decisiones a la misma lista.
/// </summary>
internal static class HistorialDeRevisionesJson
{
    private static readonly JsonSerializerOptions Opciones = new() { PropertyNamingPolicy = JsonNamingPolicy.CamelCase };

    public static readonly ValueConverter<List<DecisionDeRevision>, string> Convertidor = new(
        h => Serializar(h),
        json => Deserializar(json));

    public static readonly ValueComparer<List<DecisionDeRevision>> Comparador = new(
        (a, b) => Serializar(a) == Serializar(b),
        h => Serializar(h).GetHashCode(),
        h => Deserializar(Serializar(h)));

    public static string Serializar(List<DecisionDeRevision>? historial)
        => JsonSerializer.Serialize(historial ?? [], Opciones);

    public static List<DecisionDeRevision> Deserializar(string? json)
        => string.IsNullOrWhiteSpace(json)
            ? []
            : JsonSerializer.Deserialize<List<DecisionDeRevision>>(json, Opciones) ?? [];

    /// <summary>Observaciones de la devolución más reciente: texto en la base, Value Object en el dominio.</summary>
    public static readonly ValueConverter<Observaciones?, string?> ConvertidorDeObservaciones = new(
        o => o == null ? null : o.Valor,
        s => s == null ? null : Observaciones.Crear(s).Valor);
}
