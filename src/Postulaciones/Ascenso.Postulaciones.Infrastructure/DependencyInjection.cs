using Ascenso.Postulaciones.Application.Abstracciones;
using Ascenso.Postulaciones.Infrastructure.Adaptadores;
using Ascenso.Postulaciones.Infrastructure.Contexto;
using Ascenso.Postulaciones.Infrastructure.Mensajeria;
using Ascenso.Postulaciones.Infrastructure.Persistencia;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;

namespace Ascenso.Postulaciones.Infrastructure;

public static class DependencyInjection
{
    public static IServiceCollection AddInfrastructure(
        this IServiceCollection services,
        IConfiguration configuration,
        bool usarAdaptadoresSimulados = false)
    {
        var connectionString = configuration.GetConnectionString("Postulaciones")
            ?? "Host=localhost;Database=ascenso;Username=postgres;Password=postgres";

        services.AddDbContext<PostulacionesDbContext>(options =>
            options.UseNpgsql(connectionString, npgsql =>
                    npgsql.MigrationsHistoryTable("__ef_migrations_history", PostulacionesDbContext.Esquema))
                .UseSnakeCaseNamingConvention());

        services.AddSingleton<IReloj, RelojSistema>();
        services.AddSingleton<ICifradorDeDatos, CifradorBase64Simple>();
        services.AddScoped<ContextoDeUsuario>();
        services.AddScoped<IContextoDeUsuario>(sp => sp.GetRequiredService<ContextoDeUsuario>());
        services.AddScoped<IRepositorioDePostulantes, RepositorioDePostulantes>();
        services.AddScoped<IUnidadDeTrabajo, UnidadDeTrabajo>();
        services.AddScoped<DespachadorDeOutbox>();

        if (usarAdaptadoresSimulados)
        {
            services.AddScoped<IConvenios, ConveniosSimuladoAdapter>();
            services.AddScoped<ICalendarioAcademico, CalendarioAcademicoSimuladoAdapter>();
        }
        else
        {
            var area3Url = configuration["AREA3_PROGRAMAS_URL"] ?? "http://localhost:5003";
            var area7Url = configuration["AREA7_CALENDARIO_URL"] ?? "http://localhost:5007";

            services.AddHttpClient<IConvenios, ConveniosHttpAdapter>(c => c.BaseAddress = new Uri(area3Url));
            services.AddHttpClient<ICalendarioAcademico, CalendarioAcademicoHttpAdapter>(c => c.BaseAddress = new Uri(area7Url));
        }

        return services;
    }
}
