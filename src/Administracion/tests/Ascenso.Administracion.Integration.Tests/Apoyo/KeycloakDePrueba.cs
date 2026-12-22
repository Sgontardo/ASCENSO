using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text;
using System.Text.Json;
using System.Text.Json.Nodes;
using System.Text.RegularExpressions;
using DotNet.Testcontainers.Builders;
using DotNet.Testcontainers.Configurations;
using DotNet.Testcontainers.Containers;
using DotNet.Testcontainers.Networks;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Testcontainers.PostgreSql;

namespace Ascenso.Administracion.Integration.Tests.Apoyo;

/// <summary>Un solo Keycloak para todas las clases de pruebas que lo usan (tarda en arrancar).</summary>
[CollectionDefinition(Nombre)]
public sealed class ColeccionKeycloak : ICollectionFixture<KeycloakDePrueba>
{
    public const string Nombre = "Keycloak";
}

/// <summary>
/// La API real contra un Keycloak 26 de verdad, importado con <c>deploy/keycloak/realm-ascenso.json</c>, y un Mailpit
/// como servidor de correo (con las variables <c>KC_SMTP_*</c> que usa el realm). Sirve para probar lo que solo hace
/// Keycloak: verificación del correo, bloqueo por intentos, recuperación, segundo factor y eventos.
/// </summary>
public sealed class KeycloakDePrueba : WebApplicationFactory<Program>, IAsyncLifetime
{
    public const string ClienteDePruebas = "pruebas";
    public const string ClienteDelNavegador = "pruebas-web";
    private const int PuertoKeycloak = 8080;
    private const int PuertoMailpit = 8025;

    private readonly INetwork _red = new NetworkBuilder().Build();
    private readonly PostgreSqlContainer _postgres = new PostgreSqlBuilder().WithImage("postgres:16-alpine").WithDatabase("administracion").Build();
    private readonly IContainer _correo;
    private readonly IContainer _keycloak;
    private string _secretoAdministracion = string.Empty;
    private string _secretoServicio = string.Empty;

    public KeycloakDePrueba()
    {
        _correo = new ContainerBuilder()
            .WithImage("axllent/mailpit:v1.21")
            .WithNetwork(_red).WithNetworkAliases("correo")
            .WithPortBinding(PuertoMailpit, true)
            .WithWaitStrategy(Wait.ForUnixContainer().UntilHttpRequestIsSucceeded(r => r.ForPort(PuertoMailpit).ForPath("/api/v1/info")))
            .Build();
        _keycloak = new ContainerBuilder()
            .WithImage("quay.io/keycloak/keycloak:26.0")
            .WithNetwork(_red)
            .WithEnvironment("KC_BOOTSTRAP_ADMIN_USERNAME", "admin")
            .WithEnvironment("KC_BOOTSTRAP_ADMIN_PASSWORD", "admin")
            .WithEnvironment("KC_SMTP_HOST", "correo")
            .WithEnvironment("KC_SMTP_PORT", "1025")
            .WithEnvironment("KC_SMTP_REMITENTE", "no-responder@ascenso.test")
            .WithBindMount(RutaDelRealm(), "/opt/keycloak/data/import/realm-ascenso.json", AccessMode.ReadOnly)
            .WithCommand("start-dev", "--import-realm")
            .WithPortBinding(PuertoKeycloak, true)
            .WithWaitStrategy(Wait.ForUnixContainer().UntilHttpRequestIsSucceeded(r => r.ForPort(PuertoKeycloak).ForPath("/realms/ascenso"),
                o => o.WithTimeout(TimeSpan.FromMinutes(3))))
            .Build();
    }

    public string UrlDeKeycloak => $"http://{_keycloak.Hostname}:{_keycloak.GetMappedPublicPort(PuertoKeycloak)}";
    private string UrlDeMailpit => $"http://{_correo.Hostname}:{_correo.GetMappedPublicPort(PuertoMailpit)}";

