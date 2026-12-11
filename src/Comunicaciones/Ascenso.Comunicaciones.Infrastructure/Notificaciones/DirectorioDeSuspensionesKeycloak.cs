using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using Ascenso.Comunicaciones.Application.Notificaciones;
using Ascenso.Comunicaciones.Domain.Comun;
using Ascenso.Comunicaciones.Domain.Notificaciones;
using Ascenso.Comunicaciones.Infrastructure.Consultas;
using Ascenso.Comunicaciones.Infrastructure.Persistencia;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;

namespace Ascenso.Comunicaciones.Infrastructure.Notificaciones;

internal sealed class DirectorioDeSuspensionesKeycloak(HttpClient http, ComunicacionesDbContext db,
    IConfiguration config) : IDirectorioDeSuspensiones
{
    private static readonly Error Pendiente = new("Integracion.DirectorioDeSuspensionesPendiente",
        "La cuenta del becario o el directorio financiero aún no está disponible.");
    private sealed record Cuenta(Guid Id, bool Enabled, string Username, string? FirstName, string? LastName, string? Email);

    public async Task<Result<IReadOnlyList<DestinatarioResuelto>>> ResolverAsync(DestinatarioSolicitado destinatario,
        CancellationToken ct = default)
    {
        var url = config["KEYCLOAK_URL"]?.TrimEnd('/');
        var secreto = config["COMUNICACIONES_DIRECTORIO_CLIENT_SECRET"];
        if (string.IsNullOrWhiteSpace(url) || string.IsNullOrWhiteSpace(secreto)) return Pendiente;

        var realm = Uri.EscapeDataString(config["KEYCLOAK_REALM"] ?? "ascenso");
        var usuarios = new List<Cuenta>();
        try
        {
            using var credenciales = new FormUrlEncodedContent(new Dictionary<string, string>
            {
                ["grant_type"] = "client_credentials", ["client_id"] = "comunicaciones-directorio", ["client_secret"] = secreto
            });
            using var respuesta = await http.PostAsync($"{url}/realms/{realm}/protocol/openid-connect/token", credenciales, ct);
            respuesta.EnsureSuccessStatusCode();
            var token = await respuesta.Content.ReadFromJsonAsync<JsonElement>(ct);
            http.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", token.GetProperty("access_token").GetString());
            var baseAdmin = $"{url}/admin/realms/{realm}";
            if (destinatario.Clase == ClaseDeDestinatario.Becario)
            {
                var cuenta = await db.Set<CuentaDeBecario>().AsNoTracking()
                    .SingleOrDefaultAsync(c => c.BecarioId == destinatario.Id, ct);
                if (cuenta is null) return Pendiente;
                var usuario = await http.GetFromJsonAsync<Cuenta>($"{baseAdmin}/users/{cuenta.UsuarioId}", ct);
                if (usuario is null || usuario.Id != cuenta.UsuarioId) return Pendiente;
                usuarios.Add(usuario);
            }
            else if (destinatario.Rol == "AdministradorFinanciero")
            {
                const int tamano = 100;
                for (var inicio = 0; ; inicio += tamano)
                {
                    var pagina = await http.GetFromJsonAsync<Cuenta[]>(
                        $"{baseAdmin}/roles/AdministradorFinanciero/users?first={inicio}&max={tamano}", ct);
                    if (pagina is null) return Pendiente;
                    usuarios.AddRange(pagina);
                    if (pagina.Length < tamano) break;
                }
            }
            else return Pendiente;
        }
        catch (Exception ex) when (ex is HttpRequestException or JsonException || ex is OperationCanceledException && !ct.IsCancellationRequested)
        {
            return Pendiente;
        }
        var tipo = destinatario.Clase == ClaseDeDestinatario.Becario ? TipoDeDestinatario.Becario : TipoDeDestinatario.Interno;
        return Result.Exito<IReadOnlyList<DestinatarioResuelto>>(usuarios.Where(u => u.Enabled).Select(u =>
        {
            var nombre = $"{u.FirstName} {u.LastName}".Trim();
            return new DestinatarioResuelto(new UsuarioId(u.Id), tipo, nombre.Length == 0 ? u.Username : nombre, u.Email);
        }).ToList());
    }
}
