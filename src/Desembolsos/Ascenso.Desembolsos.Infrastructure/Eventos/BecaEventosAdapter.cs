using System.Text.Json;
using Ascenso.Desembolsos.Application.Calendario;
using Ascenso.Desembolsos.Application.Abstracciones;
using Ascenso.Desembolsos.Application.Revisiones;
using Ascenso.Desembolsos.Domain.Comun;
using Microsoft.Extensions.Configuration;

namespace Ascenso.Desembolsos.Infrastructure.Eventos;

/// <summary>Sobre común de los eventos de integración (el mismo que publica este servicio).</summary>
public sealed record SobreDeEvento(
    Guid EventoId, string? Tipo, string? Origen, DateTimeOffset? OcurridoEn, string? Correlacion, JsonElement Contenido, SobreDeEvento[]? BaseFinanciera = null);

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
            c.Periodo, c.MontoAprobadoDelPeriodo.Value, c.Moneda ?? _moneda,
            c.CompromisoExigido ?? false, c.VersionDeEstado.Value));
    }

    public Result<AplicarSuspensionDeBeca> Suspension(SobreDeEvento sobre)
    {
        if (sobre.Origen != "Ascenso.GestionDeBecas" || sobre.EventoId == Guid.Empty || sobre.OcurridoEn is null)
            return Error.Validacion("Sobre de suspensión inválido.");
        try
        {
            var c = sobre.Contenido.Deserialize<ContenidoSuspension>(Json);
            if (c is null || c.BecaId == Guid.Empty || c.BecarioId == Guid.Empty || c.PersonaId == Guid.Empty ||
                c.ProgramaId == Guid.Empty || c.RevisionIndefinida is null)
                return Error.Validacion("Contenido de suspensión incompleto.");
            return new AplicarSuspensionDeBeca(sobre.EventoId, new BecaId(c.BecaId), c.VersionDeEstado,
                c.VersionFinancieraAnterior, c.Instante, new(c.SuspensionId, c.Tipo, c.Motivo, c.AccionEsperada,
                    c.FechaDeRevision, c.RevisionIndefinida.Value), c.ProgramaId);
        }
        catch (JsonException)
        {
            return Error.Validacion("Contenido de suspensión inválido.");
        }
    }

    public Result<AplicarReactivacionDeBeca> Reactivacion(SobreDeEvento sobre)
    {
        var error = Error.Validacion("Sobre de reactivación inválido.");
        if (sobre.Origen != "Ascenso.GestionDeBecas" || sobre.EventoId == Guid.Empty ||
            sobre.OcurridoEn is null || sobre.Contenido.ValueKind != JsonValueKind.Object) return error;
        try
        {
            var datos = sobre.Contenido.Deserialize<AplicarReactivacionDeBeca>(Json);
            if (datos is null || datos.Instante == default) return error;
            return datos with { EventoId = sobre.EventoId, Instante = datos.Instante.ToUniversalTime() };
        }
        catch (JsonException) { return error; }
    }

    public Result<IComando?> TraducirRevisionOCierre(SobreDeEvento? sobre)
    {
        var tipo = sobre?.Tipo?.Trim().ToLowerInvariant() switch
        {
            "fechaderevisionmodificada" => "FechaDeRevisionModificada",
            "becareactivada" => "BecaReactivada",
            "becarevocada" => "BecaRevocada",
            "becaconcluida" => "BecaConcluida",
            _ => null
        };
        if (tipo is null)
            return Result.Exito<IComando?>(null);

        var error = Error.Validacion($"Sobre o contenido inválido para {tipo}.");
        if (sobre!.Origen != "Ascenso.GestionDeBecas" || sobre.EventoId == Guid.Empty || sobre.OcurridoEn is null ||
            sobre.Contenido.ValueKind != JsonValueKind.Object)
            return error;
        try
        {
            if (tipo is "BecaRevocada" or "BecaConcluida")
            {
                var datos = sobre.Contenido.Deserialize<FinDeBeca>(Json);
                if (datos is null || datos.Instante == default || !sobre.Contenido.TryGetProperty("causa", out var causa)
                    || causa.ValueKind != JsonValueKind.String || string.IsNullOrWhiteSpace(causa.GetString())) return error;
                var fin = datos with { EventoId = sobre.EventoId, Instante = datos.Instante.ToUniversalTime() };
                IComando comando = tipo == "BecaRevocada" ? new AplicarRevocacionDeBeca(fin) : new AplicarConclusionDeBeca(fin);
                return Result.Exito<IComando?>(comando);
            }
            var c = sobre.Contenido.Deserialize<ContenidoRevision>(Json);
            if (c is null || c.BecaId == Guid.Empty || c.VersionDeEstado < 1)
                return error;
            if (tipo != "FechaDeRevisionModificada")
                return Result.Exito<IComando?>(new ResolverRevisionesPorEstadoDeBeca(sobre.EventoId, c.BecaId,
                    tipo, c.VersionDeEstado));
            if (c.SuspensionId == Guid.Empty || c.ProgramaId == Guid.Empty || c.NuevaFecha is null)
                return error;
            return Result.Exito<IComando?>(new AplicarFechaDeRevisionModificada(sobre.EventoId, c.BecaId,
                c.SuspensionId, c.ProgramaId, c.NuevaFecha.Value, c.VersionDeEstado));
        }
        catch (JsonException)
        {
            return error;
        }
    }

    private sealed record ContenidoRevision(Guid BecaId, Guid SuspensionId, Guid ProgramaId,
        DateOnly? NuevaFecha, long VersionDeEstado);

    private sealed record ContenidoSuspension(Guid BecaId, Guid BecarioId, Guid PersonaId, Guid ProgramaId,
        Guid SuspensionId, string Tipo, string Motivo, string AccionEsperada, DateOnly? FechaDeRevision,
        bool? RevisionIndefinida, long VersionDeEstado, long VersionFinancieraAnterior, DateTimeOffset Instante);

    private sealed record ContenidoDeBeca(
        Guid BecaId, Guid? BecarioId, Guid? ProgramaId, Guid? UniversidadId, string? Periodo,
        decimal? MontoAprobadoDelPeriodo, bool? CompromisoExigido, long? VersionDeEstado, string? Moneda);
}
