using System.Collections.Concurrent;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.Logging;

namespace Ascenso.Gateway.Tests;

public sealed record PeticionCapturada(
    string Metodo,
    string Ruta,
    string Consulta,
    string? Authorization,
    string? CorrelacionId);

/// <summary>Backend HTTP de prueba que captura lo que YARP le reenvía.</summary>
public sealed class BackendFalso : IAsyncDisposable
{
    private readonly WebApplication _app;
    private readonly ConcurrentQueue<PeticionCapturada> _peticiones = new();

    public string Url { get; private set; } = string.Empty;

    public Action<HttpResponse>? ConfigurarRespuesta { get; set; }

    private BackendFalso(WebApplication app)
    {
        _app = app;
    }

    public static async Task<BackendFalso> IniciarAsync()
    {
        var builder = WebApplication.CreateBuilder();
        builder.WebHost.UseUrls("http://127.0.0.1:0");
        builder.Logging.ClearProviders();
        var app = builder.Build();
        var backend = new BackendFalso(app);

        app.Run(async contexto =>
        {
            backend._peticiones.Enqueue(new PeticionCapturada(
                contexto.Request.Method,
                contexto.Request.Path.Value ?? string.Empty,
                contexto.Request.QueryString.Value ?? string.Empty,
                contexto.Request.Headers.Authorization.FirstOrDefault(),
                contexto.Request.Headers["X-Correlation-Id"].FirstOrDefault()));

            contexto.Response.StatusCode = StatusCodes.Status200OK;
            contexto.Response.ContentType = "application/json";
            backend.ConfigurarRespuesta?.Invoke(contexto.Response);
            await contexto.Response.WriteAsync("{\"ok\":true}");
        });

        await app.StartAsync();
        backend.Url = app.Urls.First();
        return backend;
    }

    public IReadOnlyList<PeticionCapturada> Peticiones => _peticiones.ToArray();

    public PeticionCapturada UltimaPeticion => _peticiones.LastOrDefault()
        ?? throw new InvalidOperationException("El backend no recibió ninguna petición.");

    public void Reiniciar()
    {
        ConfigurarRespuesta = null;
        while (_peticiones.TryDequeue(out _))
        {
        }
    }

    public async ValueTask DisposeAsync()
    {
        await _app.StopAsync();
        await _app.DisposeAsync();
    }
}
