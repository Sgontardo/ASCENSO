using System.Text;
using System.Text.Json;

namespace Ascenso.Administracion.Integration.Tests.Seguridad;

/// <summary>
/// Contrato del realm versionado <c>deploy/keycloak/realm-ascenso.json</c> (contrato §5, RF-37, HU-40/HU-41):
/// catálogo M2M completo con scopes, audiencias, cuentas de servicio y roles exactos, corrección de
/// <c>gestion-becas-desembolsos</c>, mappers del portal y ausencia total de la propiedad <c>secret</c>.
/// </summary>
public sealed class RealmKeycloakTests
{
    private static readonly (string ClienteId, string[] Roles, string[] Audiencias)[] ClientesM2M =
    {
        ("desembolsos-programas", new[] { "Integracion" }, new[] { "programas-api" }),
        ("desembolsos-seguimiento", new[] { "Integracion" }, new[] { "gestion-becas-api", "seguimiento-api" }),
        ("revisiones-programas", new[] { "Integracion" }, new[] { "programas-api" }),
        ("revisiones-gestion-becas", new[] { "Integracion" }, new[] { "gestion-becas-api" }),
        ("revisiones-postulaciones", new[] { "ServicioInterno" }, new[] { "postulaciones-api" }),
        ("programas-gestion-becas", new[] { "Integracion" }, new[] { "gestion-becas-api" }),
        ("comunicaciones-administracion", new[] { "ServicioInterno" }, new[] { "administracion-api" }),
        ("comunicaciones-postulaciones", new[] { "ServicioInterno" }, new[] { "postulaciones-api" }),
        ("comunicaciones-programas", new[] { "Integracion" }, new[] { "programas-api" }),
        ("reporteria-administracion", new[] { "ServicioInterno" }, new[] { "administracion-api" }),
        ("reporteria-auditoria", new[] { "Integracion" }, new[] { "evaluacion-api", "programas-api", "desembolsos-api" }),
        ("administracion-calendario", new[] { "Integracion", "ServicioInterno" }, new[] { "postulaciones-api", "programas-api", "gestion-becas-api" }),
        ("desembolsos-identidad", new[] { "Integracion" }, new[] { "administracion-api" }),
        ("gestion-becas-identidad", new[] { "Integracion" }, new[] { "administracion-api" }),
        ("gestion-becas-configuracion-academica", new[] { "Integracion" }, new[] { "programas-api" }),
        ("gestion-becas-presupuesto", new[] { "Integracion" }, new[] { "programas-api" }),
        ("gestion-becas-d8", new[] { "Integracion" }, new[] { "reporteria-api" }),
        ("postulaciones-administracion", new[] { "ServicioInterno" }, new[] { "administracion-api" }),
        ("evaluacion-administracion", new[] { "Integracion" }, new[] { "administracion-api" }),
        ("programas-administracion", new[] { "Integracion" }, new[] { "administracion-api" }),
        ("programas-comunicaciones", new[] { "Integracion" }, new[] { "comunicaciones-api" }),
        ("gestion-becas-administracion", new[] { "Integracion" }, new[] { "administracion-api" }),
        ("desembolsos-eventos", new[] { "Integracion" }, new[] { "comunicaciones-api", "reporteria-api" })
    };

    private static readonly (string ClienteId, string[] Roles, string[] Audiencias)[] ClientesM2MNuevos =
    {
        ("gestion-becas-configuracion-academica", new[] { "Integracion" }, new[] { "programas-api" }),
        ("gestion-becas-presupuesto", new[] { "Integracion" }, new[] { "programas-api" }),
        ("gestion-becas-d8", new[] { "Integracion" }, new[] { "reporteria-api" }),
        ("postulaciones-administracion", new[] { "ServicioInterno" }, new[] { "administracion-api" }),
        ("evaluacion-administracion", new[] { "Integracion" }, new[] { "administracion-api" }),
        ("programas-administracion", new[] { "Integracion" }, new[] { "administracion-api" }),
        ("programas-comunicaciones", new[] { "Integracion" }, new[] { "comunicaciones-api" }),
        ("gestion-becas-administracion", new[] { "Integracion" }, new[] { "administracion-api" }),
        ("desembolsos-eventos", new[] { "Integracion" }, new[] { "comunicaciones-api", "reporteria-api" })
    };

    [Fact]
    public void Realm_EsJsonValidoYNoContieneLaPropiedadSecret()
    {
        var raiz = LeerRealm();

        raiz.GetProperty("realm").GetString().Should().Be("ascenso");
        RevisarSinSecretos(raiz, "realm");
    }

    [Fact]
    public void GestionBecasDesembolsos_EstaCorregidoConSuMapperYCuentaDeServicio()
    {
        var raiz = LeerRealm();
        var cliente = ObtenerCliente(raiz, "gestion-becas-desembolsos");

        VerificarClienteM2M(cliente, "gestion-becas-desembolsos", new[] { "desembolsos-api" });
        VerificarCuentaDeServicio(raiz, "gestion-becas-desembolsos", new[] { "Integracion" });
    }

