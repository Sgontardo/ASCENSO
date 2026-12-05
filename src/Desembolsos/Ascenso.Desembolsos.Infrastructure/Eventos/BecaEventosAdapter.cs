using System.Text.Json;
using Ascenso.Desembolsos.Application.Calendario;
using Ascenso.Desembolsos.Domain.Comun;
using Microsoft.Extensions.Configuration;

namespace Ascenso.Desembolsos.Infrastructure.Eventos;

/// <summary>Sobre común de los eventos de integración (el mismo que publica este servicio).</summary>
public sealed record SobreDeEvento(
    Guid EventoId, string? Tipo, string? Origen, DateTimeOffset? OcurridoEn, string? Correlacion, JsonElement Contenido);

/// <summary>
/// Único lugar que conoce los payloads del Área 5. Si el contrato cambia, solo cambia esta clase.
/// Devuelve null para los tipos que este servicio todavía no consume.
/// </summary>
public sealed class BecaEventosAdapter
{
    public const string ClaveMoneda = "Desembolsos:MonedaPorDefecto";

    private static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web);
    private readonly string _moneda;

    public BecaEventosAdapter(IConfiguration configuracion) =>
        _moneda = string.IsNullOrWhiteSpace(configuracion[ClaveMoneda]) ? "USD" : configuracion[ClaveMoneda]!;

    public Result<AplicarEventoDeBeca?> Traducir(SobreDeEvento? sobre)
    {
        if (sobre is null || sobre.EventoId == Guid.Empty || string.IsNullOrWhiteSpace(sobre.Tipo))
            return Error.Validacion("El sobre del evento debe traer eventoId y tipo.");

        var tipo = sobre.Tipo.Trim().ToLowerInvariant() switch
        {
            "becaotorgada" => (TipoDeEventoDeBeca?)TipoDeEventoDeBeca.Otorgada,
            "becaactivada" => TipoDeEventoDeBeca.Activada,
            "becarenovada" => TipoDeEventoDeBeca.Renovada,
            _ => null
        };
        if (tipo is null)
            return Result.Exito<AplicarEventoDeBeca?>(null);

        ContenidoDeBeca? c;
        try
        {
            c = sobre.Contenido.ValueKind == JsonValueKind.Object
                ? sobre.Contenido.Deserialize<ContenidoDeBeca>(Json)
                : null;
        }
        catch (JsonException)
        {
            c = null;
        }

        if (c is null || c.BecaId == Guid.Empty || string.IsNullOrWhiteSpace(c.Periodo)
            || c.MontoAprobadoDelPeriodo is null || c.VersionDeEstado is null)
            return Error.Validacion($"El contenido de {sobre.Tipo} no tiene los campos obligatorios.");

        return Result.Exito<AplicarEventoDeBeca?>(new AplicarEventoDeBeca(
            sobre.EventoId, tipo.Value, c.BecaId, c.BecarioId, c.ProgramaId, c.UniversidadId,
            c.Periodo, c.MontoAprobadoDelPeriodo.Value, _moneda,
            c.CompromisoExigido ?? false, c.VersionDeEstado.Value));
    }

    private sealed record ContenidoDeBeca(
        Guid BecaId, Guid? BecarioId, Guid? ProgramaId, Guid? UniversidadId, string? Periodo,
        decimal? MontoAprobadoDelPeriodo, bool? CompromisoExigido, long? VersionDeEstado);
}
