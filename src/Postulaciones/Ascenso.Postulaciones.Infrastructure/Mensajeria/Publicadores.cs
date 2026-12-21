using System.Net.Http.Json;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using System.Text.Json.Nodes;
using Ascenso.Postulaciones.Infrastructure.Persistencia;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;

namespace Ascenso.Postulaciones.Infrastructure.Mensajeria;

/// <summary>
/// Entrega un mensaje de integración a los otros servicios. El transporte (HTTP o bus) aún no está
/// acordado: este puerto lo aísla (D-A1-05).
/// </summary>
public interface IPublicadorDeIntegracion
{
    Task Publicar(OutboxRegistro mensaje, CancellationToken cancellationToken = default);
}

/// <summary>
/// Publicador HTTP multidestino: envía el evento de dominio a cada destino configurado y, cuando el destino es
/// Reportería, publica además el sobre común <c>RegistroDeBitacora</c> con identificador determinista y datos
/// saneados (Tarea 4.3, §10). No inserta filas adicionales en el outbox local.
/// </summary>
public sealed class PublicadorDeIntegracionHttp : IPublicadorDeIntegracion
{
    public const string ClaveDestinos = "EVENTOS_DESTINOS";
    public const string ClaveDestinoDeBitacora = "POSTULACIONES_BITACORA_DESTINO_URL";

    private static readonly HashSet<string> ClavesSensibles = new(StringComparer.OrdinalIgnoreCase)
    {
        "ingresoFamiliar", "ingreso_familiar", "integrantes", "composicionFamiliar", "composicion_familiar",
        "contrasena", "contraseña", "password", "clave", "token", "accessToken", "refreshToken", "idToken",
        "otp", "codigoOtp", "codigoDeVerificacion", "codigo_verificacion", "secret", "secreto"
    };

    private readonly HttpClient _http;
    private readonly IReadOnlyList<Uri> _destinos;
    private readonly IServiceScopeFactory? _scopes;
    private readonly Uri? _destinoDeBitacora;

    public PublicadorDeIntegracionHttp(HttpClient http) : this(http, Array.Empty<Uri>(), null, null) { }

    public PublicadorDeIntegracionHttp(
        HttpClient http,
        IReadOnlyList<Uri> destinos,
        IServiceScopeFactory? scopes = null,
        Uri? destinoDeBitacora = null)
    {
        _http = http;
        _destinos = destinos;
        _scopes = scopes;
        _destinoDeBitacora = destinoDeBitacora;
    }

    public static IReadOnlyList<Uri> DestinosDesde(string? valorPrimario, string? valorRespaldo = null)
    {
        var destinos = Dividir(valorPrimario);
        return destinos.Count > 0 ? destinos : Dividir(valorRespaldo);
    }

    private static List<Uri> Dividir(string? valor) =>
        (valor ?? string.Empty)
            .Split(new[] { ',', ';' }, StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)
            .Select(ValidarDestino)
            .Distinct()
            .ToList();

    private static Uri ValidarDestino(string texto)
    {
        if (!Uri.TryCreate(texto, UriKind.Absolute, out var uri)
            || (uri.Scheme != Uri.UriSchemeHttp && uri.Scheme != Uri.UriSchemeHttps)
            || !string.IsNullOrEmpty(uri.UserInfo))
            throw new InvalidOperationException(
                $"Destino de eventos inválido: '{texto}'. Debe ser http(s) sin credenciales.");
        return uri;
    }

    public async Task Publicar(OutboxRegistro mensaje, CancellationToken cancellationToken = default)
    {
        using var documento = JsonDocument.Parse(mensaje.DatosJson);
        var sobre = new
        {
            eventoId = mensaje.EventoId,
            nombre = mensaje.Nombre,
            version = mensaje.Version,
            origen = "Ascenso.Postulaciones",
            ocurridoEn = mensaje.OcurridoEn,
            actor = mensaje.Actor,
            programaId = mensaje.ProgramaId,
            personaId = mensaje.PersonaId,
            datos = documento.RootElement.Clone()
        };

        if (_destinos.Count == 0)
        {
            using var respuestaUnica = await _http.PostAsJsonAsync(string.Empty, sobre, cancellationToken);
            respuestaUnica.EnsureSuccessStatusCode();
            return;
        }

        List<Exception>? fallos = null;
        foreach (var destino in _destinos)
        {
            try
            {
                using var respuesta = await _http.PostAsJsonAsync(destino, sobre, cancellationToken);
                respuesta.EnsureSuccessStatusCode();
                if (EsReporteria(destino)
                    && !string.Equals(mensaje.Nombre, "RegistroDeBitacora", StringComparison.Ordinal))
                    await EnviarRegistroDeBitacoraAsync(destino, mensaje, cancellationToken);
            }
            catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
            {
                throw;
            }
            catch (Exception ex)
            {
                fallos ??= new List<Exception>();
                fallos.Add(ex);
            }
        }

        if (fallos is { Count: > 0 })
            throw fallos.Count == 1
                ? fallos[0]
                : new AggregateException("Falló el envío a uno o más destinos.", fallos);
    }

