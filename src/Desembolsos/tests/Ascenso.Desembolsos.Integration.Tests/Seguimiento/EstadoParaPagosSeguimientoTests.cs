using System.Diagnostics;
using Ascenso.Desembolsos.Application.Abstracciones;
using Ascenso.Desembolsos.Domain.Calendario;
using Ascenso.Desembolsos.Domain.Comun;
using Ascenso.Desembolsos.Infrastructure.Seguimiento;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Hosting.Server;
using Microsoft.AspNetCore.Hosting.Server.Features;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using NSubstitute;

namespace Ascenso.Desembolsos.Integration.Tests.Seguimiento;

/// <summary>Servidor HTTP real en loopback (puerto efímero) para verificar timeout, sin reintentos y fail-closed.</summary>
internal sealed class ServidorSeguimientoSimulado : IAsyncDisposable
{
    private readonly WebApplication _app;
    private int _peticiones;

    private ServidorSeguimientoSimulado(WebApplication app, string urlBase)
    {
        _app = app;
        UrlBase = urlBase;
    }

    public string UrlBase { get; }
    public int Peticiones => Volatile.Read(ref _peticiones);
    public string? UltimaRuta { get; private set; }
    public Func<HttpContext, Task> Responder { get; set; } =
        ctx => ctx.Response.WriteAsync("{\"estado\":\"Activa\"}");

    public void ReiniciarConteo() => Interlocked.Exchange(ref _peticiones, 0);

    public static async Task<ServidorSeguimientoSimulado> IniciarAsync()
    {
        var builder = WebApplication.CreateBuilder();
        builder.Logging.ClearProviders();
        builder.WebHost.UseUrls("http://127.0.0.1:0");

        var app = builder.Build();
        ServidorSeguimientoSimulado? instancia = null;
        app.Run(async ctx =>
        {
            Interlocked.Increment(ref instancia!._peticiones);
            instancia.UltimaRuta = ctx.Request.Path + ctx.Request.QueryString;
            await instancia.Responder(ctx);
        });

        await app.StartAsync();
        var direccion = app.Services.GetRequiredService<IServer>()
            .Features.Get<IServerAddressesFeature>()!.Addresses.Single();
        instancia = new ServidorSeguimientoSimulado(app, direccion);
        return instancia;
    }

    public async ValueTask DisposeAsync()
    {
        await _app.StopAsync();
        await _app.DisposeAsync();
    }
}

public class EstadoParaPagosSeguimientoTests : IAsyncLifetime
{
    private ServidorSeguimientoSimulado _servidor = null!;
    private readonly BecaId _becaId = BecaId.Nuevo();

    public async Task InitializeAsync() => _servidor = await ServidorSeguimientoSimulado.IniciarAsync();
    public async Task DisposeAsync() => await _servidor.DisposeAsync();

    private ServiceProvider CrearProveedor(string? url = null, int timeoutMs = 2000)
    {
        var config = new ConfigurationBuilder()
            .AddInMemoryCollection(new Dictionary<string, string?>
            {
                [SeguimientoExtensions.ClaveUrl] = url ?? _servidor.UrlBase,
                [SeguimientoExtensions.ClaveTimeoutMs] = timeoutMs.ToString()
            })
            .Build();

        var servicios = new ServiceCollection();
        servicios.AddSingleton(Substitute.For<IUsuarioActual>());
        servicios.AgregarConsultaEstadoBeca(config, esDesarrollo: false);
        return servicios.BuildServiceProvider();
    }

    [Theory]
    [InlineData("Activa", null, EstadoDeBecaParaCalendario.Activa)]
    [InlineData("Renovada", null, EstadoDeBecaParaCalendario.Renovada)]
    [InlineData("Suspendida", "Bajo promedio", EstadoDeBecaParaCalendario.Suspendida)]
    [InlineData("Revocada", "Incumplimiento", EstadoDeBecaParaCalendario.Revocada)]
    [InlineData("Concluida", null, EstadoDeBecaParaCalendario.Concluida)]
    public async Task EstadoParaPagos_devuelve_el_estado_y_motivo_sin_reintentos(
        string estadoTexto, string? motivo, EstadoDeBecaParaCalendario esperado)
    {
        _servidor.ReiniciarConteo();
        _servidor.Responder = async ctx =>
        {
            ctx.Response.ContentType = "application/json";
            await ctx.Response.WriteAsync(motivo is null
                ? $"{{\"estado\":\"{estadoTexto}\"}}"
                : $"{{\"estado\":\"{estadoTexto}\",\"motivo\":\"{motivo}\"}}");
        };

        await using var sp = CrearProveedor();
        using var alcance = sp.CreateScope();
        var consulta = alcance.ServiceProvider.GetRequiredService<IConsultaEstadoBeca>();

        var r = await consulta.EstadoParaPagosAsync(_becaId, CancellationToken.None);

        r.EsExito.Should().BeTrue();
        r.Valor.Should().Be(new EstadoBecaParaPagos(_becaId, esperado, motivo));
        _servidor.Peticiones.Should().Be(1);
        _servidor.UltimaRuta.Should().Be($"/api/seguimiento/becas/{_becaId.Valor}/estado-para-pagos");
    }