    [Fact]
    public void CatalogoM2M_Los14ClientesTienenScopesAudienciasCuentasDeServicioYRolesExactos()
    {
        var raiz = LeerRealm();

        var clientes = raiz.GetProperty("clients").EnumerateArray()
            .Select(c => c.GetProperty("clientId").GetString()).ToList();
        clientes.Should().OnlyHaveUniqueItems("no puede haber clientes duplicados en el realm");

        foreach (var (clienteId, roles, audiencias) in ClientesM2M)
        {
            var cliente = ObtenerCliente(raiz, clienteId);
            VerificarClienteM2M(cliente, clienteId, audiencias);
            VerificarCuentaDeServicio(raiz, clienteId, roles);
        }
    }

    [Fact]
    public void CatalogoM2M_ClientesNuevosArea5YAdministracion_CumplenScopesAudienciasRolesYSinSecretos()
    {
        var raiz = LeerRealm();

        foreach (var (clienteId, roles, audiencias) in ClientesM2MNuevos)
        {
            var cliente = ObtenerCliente(raiz, clienteId);
            VerificarClienteM2M(cliente, clienteId, audiencias);
            VerificarCuentaDeServicio(raiz, clienteId, roles);
        }
        RevisarSinSecretos(raiz, "realm");
    }

    private static readonly (string ClienteId, string[] Roles, string[] Audiencias)[] ClientesEventosNuevos =
    {
        ("postulaciones-eventos", new[] { "Integracion" }, new[] { "comunicaciones-api", "reporteria-api", "administracion-api" }),
        ("evaluacion-eventos", new[] { "Integracion" }, new[] { "comunicaciones-api", "reporteria-api" }),
        ("programas-eventos", new[] { "Integracion" }, new[] { "comunicaciones-api", "reporteria-api" }),
        ("gestion-becas-eventos", new[] { "Integracion" }, new[] { "comunicaciones-api", "reporteria-api" }),
        ("comunicaciones-eventos", new[] { "Integracion" }, new[] { "reporteria-api" }),
        ("reporteria-eventos", new[] { "Integracion" }, new[] { "comunicaciones-api" }),
        ("administracion-eventos", new[] { "Integracion" }, new[] { "comunicaciones-api", "reporteria-api", "evaluacion-api" })
    };

    [Fact]
    public void ClientesEventos_CumplenContratoM2MSinSecretos()
    {
        var raiz = LeerRealm();

        foreach (var (clienteId, roles, audiencias) in ClientesEventosNuevos)
        {
            var cliente = ObtenerCliente(raiz, clienteId);
            VerificarClienteM2M(cliente, clienteId, audiencias);
            VerificarCuentaDeServicio(raiz, clienteId, roles);
        }
        RevisarSinSecretos(raiz, "realm");
    }

    [Fact]
    public void AscensoWeb_TieneLosCuatroMappersDeAtributosEsperados()
    {
        var raiz = LeerRealm();
        var portal = ObtenerCliente(raiz, "ascenso-web");
        var mappers = portal.GetProperty("protocolMappers").EnumerateArray().ToList();

        var esperados = new[]
        {
            (Nombre: "programas", TipoJson: "String", Multivaluado: "true"),
            (Nombre: "es_jefatura_del_comite", TipoJson: "boolean", Multivaluado: "false"),
            (Nombre: "becarioId", TipoJson: "String", Multivaluado: "false"),
            (Nombre: "identificacion", TipoJson: "String", Multivaluado: "false")
        };

        foreach (var (nombre, tipoJson, multivaluado) in esperados)
        {
            var mapper = mappers.SingleOrDefault(m => m.GetProperty("name").GetString() == nombre);
            mapper.ValueKind.Should().Be(JsonValueKind.Object, $"falta el mapper '{nombre}' en ascenso-web");
            mapper.GetProperty("protocol").GetString().Should().Be("openid-connect");
            mapper.GetProperty("protocolMapper").GetString().Should().Be("oidc-usermodel-attribute-mapper");
            var config = mapper.GetProperty("config");
            config.GetProperty("user.attribute").GetString().Should().Be(nombre);
            config.GetProperty("claim.name").GetString().Should().Be(nombre);
            config.GetProperty("jsonType.label").GetString().Should().Be(tipoJson);
            config.GetProperty("multivalued").GetString().Should().Be(multivaluado);
            config.GetProperty("access.token.claim").GetString().Should().Be("true");
            config.GetProperty("id.token.claim").GetString().Should().Be("true");
            config.GetProperty("userinfo.token.claim").GetString().Should().Be("true");
        }
    }

