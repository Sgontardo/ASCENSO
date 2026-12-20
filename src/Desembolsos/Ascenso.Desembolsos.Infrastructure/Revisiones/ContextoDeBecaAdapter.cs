using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using System.Text.Json.Serialization;
using Ascenso.Desembolsos.Application.Revisiones;
using Ascenso.Desembolsos.Domain.Comun;
using Microsoft.Extensions.Configuration;

namespace Ascenso.Desembolsos.Infrastructure.Revisiones;

public sealed class ContextoDeBecaAdapter(HttpClient http, IConfiguration config,
    Seguridad.ProveedorDeTokenDeServicio? proveedor = null) : IContextoDeBecaPort
{
    public async Task<Result<ContextoDeBeca>> Obtener(Guid becaId, Guid programaId, CancellationToken ct)
    {
        var fallo = new Error("RevisionDeSuspension.ContextoNoDisponible", "No se pudo consultar el contexto de la beca.");
        try
        {
            var tokens = new Dictionary<(string Id, string Secreto), string>();
            var tokenProgramas = await ObtenerTokenAsync("REVISIONES_PROGRAMAS", tokens, ct);
            if (tokenProgramas is null)
                return fallo;
            var programa = await Leer<Programa>("REVISIONES_PROGRAMAS_URL", $"internos/programas/{programaId}/responsable", tokenProgramas, ct);
            var tokenGestion = await ObtenerTokenAsync("REVISIONES_GESTION_BECAS", tokens, ct);
            if (tokenGestion is null)
                return fallo;
            var beca = await Leer<Titular>("REVISIONES_GESTION_BECAS_URL", $"internos/becas/{becaId}/titular", tokenGestion, ct);
            if (programa is null || programa.CoordinadorId == Guid.Empty || beca is null || beca.ProgramaId != programaId ||
                beca.PersonaId == Guid.Empty)
                return fallo;
            var tokenPostulaciones = await ObtenerTokenAsync("REVISIONES_POSTULACIONES", tokens, ct);
            if (tokenPostulaciones is null)
                return fallo;
            var perfil = await Leer<Perfil>("REVISIONES_POSTULACIONES_URL", $"internos/personas/{beca.PersonaId}/nombre", tokenPostulaciones, ct);
            return perfil is null ? fallo : Result.Exito(new ContextoDeBeca(programa.CoordinadorId, perfil.Nombre, programa.Nombre));
        }
        catch (Exception ex) when (ex is HttpRequestException or JsonException or UriFormatException ||
            ex is OperationCanceledException && !ct.IsCancellationRequested)
        {
            return fallo;
        }
    }

    private async Task<string?> ObtenerTokenAsync(
        string prefijo, Dictionary<(string Id, string Secreto), string> cache, CancellationToken ct)
    {
        var clientId = config[$"{prefijo}_CLIENT_ID"];
        var clientSecret = config[$"{prefijo}_CLIENT_SECRET"];
        if (string.IsNullOrWhiteSpace(clientId) || string.IsNullOrWhiteSpace(clientSecret))
        {
            clientId = config["REVISIONES_CLIENT_ID"];
            clientSecret = config["REVISIONES_CLIENT_SECRET"];
        }
        if (string.IsNullOrWhiteSpace(clientId) || string.IsNullOrWhiteSpace(clientSecret))
            return null;

        if (proveedor is not null)
            return (await proveedor.ObtenerAsync(clientId, clientSecret, ct)).Parameter;

        var clave = (clientId, clientSecret);
        if (cache.TryGetValue(clave, out var existente))
            return existente;

        var realm = Uri.EscapeDataString(config["KEYCLOAK_REALM"] ?? "ascenso");
        using var formulario = new FormUrlEncodedContent(new Dictionary<string, string>
        {
            ["grant_type"] = "client_credentials",
            ["client_id"] = clientId,
            ["client_secret"] = clientSecret
        });
        using var respuesta = await http.PostAsync(Ruta("KEYCLOAK_URL", $"realms/{realm}/protocol/openid-connect/token"),
            formulario, ct);
        respuesta.EnsureSuccessStatusCode();
        var token = await respuesta.Content.ReadFromJsonAsync<Token>(ct);
        if (string.IsNullOrWhiteSpace(token?.Valor))
            return null;

        cache[clave] = token.Valor;
        return token.Valor;
    }

    private async Task<T?> Leer<T>(string clave, string ruta, string token, CancellationToken ct)
    {
        using var solicitud = new HttpRequestMessage(HttpMethod.Get, Ruta(clave, ruta));
        solicitud.Headers.Authorization = new AuthenticationHeaderValue("Bearer", token);
        using var respuesta = await http.SendAsync(solicitud, ct);
        if (respuesta.StatusCode == System.Net.HttpStatusCode.Unauthorized)
        {
            var prefijo = clave[..^4];
            var idEspecifico = config[prefijo + "_CLIENT_ID"];
            var secretoEspecifico = config[prefijo + "_CLIENT_SECRET"];
            var id = string.IsNullOrWhiteSpace(idEspecifico) || string.IsNullOrWhiteSpace(secretoEspecifico)
                ? config["REVISIONES_CLIENT_ID"] : idEspecifico;
            proveedor?.Invalidar(id, token);
        }
        respuesta.EnsureSuccessStatusCode();
        return await respuesta.Content.ReadFromJsonAsync<T>(ct);
    }

    private Uri Ruta(string clave, string ruta) => new($"{config[clave]!.TrimEnd('/')}/{ruta}", UriKind.Absolute);

    private sealed record Token([property: JsonPropertyName("access_token")] string Valor);
    private sealed record Programa(string Nombre, Guid CoordinadorId);
    private sealed record Titular(Guid PersonaId, Guid ProgramaId);
    private sealed record Perfil(string Nombre);
}

internal sealed class ContextoDeBecaSimulado(IConfiguration config) : IContextoDeBecaPort
{
    public Task<Result<ContextoDeBeca>> Obtener(Guid becaId, Guid programaId, CancellationToken ct)
    {
        var datos = config.GetSection($"ContextoDeBecaSimulado:{becaId}");
        Result<ContextoDeBeca> resultado = Guid.TryParse(datos["CoordinadorId"], out var coordinador)
            ? new ContextoDeBeca(coordinador, datos["NombreDelBecario"] ?? "Becario de prueba",
                datos["NombreDelPrograma"] ?? "Programa de prueba")
            : Error.NoEncontrado("No hay datos de prueba para la beca.");
        return Task.FromResult(resultado);
    }
}
