using System.Net.Http.Headers;
using System.Security.Cryptography;
using Ascenso.Comunicaciones.Application.Abstracciones;
using Ascenso.Comunicaciones.Application.Notificaciones;
using Ascenso.Comunicaciones.Domain.Comun;
using Ascenso.Comunicaciones.Domain.Notificaciones;
using Ascenso.Comunicaciones.Infrastructure.Almacenamiento;
using Ascenso.Comunicaciones.Infrastructure.Autorizacion;
using Ascenso.Comunicaciones.Infrastructure.Contexto;
using Ascenso.Comunicaciones.Infrastructure.Notificaciones;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.IdentityModel.JsonWebTokens;
using Microsoft.IdentityModel.Protocols.OpenIdConnect;
using Microsoft.IdentityModel.Tokens;
using Testcontainers.PostgreSql;

namespace Ascenso.Comunicaciones.Integration.Tests.Apoyo;

/// <summary>
/// La API real (Program.cs) sobre un PostgreSQL de Testcontainers, igual que en el Área 2. La validación del JWT es
/// la de producción; solo cambia el origen de las claves (una clave de prueba en lugar de las de Keycloak).
/// El correo y el SMS se reemplazan por dobles para simular proveedores y fallas; el almacén usa memoria con fallas
/// controladas y el reloj puede fijarse en pruebas que lo necesiten.
/// </summary>
public class ApiDePrueba : WebApplicationFactory<Program>, IAsyncLifetime
{
    public const string Emisor = "http://keycloak.prueba/realms/ascenso";
    public const string Audiencia = "comunicaciones-api";

    /// <summary>Postulante del directorio simulado con correo y teléfono (su cuenta es la misma id).</summary>
    public static readonly Guid PostulanteConCorreo = Guid.NewGuid();

    /// <summary>Postulante del directorio simulado con correo válido y sin teléfono.</summary>
    public static readonly Guid PostulanteSinTelefono = Guid.NewGuid();

    /// <summary>Programa del directorio simulado con su Coordinador responsable.</summary>
    public static readonly Guid ProgramaConCoordinador = Guid.NewGuid();

    /// <summary>Programa habilitado en NOTIFICACIONES_PROGRAMAS_CON_SMS para las pruebas de SMS.</summary>
    public static readonly Guid ProgramaConSms = Guid.NewGuid();
    public static readonly Guid CoordinadorDelPrograma = Guid.NewGuid();

    /// <summary>Usuarios del directorio simulado por rol (consultas derivadas y avisos a la Dirección, HU-66).</summary>
    public static readonly Guid AdministradorFinanciero = Guid.NewGuid();
    public static readonly Guid SegundoFinanciero = Guid.NewGuid();
    public static readonly Guid UsuarioDeDireccion = Guid.NewGuid();

    private static readonly SymmetricSecurityKey Clave = new(RandomNumberGenerator.GetBytes(32));

    private readonly PostgreSqlContainer _contenedor = new PostgreSqlBuilder()
        .WithImage("postgres:16-alpine")
        .WithDatabase("comunicaciones")
        .Build();

    public CanalDeCorreoDePrueba Correo { get; } = new();
    public CanalSmsDePrueba Sms { get; } = new();
    public AlmacenDeArchivosDePrueba Almacen { get; } = new();
    public RelojDePrueba Reloj { get; } = new();

    public string CadenaDeConexion => _contenedor.GetConnectionString();

    public async Task InitializeAsync()
    {
        await _contenedor.StartAsync();
        Services.GetRequiredService<AutorizacionSimulada>().Asignar(CoordinadorDelPrograma, ProgramaConCoordinador);
    }

