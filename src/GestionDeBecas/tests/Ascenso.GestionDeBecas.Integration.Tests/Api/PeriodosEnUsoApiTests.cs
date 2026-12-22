using System.IdentityModel.Tokens.Jwt;
using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Security.Claims;
using System.Text;
using System.Text.Json;
using Ascenso.GestionDeBecas.Application.Periodos;
using Ascenso.GestionDeBecas.Infrastructure.Persistencia;
using Ascenso.GestionDeBecas.Integration.Tests.Infraestructura;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.IdentityModel.Tokens;
using Npgsql;

namespace Ascenso.GestionDeBecas.Integration.Tests.Api;

[Collection(ColeccionPostgres.Nombre)]
public class PeriodosEnUsoApiTests(PostgresFixture postgres)
{
    private const string IssuerPrueba = "http://keycloak-test/realms/ascenso";
    private const string AudienciaPrueba = "gestion-becas-api";
    private static readonly SymmetricSecurityKey ClaveFirma =
        new(Encoding.UTF8.GetBytes("clave-simetrica-de-prueba-para-jwt-area5-32bytes!"));

    private sealed class ConsultaQueFalla : IConsultaUsoDePeriodo
    {
        public Task<string?> MotivoDeUsoAsync(string codigoNormalizado, CancellationToken ct = default) =>
            throw new InvalidOperationException("lectura falló");
    }

    private async Task<FabricaPeriodos> CrearHostAsync(Action<IServiceCollection>? sobrescribir = null)
    {
        var nombreDb = $"api_periodos_{Guid.NewGuid():N}";
        await using (var adminConn = new NpgsqlConnection(postgres.CadenaBase))
        {
            await adminConn.OpenAsync();
            await using var cmd = adminConn.CreateCommand();
            cmd.CommandText = $"CREATE DATABASE \"{nombreDb}\" TEMPLATE \"{PostgresFixture.BasePlantilla}\";";
            await cmd.ExecuteNonQueryAsync();
        }

        var cs = new NpgsqlConnectionStringBuilder(postgres.CadenaBase) { Database = nombreDb }.ConnectionString;
        return new FabricaPeriodos(cs, sobrescribir);
    }

    private static async Task SembrarAsync(FabricaPeriodos host, Action<GestionDeBecasDbContext> sembrar)
    {
        await using var scope = host.Services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<GestionDeBecasDbContext>();
        sembrar(db);
        await db.SaveChangesAsync();
    }

    private static BecaFila NuevaBeca(string periodo, string estado = "Concluida") => new()
    {
        Id = Guid.NewGuid(),
        OfertaId = Guid.NewGuid(),
        BecarioId = Guid.NewGuid(),
        PersonaId = Guid.NewGuid(),
        ProgramaId = Guid.NewGuid(),
        UniversidadId = Guid.NewGuid(),
        PeriodoActual = periodo,
        PeriodoAcademicoId = Guid.NewGuid(),
        MontoAprobadoDelPeriodo = 100,
        Moneda = "USD",
        DuracionEnPeriodos = 4,
        Estado = estado,
        PeriodosCubiertos = 1
    };

    private static HttpClient ClienteConRol(FabricaPeriodos host, string rol)
    {
        var cliente = host.CreateClient();
        cliente.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", EmitirJwt(rol));
        return cliente;
    }

    private static string EmitirJwt(string rolRealm, Guid? sujeto = null)
    {
        var realmAccessJson = JsonSerializer.Serialize(new { roles = new[] { rolRealm } });
        var claims = new List<Claim>
        {
            new(JwtRegisteredClaimNames.Sub, (sujeto ?? Guid.NewGuid()).ToString()),
            new("realm_access", realmAccessJson, JsonClaimValueTypes.Json),
        };
        var credenciales = new SigningCredentials(ClaveFirma, SecurityAlgorithms.HmacSha256);
        var token = new JwtSecurityToken(
            issuer: IssuerPrueba,
            audience: AudienciaPrueba,
            claims: claims,
            notBefore: DateTime.UtcNow.AddMinutes(-1),
            expires: DateTime.UtcNow.AddHours(1),
            signingCredentials: credenciales);
        return new JwtSecurityTokenHandler().WriteToken(token);
    }

