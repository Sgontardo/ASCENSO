using System.Globalization;
using System.Net.Http.Json;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using System.Text.Json.Nodes;
using Ascenso.Programas.Infrastructure.Persistence;
using Ascenso.Programas.Infrastructure.Persistence.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;

namespace Ascenso.Programas.Infrastructure.Mensajeria;

/// <summary>Entrega un mensaje de integración a los otros servicios (design decisión 6).</summary>
public interface IPublicadorDeIntegracion
{
    // null indica que todos los tipos tienen destino; una lista vacía indica que ninguno lo tiene.
    IReadOnlyCollection<string>? TiposConDestino { get; }
    Task Publicar(MensajeDeOutbox mensaje, CancellationToken ct = default);
}

/// <summary>
/// Publicador HTTP: envía cada mensaje con <c>POST</c> y el sobre del Área 2 a cada URL de <c>EVENTOS_DESTINOS</c>.
/// Si un destino falla, lanza: el mensaje queda pendiente y se reintenta entero en la siguiente corrida (los
/// receptores descartan los duplicados por <c>eventoId</c>).
/// <para>
/// Hacia Reportería (host con <c>reporteria</c> o la URL de <c>PROGRAMAS_BITACORA_DESTINO_URL</c>) emite además un
/// sobre común <c>RegistroDeBitacora</c> con <c>eventoId</c> determinista SHA-256 y datos saneados RD-25, sin
/// agregar filas al outbox ni alterar las peticiones a los demás destinos.
/// </para>
/// </summary>
public sealed class PublicadorDeIntegracionHttp : IPublicadorDeIntegracion
{
    public const string Origen = "Ascenso.Programas";
    public const string ClaveDestinos = "EVENTOS_DESTINOS";
    public const string ClaveDestinoBitacora = "PROGRAMAS_BITACORA_DESTINO_URL";

    private static readonly IReadOnlySet<string> CamposSensibles = new HashSet<string>(StringComparer.Ordinal)
    {
        "identificacion", "correo", "telefono", "numerodecuenta", "cuentabancaria", "ingreso",
        "ingresofamiliar", "composicionfamiliar", "contrasena", "password", "otp", "codigootp",
        "codigodeverificacion", "token", "secreto", "secret", "clave"
    };

    private readonly HttpClient _http;
    private readonly IReadOnlyList<Uri> _destinos;
    private readonly IServiceScopeFactory? _scopeFactory;
    private readonly Uri? _destinoBitacora;

    public PublicadorDeIntegracionHttp(
        HttpClient http,
        IReadOnlyList<Uri> destinos,
        IServiceScopeFactory? scopeFactory = null,
        Uri? destinoBitacora = null)
    {
        _http = http;
        _destinos = destinos;
        _scopeFactory = scopeFactory;
        _destinoBitacora = destinoBitacora;
    }

    public IReadOnlyCollection<string>? TiposConDestino =>
        _destinos.Count == 0 && _destinoBitacora is null ? Array.Empty<string>() : null;

    /// <summary>Lee la lista de destinos de <c>EVENTOS_DESTINOS</c> (URLs separadas por coma o punto y coma).</summary>
    public static IReadOnlyList<Uri> DestinosDesde(string? valor)
        => (valor ?? string.Empty)
            .Split([',', ';'], StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)
            .Select(u => new Uri(u, UriKind.Absolute))
            .ToList();

    /// <summary>URL opcional de <c>PROGRAMAS_BITACORA_DESTINO_URL</c>, o null si no está configurada.</summary>
    public static Uri? DestinoBitacoraDesde(IConfiguration configuracion)
    {
        var url = configuracion[ClaveDestinoBitacora];
        if (string.IsNullOrWhiteSpace(url)) return null;
        if (!Uri.TryCreate(url.Trim(), UriKind.Absolute, out var destino)
            || destino.Scheme is not ("http" or "https") || destino.UserInfo.Length != 0)
            throw new InvalidOperationException(
                $"{ClaveDestinoBitacora} debe ser una URL HTTP o HTTPS sin credenciales.");
        return destino;
    }

    public async Task Publicar(MensajeDeOutbox mensaje, CancellationToken ct = default)
    {
        using var contenido = JsonDocument.Parse(mensaje.Contenido);
        var sobre = CrearSobre(mensaje, contenido.RootElement);

        foreach (var destino in _destinos)
        {
            using var respuesta = await _http.PostAsJsonAsync(destino, sobre, ct);
            if (!respuesta.IsSuccessStatusCode)
                throw new HttpRequestException(
                    $"{destino} respondió HTTP {(int)respuesta.StatusCode} al evento {mensaje.Tipo} ({mensaje.Id}).");

            if (EsDestinoDeReporteria(destino))
                await EnviarRegistroDeBitacora(destino, mensaje, ct);
        }

        if (_destinoBitacora is not null && !_destinos.Any(destino => MismoDestino(destino, _destinoBitacora)))
            await EnviarRegistroDeBitacora(_destinoBitacora, mensaje, ct);
    }

