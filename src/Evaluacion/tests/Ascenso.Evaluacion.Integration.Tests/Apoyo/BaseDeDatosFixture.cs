using Ascenso.Evaluacion.Application;
using Ascenso.Evaluacion.Application.Abstracciones;
using Ascenso.Evaluacion.Domain.Comites;
using Ascenso.Evaluacion.Domain.Comun;
using Ascenso.Evaluacion.Domain.Rankings;
using Ascenso.Evaluacion.Infrastructure;
using Ascenso.Evaluacion.Infrastructure.Contexto;
using Ascenso.Evaluacion.Infrastructure.Identidad;
using Ascenso.Evaluacion.Infrastructure.Persistencia;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using NSubstitute;
using Testcontainers.PostgreSql;

namespace Ascenso.Evaluacion.Integration.Tests.Apoyo;

/// <summary>
/// PostgreSQL real en un contenedor (Testcontainers), con la migración aplicada. Se comparte entre
/// las pruebas de la colección; cada prueba usa sus propios programas para no interferir.
/// </summary>
public sealed class BaseDeDatosFixture : IAsyncLifetime
{
    private readonly PostgreSqlContainer _contenedor = new PostgreSqlBuilder()
        .WithImage("postgres:16-alpine")
        .WithDatabase("evaluacion")
        .Build();

    /// <summary>Directorio de evaluadores simulado y compartido: cada prueba registra a sus candidatos.</summary>
    public IDirectorioDeEvaluadores Directorio { get; } = Substitute.For<IDirectorioDeEvaluadores>();

    /// <summary>Catálogo de ciclos del Área 1 simulado y compartido: cada prueba registra sus ciclos.</summary>
    public ICatalogoDeCiclos Catalogo { get; } = Substitute.For<ICatalogoDeCiclos>();

    /// <summary>Postulaciones En evaluación del Área 1, compartidas: cada prueba registra las de sus ciclos (HU-16).</summary>
    public PostulacionesEnMemoria Postulaciones { get; } = new();

    /// <summary>Condiciones de otorgamiento del Área 3, compartidas: cada prueba registra las de sus ciclos (HU-20).</summary>
    public CondicionesEnMemoria Condiciones { get; } = new();

    /// <summary>Conflictos del Coordinador del Área 7 (HU-22): por defecto, sin conflicto; cada prueba lo ajusta.</summary>
    public IConflictosDelCoordinador ConflictosDelCoordinador { get; } = Substitute.For<IConflictosDelCoordinador>();

    public string CadenaDeConexion => _contenedor.GetConnectionString();

    public async Task InitializeAsync()
    {
        await _contenedor.StartAsync();
        ConflictosDelCoordinador.Obtener(
                Arg.Any<UsuarioId>(), Arg.Any<PostulanteId>(), Arg.Any<CancellationToken>())
            .Returns(Result.Exito(new ConflictosDelDecisor()));
        await using var servicios = CrearServicios();
        await using var alcance = servicios.CreateAsyncScope();
        await alcance.ServiceProvider.GetRequiredService<EvaluacionDbContext>().Database.MigrateAsync();
    }

    public Task DisposeAsync() => _contenedor.DisposeAsync().AsTask();

    public IConfiguration Configuracion() => new ConfigurationBuilder()
        .AddInMemoryCollection(new Dictionary<string, string?> { ["ConnectionStrings:Evaluacion"] = CadenaDeConexion, ["Keycloak:UsarDirectorioSimulado"] = "true", ["CatalogoDeCiclos:UsarSimulado"] = "true", ["CatalogoDePostulaciones:UsarSimulado"] = "true", ["ConsultaDeExpediente:UsarSimulada"] = "true", ["CondicionesDelPrograma:UsarSimulado"] = "true", ["ConflictosDelCoordinador:UsarSimulado"] = "true" })
        .Build();

    /// <summary>Aplicación + infraestructura reales, con el directorio de evaluadores simulado.</summary>
    public ServiceProvider CrearServicios(Action<IServiceCollection>? ajustes = null)
    {
        var services = new ServiceCollection();
        services.AddLogging();
        services.AgregarAplicacion();
        services.AgregarInfraestructura(Configuracion());
        services.RemoveAll<IDirectorioDeEvaluadores>();
        services.AddSingleton(Directorio);
        services.RemoveAll<ICatalogoDePostulaciones>();
        services.AddSingleton<ICatalogoDePostulaciones>(Postulaciones);
        services.RemoveAll<ICondicionesDelPrograma>();
        services.AddSingleton<ICondicionesDelPrograma>(Condiciones);
        services.RemoveAll<IConflictosDelCoordinador>();
        services.AddSingleton(ConflictosDelCoordinador);
        // Los servicios directos de persistencia no tienen request HTTP: autorizan con el perfil base del usuario.
        services.RemoveAll<IAutorizacion>();
        services.AddScoped<IAutorizacion, AutorizacionDePrueba>();
        ajustes?.Invoke(services);
        return services.BuildServiceProvider();
    }