    [Fact]
    public async Task EnUso_SinJwt_Devuelve401()
    {
        await using var host = await CrearHostAsync();
        using var anonimo = host.CreateClient();

        var respuesta = await anonimo.GetAsync("/internos/periodos/2026-1/en-uso");

        respuesta.StatusCode.Should().Be(HttpStatusCode.Unauthorized);
    }

    [Fact]
    public async Task EnUso_RolNoIntegracion_Devuelve403()
    {
        await using var host = await CrearHostAsync();
        using var cliente = ClienteConRol(host, "Coordinador");

        var respuesta = await cliente.GetAsync("/internos/periodos/2026-1/en-uso");

        respuesta.StatusCode.Should().Be(HttpStatusCode.Forbidden);
    }

    [Theory]
    [InlineData("abc")]
    [InlineData("2026-0")]
    [InlineData("2026")]
    public async Task EnUso_CodigoInvalido_Devuelve400(string codigo)
    {
        await using var host = await CrearHostAsync();
        using var cliente = ClienteConRol(host, "Integracion");

        var respuesta = await cliente.GetAsync($"/internos/periodos/{codigo}/en-uso");

        respuesta.StatusCode.Should().Be(HttpStatusCode.BadRequest);
    }

    [Theory]
    [InlineData("Concluida")]
    [InlineData("Revocada")]
    public async Task EnUso_BecaLigadaEnCualquierEstado_DevuelveEnUsoTrue(string estado)
    {
        await using var host = await CrearHostAsync();
        await SembrarAsync(host, db => db.Becas.Add(NuevaBeca("2026-1", estado)));
        using var cliente = ClienteConRol(host, "Integracion");

        var datos = await cliente.GetFromJsonAsync<JsonElement>("/internos/periodos/2026-1/en-uso");

        datos.GetProperty("codigo").GetString().Should().Be("2026-1");
        datos.GetProperty("enUso").GetBoolean().Should().BeTrue();
        datos.GetProperty("motivo").GetString().Should().Contain("becas");
    }

    [Fact]
    public async Task EnUso_CodigoRomano_ComparaContraNormalizado()
    {
        await using var host = await CrearHostAsync();
        await SembrarAsync(host, db => db.Becas.Add(NuevaBeca("2026-1")));
        using var cliente = ClienteConRol(host, "Integracion");

        var datos = await cliente.GetFromJsonAsync<JsonElement>("/internos/periodos/2026-I/en-uso");

        datos.GetProperty("enUso").GetBoolean().Should().BeTrue();
    }

    [Fact]
    public async Task EnUso_RenovacionLigada_DevuelveEnUsoTrue()
    {
        await using var host = await CrearHostAsync();
        await SembrarAsync(host, db =>
        {
            var beca = NuevaBeca("2025-1");
            db.Becas.Add(beca);
            db.Renovaciones.Add(new RenovacionFila
            {
                Id = Guid.NewGuid(),
                BecaId = beca.Id,
                PeriodoAcademicoId = Guid.NewGuid(),
                Periodo = "2026-2",
                Monto = 850,
                Moneda = "USD",
                Estado = "PendienteDeEvaluacion"
            });
        });
        using var cliente = ClienteConRol(host, "ServicioInterno");

        var datos = await cliente.GetFromJsonAsync<JsonElement>("/internos/periodos/2026-2/en-uso");

        datos.GetProperty("enUso").GetBoolean().Should().BeTrue();
        datos.GetProperty("motivo").GetString().Should().Contain("renovaciones");
    }

    [Fact]
    public async Task EnUso_SeguimientoLigado_DevuelveEnUsoTrue()
    {
        await using var host = await CrearHostAsync();
        await SembrarAsync(host, db =>
        {
            var beca = NuevaBeca("2025-1");
            db.Becas.Add(beca);
            db.Set<SeguimientoFila>().Add(new SeguimientoFila
            {
                Id = Guid.NewGuid(),
                BecaId = beca.Id,
                PeriodoAcademicoId = Guid.NewGuid(),
                Periodo = "2026-3",
                Limite = new DateOnly(2027, 2, 15)
            });
        });
        using var cliente = ClienteConRol(host, "Integracion");

        var datos = await cliente.GetFromJsonAsync<JsonElement>("/internos/periodos/2026-3/en-uso");

        datos.GetProperty("enUso").GetBoolean().Should().BeTrue();
        datos.GetProperty("motivo").GetString().Should().Contain("seguimientos");
    }

