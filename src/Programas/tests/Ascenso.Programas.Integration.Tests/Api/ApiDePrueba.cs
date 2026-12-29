using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Security.Cryptography;
using System.Text.Json;
using Ascenso.Programas.Infrastructure.Adapters;
using Ascenso.Programas.Integration.Tests.Apoyo;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.IdentityModel.JsonWebTokens;
using Microsoft.IdentityModel.Protocols.OpenIdConnect;
using Microsoft.IdentityModel.Tokens;

namespace Ascenso.Programas.Integration.Tests.Api;

/// <summary>
/// API real (Program.cs) sobre el PostgreSQL de Testcontainers, en entorno Development (aplica la migración al
/// arrancar). La validación del JWT es la de producción (JwtBearer); solo cambia el origen de la clave: en lugar de
/// descargarla de Keycloak se usa una clave de prueba con la que <see cref="Token"/> firma. Es el único lugar con
/// autenticación de prueba (design decisión 4). Las pruebas usan datos únicos porque comparten la base.
/// </summary>
public sealed class ApiDePrueba : WebApplicationFactory<Program>
{
    public const string Emisor = "http://keycloak.prueba/realms/ascenso";
    /// <summary>Emisor con el que el navegador obtiene el token (URL pública de Keycloak en Docker Compose).</summary>
    public const string EmisorPublico = "http://localhost:8080/realms/ascenso";
    public const string Audiencia = "programas-api";
    public const string ClienteAuditoria = "reporteria-auditoria";
    private static readonly SymmetricSecurityKey Clave = new(RandomNumberGenerator.GetBytes(32));

    private readonly BaseDeDatosFixture _bd;
    private readonly string? _emisorPublico;

    /// <summary>API con <c>PROGRAMAS_KEYCLOAK_ISSUER</c> configurado con el emisor público (despliegue en Compose).</summary>
    public ApiDePrueba(BaseDeDatosFixture bd) : this(bd, EmisorPublico) { }

    /// <summary>API sin <c>PROGRAMAS_KEYCLOAK_ISSUER</c>: solo se acepta el emisor interno del realm.</summary>
    public static ApiDePrueba SinEmisorPublico(BaseDeDatosFixture bd) => new(bd, null);

