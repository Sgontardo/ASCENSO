using System.Collections.Concurrent;
using System.Net;
using System.Net.Http.Json;
using Ascenso.Comunicaciones.Application.Abstracciones;
using Ascenso.Comunicaciones.Application.Notificaciones;
using Ascenso.Comunicaciones.Domain.Comun;
using Ascenso.Comunicaciones.Domain.Notificaciones;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Logging;

namespace Ascenso.Comunicaciones.Infrastructure.Notificaciones;

/// <summary>
/// Solo Development: directorio leído de <c>DirectorioSimulado</c>.
/// <list type="bullet">
/// <item><c>Contactos:n</c> con <c>Id</c> (PostulanteId, BecarioId o UsuarioId), <c>CuentaId</c>, <c>Nombre</c>, <c>Correo</c>.
/// Un id que no está en la lista se resuelve a la misma cuenta, sin correo.</item>
/// <item><c>Roles:{rol}:n</c> con los UsuarioId de ese rol, y <c>Coordinadores:{programaId}</c> con el UsuarioId del
/// coordinador del programa; estos deben estar también en <c>Contactos</c> para tener nombre y correo.</item>
/// </list>
/// </summary>
internal sealed class DirectorioDeDestinatariosSimulado : IDirectorioDeDestinatarios
{
    public const string ClaveUsar = "DirectorioDeDestinatarios:UsarSimulado";
    public const string Seccion = "DirectorioSimulado";

    private readonly IConfiguration _seccion;

    public DirectorioDeDestinatariosSimulado(IConfiguration configuracion) => _seccion = configuracion.GetSection(Seccion);

    public Task<Result<IReadOnlyList<DestinatarioResuelto>>> ResolverAsync(DestinatarioSolicitado destinatario, CancellationToken ct = default)
    {
        IReadOnlyList<DestinatarioResuelto> resueltos = destinatario.Clase switch
        {
            ClaseDeDestinatario.Postulante => new[] { Contacto(destinatario.Id!.Value, TipoDeDestinatario.Postulante) },
            ClaseDeDestinatario.Becario => new[] { Contacto(destinatario.Id!.Value, TipoDeDestinatario.Becario) },
            ClaseDeDestinatario.Usuario => new[] { Contacto(destinatario.Id!.Value, TipoDeDestinatario.Interno) },
            ClaseDeDestinatario.Rol => _seccion.GetSection($"Roles:{destinatario.Rol}").GetChildren()
                .Select(u => Contacto(Guid.Parse(u.Value!), TipoDeDestinatario.Interno)).ToList(),
            ClaseDeDestinatario.CoordinadorDelPrograma => _seccion[$"Coordinadores:{destinatario.Id}"] is { } coordinador
                ? new[] { Contacto(Guid.Parse(coordinador), TipoDeDestinatario.Interno) }
                : Array.Empty<DestinatarioResuelto>(),
            _ => Array.Empty<DestinatarioResuelto>()
        };
        return Task.FromResult(Result.Exito(resueltos));
    }

    private DestinatarioResuelto Contacto(Guid id, TipoDeDestinatario tipo)
    {
        var contacto = _seccion.GetSection("Contactos").GetChildren().FirstOrDefault(c => Guid.Parse(c["Id"]!) == id);
        return contacto is null
            ? new DestinatarioResuelto(new UsuarioId(id), tipo, "Usuario de prueba", null)
            : new DestinatarioResuelto(new UsuarioId(Guid.Parse(contacto["CuentaId"] ?? contacto["Id"]!)), tipo,
                contacto["Nombre"] ?? "Usuario de prueba", contacto["Correo"], contacto["Telefono"]);
    }
}

/// <summary>
/// Fuera de desarrollo, mientras las Áreas 1, 3 y 7 no expongan la consulta de contactos (cuenta, nombre y correo),
/// no se puede resolver a nadie: el evento queda en la bandeja y se reintenta, para no perder el aviso.
/// </summary>
internal sealed class DirectorioDeDestinatariosNoDisponible : IDirectorioDeDestinatarios
{
    public static readonly Error NoDisponible = new("Integracion.DirectorioDeDestinatariosNoDisponible",
        "Todavía no hay un directorio de contactos configurado para resolver a los destinatarios.");

    public Task<Result<IReadOnlyList<DestinatarioResuelto>>> ResolverAsync(DestinatarioSolicitado destinatario, CancellationToken ct = default) =>
        Task.FromResult(Result.Fallo<IReadOnlyList<DestinatarioResuelto>>(NoDisponible));
}