    public async Task InitializeAsync()
    {
        await _red.CreateAsync();
        await Task.WhenAll(_postgres.StartAsync(), _correo.StartAsync(), _keycloak.StartAsync());

        using var http = new HttpClient();
        http.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", await TokenDeAdministrador(http));
        var admin = $"{UrlDeKeycloak}/admin/realms/ascenso";
        var clientes = await http.GetFromJsonAsync<JsonElement>($"{admin}/clients?clientId=administracion-admin");
        var id = clientes[0].GetProperty("id").GetString();
        _secretoAdministracion = (await http.GetFromJsonAsync<JsonElement>($"{admin}/clients/{id}/client-secret")).GetProperty("value").GetString()!;
        var clientesServicio = await http.GetFromJsonAsync<JsonElement>($"{admin}/clients?clientId=gestion-becas-identidad");
        var idServicio = clientesServicio[0].GetProperty("id").GetString();
        _secretoServicio = (await http.GetFromJsonAsync<JsonElement>($"{admin}/clients/{idServicio}/client-secret")).GetProperty("value").GetString()!;
        // Cliente de pruebas con concesión directa, el claim amr y la audiencia de Administración (como ascenso-web).
        (await http.PostAsJsonAsync($"{admin}/clients", new
        {
            clientId = ClienteDePruebas, publicClient = true, directAccessGrantsEnabled = true, standardFlowEnabled = false,
            protocolMappers = new object[]
            {
                new { name = "amr", protocol = "openid-connect", protocolMapper = "oidc-amr-mapper",
                    config = new Dictionary<string, string> { ["access.token.claim"] = "true", ["id.token.claim"] = "true" } },
                new { name = "audiencia", protocol = "openid-connect", protocolMapper = "oidc-audience-mapper",
                    config = new Dictionary<string, string> { ["included.custom.audience"] = "administracion-api", ["access.token.claim"] = "true" } },
                new { name = "becarioId", protocol = "openid-connect", protocolMapper = "oidc-usermodel-attribute-mapper",
                    config = new Dictionary<string, string>
                    {
                        ["user.attribute"] = "becarioId",
                        ["claim.name"] = "becarioId",
                        ["jsonType.label"] = "String",
                        ["multivalued"] = "false",
                        ["access.token.claim"] = "true",
                        ["id.token.claim"] = "true",
                        ["userinfo.token.claim"] = "true"
                    } }
            }
        })).EnsureSuccessStatusCode();
        // Cliente del navegador (flujo con formularios) sin PKCE, para recorrer las pantallas de Keycloak.
        (await http.PostAsJsonAsync($"{admin}/clients", new
        {
            clientId = ClienteDelNavegador, publicClient = true, standardFlowEnabled = true, directAccessGrantsEnabled = false,
            redirectUris = new[] { "http://localhost/*" }
        })).EnsureSuccessStatusCode();
    }

