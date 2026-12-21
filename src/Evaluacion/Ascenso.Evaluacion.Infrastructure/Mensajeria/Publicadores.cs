using System.Globalization;
using System.Net.Http.Json;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using System.Text.Json.Nodes;
using Ascenso.Evaluacion.Infrastructure.Persistencia;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;

namespace Ascenso.Evaluacion.Infrastructure.Mensajeria;

/// <summary>
/// Entrega un mensaje de integración a los otros servicios (Comunicaciones y Auditoría del Área 6).
/// El transporte (HTTP o bus) aún no está acordado: este puerto lo aísla (D-A2-09).
/// </summary>
public interface IPublicadorDeIntegracion
{
    Task Publicar(MensajeDeOutbox mensaje, CancellationToken ct = default);
}

/// <summary>
/// Publicador HTTP: envía el sobre común del Área 2 con POST a cada destino de <c>EVENTOS_DESTINOS</c>
/// (o al respaldo <c>EVALUACION_EVENTOS_DESTINO_URL</c>). Si un destino falla, el despacho falla para que el
/// mensaje del outbox quede pendiente y se reintente (criterio 6 del plan de microservicios).
/// <para>
/// Hacia Reportería (host con <c>reporteria</c> o la URL de <c>EVALUACION_BITACORA_DESTINO_URL</c>) emite además
/// un sobre <c>RegistroDeBitacora</c> con <c>eventoId</c> determinista y datos saneados RD-25, sin agregar filas
/// al outbox ni alterar las peticiones a los demás destinos.
/// </para>
/// </summary>
internal sealed class PublicadorDeIntegracionHttp : IPublicadorDeIntegracion
{
    /// <summary>Clave de configuración transversal con las URLs de los receptores, separadas por coma o punto y coma.</summary>
    public const string ClaveDestinos = "EVENTOS_DESTINOS";

    /// <summary>Destino dedicado opcional que recibe el RegistroDeBitacora hacia Reportería.</summary>
    public const string ClaveDestinoBitacora = "EVALUACION_BITACORA_DESTINO_URL";

    private static readonly IReadOnlySet<string> CamposSensibles = new HashSet<string>(StringComparer.Ordinal)
    {
        "ingreso", "ingresofamiliar", "composicionfamiliar", "contrasena", "password", "otp", "codigootp",
        "token", "secreto", "numerocuenta", "cuentabancaria", "identificacion"
    };

    private readonly HttpClient _http;
    private readonly IReadOnlyList<Uri> _destinos;
    private readonly IServiceScopeFactory? _scopeFactory;
    private readonly Uri? _destinoBitacora;

    public PublicadorDeIntegracionHttp(
        HttpClient http,
        IEnumerable<Uri> destinos,
        IServiceScopeFactory? scopeFactory = null,
        Uri? destinoBitacora = null)
    {
        _http = http;
        _destinos = destinos.ToArray();
        _scopeFactory = scopeFactory;
        _destinoBitacora = destinoBitacora;
    }

    internal IReadOnlyList<Uri> Destinos => _destinos;

    /// <summary>
    /// Destinos configurados en <c>EVENTOS_DESTINOS</c>; si está vacío, el respaldo retrocompatible
    /// <c>EVALUACION_EVENTOS_DESTINO_URL</c>. Sin ninguno, la lista queda vacía y se usa el publicador en log.
    /// </summary>
    public static IReadOnlyList<Uri> DestinosDesde(IConfiguration configuracion)
    {
        var destinos = Dividir(configuracion[ClaveDestinos]);
        if (destinos.Count == 0)
            destinos = Dividir(configuracion[DependencyInjection.ClaveDestinoDeEventos]);
        return destinos;
    }

    /// <summary>URL opcional de <c>EVALUACION_BITACORA_DESTINO_URL</c>, o null si no está configurada.</summary>
    public static Uri? DestinoBitacoraDesde(IConfiguration configuracion)
    {
        var url = configuracion[ClaveDestinoBitacora];
        if (string.IsNullOrWhiteSpace(url))
            return null;
        if (!Uri.TryCreate(url.Trim(), UriKind.Absolute, out var destino)
            || destino.Scheme is not ("http" or "https") || destino.UserInfo.Length != 0)
            throw new InvalidOperationException($"{ClaveDestinoBitacora} debe ser una URL HTTP o HTTPS sin credenciales.");
        return destino;
    }

    private static List<Uri> Dividir(string? valor) =>
        (valor ?? string.Empty)
            .Split(new[] { ',', ';' }, StringSplitOptions.TrimEntries | StringSplitOptions.RemoveEmptyEntries)
            .Select(destino => new Uri(destino, UriKind.Absolute))
            .ToList();

