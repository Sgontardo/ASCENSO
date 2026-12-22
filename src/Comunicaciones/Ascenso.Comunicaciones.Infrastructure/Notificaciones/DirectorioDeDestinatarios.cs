using System.Collections.Concurrent;
using System.Net;
using System.Net.Http.Json;
using Ascenso.Comunicaciones.Application.Abstracciones;
using Ascenso.Comunicaciones.Application.Notificaciones;
using Ascenso.Comunicaciones.Domain.Comun;
using Ascenso.Comunicaciones.Domain.Consultas;
using Ascenso.Comunicaciones.Domain.Notificaciones;
using Ascenso.Comunicaciones.Infrastructure.Consultas;
using Ascenso.Comunicaciones.Infrastructure.Persistencia;
using Ascenso.Comunicaciones.Infrastructure.Recordatorios;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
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
            ClaseDeDestinatario.TitularDeBeca => new[] { Contacto(destinatario.Id!.Value, TipoDeDestinatario.Becario) },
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
/// Directorio HTTP real de contactos (Tarea 2.1/2.2, contrato §3.1/§3.2/§5.2): resuelve usuarios internos contra
/// Área 7, postulantes y becarios contra Área 1, coordinadores contra Área 3 y titulares de beca con las
/// proyecciones locales (<see cref="ExpedienteConocido"/> / <see cref="BecaVigenteParaPlazos"/>). Usa JWT M2M por
/// cliente y caché corta por <c>(Clase, Id)</c> con <see cref="IReloj"/>; no cachea 404 ni errores.
/// </summary>
internal sealed class DirectorioDeDestinatariosHttp : IDirectorioDeDestinatarios
{
    public const string ClaveUrl = "COMUNICACIONES_ADMINISTRACION_URL";
    public const string ClaveUrlRespaldo = "AREA7_AUTORIZACION_URL";
    public const string ClaveCacheSegundos = "DirectorioDeDestinatarios:CacheSegundos";
    public const string NombreCliente = "AdministracionContactos";
    public const string NombreClientePostulaciones = "PostulacionesContactos";
    public const string NombreClienteProgramas = "ProgramasContactos";
    public const int CachePorDefectoEnSegundos = 60;

    private readonly HttpClient _http;
    private readonly IReloj _reloj;
    private readonly ILogger<DirectorioDeDestinatariosHttp> _logger;
    private readonly TimeSpan _ttl;
    private readonly HttpClient? _httpPostulaciones;
    private readonly HttpClient? _httpProgramas;
    private readonly IServiceScopeFactory? _alcances;
    private readonly ConcurrentDictionary<(ClaseDeDestinatario Clase, Guid Id), EntradaCache> _cache = new();

    public DirectorioDeDestinatariosHttp(HttpClient http, IReloj reloj, IConfiguration configuracion,
        ILogger<DirectorioDeDestinatariosHttp> logger, HttpClient? httpPostulaciones = null,
        HttpClient? httpProgramas = null, IServiceScopeFactory? alcances = null)
    {
        _http = http;
        _reloj = reloj;
        _logger = logger;
        _httpPostulaciones = httpPostulaciones;
        _httpProgramas = httpProgramas;
        _alcances = alcances;
        var segundos = configuracion.GetValue<int?>(ClaveCacheSegundos) ?? CachePorDefectoEnSegundos;
        _ttl = segundos <= 0 ? TimeSpan.Zero : TimeSpan.FromSeconds(segundos);
    }

    public async Task<Result<IReadOnlyList<DestinatarioResuelto>>> ResolverAsync(
        DestinatarioSolicitado destinatario, CancellationToken ct = default)
    {
        if (destinatario.Clase == ClaseDeDestinatario.Rol || destinatario.Id is not { } id)
            return NoDisponible();

        var clave = (destinatario.Clase, id);
        var ahora = _reloj.Ahora;
        if (_ttl > TimeSpan.Zero && _cache.TryGetValue(clave, out var cacheada) && cacheada.ExpiraEn > ahora)
            return Result.Exito<IReadOnlyList<DestinatarioResuelto>>(cacheada.Destinatarios);

        var resultado = destinatario.Clase switch
        {
            ClaseDeDestinatario.Usuario => await ResolverUsuarioAsync(id, ct),
            ClaseDeDestinatario.Postulante => await ResolverPostulanteAsync(id, ct),
            ClaseDeDestinatario.Becario => await ResolverBecarioAsync(id, ct),
            ClaseDeDestinatario.TitularDeBeca => await ResolverTitularDeBecaAsync(id, ct),
            ClaseDeDestinatario.CoordinadorDelPrograma => await ResolverCoordinadorDelProgramaAsync(id, ct),
            _ => NoDisponible()
        };

        if (resultado.EsExito && resultado.Valor.Count > 0 && _ttl > TimeSpan.Zero)
            _cache[clave] = new EntradaCache(resultado.Valor, ahora.Add(_ttl));
        return resultado;
    }