    [Fact]
    public async Task EnUso_VentanaLigada_DevuelveEnUsoTrue()
    {
        await using var host = await CrearHostAsync();
        await SembrarAsync(host, db => db.Set<VentanaDeRenovacionFila>().Add(new VentanaDeRenovacionFila
        {
            ProgramaId = Guid.NewGuid(),
            PeriodoAcademicoId = Guid.NewGuid(),
            EventoId = Guid.NewGuid(),
            Periodo = "2026-4",
            Desde = DateTimeOffset.UtcNow,
            Hasta = DateTimeOffset.UtcNow.AddDays(1),
            Version = 1
        }));
        using var cliente = ClienteConRol(host, "ServicioInterno");

        var datos = await cliente.GetFromJsonAsync<JsonElement>("/internos/periodos/2026-4/en-uso");

        datos.GetProperty("enUso").GetBoolean().Should().BeTrue();
        datos.GetProperty("motivo").GetString().Should().Contain("ventanas");
    }

    [Fact]
    public async Task EnUso_PeriodoLibre_DevuelveEnUsoFalse()
    {
        await using var host = await CrearHostAsync();
        using var cliente = ClienteConRol(host, "ServicioInterno");

        var respuesta = await cliente.GetAsync("/internos/periodos/2026-5/en-uso");

        respuesta.StatusCode.Should().Be(HttpStatusCode.OK);
        var datos = await respuesta.Content.ReadFromJsonAsync<JsonElement>();
        datos.GetProperty("codigo").GetString().Should().Be("2026-5");
        datos.GetProperty("enUso").GetBoolean().Should().BeFalse();
        datos.GetProperty("motivo").ValueKind.Should().Be(JsonValueKind.Null);
    }

    [Fact]
    public async Task EnUso_FalloDeLectura_Devuelve503()
    {
        await using var host = await CrearHostAsync(servicios =>
        {
            servicios.RemoveAll<IConsultaUsoDePeriodo>();
            servicios.AddScoped<IConsultaUsoDePeriodo, ConsultaQueFalla>();
        });
        using var cliente = ClienteConRol(host, "Integracion");

        var respuesta = await cliente.GetAsync("/internos/periodos/2026-1/en-uso");

        respuesta.StatusCode.Should().Be(HttpStatusCode.ServiceUnavailable);
        var problema = await respuesta.Content.ReadFromJsonAsync<JsonElement>();
        problema.GetProperty("codigo").GetString().Should().Be("Periodo.NoDisponible");
    }

    private sealed class FabricaPeriodos(string cadenaDeConexion, Action<IServiceCollection>? sobrescribir)
        : WebApplicationFactory<Program>
    {
        protected override void ConfigureWebHost(IWebHostBuilder builder)
        {
            builder.UseEnvironment("Development");
            builder.ConfigureAppConfiguration((_, cfg) => cfg.AddInMemoryCollection(new Dictionary<string, string?>
            {
                ["ConnectionStrings:GestionDeBecas"] = cadenaDeConexion,
                ["GestionDeBecas:AplicarMigracionesAlIniciar"] = "true",
                ["Hangfire:Habilitado"] = "false",
                ["KEYCLOAK_URL"] = "http://keycloak-test",
                ["KEYCLOAK_REALM"] = "ascenso",
                ["KEYCLOAK_AUDIENCIA"] = AudienciaPrueba,
                ["AREA7_CALENDARIO_URL"] = "http://calendario-test:8080",
            }));

            builder.ConfigureServices(services =>
            {
                services.PostConfigure<JwtBearerOptions>(JwtBearerDefaults.AuthenticationScheme, opts =>
                {
                    opts.Authority = null;
                    opts.MetadataAddress = null!;
                    opts.RequireHttpsMetadata = false;
                    opts.TokenValidationParameters = new TokenValidationParameters
                    {
                        ValidateIssuer = true,
                        ValidIssuer = IssuerPrueba,
                        ValidateAudience = true,
                        ValidAudience = AudienciaPrueba,
                        ValidateIssuerSigningKey = true,
                        IssuerSigningKey = ClaveFirma,
                        ValidateLifetime = true,
                    };
                });
                sobrescribir?.Invoke(services);
            });
        }

        protected override void Dispose(bool disposing)
        {
            base.Dispose(disposing);
            if (disposing)
                NpgsqlConnection.ClearPool(new NpgsqlConnection(cadenaDeConexion));
        }
    }
}
