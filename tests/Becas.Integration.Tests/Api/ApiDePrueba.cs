using System.Net.Http.Json;
using System.Text.Json;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;

namespace Becas.Integration.Tests.Api;

/// <summary>
/// API en memoria para las pruebas: entorno Development y una base SQLite nueva por ejecución,
/// para que el esquema siempre refleje el modelo actual (EnsureCreated no altera bases existentes).
/// </summary>
public sealed class ApiDePrueba : WebApplicationFactory<Program>
{
    private readonly string _archivo = Path.Combine(Path.GetTempPath(), $"becas-pruebas-{Guid.NewGuid():N}.db");

    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        builder.UseEnvironment("Development");
        builder.UseSetting("ConnectionStrings:DefaultConnection", $"Data Source={_archivo}");
    }

    protected override void Dispose(bool disposing)
    {
        base.Dispose(disposing);
        Microsoft.Data.Sqlite.SqliteConnection.ClearAllPools();
        try { File.Delete(_archivo); } catch (IOException) { /* el archivo temporal se limpia en la próxima ejecución */ }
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
