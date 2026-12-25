using Ascenso.Administracion.Infrastructure.Persistencia;
using Ascenso.Comunicaciones.Infrastructure.Persistencia;
using Ascenso.Reporteria.Infrastructure.Persistencia;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Npgsql;

namespace Ascenso.Demo.Areas67;

public sealed record CadenasDeConexion(string Identidad, string Comunicaciones, string Reporteria);

public sealed class ContextoAreas67
{
    private readonly IConfiguration _configuracion;

    private ContextoAreas67(
        IConfiguration configuracion,
        Guid programaId,
        ManifiestoAreas67 manifiesto,
        bool aislado,
        DateTimeOffset ahora,
        Guid cuentaPostulanteId,
        Guid cuentaBecarioId,
        Guid coordinadorId,
        Guid finanzasId)
    {
        _configuracion = configuracion;
        ProgramaId = programaId;
        Manifiesto = manifiesto;
        Aislado = aislado;
        Ahora = ahora;
        CuentaPostulanteId = cuentaPostulanteId;
        CuentaBecarioId = cuentaBecarioId;
        CoordinadorId = coordinadorId;
        FinanzasId = finanzasId;
    }

    public Guid ProgramaId { get; }
    public ManifiestoAreas67 Manifiesto { get; }
    public bool Aislado { get; }
    public DateTimeOffset Ahora { get; }
    public Guid CuentaPostulanteId { get; }
    public Guid CuentaBecarioId { get; }
    public Guid CoordinadorId { get; }
    public Guid FinanzasId { get; }

    public static ContextoAreas67 CrearAislado(
        ManifiestoAreas67? manifiesto = null,
        IDictionary<string, string?>? valores = null,
        DateTimeOffset? ahora = null)
    {
        manifiesto ??= ManifiestoAreas67.Cargar();
        var diccionario = new Dictionary<string, string?>(StringComparer.OrdinalIgnoreCase);
        if (valores is not null)
            foreach (var par in valores) diccionario[par.Key] = par.Value;
        var configuracion = LectorDeEnv.ConstruirConfiguracion(diccionario, incluirEntorno: false);
        var programaId = Identificadores.ProgramaPrincipal(configuracion, aislado: true);
        return new ContextoAreas67(
            configuracion,
            programaId,
            manifiesto,
            aislado: true,
            ahora ?? DateTimeOffset.UtcNow,
            ReferenciasAreas.PostulanteCuentaAisladaId,
            ReferenciasAreas.BecarioCuentaAisladaId,
            ReferenciasAreas.CoordinadorAisladoId,
            ReferenciasAreas.FinanzasAisladoId);
    }

    public static async Task<ContextoAreas67> CrearDemoLocalAsync(
        IReadOnlyDictionary<string, string?> valoresEnv,
        ManifiestoAreas67? manifiesto = null,
        DateTimeOffset? ahora = null,
        CancellationToken ct = default)
    {
        manifiesto ??= ManifiestoAreas67.Cargar();
        var diccionario = new Dictionary<string, string?>(StringComparer.OrdinalIgnoreCase);
        foreach (var par in valoresEnv) diccionario[par.Key] = par.Value;
        foreach (var par in LectorDeEnv.LeerEntornoSinSecretos()) diccionario[par.Key] = par.Value;

        var configuracion = LectorDeEnv.ConstruirConfiguracion(diccionario, incluirEntorno: false);
        var programaId = Identificadores.ProgramaPrincipal(configuracion, aislado: false);
        var cadena = CrearCadenaDemoLocal(configuracion, "ascenso_identidad");

        await using var conexion = new NpgsqlConnection(cadena);
        await conexion.OpenAsync(ct);

        async Task<Guid> Cuenta(string correo)
        {
            await using var comando = new NpgsqlCommand(
                "SELECT id FROM administracion.cuenta WHERE correo = @correo AND estado = 'Activa'", conexion);
            comando.Parameters.AddWithValue("correo", correo);
            var resultado = await comando.ExecuteScalarAsync(ct);
            if (resultado is not Guid id)
                throw new InvalidOperationException(
                    $"No se encontró la cuenta activa {correo} en ascenso_identidad; ejecute primero las semillas de Área 7.");
            return id;
        }

        async Task<Guid> Usuario(string correo)
        {
            await using var comando = new NpgsqlCommand(
                "SELECT id FROM administracion.usuario WHERE correo = @correo", conexion);
            comando.Parameters.AddWithValue("correo", correo);
            var resultado = await comando.ExecuteScalarAsync(ct);
            if (resultado is not Guid id)
                throw new InvalidOperationException(
                    $"No se encontró el usuario {correo} en ascenso_identidad; ejecute primero la semilla de usuarios de Área 7.");
            return id;
        }

        var postulante = await Cuenta("postulante.demo@ascenso.test");
        var becario = await Cuenta("becario.demo@ascenso.test");
        var coordinador = await Usuario("coordinador.demo@ascenso.test");
        var finanzas = await Usuario("finanzas.demo@ascenso.test");
        return new ContextoAreas67(
            configuracion,
            programaId,
            manifiesto,
            aislado: false,
            ahora ?? DateTimeOffset.UtcNow,
            postulante,
            becario,
            coordinador,
            finanzas);
    }