    public new async Task DisposeAsync()
    {
        await base.DisposeAsync();
        await _contenedor.DisposeAsync();
    }

    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        builder.UseEnvironment("Development");
        builder.UseSetting("ConnectionStrings:Comunicaciones", CadenaDeConexion);
        builder.UseSetting("KEYCLOAK_URL", "http://keycloak.prueba");
        builder.UseSetting("KEYCLOAK_REALM", "ascenso");
        builder.UseSetting("KEYCLOAK_AUDIENCIA", Audiencia);
        builder.UseSetting("Comunicaciones:AplicarMigracionesAlIniciar", "true");
        builder.UseSetting("Hangfire:Habilitado", "false");
        builder.UseSetting("Notificaciones:MaximoDeIntentos", "1");
        builder.UseSetting("DirectorioDeDestinatarios:UsarSimulado", "true");
        builder.UseSetting("Autorizacion:UsarSimulado", "true");
        builder.UseSetting("DirectorioSimulado:Contactos:0:Id", PostulanteConCorreo.ToString());
        builder.UseSetting("DirectorioSimulado:Contactos:0:Nombre", "Postulante de prueba");
        builder.UseSetting("DirectorioSimulado:Contactos:0:Correo", "postulante@prueba.test");
        builder.UseSetting("DirectorioSimulado:Contactos:0:Telefono", "+58 (412) 123-4567");
        builder.UseSetting("DirectorioSimulado:Contactos:1:Id", PostulanteSinTelefono.ToString());
        builder.UseSetting("DirectorioSimulado:Contactos:1:Nombre", "Postulante sin teléfono");
        builder.UseSetting("DirectorioSimulado:Contactos:1:Correo", "sin-telefono@prueba.test");
        builder.UseSetting($"DirectorioSimulado:Coordinadores:{ProgramaConCoordinador}", CoordinadorDelPrograma.ToString());
        builder.UseSetting("DirectorioSimulado:Roles:AdministradorFinanciero:0", AdministradorFinanciero.ToString());
        builder.UseSetting("DirectorioSimulado:Roles:AdministradorFinanciero:1", SegundoFinanciero.ToString());
        builder.UseSetting("DirectorioSimulado:Roles:Direccion:0", UsuarioDeDireccion.ToString());
        builder.UseSetting("NOTIFICACIONES_PROGRAMAS_CON_SMS", ProgramaConSms.ToString());
        builder.UseSetting("AlmacenDeArchivos:UsarSimulado", "true");
        ConfigurarAjustes(builder);

        builder.ConfigureTestServices(services =>
        {
            services.Configure<JwtBearerOptions>(JwtBearerDefaults.AuthenticationScheme, opciones =>
            {
                opciones.Configuration = new OpenIdConnectConfiguration { Issuer = Emisor };
                opciones.TokenValidationParameters.IssuerSigningKey = Clave;
                opciones.TokenValidationParameters.ValidIssuer = Emisor;
            });
            services.RemoveAll<ICanalDeEnvio>();
            services.AddSingleton<ICanalDeEnvio>(Correo);
            services.AddSingleton<ICanalDeEnvio, CanalDeSms>();
            services.RemoveAll<ICanalSms>();
            services.AddSingleton<ICanalSms>(Sms);
            services.RemoveAll<IAlmacenDeArchivos>();
            services.AddSingleton<IAlmacenDeArchivos>(Almacen);
            services.RemoveAll<IReloj>();
            services.AddSingleton<IReloj>(Reloj);
            ConfigurarServiciosDePrueba(services);
        });
    }

    protected virtual void ConfigurarAjustes(IWebHostBuilder builder) { }

    protected virtual void ConfigurarServiciosDePrueba(IServiceCollection services) { }

    /// <summary>JWT con la forma de Keycloak: sub, realm_access.roles y amr.</summary>
    public static string Token(IEnumerable<string> roles, bool conSegundoFactor = true, Guid? sujeto = null, string? audiencia = null) =>
        new JsonWebTokenHandler().CreateToken(new SecurityTokenDescriptor
        {
            Issuer = Emisor,
            Audience = audiencia ?? Audiencia,
            Expires = DateTime.UtcNow.AddMinutes(10),
            SigningCredentials = new SigningCredentials(Clave, SecurityAlgorithms.HmacSha256),
            Claims = new Dictionary<string, object>
            {
                ["sub"] = (sujeto ?? Guid.NewGuid()).ToString(),
                ["realm_access"] = new Dictionary<string, object> { ["roles"] = roles.ToArray() },
                ["amr"] = conSegundoFactor ? new[] { "pwd", "otp" } : new[] { "pwd" }
            }
        });

    public HttpClient ClienteDe(string rol, bool conSegundoFactor = true, Guid? sujeto = null)
    {
        var cliente = CreateClient();
        cliente.DefaultRequestHeaders.Authorization =
            new AuthenticationHeaderValue("Bearer", Token(new[] { rol }, conSegundoFactor, sujeto));
        return cliente;
    }

    /// <summary>Cliente con JWT M2M de cuenta de servicio (rol Integracion, sin amr=otp).</summary>
    public HttpClient ClienteDeServicio()
    {
        var cliente = CreateClient();
        cliente.DefaultRequestHeaders.Authorization =
            new AuthenticationHeaderValue("Bearer", Token(new[] { "Integracion" }, conSegundoFactor: false));
        return cliente;
    }
}