    private bool EsDestinoDeReporteria(Uri destino) =>
        destino.Host.Contains("reporteria", StringComparison.OrdinalIgnoreCase)
        || (_destinoBitacora is not null && MismoDestino(destino, _destinoBitacora));

    private static bool MismoDestino(Uri izquierdo, Uri derecho) =>
        string.Equals(izquierdo.Scheme, derecho.Scheme, StringComparison.OrdinalIgnoreCase)
        && string.Equals(izquierdo.Host, derecho.Host, StringComparison.OrdinalIgnoreCase)
        && izquierdo.Port == derecho.Port
        && string.Equals(izquierdo.AbsolutePath.TrimEnd('/'), derecho.AbsolutePath.TrimEnd('/'),
            StringComparison.OrdinalIgnoreCase);

    private async Task EnviarRegistroDeBitacora(Uri destino, MensajeDeOutbox mensaje, CancellationToken ct)
    {
        var datosDelEvento = Sanear(mensaje.Contenido);
        var actorId = ExtraerGuid(datosDelEvento, "actorid") ?? Guid.Empty;
        var actorRol = ExtraerTexto(datosDelEvento, "actorrol") ?? "Desconocido";
        var agregadoId = ExtraerIdDelAgregado(datosDelEvento);
        var programaId = ExtraerGuid(datosDelEvento, "programaid");

        BitacoraEntry? fila = null;
        if (_scopeFactory is not null)
        {
            try
            {
                await using var alcance = _scopeFactory.CreateAsyncScope();
                var db = alcance.ServiceProvider.GetRequiredService<BecasDbContext>();
                var consulta = db.Bitacora.AsNoTracking().Where(b => b.Evento == mensaje.Tipo);
                if (agregadoId is { } agregadoFila) consulta = consulta.Where(b => b.AgregadoId == agregadoFila);
                if (actorId != Guid.Empty) consulta = consulta.Where(b => b.ActorId == actorId);
                var encontrada = await consulta.OrderByDescending(b => b.FechaHora).FirstOrDefaultAsync(ct);
                if (encontrada is not null)
                {
                    fila = new BitacoraEntry(encontrada.Id, encontrada.Evento, encontrada.ActorId, encontrada.ActorRol,
                        encontrada.FechaHora, encontrada.AgregadoId, encontrada.Justificacion, encontrada.Datos);
                }
                else
                {
                    var porEvento = await db.Bitacora.AsNoTracking()
                        .Where(b => b.Evento == mensaje.Tipo)
                        .OrderByDescending(b => b.FechaHora).FirstOrDefaultAsync(ct);
                    if (porEvento is not null)
                        fila = new BitacoraEntry(porEvento.Id, porEvento.Evento, porEvento.ActorId, porEvento.ActorRol,
                            porEvento.FechaHora, porEvento.AgregadoId, porEvento.Justificacion, porEvento.Datos);
                }
            }
            catch (Exception) when (!ct.IsCancellationRequested)
            {
                // La bitácora local es un enriquecimiento opcional del sobre consolidado.
            }
        }

        var datos = Sanear(fila?.Datos ?? mensaje.Contenido);
        var evento = fila?.Evento ?? mensaje.Tipo;
        var ocurridoEn = fila?.FechaHora ?? mensaje.OcurridoEn;
        var actorFinalId = fila is not null && fila.ActorId != Guid.Empty ? fila.ActorId : actorId;
        var actorRolFinal = fila?.ActorRol ?? actorRol;
        var tipoActor = string.Equals(actorRolFinal, "Sistema", StringComparison.OrdinalIgnoreCase)
            ? "Sistema"
            : fila is not null || actorFinalId != Guid.Empty ? "Usuario" : "Desconocido";
        var justificacion = !string.IsNullOrWhiteSpace(fila?.Justificacion)
            ? fila!.Justificacion
            : ExtraerTexto(datos, "justificacion");
        var programaFinal = programaId ?? ExtraerGuid(datos, "programaid")
            ?? (EsAgregadoPrograma(mensaje.Tipo) ? (fila?.AgregadoId ?? agregadoId) : null);
        var agregado = InferirAgregado(mensaje.Tipo);

        var sobre = new
        {
            eventoId = EventoIdDeterminista(mensaje.Id),
            tipo = "RegistroDeBitacora",
            origen = Origen,
            ocurridoEn = mensaje.OcurridoEn,
            correlacion = mensaje.Correlacion,
            contenido = new
            {
                registroId = mensaje.Id,
                eventoId = mensaje.Id,
                accion = evento,
                evento,
                agregado,
                programaId = programaFinal,
                actor = new { tipo = tipoActor, usuarioId = actorFinalId, rol = actorRolFinal },
                actorId = actorFinalId,
                actorRol = actorRolFinal,
                ocurridoEn,
                justificacion,
                datos = ElementoDe(datos?.ToJsonString() ?? "{}")
            }
        };

        using var respuesta = await _http.PostAsJsonAsync(destino, sobre, ct);
        if (!respuesta.IsSuccessStatusCode)
            throw new HttpRequestException(
                $"{destino} respondió HTTP {(int)respuesta.StatusCode} al RegistroDeBitacora ({mensaje.Id}).");
    }