    public CadenasDeConexion CrearCadenasDemoLocal() => new(
        CrearCadenaDemoLocal(_configuracion, "ascenso_identidad"),
        CrearCadenaDemoLocal(_configuracion, "ascenso_comunicaciones"),
        CrearCadenaDemoLocal(_configuracion, "ascenso_reporteria"));

    public AdministracionDbContext CrearContextoAdministracion(string cadena) => new(OpcionesAdministracion(cadena));

    public ComunicacionesDbContext CrearContextoComunicaciones(string cadena) =>
        new(OpcionesComunicaciones(cadena));

    public ReporteriaDbContext CrearContextoReporteria(string cadena) => new(OpcionesReporteria(cadena));

    public static DbContextOptions<AdministracionDbContext> OpcionesAdministracion(string cadena) =>
        new DbContextOptionsBuilder<AdministracionDbContext>()
            .UseNpgsql(cadena, npgsql => npgsql.MigrationsHistoryTable("__historial_migraciones", AdministracionDbContext.Esquema))
            .UseSnakeCaseNamingConvention()
            .Options;

    public static DbContextOptions<ComunicacionesDbContext> OpcionesComunicaciones(string cadena) =>
        new DbContextOptionsBuilder<ComunicacionesDbContext>()
            .UseNpgsql(cadena, npgsql => npgsql.MigrationsHistoryTable("__historial_migraciones", ComunicacionesDbContext.Esquema))
            .UseSnakeCaseNamingConvention()
            .Options;

    public static DbContextOptions<ReporteriaDbContext> OpcionesReporteria(string cadena) =>
        new DbContextOptionsBuilder<ReporteriaDbContext>()
            .UseNpgsql(cadena, npgsql => npgsql.MigrationsHistoryTable("__historial_migraciones", ReporteriaDbContext.Esquema))
            .UseSnakeCaseNamingConvention()
            .Options;

    private static string CrearCadenaDemoLocal(IConfiguration configuracion, string baseDatos)
    {
        var puerto = int.TryParse(configuracion["POSTGRES_PORT"], out var valor) ? valor : 5432;
        var usuario = configuracion["POSTGRES_USER"];
        var contrasena = configuracion["POSTGRES_PASSWORD"];
        if (string.IsNullOrWhiteSpace(usuario) || string.IsNullOrWhiteSpace(contrasena))
            throw new InvalidOperationException("Faltan POSTGRES_USER o POSTGRES_PASSWORD en el entorno local.");

        return new NpgsqlConnectionStringBuilder
        {
            Host = "127.0.0.1",
            Port = puerto,
            Username = usuario,
            Password = contrasena,
            Database = baseDatos
        }.ConnectionString;
    }
}
