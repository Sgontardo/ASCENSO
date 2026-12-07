using System.Text.Json;
using Ascenso.Reporteria.Domain.Bitacora;
using Ascenso.Reporteria.Domain.Comun;

namespace Ascenso.Reporteria.Application.Bitacora;

/// <summary>Registro de bitácora que otro servicio publicó, ya leído pero aún sin validar ni enmascarar.</summary>
public sealed record RegistroRecibido(
    Guid ClaveDeIdempotencia,
    string Origen,
    DateTimeOffset OcurridoEn,
    string? ActorTipo,
    Guid? ActorUsuarioId,
    string? ActorNombre,
    string? ActorRol,
    string? Accion,
    string? EntidadTipo,
    string? EntidadId,
    Guid? ProgramaId,
    Guid? PersonaAfectadaId,
    string? EstadoAnterior,
    string? EstadoNuevo,
    string? Justificacion,
    JsonElement? Datos);

/// <summary>
/// Lee el contrato <c>RegistroDeBitacora</c> (ver README). Acepta la forma completa
/// (<c>registroId, accion, actor{…}, entidad{…}, …</c>) y también la fila de bitácora local que ya tienen los
/// servicios del equipo (<c>eventoId, evento, agregado, actorId, actorRol, datos</c>): en ese caso la entidad, el
/// programa, la persona, los estados y la justificación se toman de los datos del evento.
/// </summary>
public static class LectorDeRegistroRecibido
{
    public const string TipoDelContrato = "RegistroDeBitacora";

    public static Result<RegistroRecibido> Leer(JsonElement contenido, string origen, DateTimeOffset? ocurridoDelSobre, DateTimeOffset recibidoEn)
    {
        if (contenido.ValueKind != JsonValueKind.Object)
            return Error.Validacion("El registro de bitácora debe ser un objeto JSON.");

        var clave = Guid_(contenido, "registroId") ?? Guid_(contenido, "eventoId");
        if (clave is null || clave == Guid.Empty)
            return Error.Validacion("El registro de bitácora debe traer registroId.");

        var datos = Datos(contenido);
        var actor = Objeto(contenido, "actor");
        var entidad = Objeto(contenido, "entidad");
        var agregado = Texto(contenido, "agregado");

        return new RegistroRecibido(
            clave.Value,
            origen,
            Fecha(contenido, "ocurridoEn") ?? ocurridoDelSobre ?? recibidoEn,
            ActorTipo: actor is { } a1 ? Texto(a1, "tipo") : Texto(contenido, "actorTipo"),
            ActorUsuarioId: actor is { } a2 ? Guid_(a2, "usuarioId") ?? Guid_(a2, "id") : Guid_(contenido, "actorId"),
            ActorNombre: (actor is { } a3 ? Texto(a3, "nombre") : Texto(contenido, "actorNombre"))
                         ?? Texto(contenido, "proceso") ?? DeDatos(datos, Texto, "proceso"),
            ActorRol: actor is { } a4 ? Texto(a4, "rol") : Texto(contenido, "actorRol"),
            Accion: Texto(contenido, "accion") ?? Texto(contenido, "evento"),
            EntidadTipo: (entidad is { } e1 ? Texto(e1, "tipo") : null) ?? agregado,
            EntidadId: (entidad is { } e2 ? Texto(e2, "id") ?? Guid_(e2, "id")?.ToString() : null)
                       ?? IdDelAgregado(datos, agregado)
                       ?? (agregado is null && entidad is null ? null : $"registro:{clave.Value}"),
            ProgramaId: Guid_(contenido, "programaId") ?? DeDatos(datos, Guid_, "programaId"),
            PersonaAfectadaId: Guid_(contenido, "personaAfectadaId")
                               ?? DeDatos(datos, Guid_, "personaAfectadaId", "postulanteId", "becarioId"),
            EstadoAnterior: Texto(contenido, "estadoAnterior") ?? DeDatos(datos, Texto, "estadoAnterior"),
            EstadoNuevo: Texto(contenido, "estadoNuevo") ?? DeDatos(datos, Texto, "estadoNuevo"),
            Justificacion: Texto(contenido, "justificacion")
                           ?? DeDatos(datos, Texto, "justificacion", "motivo", "causa"),
            Datos: datos);
    }

    /// <summary>Los datos pueden venir como objeto o como texto JSON (así los guarda la bitácora local).</summary>
    private static JsonElement? Datos(JsonElement contenido)
    {
        if (!contenido.TryGetProperty("datos", out var datos)) return null;
        return datos.ValueKind switch
        {
            JsonValueKind.Object => datos.Clone(),
            JsonValueKind.String when datos.GetString() is { Length: > 0 } texto => JsonDocument.Parse(texto).RootElement.Clone(),
            _ => null
        };
    }

    private static string? IdDelAgregado(JsonElement? datos, string? agregado)
    {
        if (datos is null) return null;
        var nombres = new List<string>();
        if (!string.IsNullOrWhiteSpace(agregado))
            nombres.Add(char.ToLowerInvariant(agregado[0]) + agregado[1..] + "Id");
        nombres.Add("id");
        nombres.Add("becaId"); // HU-67/68: lo que se decide sobre una beca se busca por la beca
        return DeDatos(datos, Guid_, nombres.ToArray())?.ToString() ?? DeDatos(datos, Texto, nombres.ToArray());
    }

    private static T? DeDatos<T>(JsonElement? datos, Func<JsonElement, string, T?> leer, params string[] nombres)
    {
        if (datos is not { ValueKind: JsonValueKind.Object } objeto) return default;
        foreach (var nombre in nombres)
            if (leer(objeto, nombre) is { } valor)
                return valor;
        return default;
    }

    private static JsonElement? Objeto(JsonElement json, string nombre) =>
        json.TryGetProperty(nombre, out var valor) && valor.ValueKind == JsonValueKind.Object ? valor : null;

    private static string? Texto(JsonElement json, string nombre) =>
        json.TryGetProperty(nombre, out var valor) && valor.ValueKind == JsonValueKind.String
        && !string.IsNullOrWhiteSpace(valor.GetString()) ? valor.GetString()!.Trim() : null;

    private static DateTimeOffset? Fecha(JsonElement json, string nombre) =>
        json.TryGetProperty(nombre, out var valor) && valor.ValueKind == JsonValueKind.String
        && valor.TryGetDateTimeOffset(out var fecha) ? fecha : null;

    /// <summary>Guid directo o id tipado <c>{ "valor": guid }</c>.</summary>
    private static Guid? Guid_(JsonElement json, string nombre)
    {
        if (!json.TryGetProperty(nombre, out var valor)) return null;
        if (valor.ValueKind == JsonValueKind.Object && valor.TryGetProperty("valor", out var interno))
            valor = interno;
        return valor.ValueKind == JsonValueKind.String && valor.TryGetGuid(out var id) && id != Guid.Empty ? id : null;
    }
}