    public async Task Publicar(MensajeDeOutbox mensaje, CancellationToken ct = default)
    {
        var sobre = new
        {
            eventoId = mensaje.Id,
            tipo = mensaje.Tipo,
            origen = "Ascenso.Evaluacion",
            ocurridoEn = mensaje.OcurridoEn,
            correlacion = mensaje.Correlacion,
            contenido = ElementoDe(mensaje.Contenido)
        };

        foreach (var destino in _destinos)
        {
            var respuesta = await _http.PostAsJsonAsync(destino, sobre, ct);
            respuesta.EnsureSuccessStatusCode();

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
        RegistroDeBitacora? fila = null;
        if (_scopeFactory is not null)
        {
            await using var alcance = _scopeFactory.CreateAsyncScope();
            var db = alcance.ServiceProvider.GetRequiredService<EvaluacionDbContext>();
            fila = await db.Bitacora.AsNoTracking()
                .FirstOrDefaultAsync(b => b.EventoId == mensaje.Id, ct);
        }

        var bruto = fila?.Datos ?? mensaje.Contenido;
        var datos = Sanear(bruto);
        var justificacion = ExtraerJustificacion(datos);
        Guid? programaId = fila?.ProgramaId ?? ExtraerProgramaId(datos);
        var ocurridoEn = fila?.OcurridoEn ?? mensaje.OcurridoEn;
        var evento = fila?.Evento ?? mensaje.Tipo;
        var agregado = fila?.Agregado ?? string.Empty;
        var actorId = fila?.ActorId ?? Guid.Empty;
        var actorRol = fila?.ActorRol ?? "Desconocido";
        var tipoActor = fila is null ? "Desconocido"
            : string.Equals(actorRol, "Sistema", StringComparison.Ordinal) ? "Sistema" : "Usuario";
        var eventoId = fila?.EventoId ?? mensaje.Id;

        var sobre = new
        {
            eventoId = EventoIdDeterminista(mensaje.Id),
            tipo = "RegistroDeBitacora",
            origen = "Ascenso.Evaluacion",
            ocurridoEn = mensaje.OcurridoEn,
            correlacion = mensaje.Correlacion,
            contenido = new
            {
                registroId = eventoId,
                eventoId,
                accion = evento,
                evento,
                agregado,
                programaId,
                actor = new { tipo = tipoActor, usuarioId = actorId, rol = actorRol },
                actorId,
                actorRol,
                ocurridoEn,
                justificacion,
                datos = ElementoDe(datos?.ToJsonString() ?? "{}")
            }
        };

        var respuesta = await _http.PostAsJsonAsync(destino, sobre, ct);
        respuesta.EnsureSuccessStatusCode();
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

    private static JsonNode? Sanear(string json)
    {
        JsonNode? nodo;
        try
        {
            nodo = JsonNode.Parse(json);
        }
        catch (JsonException)
        {
            return null;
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

    private static string? ExtraerJustificacion(JsonNode? datos)
    {
        if (datos is not JsonObject objeto)
            return null;
        foreach (var propiedad in objeto)
        {
            if (NormalizarClave(propiedad.Key) != "justificacion")
                continue;
            if (propiedad.Value is JsonValue valor && valor.TryGetValue<string>(out var texto))
                return texto;
        }

        return null;
    }

    private static Guid? ExtraerProgramaId(JsonNode? datos)
    {
        if (datos is not JsonObject objeto)
            return null;
        foreach (var propiedad in objeto)
        {
            if (NormalizarClave(propiedad.Key) != "programaid")
                continue;
            if (propiedad.Value is JsonValue valor && valor.TryGetValue<string>(out var texto)
                && Guid.TryParse(texto, out var guid) && guid != Guid.Empty)
                return guid;
        }

        return null;
    }
}

/// <summary>Publicador de desarrollo: sin destino configurado, solo deja constancia en el log.</summary>
internal sealed class PublicadorDeIntegracionEnLog : IPublicadorDeIntegracion
{
    private readonly ILogger<PublicadorDeIntegracionEnLog> _logger;

    public PublicadorDeIntegracionEnLog(ILogger<PublicadorDeIntegracionEnLog> logger) => _logger = logger;

    public Task Publicar(MensajeDeOutbox mensaje, CancellationToken ct = default)
    {
        _logger.LogInformation("[{Correlacion}] Evento de integración {Tipo} ({EventoId}) listo para el Área 6",
            mensaje.Correlacion, mensaje.Tipo, mensaje.Id);
        return Task.CompletedTask;
    }
}