    /// <summary>Registra un candidato en el directorio simulado (persona con rol de Miembro del comité).</summary>
    public MiembroCandidato Candidato(string nombre, TipoDeMiembro tipo)
    {
        var candidato = new MiembroCandidato(UsuarioId.Nuevo(), nombre, tipo);
        Directorio.Obtener(candidato.UsuarioId, Arg.Any<CancellationToken>()).Returns(candidato);
        return candidato;
    }

    /// <summary>Registra un ciclo de postulación del programa en el catálogo simulado (HU-03).</summary>
    public CicloId Ciclo(ProgramaId programa, DateTimeOffset apertura)
    {
        var ciclo = CicloId.Nuevo();
        Catalogo.Obtener(ciclo, Arg.Any<CancellationToken>()).Returns(new CicloDePostulacion(ciclo, programa, apertura));
        return ciclo;
    }
}

/// <summary>Autorización de prueba para alcances directos (sin HTTP): mismo perfil base D-A7-08 del rol actual.</summary>
internal sealed class AutorizacionDePrueba(IUsuarioActual usuario) : IAutorizacion
{
    private static readonly IReadOnlySet<string> TodosLosPermisos = new HashSet<string>(StringComparer.Ordinal)
    {
        PermisosDeEvaluacion.ConformarComite, PermisosDeEvaluacion.ConfigurarRubrica,
        PermisosDeEvaluacion.AsignarEvaluadores, PermisosDeEvaluacion.CerrarRevision,
        PermisosDeEvaluacion.EmitirRanking, PermisosDeEvaluacion.ResolverCasosLimite,
        PermisosDeEvaluacion.EvaluarPostulaciones, PermisosDeEvaluacion.VerDatosSocioeconomicos
    };

    public Task<ContextoDeAutorizacion?> ObtenerContextoAsync(Guid usuarioId, CancellationToken ct = default)
    {
        // Las pruebas de fallo atómico de bitácora ponen el rol en null para violar la restricción NOT NULL;
        // se deja pasar la autorización para que el comando llegue a confirmar y falle en la base.
        if (usuario.Rol is null)
            return Task.FromResult<ContextoDeAutorizacion?>(new ContextoDeAutorizacion(
                usuarioId, true, "Coordinador", TodosLosPermisos, "Todos", new HashSet<Guid>()));

        return Task.FromResult<ContextoDeAutorizacion?>(PerfilDeAutorizacionBase.Desde(
            usuarioId, usuario.Rol, usuario.ProgramasACargo.Select(p => p.Valor)));
    }
}

[CollectionDefinition(Nombre)]
public sealed class ColeccionBaseDeDatos : ICollectionFixture<BaseDeDatosFixture>
{
    public const string Nombre = "BaseDeDatos";
}

internal static class ExtensionesDePrueba
{
    /// <summary>Crea un alcance (como una solicitud HTTP) con un Coordinador a cargo de los programas dados.</summary>
    public static AsyncServiceScope ComoCoordinador(this ServiceProvider servicios, params ProgramaId[] programas)
    {
        var alcance = servicios.CreateAsyncScope();
        alcance.ServiceProvider.GetRequiredService<ContextoDeEjecucion>()
            .EstablecerUsuario(UsuarioId.Nuevo(), "Coordinador", programas, tiene2FA: true);
        return alcance;
    }

    /// <summary>Crea un alcance (como una solicitud HTTP) con el Miembro del comité indicado, con 2FA (HU-17).</summary>
    public static AsyncServiceScope ComoEvaluador(this ServiceProvider servicios, UsuarioId evaluador)
    {
        var alcance = servicios.CreateAsyncScope();
        alcance.ServiceProvider.GetRequiredService<ContextoDeEjecucion>()
            .EstablecerUsuario(evaluador, "MiembroDelComite", Array.Empty<ProgramaId>(), tiene2FA: true);
        return alcance;
    }
}