    /// <summary>Cliente con JWT M2M real (client_credentials de gestion-becas-identidad, rol Integracion, sin OTP).</summary>
    public async Task<HttpClient> ClienteDeServicio()
    {
        using var http = new HttpClient();
        using var respuesta = await http.PostAsync($"{UrlDeKeycloak}/realms/ascenso/protocol/openid-connect/token",
            new FormUrlEncodedContent(new Dictionary<string, string>
            {
                ["grant_type"] = "client_credentials",
                ["client_id"] = "gestion-becas-identidad",
                ["client_secret"] = _secretoServicio
            }));
        respuesta.EnsureSuccessStatusCode();
        var token = (await respuesta.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("access_token").GetString()!;
        var cliente = CreateClient();
        cliente.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", token);
        return cliente;
    }

    /// <summary>
    /// Usuario del personal creado directo en Keycloak, con su rol y, si se da <paramref name="secretoOtp"/>, su
    /// aplicación autenticadora ya vinculada (la clave TOTP son los bytes UTF-8 del secreto).
    /// </summary>
    public async Task<Guid> CrearPersonalEnKeycloak(string correo, string contrasena, string rol, string? secretoOtp = null)
    {
        using var http = new HttpClient();
        http.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", await TokenDeAdministrador(http));
        var admin = $"{UrlDeKeycloak}/admin/realms/ascenso";
        var credenciales = new List<object> { new { type = "password", value = contrasena, temporary = false } };
        if (secretoOtp is not null)
            credenciales.Add(new
            {
                type = "otp", userLabel = "pruebas",
                secretData = JsonSerializer.Serialize(new { value = secretoOtp }),
                credentialData = JsonSerializer.Serialize(new { subType = "totp", digits = 6, period = 30, algorithm = "HmacSHA1", counter = 0 })
            });
        using var creado = await http.PostAsJsonAsync($"{admin}/users", new
        {
            username = correo, email = correo, firstName = "Personal", enabled = true, emailVerified = true, credentials = credenciales
        });
        creado.EnsureSuccessStatusCode();
        var id = creado.Headers.Location!.Segments[^1];
        var rolKc = await http.GetFromJsonAsync<JsonElement>($"{admin}/roles/{rol}");
        (await http.PostAsJsonAsync($"{admin}/users/{id}/role-mappings/realm", new[] { rolKc })).EnsureSuccessStatusCode();
        return Guid.Parse(id);
    }

    /// <summary>Atributos del usuario en Keycloak (lectura directa con la cuenta de administración).</summary>
    public async Task<Dictionary<string, string[]>> AtributosDeUsuario(Guid usuarioId)
    {
        using var http = new HttpClient();
        http.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", await TokenDeAdministrador(http));
        var usuario = await http.GetFromJsonAsync<JsonElement>($"{UrlDeKeycloak}/admin/realms/ascenso/users/{usuarioId}");
        var atributos = new Dictionary<string, string[]>(StringComparer.Ordinal);
        if (usuario.TryGetProperty("attributes", out var propiedades) && propiedades.ValueKind == JsonValueKind.Object)
            foreach (var propiedad in propiedades.EnumerateObject())
                atributos[propiedad.Name] = propiedad.Value.EnumerateArray().Select(v => v.GetString() ?? string.Empty).ToArray();
        return atributos;
    }

    /// <summary>Vigencia actual de los enlaces de acción generados por administración en el realm de prueba.</summary>
    public async Task<int> ActionTokenGeneratedByAdminLifespanAsync()
    {
        using var http = new HttpClient();
        http.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", await TokenDeAdministrador(http));
        var realm = await http.GetFromJsonAsync<JsonElement>($"{UrlDeKeycloak}/admin/realms/ascenso");
        return realm.GetProperty("actionTokenGeneratedByAdminLifespan").GetInt32();
    }

    /// <summary>Actualiza <c>actionTokenGeneratedByAdminLifespan</c> del realm de prueba vía Admin API.</summary>
    public async Task EstablecerActionTokenGeneratedByAdminLifespanAsync(int segundos)
    {
        using var http = new HttpClient();
        http.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", await TokenDeAdministrador(http));
        var realm = await http.GetFromJsonAsync<JsonElement>($"{UrlDeKeycloak}/admin/realms/ascenso");
        var representacion = JsonNode.Parse(realm.GetRawText())!.AsObject();
        representacion["actionTokenGeneratedByAdminLifespan"] = segundos;
        var respuesta = await http.PutAsJsonAsync($"{UrlDeKeycloak}/admin/realms/ascenso", representacion);
        respuesta.EnsureSuccessStatusCode();
    }

    /// <summary>Código TOTP de 6 dígitos (RFC 6238, HMAC-SHA1, 30 s) para el instante dado.</summary>
    public static string CodigoTotp(string secreto, DateTimeOffset instante)
    {
        var contador = BitConverter.GetBytes(instante.ToUnixTimeSeconds() / 30);
        if (BitConverter.IsLittleEndian) Array.Reverse(contador);
        var hash = new System.Security.Cryptography.HMACSHA1(Encoding.UTF8.GetBytes(secreto)).ComputeHash(contador);
        var desplazamiento = hash[^1] & 0x0f;
        var valor = ((hash[desplazamiento] & 0x7f) << 24) | (hash[desplazamiento + 1] << 16) | (hash[desplazamiento + 2] << 8) | hash[desplazamiento + 3];
        return (valor % 1_000_000).ToString("D6");
    }

    /// <summary>Abre la pantalla de inicio de sesión de Keycloak con el cliente del navegador.</summary>
    public Task<string> AbrirInicioDeSesion(Navegador navegador) =>
        navegador.Abrir(HttpMethod.Get, $"{UrlDeKeycloak}/realms/ascenso/protocol/openid-connect/auth?client_id={ClienteDelNavegador}" +
            $"&response_type=code&scope=openid&redirect_uri={Uri.EscapeDataString("http://localhost/fin")}");

    /// <summary>Envía el formulario de la página con los campos dados; devuelve la página siguiente ("" si volvió al portal).</summary>
    public static Task<string> EnviarFormulario(Navegador navegador, string html, IDictionary<string, string> campos)
    {
        var accion = WebUtility.HtmlDecode(Regex.Match(html, "<form[^>]*action=\"([^\"]+)\"").Groups[1].Value);
        return navegador.Abrir(HttpMethod.Post, accion, new FormUrlEncodedContent(campos));
    }

    /// <summary>Valor de un campo oculto del formulario (por ejemplo, <c>totpSecret</c> al vincular la aplicación).</summary>
    public static string? CampoOculto(string html, string nombre)
    {
        var campo = Regex.Match(html, $"<input[^>]*name=\"{nombre}\"[^>]*>");
        return campo.Success ? WebUtility.HtmlDecode(Regex.Match(campo.Value, "value=\"([^\"]*)\"").Groups[1].Value) : null;
    }

    public new async Task DisposeAsync()
    {
        await base.DisposeAsync();
        await _keycloak.DisposeAsync();
        await _correo.DisposeAsync();
        await _postgres.DisposeAsync();
        await _red.DisposeAsync();
    }

    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        builder.UseEnvironment("Development");
        builder.UseSetting("ConnectionStrings:Administracion", _postgres.GetConnectionString());
        builder.UseSetting("KEYCLOAK_URL", UrlDeKeycloak);
        builder.UseSetting("KEYCLOAK_REALM", "ascenso");
        builder.UseSetting("KEYCLOAK_AUDIENCIA", "administracion-api");
        builder.UseSetting("KEYCLOAK_ADMIN_CLIENTE_ID", "administracion-admin");
        builder.UseSetting("KEYCLOAK_ADMIN_CLIENTE_SECRETO", _secretoAdministracion);
        builder.UseSetting("Cuentas:ClienteDelPortal", "ascenso-web");
        builder.UseSetting("Cuentas:UrlDelPortal", "http://localhost:3000/");
        builder.UseSetting("Administracion:AplicarMigracionesAlIniciar", "true");
        builder.UseSetting("Hangfire:Habilitado", "false");
        builder.UseSetting("UsoDePeriodo:UsarSimulado", "true");
        builder.UseSetting("DirectorioDePersonal:UsarSimulado", "true");
        builder.UseSetting("DirectorioDeCuentas:UsarSimulado", "true");
        builder.UseSetting("ProveedorDeIdentidad:UsarSimulado", "false");
    }

    /// <summary>Inicio de sesión directo (contraseña) con el cliente de pruebas: estado HTTP y cuerpo.</summary>
    public async Task<(HttpStatusCode Estado, JsonElement Cuerpo)> IniciarSesion(string correo, string contrasena, string? codigo = null)
    {
        using var http = new HttpClient();
        var campos = new Dictionary<string, string>
        {
            ["grant_type"] = "password", ["client_id"] = ClienteDePruebas, ["username"] = correo, ["password"] = contrasena
        };
        if (codigo is not null) campos["totp"] = codigo;
        using var respuesta = await http.PostAsync($"{UrlDeKeycloak}/realms/ascenso/protocol/openid-connect/token", new FormUrlEncodedContent(campos));
        return (respuesta.StatusCode, await respuesta.Content.ReadFromJsonAsync<JsonElement>());
    }

    /// <summary>Roles del realm en el token de acceso de un inicio de sesión exitoso.</summary>
    public static IReadOnlyList<string> RolesDelToken(JsonElement cuerpo) =>
        CargaDelJwt(cuerpo.GetProperty("access_token").GetString()!).GetProperty("realm_access").GetProperty("roles")
            .EnumerateArray().Select(r => r.GetString()!).ToList();

    public static JsonElement CargaDelJwt(string jwt)
    {
        var carga = jwt.Split('.')[1].Replace('-', '+').Replace('_', '/');
        carga = carga.PadRight(carga.Length + (4 - carga.Length % 4) % 4, '=');
        return JsonDocument.Parse(Encoding.UTF8.GetString(Convert.FromBase64String(carga))).RootElement;
    }

    /// <summary>Enlace de acción (action-token) del último correo que Keycloak envió a <paramref name="correo"/>.</summary>
    public async Task<string> EnlaceDelUltimoCorreo(string correo, int correosEsperados = 1)
    {
        using var http = new HttpClient();
        for (var intento = 0; intento < 40; intento++)
        {
            var busqueda = await http.GetFromJsonAsync<JsonElement>($"{UrlDeMailpit}/api/v1/search?query={Uri.EscapeDataString($"to:\"{correo}\"")}");
            var mensajes = busqueda.GetProperty("messages");
            if (mensajes.GetArrayLength() >= correosEsperados)
            {
                var id = mensajes[0].GetProperty("ID").GetString();
                var html = (await http.GetFromJsonAsync<JsonElement>($"{UrlDeMailpit}/api/v1/message/{id}")).GetProperty("HTML").GetString()!;
                return EnlaceDeAccion(html) ?? throw new InvalidOperationException("El correo no trae el enlace de la acción.");
            }
            await Task.Delay(250);
        }
        throw new TimeoutException($"No llegó el correo a {correo}: " + await http.GetStringAsync($"{UrlDeMailpit}/api/v1/messages"));
    }