/// <summary>
/// Directorio HTTP real de contactos (Tarea 2.1, contrato §3.1/§3.2/§5.2): resuelve los usuarios internos contra
/// <c>GET {COMUNICACIONES_ADMINISTRACION_URL}/internos/usuarios/{id}/contacto</c> con JWT M2M, caché corta por
/// <c>DirectorioDeDestinatarios:CacheSegundos</c> (60 s por defecto; <c>&lt;= 0</c> la desactiva) usando <see cref="IReloj"/>.
/// Un 404 devuelve lista vacía sin cachear; los errores HTTP/JSON/timeout y las clases aún no implementadas devuelven
/// <see cref="DirectorioDeDestinatariosNoDisponible.NoDisponible"/> sin cachear para que la bandeja reintente.
/// </summary>
internal sealed class DirectorioDeDestinatariosHttp : IDirectorioDeDestinatarios
{
    public const string ClaveUrl = "COMUNICACIONES_ADMINISTRACION_URL";
    public const string ClaveUrlRespaldo = "AREA7_AUTORIZACION_URL";
    public const string ClaveCacheSegundos = "DirectorioDeDestinatarios:CacheSegundos";
    public const string NombreCliente = "AdministracionContactos";
    public const int CachePorDefectoEnSegundos = 60;

    private readonly HttpClient _http;
    private readonly IReloj _reloj;
    private readonly ILogger<DirectorioDeDestinatariosHttp> _logger;
    private readonly TimeSpan _ttl;
    private readonly ConcurrentDictionary<Guid, EntradaCache> _cache = new();

    public DirectorioDeDestinatariosHttp(HttpClient http, IReloj reloj, IConfiguration configuracion,
        ILogger<DirectorioDeDestinatariosHttp> logger)
    {
        _http = http;
        _reloj = reloj;
        _logger = logger;
        var segundos = configuracion.GetValue<int?>(ClaveCacheSegundos) ?? CachePorDefectoEnSegundos;
        _ttl = segundos <= 0 ? TimeSpan.Zero : TimeSpan.FromSeconds(segundos);
    }

    public async Task<Result<IReadOnlyList<DestinatarioResuelto>>> ResolverAsync(
        DestinatarioSolicitado destinatario, CancellationToken ct = default)
    {
        if (destinatario.Clase != ClaseDeDestinatario.Usuario || destinatario.Id is not { } id)
            return DirectorioDeDestinatariosNoDisponible.NoDisponible;

        var ahora = _reloj.Ahora;
        if (_ttl > TimeSpan.Zero && _cache.TryGetValue(id, out var cacheada) && cacheada.ExpiraEn > ahora)
            return Result.Exito<IReadOnlyList<DestinatarioResuelto>>(cacheada.Destinatarios);

        try
        {
            using var respuesta = await _http.GetAsync($"internos/usuarios/{id}/contacto", ct);
            if (respuesta.StatusCode == HttpStatusCode.NotFound)
                return Result.Exito<IReadOnlyList<DestinatarioResuelto>>(Array.Empty<DestinatarioResuelto>());
            if (!respuesta.IsSuccessStatusCode)
            {
                _logger.LogError("Administración respondió {Estado} al consultar el contacto de {Usuario}.",
                    respuesta.StatusCode, id);
                return DirectorioDeDestinatariosNoDisponible.NoDisponible;
            }

            var contacto = await respuesta.Content.ReadFromJsonAsync<ContactoDelUsuarioDto>(ct);
            if (contacto is null)
            {
                _logger.LogError("Administración no devolvió un contacto válido para {Usuario}.", id);
                return DirectorioDeDestinatariosNoDisponible.NoDisponible;
            }

            IReadOnlyList<DestinatarioResuelto> resueltos = new[]
            {
                new DestinatarioResuelto(
                    new UsuarioId(contacto.UsuarioId == Guid.Empty ? id : contacto.UsuarioId),
                    TipoDe(contacto.Tipo),
                    contacto.Nombre ?? string.Empty,
                    contacto.Correo,
                    contacto.Telefono)
            };
            if (_ttl > TimeSpan.Zero)
                _cache[id] = new EntradaCache(resueltos, ahora.Add(_ttl));
            return Result.Exito(resueltos);
        }
        catch (Exception ex) when ((ex is HttpRequestException or TaskCanceledException or System.Text.Json.JsonException
                                       or NotSupportedException) && !ct.IsCancellationRequested)
        {
            _logger.LogError(ex, "No se pudo consultar el contacto de {Usuario} en Administración.", id);
            return DirectorioDeDestinatariosNoDisponible.NoDisponible;
        }
    }

    private static TipoDeDestinatario TipoDe(string? tipo)
    {
        var normalizado = tipo?.Trim();
        if (string.Equals(normalizado, "Postulante", StringComparison.OrdinalIgnoreCase))
            return TipoDeDestinatario.Postulante;
        if (string.Equals(normalizado, "Becario", StringComparison.OrdinalIgnoreCase)
            || string.Equals(normalizado, "BecarioA", StringComparison.OrdinalIgnoreCase))
            return TipoDeDestinatario.Becario;
        return TipoDeDestinatario.Interno;
    }

    internal sealed record ContactoDelUsuarioDto(Guid UsuarioId, string? Nombre, string? Correo, bool Activo, string? Tipo,
        string? Telefono = null);

    private sealed record EntradaCache(IReadOnlyList<DestinatarioResuelto> Destinatarios, DateTimeOffset ExpiraEn);
}
