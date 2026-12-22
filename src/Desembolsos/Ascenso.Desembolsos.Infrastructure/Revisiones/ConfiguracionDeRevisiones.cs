using System.Globalization;
using Ascenso.Desembolsos.Application.Abstracciones;
using Ascenso.Desembolsos.Application.Revisiones;
using Ascenso.Desembolsos.Domain.Comun;
using Ascenso.Desembolsos.Domain.Revisiones;
using Ascenso.Desembolsos.Infrastructure.Seguridad;
using MediatR;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;

namespace Ascenso.Desembolsos.Infrastructure.Revisiones;

public sealed record ConfiguracionDeRevisiones(TimeZoneInfo Zona, string Cron, string EnlacePlantilla, PoliticaDeAvisos Politica)
{
    public static ConfiguracionDeRevisiones Leer(IConfiguration config)
    {
        var hora = config["AVISOS_HORA"];
        if (!TimeOnly.TryParseExact(string.IsNullOrWhiteSpace(hora) ? "08:00" : hora, "HH:mm",
                CultureInfo.InvariantCulture, DateTimeStyles.None, out var local))
            throw new InvalidOperationException("AVISOS_HORA debe tener el formato HH:mm.");
        var zona = TimeZoneInfo.FindSystemTimeZoneById(config["FUNDACION_ZONA_HORARIA"] is { Length: > 0 } id
            ? id : "America/Caracas");
        var plantilla = config["ENLACE_BECA_PLANTILLA"] is { Length: > 0 } valor
            ? valor : "{FRONTEND_URL}/seguimiento/becas/{becaId}";
        var enlace = plantilla.Replace("{FRONTEND_URL}", (config["FRONTEND_URL"] ?? "").TrimEnd('/'));
        if (!enlace.Contains("{becaId}", StringComparison.Ordinal))
            throw new InvalidOperationException("ENLACE_BECA_PLANTILLA debe contener {becaId}.");
        var intervalo = Entero(config, "AvisosDeSuspension:IntervaloEnDias", 7);
        var escalamiento = Entero(config, "AvisosDeSuspension:AvisoDesdeElCualEscala", 3);
        return new(zona, $"{local.Minute} {local.Hour} * * *", enlace, new(intervalo, escalamiento));
    }

    private static int Entero(IConfiguration config, string clave, int defecto)
    {
        var valor = config[clave];
        if (string.IsNullOrWhiteSpace(valor))
            return defecto;
        if (!int.TryParse(valor, NumberStyles.None, CultureInfo.InvariantCulture, out var numero) || numero < 1)
            throw new InvalidOperationException($"{clave} debe ser un entero positivo.");
        return numero;
    }
}

internal sealed class EjecutarAvisoDeRevision(IServiceScopeFactory scopes) : IEjecutarAvisoDeRevision
{
    public async Task<Result> Ejecutar(Guid suspensionId, CancellationToken ct)
    {
        // Precargar fuera de la transacción. El segundo scope relee la revisión bajo bloqueo.
        ContextoPrevio previo;
        await using (var lectura = scopes.CreateAsyncScope())
        {
            var sp = lectura.ServiceProvider;
            var revision = await sp.GetRequiredService<IRevisionDeSuspensionRepository>().ObtenerAsync(suspensionId, ct);
            if (revision is null)
                return Result.Exito();
            var resultado = await sp.GetRequiredService<IContextoDeBecaPort>()
                .Obtener(revision.BecaId, revision.ProgramaId, ct);
            if (resultado.EsFallo)
                return resultado.Error;
            previo = new(revision.BecaId, revision.ProgramaId, resultado.Valor);
        }

        await using var scope = scopes.CreateAsyncScope();
        return await scope.ServiceProvider.GetRequiredService<ISender>()
            .Send(new RegistrarAvisoDeRevisionVencida(suspensionId) { Contexto = previo }, ct);
    }
}

internal static class RevisionesExtensions
{
    internal static void AgregarTrabajosDeRevision(this IServiceCollection services, IConfiguration config, bool esDesarrollo)
    {
        var ajustes = ConfiguracionDeRevisiones.Leer(config);
        services.AddSingleton(ajustes);
        services.AddSingleton(ajustes.Zona);
        services.AddSingleton(ajustes.Politica);
        services.AddScoped<AlertarRevisionesDeSuspensionService>();
        services.AddSingleton<IEjecutarAvisoDeRevision, EjecutarAvisoDeRevision>();
        services.AgregarProveedorDeTokenDeServicio(config);
        services.AddHttpClient<IAlcanceDeAlertasDeRevision, AlcanceDeAlertasHttp>(http => http.Timeout = TimeSpan.FromSeconds(5))
                .ConfigurePrimaryHttpMessageHandler(() => new HttpClientHandler { AllowAutoRedirect = false })
                .AddHttpMessageHandler(sp => new ManejadorTokenDeServicio(
                    sp.GetRequiredService<ProveedorDeTokenDeServicio>(),
                    config,
                    "DESEMBOLSOS_IDENTIDAD_CLIENT_ID",
                    "DESEMBOLSOS_IDENTIDAD_CLIENT_SECRET"));
        services.RemoveAll<IRequestHandler<RegistrarAvisoDeRevisionVencida, Result>>();
        services.AddScoped<IRequestHandler<RegistrarAvisoDeRevisionVencida, Result>>(sp => new RegistrarAvisoDeRevisionVencidaHandler(
            sp.GetRequiredService<IRevisionDeSuspensionRepository>(), sp.GetRequiredService<IBecasParaPagosRepository>(),
            sp.GetRequiredService<IContextoDeBecaPort>(), sp.GetRequiredService<IAlertasDeRevisionRepository>(),
            sp.GetRequiredService<IReloj>(), ajustes.Politica, ajustes.Zona, ajustes.EnlacePlantilla));

        var urls = new[] { "REVISIONES_PROGRAMAS_URL", "REVISIONES_POSTULACIONES_URL", "REVISIONES_GESTION_BECAS_URL", "KEYCLOAK_URL" };
        var prefijos = new[] { "REVISIONES_PROGRAMAS", "REVISIONES_GESTION_BECAS", "REVISIONES_POSTULACIONES" };
        var tieneRespaldo = !string.IsNullOrWhiteSpace(config["REVISIONES_CLIENT_ID"])
            && !string.IsNullOrWhiteSpace(config["REVISIONES_CLIENT_SECRET"]);
        var faltanCredenciales = prefijos.Any(p =>
            !tieneRespaldo && (string.IsNullOrWhiteSpace(config[$"{p}_CLIENT_ID"]) || string.IsNullOrWhiteSpace(config[$"{p}_CLIENT_SECRET"])));
        if (urls.Any(clave => string.IsNullOrWhiteSpace(config[clave])) || faltanCredenciales)
        {
            if (!esDesarrollo)
                throw new InvalidOperationException("Falta configurar las consultas internas de avisos de suspensión.");
            services.AddScoped<IContextoDeBecaPort, ContextoDeBecaSimulado>();
            return;
        }
        services.AddHttpClient<IContextoDeBecaPort, ContextoDeBecaAdapter>(http => http.Timeout = TimeSpan.FromSeconds(10))
            .ConfigurePrimaryHttpMessageHandler(() => new HttpClientHandler { AllowAutoRedirect = false });
    }
}