    /// <summary>
    /// Sigue el enlace del correo como lo haría la persona: la página intermedia de Keycloak trae otro enlace de acción
    /// y, si la acción es cambiar la contraseña, se envía el formulario con <paramref name="contrasenaNueva"/>.
    /// </summary>
    public static async Task CompletarAccion(string enlace, string? contrasenaNueva = null)
    {
        var navegador = new Navegador();
        var html = await navegador.Abrir(HttpMethod.Get, enlace);
        for (var paso = 0; paso < 5; paso++)
        {
            if (contrasenaNueva is not null && html.Contains("password-new"))
            {
                var accion = WebUtility.HtmlDecode(Regex.Match(html, "<form[^>]*action=\"([^\"]+)\"").Groups[1].Value);
                html = await navegador.Abrir(HttpMethod.Post, accion, new FormUrlEncodedContent(new Dictionary<string, string>
                {
                    ["password-new"] = contrasenaNueva, ["password-confirm"] = contrasenaNueva
                }));
                contrasenaNueva = null;
                continue;
            }
            var siguiente = EnlaceDeAccion(html);
            if (siguiente is null) return;
            html = await navegador.Abrir(HttpMethod.Get, siguiente);
        }
        throw new InvalidOperationException("Keycloak no terminó la acción del correo.");
    }