    private ApiDePrueba(BaseDeDatosFixture bd, string? emisorPublico)
    {
        _bd = bd;
        _emisorPublico = emisorPublico;
    }

    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        builder.UseEnvironment("Development");
        builder.UseSetting("ConnectionStrings:Programas", _bd.CadenaDeConexion);
        builder.UseSetting("KEYCLOAK_URL", "http://keycloak.prueba");
        builder.UseSetting("KEYCLOAK_REALM", "ascenso");
        builder.UseSetting("KEYCLOAK_AUDIENCIA", Audiencia);
        builder.UseSetting("PROGRAMAS_KEYCLOAK_ISSUER", _emisorPublico ?? string.Empty);
        builder.UseSetting("Hangfire:Habilitado", "false");
        builder.UseSetting("PROGRAMAS_CLAVE_CIFRADO", BaseDeDatosFixture.ClaveDeCifrado);
        builder.UseSetting("PROGRAMAS_AUDITORIA_CLIENT_ID", ClienteAuditoria);
        builder.UseSetting("Almacen:CarpetaLocal", Path.Combine(Path.GetTempPath(), "ascenso-pruebas-documentos"));
        builder.ConfigureTestServices(services =>
            services.Configure<JwtBearerOptions>(JwtBearerDefaults.AuthenticationScheme, opciones =>
            {
                opciones.Configuration = new OpenIdConnectConfiguration { Issuer = Emisor };
                opciones.TokenValidationParameters.IssuerSigningKey = Clave;
            }));
    }

    /// <summary>JWT con la forma de Keycloak: sub, realm_access.roles y amr (otp = verificación en dos pasos).</summary>
    public static string Token(
        string tipoDeUsuario,
        bool con2FA = true,
        Guid? usuarioId = null,
        string emisor = Emisor,
        DateTime? expira = null,
        SecurityKey? clave = null,
        string? cliente = null,
        params string[] otrosRoles)
    {
        var vence = expira ?? DateTime.UtcNow.AddMinutes(10);
        var claims = new Dictionary<string, object>
        {
            ["sub"] = (usuarioId ?? Guid.NewGuid()).ToString(),
            ["realm_access"] = new Dictionary<string, object>
            {
                ["roles"] = new[] { "default-roles-ascenso", "offline_access", tipoDeUsuario }.Concat(otrosRoles).ToArray()
            },
            ["amr"] = con2FA ? new[] { "pwd", "otp" } : new[] { "pwd" }
        };
        if (cliente is not null) claims["azp"] = cliente;
        return new JsonWebTokenHandler().CreateToken(new SecurityTokenDescriptor
        {
            Issuer = emisor, Audience = Audiencia, NotBefore = vence.AddMinutes(-20), IssuedAt = vence.AddMinutes(-20),
            Expires = vence, SigningCredentials = new SigningCredentials(clave ?? Clave, SecurityAlgorithms.HmacSha256),
            Claims = claims
        });
    }

    /// <summary>Cliente HTTP autenticado con un JWT del tipo de usuario dado.</summary>
    public HttpClient Cliente(string tipoDeUsuario, bool con2FA = true, Guid? usuarioId = null, string? cliente = null)
        => ConToken(Token(tipoDeUsuario, con2FA, usuarioId, cliente: cliente));

    /// <summary>Configura un override de autorización simulada (Development) para el usuario indicado.</summary>
    public void ConfigurarAutorizacion(
        Guid usuarioId,
        IEnumerable<string> permisos,
        string alcance = "Todos",
        IEnumerable<Guid>? programas = null,
        bool activo = true,
        string tipo = "PersonalInterno") =>
        Services.GetRequiredService<AutorizacionSimulada>()
            .Configurar(usuarioId, permisos, alcance, programas, activo, tipo);

    public void RevocarPermiso(Guid usuarioId, string permiso) =>
        Services.GetRequiredService<AutorizacionSimulada>().Revocar(usuarioId, permiso);

    public void DesactivarUsuario(Guid usuarioId) =>
        Services.GetRequiredService<AutorizacionSimulada>().Desactivar(usuarioId);

    public void RestablecerAutorizacion(Guid usuarioId) =>
        Services.GetRequiredService<AutorizacionSimulada>().Restablecer(usuarioId);

    public HttpClient ConToken(string token)
    {
        var cliente = CreateClient();
        cliente.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", token);
        return cliente;
    }

    /// <summary>
    /// HU-29 (tarea 5.3): registrar un programa exige donantes registrados y activos. Registra uno por la API como
    /// Administrador Financiero con 2FA y devuelve su id.
    /// </summary>
    public async Task<Guid> RegistrarDonanteAsync(string? identificacion = null, string nombre = "Donante de prueba")
    {
        var respuesta = await Cliente("AdministradorFinanciero").PostAsJsonAsync(RutaDonantes, new
        {
            Nombre = nombre,
            Tipo = 1, // Empresa
            Identificacion = identificacion ?? IdentificacionNueva(),
            Contacto = new { Persona = "Ana Pérez", Correo = "ana@empresa.com", Telefono = "0212-5551234" }
        });
        respuesta.EnsureSuccessStatusCode();
        return (await respuesta.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("id").GetGuid();
    }

    /// <summary>Ruta de donantes, bajo el prefijo del servicio (cambio técnico, design decisión 5).</summary>
    public const string RutaDonantes = "/api/programas/donantes";

    /// <summary>RIF de empresa válido y distinto en cada llamada.</summary>
    public static string IdentificacionNueva() => "J" + Random.Shared.NextInt64(100_000_000, 1_000_000_000);

    // ── HU-30 (tarea 5.3): universidades aliadas reales para las pruebas de la HU-27 y la HU-30 ──

    public sealed record UniversidadDePrueba(Guid Id, string Rif, IReadOnlyDictionary<string, Guid> Carreras);

    public static readonly byte[] PdfDePrueba = System.Text.Encoding.ASCII.GetBytes("%PDF-1.7 convenio de prueba");

    /// <summary>RIF de universidad válido y distinto en cada llamada.</summary>
    public static string RifNuevo() => "J-" + Random.Shared.Next(10_000_000, 100_000_000) + "-" + Random.Shared.Next(0, 10);

    public static object DatosDeUniversidad(
        string? rif = null, object[]? carreras = null, string inicio = "2026-01-01", string fin = "2028-12-31",
        object? integracion = null) => new
    {
        Nombre = "Universidad de prueba " + Guid.NewGuid().ToString()[..6],
        Identificacion = rif ?? RifNuevo(),
        Convenio = new { Resumen = "Convenio marco de becas", Inicio = inicio, Fin = fin },
        Carreras = carreras ?? new object[]
        {
            new { Nombre = "Ingeniería Informática", PeriodoAcademicoId = Guid.NewGuid(), Costo = 1_200m },
            new { Nombre = "Derecho", PeriodoAcademicoId = Guid.NewGuid(), Costo = 1_200m }
        },
        Contacto = new { Nombre = "María Gómez", Cargo = "Coordinadora de becas", Correo = "becas@universidad.edu.ve", Telefono = "0212-4074444" },
        DatosBancarios = new { Banco = "Banco Mercantil", TipoDeCuenta = 1, NumeroDeCuenta = "01050123450000001234", Titular = "Universidad" },
        Integracion = integracion
    };

    /// <summary>Formulario multipart: el campo "datos" en JSON y el PDF del convenio en "documento".</summary>
    public static MultipartFormDataContent Multipart(object datos, byte[]? documento = null)
    {
        var formulario = new MultipartFormDataContent
        {
            { new StringContent(JsonSerializer.Serialize(datos, new JsonSerializerOptions(JsonSerializerDefaults.Web))), "datos" }
        };
        var archivo = new ByteArrayContent(documento ?? PdfDePrueba);
        archivo.Headers.ContentType = new System.Net.Http.Headers.MediaTypeHeaderValue("application/pdf");
        formulario.Add(archivo, "documento", "convenio.pdf");
        return formulario;
    }

    /// <summary>Registra por la API una universidad con convenio Vigente y dos carreras; devuelve sus ids.</summary>
    public async Task<UniversidadDePrueba> RegistrarUniversidadAsync(object[]? datosDeCarreras = null, object? integracion = null)
    {
        var rif = RifNuevo();
        var respuesta = await Cliente("Direccion").PostAsync("/api/programas/universidades",
            Multipart(DatosDeUniversidad(rif, datosDeCarreras, integracion: integracion)));
        respuesta.EnsureSuccessStatusCode();
        var u = await respuesta.Content.ReadFromJsonAsync<JsonElement>();
        var carreras = u.GetProperty("carreras").EnumerateArray()
            .ToDictionary(c => c.GetProperty("nombre").GetString()!, c => c.GetProperty("id").GetGuid());
        return new UniversidadDePrueba(u.GetProperty("id").GetGuid(), rif, carreras);
    }

    public sealed record ProgramaDePrueba(Guid Id, Guid CoordinadorId);

    /// <summary>
    /// HU-33: programa Vigente por el flujo real (Dirección registra, el Coordinador configura y envía, la Dirección
    /// aprueba) con el presupuesto y el cupo dados.
    /// </summary>
    public async Task<ProgramaDePrueba> RegistrarProgramaVigenteAsync(decimal presupuesto = 5_000m, int cupo = 1, object? cobertura = null,
        bool permiteAcumulacion = false, UniversidadDePrueba? universidadElegible = null, bool exigeCompromiso = false,
        Guid? periodoInicioId = null)
    {
        var coordinador = Guid.NewGuid();
        var registro = await Cliente("Direccion").PostAsJsonAsync("/api/programas", new
        {
            Nombre = "Beca Vigente " + Guid.NewGuid().ToString()[..8],
            PeriodoInicioId = periodoInicioId ?? Guid.NewGuid(),
            Cobertura = cobertura ?? new { Tipo = 1 },
            Cupo = cupo,
            DuracionPeriodos = 4,
            PermiteAcumulacion = permiteAcumulacion,
            ExigeCompromiso = exigeCompromiso,
            CoordinadorId = coordinador,
            Aportes = new[] { new { DonanteId = await RegistrarDonanteAsync(), Monto = presupuesto } }
        });
        registro.EnsureSuccessStatusCode();
        var id = (await registro.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("id").GetGuid();

        var universidad = universidadElegible ?? await RegistrarUniversidadAsync();
        var coord = Cliente("Coordinador", usuarioId: coordinador);
        (await coord.PutAsJsonAsync($"/api/programas/{id}/configuracion", new
        {
            Universidades = new[] { new { UniversidadId = universidad.Id, CarreraIds = new[] { universidad.Carreras["Ingeniería Informática"] } } },
            Condiciones = new[] { new { Nombre = "Promedio mínimo", TipoDeDato = 1, Minimo = 15m, Obligatoria = true, Consecuencia = 2, EsPromedioMinimo = true } },
            Renovacion = new { PromedioMinimo = 14m, VentanaDeSolicitudEnDias = 30, ExcepcionAConclusionAutomatica = false },
            Plazos = new { DiasParaResponderOferta = 10, DiasParaEntregarCompromiso = exigeCompromiso ? 15 : (int?)null, DuracionMaximaDePausaEnDias = 180,
                DiasParaReporteAcademico = 20, DiasDeAntelacionDeRecordatorios = 5 },
            TextoDelCompromiso = exigeCompromiso ? "Me comprometo a cumplir las condiciones del programa." : null
        })).EnsureSuccessStatusCode();
        (await coord.PostAsync($"/api/programas/{id}/configuracion/enviar", null)).EnsureSuccessStatusCode();

        var resumen = await Cliente("Direccion").GetFromJsonAsync<JsonElement>($"/api/programas/{id}/resumen-de-revision");
        (await Cliente("Direccion").PostAsJsonAsync($"/api/programas/{id}/aprobacion",
            new { VersionRevisada = resumen.GetProperty("versionDeRevision").GetInt32(), Comentario = "Aprobado" })).EnsureSuccessStatusCode();
        return new ProgramaDePrueba(id, coordinador);
    }
}