    private static Result<IReadOnlyList<DestinatarioResuelto>> NoDisponible() =>
        Result.Fallo<IReadOnlyList<DestinatarioResuelto>>(DirectorioDeDestinatariosNoDisponible.NoDisponible);

    private async Task<Result<IReadOnlyList<DestinatarioResuelto>>> ResolverUsuarioAsync(Guid id, CancellationToken ct)
    {
        var contacto = await ContactoAdministracionAsync(id, tipoForzado: null, ct);
        if (contacto.EsFallo) return Result.Fallo<IReadOnlyList<DestinatarioResuelto>>(contacto.Error);
        return Result.Exito<IReadOnlyList<DestinatarioResuelto>>(contacto.Valor is { } resuelto
            ? new[] { resuelto }
            : Array.Empty<DestinatarioResuelto>());
    }

    private async Task<Result<IReadOnlyList<DestinatarioResuelto>>> ResolverPostulanteAsync(Guid personaId, CancellationToken ct)
    {
        var contacto = await ContactoPersonaAsync(_httpPostulaciones, personaId, TipoDeDestinatario.Postulante, ct);
        if (contacto.EsFallo) return Result.Fallo<IReadOnlyList<DestinatarioResuelto>>(contacto.Error);
        return Result.Exito<IReadOnlyList<DestinatarioResuelto>>(contacto.Valor is { } resuelto
            ? new[] { resuelto }
            : Array.Empty<DestinatarioResuelto>());
    }

    private async Task<Result<IReadOnlyList<DestinatarioResuelto>>> ResolverBecarioAsync(Guid becarioId, CancellationToken ct)
    {
        var personaId = await PersonaDeBecarioAsync(becarioId, ct);
        var contacto = await ContactoPersonaAsync(_httpPostulaciones, personaId ?? becarioId, TipoDeDestinatario.Becario, ct);
        if (contacto.EsFallo) return Result.Fallo<IReadOnlyList<DestinatarioResuelto>>(contacto.Error);
        if (contacto.Valor is { } resuelto)
            return Result.Exito<IReadOnlyList<DestinatarioResuelto>>(new[] { resuelto });

        var usuarioId = await CuentaDeBecarioAsync(becarioId, ct);
        if (usuarioId is { } usuario)
        {
            var respaldo = await ContactoAdministracionAsync(usuario, TipoDeDestinatario.Becario, ct);
            if (respaldo.EsFallo) return Result.Fallo<IReadOnlyList<DestinatarioResuelto>>(respaldo.Error);
            if (respaldo.Valor is { } alterno)
                return Result.Exito<IReadOnlyList<DestinatarioResuelto>>(new[] { alterno });
        }
        return Result.Exito<IReadOnlyList<DestinatarioResuelto>>(Array.Empty<DestinatarioResuelto>());
    }

    private async Task<Result<IReadOnlyList<DestinatarioResuelto>>> ResolverTitularDeBecaAsync(Guid becaId, CancellationToken ct)
    {
        if (_alcances is null) return NoDisponible();
        using var alcance = _alcances.CreateScope();
        var db = alcance.ServiceProvider.GetService<ComunicacionesDbContext>();
        if (db is null) return NoDisponible();

        var expediente = await db.Set<ExpedienteConocido>().AsNoTracking()
            .Where(e => e.Tipo == TipoDeExpediente.Beca && e.Id == becaId)
            .Select(e => new { e.BecarioId, e.PostulanteId })
            .FirstOrDefaultAsync(ct);
        if (expediente is not null)
        {
            if (expediente.BecarioId is { } becarioId && becarioId != Guid.Empty)
                return await ResolverBecarioAsync(becarioId, ct);
            if (expediente.PostulanteId != Guid.Empty)
                return await ResolverPostulanteAsync(expediente.PostulanteId, ct);
        }

        var becarioVigente = await db.Set<BecaVigenteParaPlazos>().AsNoTracking()
            .Where(b => b.BecaId == becaId)
            .Select(b => (Guid?)b.BecarioId)
            .FirstOrDefaultAsync(ct);
        if (becarioVigente is { } vigente && vigente != Guid.Empty)
            return await ResolverBecarioAsync(vigente, ct);
        return NoDisponible();
    }