    [Theory]
    [InlineData(503)]
    [InlineData(500)]
    [InlineData(404)]
    public async Task Respuesta_de_error_HTTP_produce_EstadoDeBecaNoVerificable_sin_reintentar(int statusCode)
    {
        _servidor.ReiniciarConteo();
        _servidor.Responder = ctx =>
        {
            ctx.Response.StatusCode = statusCode;
            return Task.CompletedTask;
        };

        await using var sp = CrearProveedor();
        using var alcance = sp.CreateScope();
        var consulta = alcance.ServiceProvider.GetRequiredService<IConsultaEstadoBeca>();

        var r = await consulta.EstadoParaPagosAsync(_becaId, CancellationToken.None);

        r.EsFallo.Should().BeTrue();
        r.Error.Should().Be(CalendarioErrors.EstadoDeBecaNoVerificable);
        _servidor.Peticiones.Should().Be(1, "la consulta síncrona antes del pago no debe reintentar");
    }

    [Theory]
    [InlineData("{\"estado\":\"Inventado\"}")]
    [InlineData("{\"estado\":\"1\"}")]
    [InlineData("{}")]
    [InlineData("no-es-json")]
    public async Task Respuesta_desconocida_o_corrupta_produce_EstadoDeBecaNoVerificable(string cuerpo)
    {
        _servidor.ReiniciarConteo();
        _servidor.Responder = async ctx =>
        {
            ctx.Response.ContentType = "application/json";
            await ctx.Response.WriteAsync(cuerpo);
        };

        await using var sp = CrearProveedor();
        using var alcance = sp.CreateScope();
        var consulta = alcance.ServiceProvider.GetRequiredService<IConsultaEstadoBeca>();

        var r = await consulta.EstadoParaPagosAsync(_becaId, CancellationToken.None);

        r.EsFallo.Should().BeTrue();
        r.Error.Should().Be(CalendarioErrors.EstadoDeBecaNoVerificable);
        _servidor.Peticiones.Should().Be(1);
    }

    [Fact]
    public async Task Tiempo_de_espera_agotado_produce_EstadoDeBecaNoVerificable_sin_reintentar()
    {
        _servidor.ReiniciarConteo();
        _servidor.Responder = async ctx => await Task.Delay(2500, ctx.RequestAborted);

        await using var sp = CrearProveedor(timeoutMs: 150);
        using var alcance = sp.CreateScope();
        var consulta = alcance.ServiceProvider.GetRequiredService<IConsultaEstadoBeca>();

        var sw = Stopwatch.StartNew();
        var r = await consulta.EstadoParaPagosAsync(_becaId, CancellationToken.None);
        sw.Stop();

        r.EsFallo.Should().BeTrue();
        r.Error.Should().Be(CalendarioErrors.EstadoDeBecaNoVerificable);
        sw.ElapsedMilliseconds.Should().BeLessThan(1500);
        _servidor.Peticiones.Should().Be(1);
    }

    [Fact]
    public async Task Servidor_inalcanzable_produce_EstadoDeBecaNoVerificable()
    {
        // Puerto cerrado luego de detener una instancia temporal.
        var efimero = await ServidorSeguimientoSimulado.IniciarAsync();
        var urlCaida = efimero.UrlBase;
        await efimero.DisposeAsync();

        await using var sp = CrearProveedor(url: urlCaida, timeoutMs: 500);
        using var alcance = sp.CreateScope();
        var consulta = alcance.ServiceProvider.GetRequiredService<IConsultaEstadoBeca>();

        var r = await consulta.EstadoParaPagosAsync(_becaId, CancellationToken.None);

        r.EsFallo.Should().BeTrue();
        r.Error.Should().Be(CalendarioErrors.EstadoDeBecaNoVerificable);
    }
}
