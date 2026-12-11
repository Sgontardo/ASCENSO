using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using System.Text.Json.Serialization;
using Ascenso.Desembolsos.Application.Revisiones;
using Ascenso.Desembolsos.Domain.Comun;
using Microsoft.Extensions.Configuration;

namespace Ascenso.Desembolsos.Infrastructure.Revisiones;

public sealed class ContextoDeBecaAdapter(HttpClient http, IConfiguration config) : IContextoDeBecaPort
{
    public async Task<Result<ContextoDeBeca>> Obtener(Guid becaId, Guid programaId, CancellationToken ct)
    {
        var fallo = new Error("RevisionDeSuspension.ContextoNoDisponible", "No se pudo consultar el contexto de la beca.");
        try
        {
            var realm = Uri.EscapeDataString(config["KEYCLOAK_REALM"] ?? "ascenso");
            using var formulario = new FormUrlEncodedContent(new Dictionary<string, string>
            {
                ["grant_type"] = "client_credentials", ["client_id"] = config["REVISIONES_CLIENT_ID"]!,
                ["client_secret"] = config["REVISIONES_CLIENT_SECRET"]!
            });
            using var respuesta = await http.PostAsync(Ruta("KEYCLOAK_URL", $"realms/{realm}/protocol/openid-connect/token"),
                formulario, ct);
            respuesta.EnsureSuccessStatusCode();
            var token = await respuesta.Content.ReadFromJsonAsync<Token>(ct);
            if (string.IsNullOrWhiteSpace(token?.Valor))
                return fallo;
            var programa = await Leer<Programa>("REVISIONES_PROGRAMAS_URL", $"internos/programas/{programaId}/responsable", token.Valor, ct);
            var beca = await Leer<Titular>("REVISIONES_GESTION_BECAS_URL", $"internos/becas/{becaId}/titular", token.Valor, ct);
            if (programa is null || programa.CoordinadorId == Guid.Empty || beca is null || beca.ProgramaId != programaId ||
                beca.PersonaId == Guid.Empty)
                return fallo;
            var perfil = await Leer<Perfil>("REVISIONES_POSTULACIONES_URL", $"internos/personas/{beca.PersonaId}/nombre", token.Valor, ct);
            return perfil is null ? fallo : Result.Exito(new ContextoDeBeca(programa.CoordinadorId, perfil.Nombre, programa.Nombre));
        }
        catch (Exception ex) when (ex is HttpRequestException or JsonException or UriFormatException ||
            ex is OperationCanceledException && !ct.IsCancellationRequested)
        {
            return fallo;
        }
    }

    private async Task<T?> Leer<T>(string clave, string ruta, string token, CancellationToken ct)
    {
        using var solicitud = new HttpRequestMessage(HttpMethod.Get, Ruta(clave, ruta));
        solicitud.Headers.Authorization = new AuthenticationHeaderValue("Bearer", token);
        using var respuesta = await http.SendAsync(solicitud, ct);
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