    private async Task<Result<IReadOnlyList<DestinatarioResuelto>>> ResolverCoordinadorDelProgramaAsync(Guid programaId, CancellationToken ct)
    {
        if (_httpProgramas is null || _httpProgramas.BaseAddress is null) return NoDisponible();
        try
        {
            using var respuesta = await _httpProgramas.GetAsync($"internos/programas/{programaId}/responsables", ct);
            if (respuesta.StatusCode == HttpStatusCode.NotFound)
                return Result.Exito<IReadOnlyList<DestinatarioResuelto>>(Array.Empty<DestinatarioResuelto>());
            if (!respuesta.IsSuccessStatusCode)
            {
                _logger.LogError("Programas respondió {Estado} al consultar los responsables de {Programa}.",
                    respuesta.StatusCode, programaId);
                return NoDisponible();
            }

            var cuerpo = await respuesta.Content.ReadFromJsonAsync<ResponsablesDelProgramaDto>(ct);
            if (cuerpo is null)
            {
                _logger.LogError("Programas no devolvió responsables válidos para {Programa}.", programaId);
                return NoDisponible();
            }
            IReadOnlyList<DestinatarioResuelto> resueltos = (cuerpo.Coordinadores ?? new List<CoordinadorDelProgramaDto>())
                .Where(c => c.UsuarioId != Guid.Empty)
                .Select(c => new DestinatarioResuelto(new UsuarioId(c.UsuarioId), TipoDeDestinatario.Interno,
                    c.Nombre ?? string.Empty, c.Correo))
                .ToList();
            return Result.Exito(resueltos);
        }
        catch (Exception ex) when (!ct.IsCancellationRequested &&
            ex is HttpRequestException or TaskCanceledException or System.Text.Json.JsonException or NotSupportedException)
        {
            _logger.LogError(ex, "No se pudieron consultar los responsables de {Programa} en Programas.", programaId);
            return NoDisponible();
        }
    }

    private async Task<Result<DestinatarioResuelto?>> ContactoAdministracionAsync(Guid id, TipoDeDestinatario? tipoForzado,
        CancellationToken ct)
    {
        if (_http.BaseAddress is null) return Result.Fallo<DestinatarioResuelto?>(DirectorioDeDestinatariosNoDisponible.NoDisponible);
        try
        {
            using var respuesta = await _http.GetAsync($"internos/usuarios/{id}/contacto", ct);
            if (respuesta.StatusCode == HttpStatusCode.NotFound) return Result.Exito<DestinatarioResuelto?>(null);
            if (!respuesta.IsSuccessStatusCode)
            {
                _logger.LogError("Administración respondió {Estado} al consultar el contacto de {Usuario}.",
                    respuesta.StatusCode, id);
                return Result.Fallo<DestinatarioResuelto?>(DirectorioDeDestinatariosNoDisponible.NoDisponible);
            }

            var contacto = await respuesta.Content.ReadFromJsonAsync<ContactoDelUsuarioDto>(ct);
            if (contacto is null)
            {
                _logger.LogError("Administración no devolvió un contacto válido para {Usuario}.", id);
                return Result.Fallo<DestinatarioResuelto?>(DirectorioDeDestinatariosNoDisponible.NoDisponible);
            }
            return Result.Exito<DestinatarioResuelto?>(new DestinatarioResuelto(
                new UsuarioId(contacto.UsuarioId == Guid.Empty ? id : contacto.UsuarioId),
                tipoForzado ?? TipoDe(contacto.Tipo),
                contacto.Nombre ?? string.Empty,
                contacto.Correo,
                contacto.Telefono));
        }
        catch (Exception ex) when (!ct.IsCancellationRequested &&
            ex is HttpRequestException or TaskCanceledException or System.Text.Json.JsonException or NotSupportedException)
        {
            _logger.LogError(ex, "No se pudo consultar el contacto de {Usuario} en Administración.", id);
            return Result.Fallo<DestinatarioResuelto?>(DirectorioDeDestinatariosNoDisponible.NoDisponible);
        }
    }