    private static void VerificarClienteM2M(JsonElement cliente, string clienteId, string[] audiencias)
    {
        cliente.GetProperty("publicClient").GetBoolean().Should().BeFalse(clienteId);
        cliente.GetProperty("protocol").GetString().Should().Be("openid-connect", clienteId);
        cliente.GetProperty("clientAuthenticatorType").GetString().Should().Be("client-secret", clienteId);
        cliente.GetProperty("standardFlowEnabled").GetBoolean().Should().BeFalse(clienteId);
        cliente.GetProperty("implicitFlowEnabled").GetBoolean().Should().BeFalse(clienteId);
        cliente.GetProperty("directAccessGrantsEnabled").GetBoolean().Should().BeFalse(clienteId);
        cliente.GetProperty("serviceAccountsEnabled").GetBoolean().Should().BeTrue(clienteId);
        cliente.GetProperty("fullScopeAllowed").GetBoolean().Should().BeTrue(clienteId);
        cliente.GetProperty("defaultClientScopes").EnumerateArray().Select(e => e.GetString())
            .Should().Equal(new[] { "roles", "basic" }, $"{clienteId} debe tener los scopes roles y basic");

        var mappers = cliente.GetProperty("protocolMappers").EnumerateArray().ToList();
        var mappersDeAudiencia = mappers
            .Where(m => m.TryGetProperty("protocolMapper", out var pm) && pm.GetString() == "oidc-audience-mapper")
            .ToList();
        mappersDeAudiencia.Should().HaveCount(audiencias.Length, $"{clienteId} debe tener un mapper por audiencia");

        foreach (var audiencia in audiencias)
        {
            var mapper = mappersDeAudiencia.SingleOrDefault(m =>
                m.GetProperty("config").TryGetProperty("included.custom.audience", out var a) && a.GetString() == audiencia);
            mapper.ValueKind.Should().Be(JsonValueKind.Object, $"falta el mapper de audiencia '{audiencia}' en {clienteId}");
            mapper.GetProperty("name").GetString().Should().Be($"audiencia {audiencia}");
            mapper.GetProperty("protocol").GetString().Should().Be("openid-connect");
            mapper.GetProperty("protocolMapper").GetString().Should().Be("oidc-audience-mapper");
            mapper.GetProperty("consentRequired").GetBoolean().Should().BeFalse();
            var config = mapper.GetProperty("config");
            config.GetProperty("included.custom.audience").GetString().Should().Be(audiencia);
            config.GetProperty("access.token.claim").GetString().Should().Be("true");
            config.GetProperty("id.token.claim").GetString().Should().Be("false");
            config.GetProperty("introspection.token.claim").GetString().Should().Be("true");
        }
    }

    private static void VerificarCuentaDeServicio(JsonElement raiz, string clienteId, string[] roles)
    {
        var usuarios = raiz.GetProperty("users").EnumerateArray().ToList();
        var cuenta = usuarios.SingleOrDefault(u =>
            u.TryGetProperty("serviceAccountClientId", out var sc) && sc.GetString() == clienteId);
        cuenta.ValueKind.Should().Be(JsonValueKind.Object, $"falta la cuenta service-account-{clienteId}");
        cuenta.GetProperty("username").GetString().Should().Be($"service-account-{clienteId}");
        cuenta.GetProperty("enabled").GetBoolean().Should().BeTrue();
        cuenta.GetProperty("realmRoles").EnumerateArray().Select(r => r.GetString())
            .Should().BeEquivalentTo(roles, $"roles exactos de service-account-{clienteId}");
    }

    private static void RevisarSinSecretos(JsonElement elemento, string ruta)
    {
        if (elemento.ValueKind == JsonValueKind.Object)
        {
            foreach (var propiedad in elemento.EnumerateObject())
            {
                string.Equals(propiedad.Name, "secret", StringComparison.OrdinalIgnoreCase)
                    .Should().BeFalse($"no debe existir la propiedad 'secret' en {ruta}.{propiedad.Name}");
                RevisarSinSecretos(propiedad.Value, $"{ruta}.{propiedad.Name}");
            }
        }
        else if (elemento.ValueKind == JsonValueKind.Array)
        {
            var indice = 0;
            foreach (var item in elemento.EnumerateArray())
                RevisarSinSecretos(item, $"{ruta}[{indice++}]");
        }
    }

    private static JsonElement ObtenerCliente(JsonElement raiz, string clienteId)
    {
        var cliente = raiz.GetProperty("clients").EnumerateArray()
            .SingleOrDefault(c => c.TryGetProperty("clientId", out var id) && id.GetString() == clienteId);
        if (cliente.ValueKind != JsonValueKind.Object)
            throw new InvalidOperationException($"No existe el cliente '{clienteId}' en deploy/keycloak/realm-ascenso.json.");
        return cliente;
    }

    private static JsonElement LeerRealm()
    {
        using var documento = JsonDocument.Parse(File.ReadAllText(RutaDelRealm(), Encoding.UTF8));
        return documento.RootElement.Clone();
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
