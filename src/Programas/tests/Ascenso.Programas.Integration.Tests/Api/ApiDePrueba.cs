using System.Net.Http.Json;
using System.Text.Json;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Ascenso.Programas.Integration.Tests.Apoyo;

namespace Ascenso.Programas.Integration.Tests.Api;

/// <summary>
/// API real (Program.cs) sobre el PostgreSQL de Testcontainers, en entorno Development (aplica la migración al
/// arrancar). Las pruebas usan datos únicos (nombres e identificaciones aleatorios) porque comparten la base.
/// </summary>
public sealed class ApiDePrueba : WebApplicationFactory<Program>
{
    private readonly BaseDeDatosFixture _bd;

    public ApiDePrueba(BaseDeDatosFixture bd) => _bd = bd;

    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        builder.UseEnvironment("Development");
        builder.UseSetting("ConnectionStrings:Programas", _bd.CadenaDeConexion);
    }

    /// <summary>
    /// HU-29 (tarea 5.3): registrar un programa exige donantes registrados y activos. Registra uno por la API como
    /// Administrador Financiero con 2FA y devuelve su id.
    /// </summary>
    public async Task<Guid> RegistrarDonanteAsync(string? identificacion = null, string nombre = "Donante de prueba")
    {
        var respuesta = await Cliente("AdministradorFinanciero").PostAsJsonAsync("/api/donantes", new
        {
            Nombre = nombre,
            Tipo = 1, // Empresa
            Identificacion = identificacion ?? IdentificacionNueva(),
            Contacto = new { Persona = "Ana Pérez", Correo = "ana@empresa.com", Telefono = "0212-5551234" }
        });
        respuesta.EnsureSuccessStatusCode();
        return (await respuesta.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("id").GetGuid();
    }

    /// <summary>RIF de empresa válido y distinto en cada llamada.</summary>
    public static string IdentificacionNueva() => "J" + Random.Shared.NextInt64(100_000_000, 1_000_000_000);

    public HttpClient Cliente(string tipoDeUsuario, bool con2FA = true, Guid? usuarioId = null)
    {
        var client = CreateClient();
        client.DefaultRequestHeaders.Add("X-Test-Role", tipoDeUsuario);
        client.DefaultRequestHeaders.Add("X-Test-2FA", con2FA ? "true" : "false");
        if (usuarioId is not null)
            client.DefaultRequestHeaders.Add("X-Test-UserId", usuarioId.Value.ToString());
        return client;
    }
}