    /// <summary>
    /// Navegador mínimo: guarda las cookies a mano porque Keycloak las marca <c>Secure</c> y <see cref="CookieContainer"/>
    /// no las devuelve por http, aunque sea localhost. Sigue las redirecciones salvo las que van al portal.
    /// </summary>
    public sealed class Navegador
    {
        private readonly HttpClient _http = new(new HttpClientHandler { AllowAutoRedirect = false, UseCookies = false });
        private readonly Dictionary<string, string> _cookies = new();

        public async Task<string> Abrir(HttpMethod metodo, string url, HttpContent? contenido = null) =>
            (await AbrirConEstado(metodo, url, contenido)).Html;

        /// <summary>Abre la URL siguiendo redirecciones y devuelve también el estado HTTP final y la URL final.</summary>
        public async Task<(HttpStatusCode Estado, string Html, string Url)> AbrirConEstado(
            HttpMethod metodo, string url, HttpContent? contenido = null)
        {
            for (var salto = 0; salto < 10; salto++)
            {
                using var pedido = new HttpRequestMessage(metodo, url) { Content = contenido };
                if (_cookies.Count > 0) pedido.Headers.Add("Cookie", string.Join("; ", _cookies.Select(c => $"{c.Key}={c.Value}")));
                using var respuesta = await _http.SendAsync(pedido);
                if (respuesta.Headers.TryGetValues("Set-Cookie", out var nuevas))
                    foreach (var cookie in nuevas.Select(c => c.Split(';')[0].Split('=', 2)))
                        _cookies[cookie[0]] = cookie[1];
                var destino = respuesta.Headers.Location;
                if ((int)respuesta.StatusCode is < 300 or >= 400 || destino is null)
                    return (respuesta.StatusCode, await respuesta.Content.ReadAsStringAsync(), url);
                url = new Uri(new Uri(url), destino).ToString();
                if (!url.Contains("/realms/")) return (respuesta.StatusCode, string.Empty, url); // volvió al portal: la acción terminó
                metodo = HttpMethod.Get;
                contenido = null;
            }
            throw new InvalidOperationException("Demasiadas redirecciones.");
        }
    }

    private static string? EnlaceDeAccion(string html)
    {
        var encontrado = Regex.Match(html, "href=\"([^\"]*action-token[^\"]*)\"");
        return encontrado.Success ? WebUtility.HtmlDecode(encontrado.Groups[1].Value) : null;
    }

    private async Task<string> TokenDeAdministrador(HttpClient http)
    {
        using var respuesta = await http.PostAsync($"{UrlDeKeycloak}/realms/master/protocol/openid-connect/token", new FormUrlEncodedContent(
            new Dictionary<string, string> { ["grant_type"] = "password", ["client_id"] = "admin-cli", ["username"] = "admin", ["password"] = "admin" }));
        respuesta.EnsureSuccessStatusCode();
        return (await respuesta.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("access_token").GetString()!;
    }

    private static string RutaDelRealm()
    {
        for (var carpeta = new DirectoryInfo(AppContext.BaseDirectory); carpeta is not null; carpeta = carpeta.Parent)
        {
            var ruta = Path.Combine(carpeta.FullName, "deploy", "keycloak", "realm-ascenso.json");
            if (File.Exists(ruta)) return ruta;
        }
        throw new FileNotFoundException("No se encontró deploy/keycloak/realm-ascenso.json.");
    }
}
