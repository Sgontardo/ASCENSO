using System.Security.Cryptography;
using Ascenso.Evaluacion.Infrastructure.Persistencia;
using Ascenso.Postulaciones.Infrastructure.Persistencia;
using Ascenso.Programas.Infrastructure.Persistence;
using Ascenso.Programas.Infrastructure.Persistence.Conversiones;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Npgsql;

namespace Ascenso.Demo.Areas123;

public sealed record IdentidadesAreas123(
    Guid DireccionId,
    Guid CoordinadorId,
    Guid FinanzasId,
    Guid Evaluador1Id,
    Guid Evaluador2Id,
    Guid PostulanteCuentaId,
    Guid BecarioCuentaId);

public sealed record PeriodoDemo(Guid Id, string Codigo);

public sealed record CadenasDeConexion(string Programas, string Postulacion, string Evaluacion);

public sealed class ContextoAreas123
{
    private readonly IConfiguration _configuracion;
    private readonly string _claveCifradoProgramas;

    private ContextoAreas123(
        Guid programaId,
        IdentidadesAreas123 identidades,
        PeriodoDemo periodoActual,
        Guid periodoAnteriorId,
        string periodoAnteriorCodigo,
        ManifiestoAreas123 manifiesto,
        bool aislado,
        DateTimeOffset ahora,
        CifradorAesGcm cifradorDePostulaciones,
        IConfiguration configuracion,
        string claveCifradoProgramas)
    {
        ProgramaId = programaId;
        Identidades = identidades;
        PeriodoActual = periodoActual;
        PeriodoAnteriorId = periodoAnteriorId;
        PeriodoAnteriorCodigo = periodoAnteriorCodigo;
        Manifiesto = manifiesto;
        Aislado = aislado;
        Ahora = ahora;
        CifradorDePostulaciones = cifradorDePostulaciones;
        _configuracion = configuracion;
        _claveCifradoProgramas = claveCifradoProgramas;
    }

    public Guid ProgramaId { get; }
    public IdentidadesAreas123 Identidades { get; }
    public PeriodoDemo PeriodoActual { get; }
    public Guid PeriodoAnteriorId { get; }
    public string PeriodoAnteriorCodigo { get; }
    public ManifiestoAreas123 Manifiesto { get; }
    public bool Aislado { get; }
    public DateTimeOffset Ahora { get; }
    public CifradorAesGcm CifradorDePostulaciones { get; }

    public static ContextoAreas123 CrearAislado(
        ManifiestoAreas123? manifiesto = null,
        IDictionary<string, string?>? valores = null,
        DateTimeOffset? ahora = null)
    {
        manifiesto ??= ManifiestoAreas123.Cargar();
        var diccionario = new Dictionary<string, string?>(StringComparer.OrdinalIgnoreCase);
        if (valores is not null)
            foreach (var par in valores) diccionario[par.Key] = par.Value;

        if (string.IsNullOrWhiteSpace(diccionario.GetValueOrDefault("PROGRAMAS_CLAVE_CIFRADO")))
            diccionario["PROGRAMAS_CLAVE_CIFRADO"] = Convert.ToBase64String(RandomNumberGenerator.GetBytes(32));

        // En modo aislado no se fija POSTULACIONES_CLAVE_CIFRADO para que el cifrador use una clave efímera.
        var configuracion = LectorDeEnv.ConstruirConfiguracion(diccionario, incluirEntorno: false);
        var programaId = Identificadores.ProgramaPrincipal(configuracion, aislado: true);
        var cifrador = CifradorAesGcm.DesdeConfiguracion(configuracion, permitirClaveEfimera: true);
        var identidades = new IdentidadesAreas123(
            Ids.DireccionId, Ids.CoordinadorId, Ids.FinanzasId, Ids.Evaluador1Id, Ids.Evaluador2Id,
            Ids.PostulanteCuentaAisladaId, Ids.BecarioCuentaAisladaId);
        var periodoActual = new PeriodoDemo(Ids.PeriodoActualAisladoId, manifiesto.CicloEnCurso.PeriodoActualCodigo);

        var contexto = new ContextoAreas123(
            programaId, identidades, periodoActual, Ids.PeriodoAnteriorId,
            manifiesto.CicloConsolidado.PeriodoAnteriorCodigo,
            manifiesto, true, ahora ?? DateTimeOffset.UtcNow, cifrador, configuracion,
            diccionario["PROGRAMAS_CLAVE_CIFRADO"]!);
        contexto.ConfigurarCifradoDeProgramas();
        return contexto;
    }