/// <summary>Correo de prueba: guarda lo enviado o falla como un proveedor caído.</summary>
public sealed class CanalDeCorreoDePrueba : ICanalDeEnvio
{
    public Canal Canal => Canal.Correo;

    public bool Fallar { get; set; }

    public List<Guid> Enviadas { get; } = new();

    public Task<Result> EnviarAsync(Notificacion notificacion, string titulo, CancellationToken ct = default)
    {
        if (Fallar)
            return Task.FromResult(Result.Fallo(new Error("Integracion.SmtpNoDisponible", "El servidor de correo no responde.")));
        lock (Enviadas)
            Enviadas.Add(notificacion.Id.Valor);
        return Task.FromResult(Result.Exito());
    }
}

public sealed record EnvioDeSms(string Telefono, string Mensaje);

/// <summary>SMS de prueba: guarda lo enviado o falla como un proveedor caído.</summary>
public sealed class CanalSmsDePrueba : ICanalSms
{
    public bool Fallar { get; set; }

    public List<EnvioDeSms> Enviados { get; } = new();

    public Task<Result> EnviarAsync(string telefono, string mensaje, CancellationToken ct = default)
    {
        if (Fallar)
            return Task.FromResult(Result.Fallo(new Error("Integracion.SmsNoEnviado", "El proveedor SMS no responde.")));
        lock (Enviados)
            Enviados.Add(new EnvioDeSms(telefono, mensaje));
        return Task.FromResult(Result.Exito());
    }
}

/// <summary>Almacén de archivos de prueba con el mismo contrato que Firebase y fallas controladas.</summary>
public sealed class AlmacenDeArchivosDePrueba : IAlmacenDeArchivos
{
    private readonly AlmacenDeArchivosEnMemoria _memoria = new();
    private readonly List<string> _rutas = new();

    public bool FallarGuardar { get; set; }
    public bool FallarLeer { get; set; }

    public IReadOnlyList<string> Rutas
    {
        get
        {
            lock (_rutas) return _rutas.ToList();
        }
    }

    public Task<Result> GuardarAsync(string ruta, byte[] contenido, string tipoDeContenido, CancellationToken ct = default)
    {
        if (FallarGuardar) return Task.FromResult(Result.Fallo(AlmacenDeArchivosErrors.NoDisponible));
        lock (_rutas) _rutas.Add(ruta);
        return _memoria.GuardarAsync(ruta, contenido, tipoDeContenido, ct);
    }

    public Task<Result<byte[]?>> LeerAsync(string ruta, CancellationToken ct = default) =>
        FallarLeer
            ? Task.FromResult(Result.Fallo<byte[]?>(AlmacenDeArchivosErrors.NoDisponible))
            : _memoria.LeerAsync(ruta, ct);

    public Task<Result> EliminarAsync(string ruta, CancellationToken ct = default) => _memoria.EliminarAsync(ruta, ct);
}

/// <summary>Reloj de prueba: por defecto la hora real, fijable en pruebas de fechas y feriados.</summary>
public sealed class RelojDePrueba : IReloj
{
    public DateTimeOffset? Fijo { get; set; }

    public DateTimeOffset Ahora => RelojDelSistema.RecortarAMicrosegundos(Fijo ?? DateTimeOffset.UtcNow);
}