    private static Guid EventoIdDeterminista(Guid eventoId)
    {
        var hash = SHA256.HashData(Encoding.UTF8.GetBytes($"bitacora:{eventoId:D}"));
        return new Guid(hash.AsSpan(0, 16));
    }

    private static JsonElement ElementoDe(string json)
    {
        try
        {
            using var documento = JsonDocument.Parse(json);
            return documento.RootElement.Clone();
        }
        catch (JsonException)
        {
            return JsonDocument.Parse("{}").RootElement.Clone();
        }
    }

    private static JsonNode? Sanear(string? json)
    {
        if (string.IsNullOrWhiteSpace(json)) return new JsonObject();
        JsonNode? nodo;
        try
        {
            nodo = JsonNode.Parse(json);
        }
        catch (JsonException)
        {
            return new JsonObject();
        }

        return SanearNodo(nodo);
    }

    private static JsonNode? SanearNodo(JsonNode? nodo)
    {
        if (nodo is JsonObject objeto)
        {
            var limpio = new JsonObject();
            foreach (var propiedad in objeto)
            {
                if (CamposSensibles.Contains(NormalizarClave(propiedad.Key)))
                    continue;
                limpio[propiedad.Key] = SanearNodo(propiedad.Value);
            }

            return limpio;
        }

        if (nodo is JsonArray arreglo)
        {
            var limpio = new JsonArray();
            foreach (var elemento in arreglo)
                limpio.Add(SanearNodo(elemento));
            return limpio;
        }

        return nodo?.DeepClone();
    }

    private static string NormalizarClave(string clave)
    {
        var normalizada = new StringBuilder(clave.Length);
        foreach (var caracter in clave.Normalize(NormalizationForm.FormD))
        {
            if (CharUnicodeInfo.GetUnicodeCategory(caracter) == UnicodeCategory.NonSpacingMark
                || caracter is '-' or '_' || char.IsWhiteSpace(caracter))
                continue;
            normalizada.Append(char.ToLowerInvariant(caracter));
        }

        return normalizada.ToString();
    }

    private static string? ExtraerTexto(JsonNode? datos, string claveNormalizada)
    {
        if (datos is not JsonObject objeto) return null;
        foreach (var propiedad in objeto)
        {
            if (NormalizarClave(propiedad.Key) != claveNormalizada) continue;
            if (propiedad.Value is JsonValue valor && valor.TryGetValue<string>(out var texto)
                && !string.IsNullOrWhiteSpace(texto))
                return texto;
        }

        return null;
    }

    private static Guid? ExtraerGuid(JsonNode? datos, string claveNormalizada)
    {
        var texto = ExtraerTexto(datos, claveNormalizada);
        return Guid.TryParse(texto, out var id) && id != Guid.Empty ? id : null;
    }

    private static Guid? ExtraerIdDelAgregado(JsonNode? datos)
    {
        foreach (var clave in new[]
                 {
                     "agregadoid", "becarioid", "ofertaid", "compromisoid", "universidadid", "convenioid",
                     "donanteid", "programaid", "aporteid", "ajusteid", "reservaid"
                 })
        {
            if (ExtraerGuid(datos, clave) is { } id) return id;
        }

        return null;
    }

    private static bool EsAgregadoPrograma(string tipo)
        => tipo.StartsWith("Programa", StringComparison.Ordinal)
           || tipo.StartsWith("Configuracion", StringComparison.Ordinal)
           || tipo.StartsWith("Coordinador", StringComparison.Ordinal)
           || tipo.StartsWith("Aporte", StringComparison.Ordinal)
           || tipo.StartsWith("Reserva", StringComparison.Ordinal)
           || tipo.StartsWith("Presupuesto", StringComparison.Ordinal);

    private static string InferirAgregado(string tipo)
    {
        if (tipo.StartsWith("Oferta", StringComparison.Ordinal)) return "Oferta";
        if (tipo.StartsWith("Becario", StringComparison.Ordinal)) return "Becario";
        if (tipo.StartsWith("Compromiso", StringComparison.Ordinal)) return "Compromiso";
        if (tipo.StartsWith("Donante", StringComparison.Ordinal)) return "Donante";
        if (tipo.StartsWith("Aporte", StringComparison.Ordinal)) return "Aporte";
        if (tipo.StartsWith("Universidad", StringComparison.Ordinal)
            || tipo.StartsWith("Convenio", StringComparison.Ordinal)
            || tipo.StartsWith("Carrera", StringComparison.Ordinal)
            || tipo.StartsWith("DatosBancarios", StringComparison.Ordinal)
            || tipo.StartsWith("Costo", StringComparison.Ordinal)) return "Universidad";
        return "Programa";
    }

    internal static SobreDeEvento CrearSobre(MensajeDeOutbox mensaje, JsonElement contenido)
        => new(mensaje.Id, mensaje.Tipo, Origen, mensaje.OcurridoEn, mensaje.Correlacion, contenido);

    private sealed record BitacoraEntry(
        Guid Id, string Evento, Guid ActorId, string ActorRol, DateTimeOffset FechaHora, Guid AgregadoId,
        string Justificacion, string? Datos);
}