    public static async Task<ContextoAreas123> CrearDemoLocalAsync(
        IReadOnlyDictionary<string, string?> valoresEnv,
        ManifiestoAreas123? manifiesto = null,
        DateTimeOffset? ahora = null,
        CancellationToken ct = default)
    {
        manifiesto ??= ManifiestoAreas123.Cargar();
        var diccionario = new Dictionary<string, string?>(StringComparer.OrdinalIgnoreCase);
        foreach (var par in valoresEnv) diccionario[par.Key] = par.Value;
        foreach (var par in LectorDeEnv.LeerEntornoSinSecretos()) diccionario[par.Key] = par.Value;

        var configuracion = LectorDeEnv.ConstruirConfiguracion(diccionario, incluirEntorno: false);
        var programaId = Identificadores.ProgramaPrincipal(configuracion, aislado: false);
        var cifrador = CifradorAesGcm.DesdeConfiguracion(configuracion, permitirClaveEfimera: false);
        var (identidades, periodoActual) = await ResolvedorDeIdentidades.ResolverDemoLocalAsync(configuracion, programaId, ct);
        var claveProgramas = configuracion[CifradoDeDatosSensibles.ClaveDeConfiguracion];
        if (string.IsNullOrWhiteSpace(claveProgramas))
            throw new InvalidOperationException(
                $"Falta {CifradoDeDatosSensibles.ClaveDeConfiguracion} en el entorno para cifrar los datos bancarios de la universidad.");

        var contexto = new ContextoAreas123(
            programaId, identidades, periodoActual, Ids.PeriodoAnteriorId,
            manifiesto.CicloConsolidado.PeriodoAnteriorCodigo,
            manifiesto, false, ahora ?? DateTimeOffset.UtcNow, cifrador, configuracion, claveProgramas);
        contexto.ConfigurarCifradoDeProgramas();
        return contexto;
    }

    public CadenasDeConexion CrearCadenasDemoLocal()
    {
        var puerto = int.TryParse(_configuracion["POSTGRES_PORT"], out var valor) ? valor : 5432;
        var usuario = _configuracion["POSTGRES_USER"];
        var contrasena = _configuracion["POSTGRES_PASSWORD"];
        if (string.IsNullOrWhiteSpace(usuario) || string.IsNullOrWhiteSpace(contrasena))
            throw new InvalidOperationException("Faltan POSTGRES_USER o POSTGRES_PASSWORD en el entorno local.");

        string Para(string baseDatos) => new NpgsqlConnectionStringBuilder
        {
            Host = "127.0.0.1",
            Port = puerto,
            Username = usuario,
            Password = contrasena,
            Database = baseDatos
        }.ConnectionString;

        return new CadenasDeConexion(
            Para("ascenso_programas"),
            Para("ascenso_postulacion"),
            Para("ascenso_evaluacion"));
    }

    public void ConfigurarCifradoDeProgramas() => CifradoDeDatosSensibles.ConfigurarDesde(_claveCifradoProgramas);

    public BecasDbContext CrearContextoProgramas(string cadena)
    {
        ConfigurarCifradoDeProgramas();
        var builder = new DbContextOptionsBuilder<BecasDbContext>();
        BecasDbContext.Opciones(builder, cadena);
        return new BecasDbContext(builder.Options);
    }

    public PostulacionesDbContext CrearContextoPostulacion(string cadena) =>
        new(new DbContextOptionsBuilder<PostulacionesDbContext>()
            .UseNpgsql(cadena, npgsql => npgsql.MigrationsHistoryTable("__ef_migrations_history", PostulacionesDbContext.Esquema))
            .UseSnakeCaseNamingConvention()
            .Options);

    public EvaluacionDbContext CrearContextoEvaluacion(string cadena) =>
        new(new DbContextOptionsBuilder<EvaluacionDbContext>()
            .UseNpgsql(cadena, npgsql => npgsql.MigrationsHistoryTable("__historial_migraciones", EvaluacionDbContext.Esquema))
            .UseSnakeCaseNamingConvention()
            .Options);
}
