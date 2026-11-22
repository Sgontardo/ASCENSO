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