    private bool EsReporteria(Uri destino) =>
        destino.Host.Contains("reporteria", StringComparison.OrdinalIgnoreCase)
        || (_destinoDeBitacora is not null &&
            string.Equals(
                destino.GetLeftPart(UriPartial.Path).TrimEnd('/'),
                _destinoDeBitacora.GetLeftPart(UriPartial.Path).TrimEnd('/'),
                StringComparison.OrdinalIgnoreCase));

    private async Task EnviarRegistroDeBitacoraAsync(
        Uri destino, OutboxRegistro mensaje, CancellationToken cancellationToken)
    {
        BitacoraRegistro? fila = null;
        if (_scopes is not null)
        {
            try
            {
                await using var alcance = _scopes.CreateAsyncScope();
                var db = alcance.ServiceProvider.GetService<PostulacionesDbContext>();
                if (db is not null)
                    fila = await db.Bitacora.AsNoTracking()
                        .FirstOrDefaultAsync(b => b.Id == mensaje.EventoId, cancellationToken);
            }
            catch (Exception) when (!cancellationToken.IsCancellationRequested)
            {
                // La bitácora local es un enriquecimiento opcional del sobre consolidado.
            }
        }

        var eventoBitacoraId = new Guid(
            SHA256.HashData(Encoding.UTF8.GetBytes($"bitacora:{mensaje.EventoId:D}"))[..16]);
        var actorTexto = fila?.Actor ?? mensaje.Actor;
        Guid? actorId = Guid.TryParse(actorTexto, out var actorGuid) && actorGuid != Guid.Empty
            ? actorGuid
            : null;
        var ocurridoEn = fila?.OcurridoEn ?? mensaje.OcurridoEn;
        var sobreBitacora = new
        {
            eventoId = eventoBitacoraId,
            tipo = "RegistroDeBitacora",
            origen = "Ascenso.Postulaciones",
            ocurridoEn,
            contenido = new
            {
                registroId = mensaje.EventoId,
                evento = fila?.Evento ?? mensaje.Nombre,
                agregado = fila?.Entidad ?? InferirAgregado(mensaje.Nombre),
                actorId,
                actorRol = actorId.HasValue ? "Usuario" : "Sistema",
                ocurridoEn,
                programaId = mensaje.ProgramaId,
                personaAfectadaId = mensaje.PersonaId,
                datos = Sanear(mensaje.DatosJson)
            }
        };

        using var respuesta = await _http.PostAsJsonAsync(destino, sobreBitacora, cancellationToken);
        respuesta.EnsureSuccessStatusCode();
    }

    private static string InferirAgregado(string nombreEvento) =>
        nombreEvento.Contains("Ciclo", StringComparison.OrdinalIgnoreCase) ? "CicloPostulacion"
        : nombreEvento.Contains("Perfil", StringComparison.OrdinalIgnoreCase)
          || nombreEvento.Contains("Postulante", StringComparison.OrdinalIgnoreCase) ? "Postulante"
        : "Postulacion";

    private static JsonNode? Sanear(string datosJson)
    {
        try
        {
            var nodo = JsonNode.Parse(datosJson);
            SanearNodo(nodo);
            return nodo;
        }
        catch (JsonException)
        {
            return new JsonObject();
        }
    }

    private static void SanearNodo(JsonNode? nodo)
    {
        if (nodo is JsonObject objeto)
        {
            foreach (var clave in objeto.Select(par => par.Key).ToList())
            {
                if (EsClaveSensible(clave))
                    objeto.Remove(clave);
                else
                    SanearNodo(objeto[clave]);
            }
        }
        else if (nodo is JsonArray arreglo)
        {
            foreach (var elemento in arreglo)
                SanearNodo(elemento);
        }
    }

    private static bool EsClaveSensible(string clave)
    {
        var normalizada = new string(clave
            .Normalize(NormalizationForm.FormD)
            .Where(c => System.Globalization.CharUnicodeInfo.GetUnicodeCategory(c)
                != System.Globalization.UnicodeCategory.NonSpacingMark)
            .Where(c => char.IsLetterOrDigit(c))
            .ToArray());
        return ClavesSensibles.Any(sensible =>
        {
            var normalizadaSensible = new string(sensible
                .Normalize(NormalizationForm.FormD)
                .Where(c => char.IsLetterOrDigit(c))
                .ToArray());
            return normalizada.Contains(normalizadaSensible, StringComparison.OrdinalIgnoreCase);
        });
    }
}

/// <summary>Publicador de desarrollo: sin destino configurado, solo deja constancia en el log.</summary>
internal sealed class PublicadorDeIntegracionEnLog(ILogger<PublicadorDeIntegracionEnLog> logger) : IPublicadorDeIntegracion
{
    public Task Publicar(OutboxRegistro mensaje, CancellationToken cancellationToken = default)
    {
        logger.LogInformation(
            "Evento de integración {Nombre} ({EventoId}) listo para publicar; no hay destino configurado",
            mensaje.Nombre, mensaje.EventoId);
        return Task.CompletedTask;
    }
}