    private async Task<Result<DestinatarioResuelto?>> ContactoPersonaAsync(HttpClient? cliente, Guid personaId,
        TipoDeDestinatario tipo, CancellationToken ct)
    {
        if (cliente is null || cliente.BaseAddress is null)
            return Result.Fallo<DestinatarioResuelto?>(DirectorioDeDestinatariosNoDisponible.NoDisponible);
        try
        {
            using var respuesta = await cliente.GetAsync($"internos/personas/{personaId}/contacto", ct);
            if (respuesta.StatusCode == HttpStatusCode.NotFound) return Result.Exito<DestinatarioResuelto?>(null);
            if (!respuesta.IsSuccessStatusCode)
            {
                _logger.LogError("Postulaciones respondió {Estado} al consultar el contacto de {Persona}.",
                    respuesta.StatusCode, personaId);
                return Result.Fallo<DestinatarioResuelto?>(DirectorioDeDestinatariosNoDisponible.NoDisponible);
            }

            var contacto = await respuesta.Content.ReadFromJsonAsync<ContactoDePersonaDto>(ct);
            if (contacto is null)
            {
                _logger.LogError("Postulaciones no devolvió un contacto válido para {Persona}.", personaId);
                return Result.Fallo<DestinatarioResuelto?>(DirectorioDeDestinatariosNoDisponible.NoDisponible);
            }
            var cuenta = contacto.CuentaId ?? contacto.PersonaId ?? personaId;
            return Result.Exito<DestinatarioResuelto?>(new DestinatarioResuelto(
                new UsuarioId(cuenta == Guid.Empty ? personaId : cuenta), tipo,
                contacto.Nombre ?? string.Empty, contacto.Correo, contacto.Telefono));
        }
        catch (Exception ex) when (!ct.IsCancellationRequested &&
            ex is HttpRequestException or TaskCanceledException or System.Text.Json.JsonException or NotSupportedException)
        {
            _logger.LogError(ex, "No se pudo consultar el contacto de {Persona} en Postulaciones.", personaId);
            return Result.Fallo<DestinatarioResuelto?>(DirectorioDeDestinatariosNoDisponible.NoDisponible);
        }
    }

    private async Task<Guid?> PersonaDeBecarioAsync(Guid becarioId, CancellationToken ct)
    {
        if (_alcances is null) return null;
        using var alcance = _alcances.CreateScope();
        var db = alcance.ServiceProvider.GetService<ComunicacionesDbContext>();
        if (db is null) return null;
        return await db.Set<ExpedienteConocido>().AsNoTracking()
            .Where(e => e.BecarioId == becarioId && e.PostulanteId != Guid.Empty)
            .Select(e => (Guid?)e.PostulanteId)
            .FirstOrDefaultAsync(ct);
    }

    private async Task<Guid?> CuentaDeBecarioAsync(Guid becarioId, CancellationToken ct)
    {
        if (_alcances is null) return null;
        using var alcance = _alcances.CreateScope();
        var db = alcance.ServiceProvider.GetService<ComunicacionesDbContext>();
        if (db is null) return null;
        return await db.Set<CuentaDeBecario>().AsNoTracking()
            .Where(c => c.BecarioId == becarioId)
            .Select(c => (Guid?)c.UsuarioId)
            .FirstOrDefaultAsync(ct);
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

    private sealed record ContactoDePersonaDto(Guid? PersonaId, Guid? CuentaId, string? Nombre, string? Correo,
        string? Telefono = null);

    private sealed record ResponsablesDelProgramaDto(Guid? ProgramaId, List<CoordinadorDelProgramaDto>? Coordinadores);

    private sealed record CoordinadorDelProgramaDto(Guid UsuarioId, string? Nombre, string? Correo);

    private sealed record EntradaCache(IReadOnlyList<DestinatarioResuelto> Destinatarios, DateTimeOffset ExpiraEn);
}
