using System.IdentityModel.Tokens.Jwt;
using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Security.Claims;
using System.Text;
using System.Text.Json;
using Ascenso.GestionDeBecas.Infrastructure.Calendario;
using Ascenso.GestionDeBecas.Infrastructure.Persistencia;
using Ascenso.GestionDeBecas.Integration.Tests.Infraestructura;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.IdentityModel.Tokens;
using Npgsql;

namespace Ascenso.GestionDeBecas.Integration.Tests.Api;

[Collection(ColeccionPostgres.Nombre)]
public class GestionDeBecasApiTests(PostgresFixture postgres)
{
    private const string IssuerPrueba = "http://keycloak-test/realms/ascenso";
    private const string AudienciaPrueba = "gestion-becas-api";
    private static readonly SymmetricSecurityKey ClaveFirma =
        new(Encoding.UTF8.GetBytes("clave-simetrica-de-prueba-para-jwt-area5-32bytes!"));

    [Fact]
    public async Task Renovaciones_se_muestran_solo_al_becario_titular()
    {
        await using var host = await CrearHostAsync();
        var titular = Guid.NewGuid();
        var becaId = Guid.NewGuid();
        var renovacionId = Guid.NewGuid();
        var ruta = $"/api/seguimiento/becas/{becaId}/renovaciones";
        using var consulta = host.CreateClient();
        using var integracion = host.crearClienteIntegracion();
        var aceptacion = new
        {
            eventoId = Guid.NewGuid(), tipo = "OfertaAceptada",
            contenido = new
            {
                becaId, ofertaId = Guid.NewGuid(), becarioId = Guid.NewGuid(), personaId = titular,
                programaId = Guid.NewGuid(), universidadId = Guid.NewGuid(), periodoAcademicoId = Guid.NewGuid(),
                periodo = "2026-1", montoPorPeriodo = 900m, duracionEnPeriodos = 4, exigeCompromiso = false
            }
        };
        (await integracion.PostAsJsonAsync("/internos/eventos", aceptacion)).StatusCode.Should().Be(HttpStatusCode.OK);
        await using (var scope = host.Services.CreateAsyncScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<GestionDeBecasDbContext>();
            db.Renovaciones.Add(new RenovacionFila
            {
                Id = renovacionId, BecaId = becaId, PeriodoAcademicoId = Guid.NewGuid(), Periodo = "2026-2",
                Monto = 850, Moneda = "USD", Estado = "PendienteDeEvaluacion"
            });
            await db.SaveChangesAsync();
        }

        (await consulta.GetAsync(ruta)).StatusCode.Should().Be(HttpStatusCode.Unauthorized);
        consulta.DefaultRequestHeaders.Authorization = new("Bearer", EmitirJwt("Postulante", titular));
        (await consulta.GetAsync(ruta)).StatusCode.Should().Be(HttpStatusCode.Forbidden);
        consulta.DefaultRequestHeaders.Authorization = new("Bearer", EmitirJwt("Becario"));
        (await consulta.GetAsync(ruta)).StatusCode.Should().Be(HttpStatusCode.NotFound);
        consulta.DefaultRequestHeaders.Authorization = new("Bearer", EmitirJwt("Becario", titular));
        using var respuesta = await consulta.GetAsync(ruta);
        respuesta.StatusCode.Should().Be(HttpStatusCode.OK);
        var datos = await respuesta.Content.ReadFromJsonAsync<JsonElement>();
        datos.GetProperty("periodosRestantes").GetInt32().Should().Be(3);
        datos.GetProperty("solicitudes")[0].GetProperty("id").GetGuid().Should().Be(renovacionId);
        datos.GetProperty("solicitudes")[0].GetProperty("estado").GetString().Should().Be("PendienteDeEvaluacion");
    }

    [Fact]
    public async Task Salud_responde_200_sin_autenticacion()
    {
        await using var host = await CrearHostAsync();
        using var client = host.CreateClient();

        using var respuesta = await client.GetAsync("/salud");

        respuesta.StatusCode.Should().Be(HttpStatusCode.OK);
    }

    [Fact]
    public async Task Receptor_de_eventos_exige_JWT_con_politica_Integracion()
    {
        await using var host = await CrearHostAsync();
        var sobre = new
        {
            eventoId = Guid.NewGuid(),
            tipo = "BecarioHabilitado",
            origen = "Ascenso.Programas",
            ocurridoEn = DateTimeOffset.UtcNow,
            contenido = new { becarioId = Guid.NewGuid() }
        };

        using var anonimo = host.CreateClient();
        (await anonimo.PostAsJsonAsync("/internos/eventos", sobre))
            .StatusCode.Should().Be(HttpStatusCode.Unauthorized);

        using var postulante = host.CreateClient();
        postulante.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", EmitirJwt("Postulante"));
        (await postulante.PostAsJsonAsync("/internos/eventos", sobre))
            .StatusCode.Should().Be(HttpStatusCode.Forbidden);

        using var integracion = host.crearClienteIntegracion();
        (await integracion.PostAsJsonAsync("/internos/eventos", sobre))
            .StatusCode.Should().Be(HttpStatusCode.OK);
    }

    [Fact]
    public async Task OfertaAceptada_sin_periodo_lo_resuelve_en_Calendario_y_reintenta_con_503_si_Calendario_falla()
    {
        var calendarioDisponible = false;
        var periodoAcademicoId = Guid.NewGuid();

        await using var host = await CrearHostAsync(req =>
        {
            if (!calendarioDisponible)
                return new HttpResponseMessage(HttpStatusCode.ServiceUnavailable);

            req.RequestUri!.AbsolutePath.Should().Be($"/api/calendario/periodos/{periodoAcademicoId}");
            return new HttpResponseMessage(HttpStatusCode.OK)
            {
                Content = JsonContent.Create(new
                {
                    id = periodoAcademicoId,
                    codigo = "2026-2",
                    fechaInicio = "2026-09-01",
                    fechaFin = "2026-12-31",
                    estado = "Actual"
                })
            };
        });

        using var client = host.crearClienteIntegracion();
        var eventoId = Guid.NewGuid();
        var becaId = Guid.NewGuid();
        var postulanteId = Guid.NewGuid();

        // Payload exacto de Programas (PR #177 + PR #180): sin campo 'periodo' y con 'postulanteId'
        var sobreOferta = new
        {
            eventoId,
            tipo = "OfertaAceptada",
            origen = "Ascenso.Programas",
            ocurridoEn = DateTimeOffset.UtcNow,
            contenido = new
            {
                ofertaId = Guid.NewGuid(),
                programaId = Guid.NewGuid(),
                cicloId = Guid.NewGuid(),
                postulacionId = Guid.NewGuid(),
                postulanteId,
                becaId,
                becarioId = Guid.NewGuid(),
                universidadId = Guid.NewGuid(),
                periodoAcademicoId,
                montoPorPeriodo = 1600m,
                duracionEnPeriodos = 8,
                condiciones = new[] { "Mantener promedio >= 16" },
                exigeCompromiso = true,
                actorId = postulanteId,
                actorRol = "Postulante"
            }
        };

        // 1) Calendario caído -> 503 Service Unavailable y NO marca el evento procesado
        using var rFallo = await client.PostAsJsonAsync("/internos/eventos", sobreOferta);
        rFallo.StatusCode.Should().Be(HttpStatusCode.ServiceUnavailable);

        await using (var scope = host.Services.CreateAsyncScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<GestionDeBecasDbContext>();
            (await db.EventosProcesados.AnyAsync(e => e.EventoId == eventoId)).Should().BeFalse();
        }

        // 2) Calendario operativo -> reintento con el mismo eventoId responde 200 OK, guarda postulanteId como PersonaId y periodo 2026-2
        calendarioDisponible = true;
        using var rExito = await client.PostAsJsonAsync("/internos/eventos", sobreOferta);
        rExito.StatusCode.Should().Be(HttpStatusCode.OK);

        using var rDetalle = await client.GetAsync($"/api/seguimiento/becas/{becaId}");
        rDetalle.StatusCode.Should().Be(HttpStatusCode.OK);
        using var doc = JsonDocument.Parse(await rDetalle.Content.ReadAsStringAsync());
        doc.RootElement.GetProperty("periodo").GetString().Should().Be("2026-2");
        doc.RootElement.GetProperty("estado").GetString().Should().Be("Otorgada");

        await using (var scope = host.Services.CreateAsyncScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<GestionDeBecasDbContext>();
            var beca = await db.Becas.AsNoTracking().SingleAsync(b => b.Id == becaId);
            beca.PersonaId.Should().Be(postulanteId);
            beca.PeriodoActual.Should().Be("2026-2");
        }
    }

    [Fact]
    public async Task Consultas_de_beca_exigen_JWT_con_politica_Integracion()
    {
        await using var host = await CrearHostAsync();
        using var anonimo = host.CreateClient();
        var becaId = Guid.NewGuid();

        (await anonimo.GetAsync($"/api/seguimiento/becas/{becaId}/estado-para-pagos"))
            .StatusCode.Should().Be(HttpStatusCode.Unauthorized);
        (await anonimo.GetAsync($"/api/seguimiento/becas/{becaId}"))
            .StatusCode.Should().Be(HttpStatusCode.Unauthorized);

        using var sinRol = host.CreateClient();
        sinRol.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", EmitirJwt("Postulante"));
        (await sinRol.GetAsync($"/api/seguimiento/becas/{becaId}/estado-para-pagos"))
            .StatusCode.Should().Be(HttpStatusCode.Forbidden);

        using var integracion = host.crearClienteIntegracion();
        (await integracion.GetAsync($"/api/seguimiento/becas/{becaId}/estado-para-pagos"))
            .StatusCode.Should().Be(HttpStatusCode.NotFound);
        (await integracion.GetAsync($"/api/seguimiento/becas/{becaId}"))
            .StatusCode.Should().Be(HttpStatusCode.NotFound);
    }

    [Fact]
    public async Task Caso1_E2E_programa_con_compromiso_nace_Otorgada_y_pasa_a_Activa_con_CompromisoAprobado()
    {
        await using var host = await CrearHostAsync();
        using var client = host.crearClienteIntegracion();

        var becaId = Guid.NewGuid();
        var ofertaId = Guid.NewGuid();
        var becarioId = Guid.NewGuid();
        var postulanteId = Guid.NewGuid();
        var programaId = Guid.NewGuid();
        var universidadId = Guid.NewGuid();
        var periodoAcademicoId = Guid.NewGuid();

        // 1) Llega OfertaAceptada con exigeCompromiso = true (usando postulanteId como respaldo de personaId)
        using var rOferta = await client.PostAsJsonAsync("/internos/eventos", new
        {
            eventoId = Guid.NewGuid(),
            tipo = "OfertaAceptada",
            origen = "Ascenso.Programas",
            ocurridoEn = DateTimeOffset.UtcNow,
            correlacion = ofertaId.ToString(),
            contenido = new
            {
                ofertaId,
                programaId,
                postulanteId,
                becaId,
                becarioId,
                universidadId,
                periodoAcademicoId,
                periodo = "2026-1",
                montoPorPeriodo = 1850.50m,
                duracionEnPeriodos = 8,
                exigeCompromiso = true,
                actorId = postulanteId,
                actorRol = "Postulante"
            }
        });
        rOferta.StatusCode.Should().Be(HttpStatusCode.OK);

        // Verificar estado Otorgada como texto en ambos endpoints de lectura
        using var rEstado1 = await client.GetAsync($"/api/seguimiento/becas/{becaId}/estado-para-pagos");
        rEstado1.StatusCode.Should().Be(HttpStatusCode.OK);
        using (var doc = JsonDocument.Parse(await rEstado1.Content.ReadAsStringAsync()))
        {
            doc.RootElement.GetProperty("becarioId").GetGuid().Should().Be(becarioId);
            doc.RootElement.GetProperty("estado").ValueKind.Should().Be(JsonValueKind.String);
            doc.RootElement.GetProperty("estado").GetString().Should().Be("Otorgada");
        }

        using var rDetalle1 = await client.GetAsync($"/api/seguimiento/becas/{becaId}");
        rDetalle1.StatusCode.Should().Be(HttpStatusCode.OK);
        using (var doc = JsonDocument.Parse(await rDetalle1.Content.ReadAsStringAsync()))
        {
            doc.RootElement.GetProperty("estado").GetString().Should().Be("Otorgada");
            doc.RootElement.GetProperty("programaId").GetGuid().Should().Be(programaId);
            doc.RootElement.GetProperty("universidadId").GetGuid().Should().Be(universidadId);
            doc.RootElement.GetProperty("periodo").GetString().Should().Be("2026-1");
            doc.RootElement.GetProperty("montoAprobadoDelPeriodo").GetDecimal().Should().Be(1850.50m);
            doc.RootElement.GetProperty("compromisoExigido").GetBoolean().Should().BeTrue();
            doc.RootElement.GetProperty("compromisoAprobado").GetBoolean().Should().BeFalse();
            doc.RootElement.GetProperty("versionDeEstado").GetInt64().Should().Be(1);
        }

        // 2) Llega CompromisoAprobado con el mismo becaId
        var coordinadorId = Guid.NewGuid();
        using var rCompromiso = await client.PostAsJsonAsync("/internos/eventos", new
        {
            eventoId = Guid.NewGuid(),
            tipo = "CompromisoAprobado",
            origen = "Ascenso.Programas",
            ocurridoEn = DateTimeOffset.UtcNow,
            correlacion = becaId.ToString(),
            contenido = new
            {
                compromisoId = Guid.NewGuid(),
                becaId,
                becarioId,
                programaId,
                coordinadorId
            }
        });
        rCompromiso.StatusCode.Should().Be(HttpStatusCode.OK);

        using var rDetalle2 = await client.GetAsync($"/api/seguimiento/becas/{becaId}");
        rDetalle2.StatusCode.Should().Be(HttpStatusCode.OK);
        using (var doc = JsonDocument.Parse(await rDetalle2.Content.ReadAsStringAsync()))
        {
            doc.RootElement.GetProperty("estado").GetString().Should().Be("Activa");
            doc.RootElement.GetProperty("compromisoAprobado").GetBoolean().Should().BeTrue();
            doc.RootElement.GetProperty("versionDeEstado").GetInt64().Should().Be(2);
        }

        await using var scope = host.Services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<GestionDeBecasDbContext>();
        (await db.Bitacora.AsNoTracking().Select(b => b.TipoDeEvento).ToListAsync())
            .Should().BeEquivalentTo(["BecaOtorgada", "BecaActivada"]);
        (await db.OutboxMensajes.AsNoTracking().Select(o => o.Tipo).ToListAsync())
            .Should().BeEquivalentTo(["BecaOtorgada", "BecaActivada"]);
    }

    [Fact]
    public async Task Caso2_E2E_programa_sin_compromiso_queda_Activa_de_inmediato()
    {
        await using var host = await CrearHostAsync();
        using var client = host.crearClienteIntegracion();
        var becaId = Guid.NewGuid();

        using var rOferta = await client.PostAsJsonAsync("/internos/eventos", new
        {
            eventoId = Guid.NewGuid(),
            tipo = "OfertaAceptada",
            origen = "Ascenso.Programas",
            ocurridoEn = DateTimeOffset.UtcNow,
            contenido = new
            {
                ofertaId = Guid.NewGuid(),
                programaId = Guid.NewGuid(),
                personaId = Guid.NewGuid(),
                becaId,
                becarioId = Guid.NewGuid(),
                universidadId = Guid.NewGuid(),
                periodoAcademicoId = Guid.NewGuid(),
                periodo = "2026-2",
                montoPorPeriodo = 1400m,
                duracionEnPeriodos = 6,
                exigeCompromiso = false
            }
        });
        rOferta.StatusCode.Should().Be(HttpStatusCode.OK);

        using var rEstado = await client.GetAsync($"/api/seguimiento/becas/{becaId}/estado-para-pagos");
        rEstado.StatusCode.Should().Be(HttpStatusCode.OK);
        using var doc = JsonDocument.Parse(await rEstado.Content.ReadAsStringAsync());
        doc.RootElement.GetProperty("estado").GetString().Should().Be("Activa");

        await using var scope = host.Services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<GestionDeBecasDbContext>();
        (await db.OutboxMensajes.AsNoTracking().Select(o => o.Tipo).ToListAsync())
            .Should().BeEquivalentTo(["BecaOtorgada", "BecaActivada"]);
    }

    [Fact]
    public async Task CompromisoAprobado_fuera_de_orden_responde_503_sin_marcar_procesado_y_triunfa_al_reintentar()
    {
        await using var host = await CrearHostAsync();
        using var client = host.crearClienteIntegracion();

        var eventoCompromisoId = Guid.NewGuid();
        var becaId = Guid.NewGuid();
        var becarioId = Guid.NewGuid();
        var programaId = Guid.NewGuid();

        var sobreCompromiso = new
        {
            eventoId = eventoCompromisoId,
            tipo = "CompromisoAprobado",
            origen = "Ascenso.Programas",
            ocurridoEn = DateTimeOffset.UtcNow,
            contenido = new
            {
                compromisoId = Guid.NewGuid(),
                becaId,
                becarioId,
                programaId,
                coordinadorId = Guid.NewGuid()
            }
        };

        // 1) Llega antes de OfertaAceptada -> 503 Service Unavailable y NO queda en eventos_procesados
        using var rTemprano = await client.PostAsJsonAsync("/internos/eventos", sobreCompromiso);
        rTemprano.StatusCode.Should().Be(HttpStatusCode.ServiceUnavailable);

        await using (var scope = host.Services.CreateAsyncScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<GestionDeBecasDbContext>();
            (await db.EventosProcesados.AnyAsync(e => e.EventoId == eventoCompromisoId)).Should().BeFalse();
        }

        // 2) Llega OfertaAceptada -> 200 OK (Otorgada)
        using var rOferta = await client.PostAsJsonAsync("/internos/eventos", new
        {
            eventoId = Guid.NewGuid(),
            tipo = "OfertaAceptada",
            origen = "Ascenso.Programas",
            ocurridoEn = DateTimeOffset.UtcNow,
            contenido = new
            {
                ofertaId = Guid.NewGuid(),
                programaId,
                postulanteId = Guid.NewGuid(),
                becaId,
                becarioId,
                universidadId = Guid.NewGuid(),
                periodoAcademicoId = Guid.NewGuid(),
                periodo = "2026-1",
                montoPorPeriodo = 1500m,
                duracionEnPeriodos = 8,
                exigeCompromiso = true
            }
        });
        rOferta.StatusCode.Should().Be(HttpStatusCode.OK);

        // 3) Reintento del mismo eventoId de CompromisoAprobado -> ahora responde 200 OK y activa la beca
        using var rReintento = await client.PostAsJsonAsync("/internos/eventos", sobreCompromiso);
        rReintento.StatusCode.Should().Be(HttpStatusCode.OK);

        using var rEstado = await client.GetAsync($"/api/seguimiento/becas/{becaId}/estado-para-pagos");
        using var doc = JsonDocument.Parse(await rEstado.Content.ReadAsStringAsync());
        doc.RootElement.GetProperty("estado").GetString().Should().Be("Activa");
    }

    [Fact]
    public async Task Receptor_rechaza_400_si_faltan_campos_obligatorios_e_ignora_200_eventos_no_suscritos()
    {
        await using var host = await CrearHostAsync();
        using var client = host.crearClienteIntegracion();

        // Falta universidadId y periodo -> 400 Bad Request
        using var rIncompleto = await client.PostAsJsonAsync("/internos/eventos", new
        {
            eventoId = Guid.NewGuid(),
            tipo = "OfertaAceptada",
            origen = "Ascenso.Programas",
            ocurridoEn = DateTimeOffset.UtcNow,
            contenido = new
            {
                ofertaId = Guid.NewGuid(),
                programaId = Guid.NewGuid(),
                postulanteId = Guid.NewGuid(),
                becaId = Guid.NewGuid(),
                becarioId = Guid.NewGuid(),
                periodoAcademicoId = Guid.NewGuid(),
                montoPorPeriodo = 1500m,
                duracionEnPeriodos = 8,
                exigeCompromiso = true
            }
        });
        rIncompleto.StatusCode.Should().Be(HttpStatusCode.BadRequest);

        // Evento de otra índole en EVENTOS_DESTINOS -> 200 OK ignorado sin bloquear el outbox emisor
        using var rAjeno = await client.PostAsJsonAsync("/internos/eventos", new
        {
            eventoId = Guid.NewGuid(),
            tipo = "BecarioHabilitado",
            origen = "Ascenso.Programas",
            ocurridoEn = DateTimeOffset.UtcNow,
            contenido = new { becarioId = Guid.NewGuid() }
        });
        rAjeno.StatusCode.Should().Be(HttpStatusCode.OK);
    }

    private async Task<FabricaApiPrueba> CrearHostAsync(
        Func<HttpRequestMessage, HttpResponseMessage>? simuladorCalendario = null)
    {
        var nombreDb = $"api_e2e_{Guid.NewGuid():N}";
        await using (var adminConn = new NpgsqlConnection(postgres.CadenaBase))
        {
            await adminConn.OpenAsync();
            await using var cmd = adminConn.CreateCommand();
            cmd.CommandText = $"CREATE DATABASE \"{nombreDb}\";";
            await cmd.ExecuteNonQueryAsync();
        }

        var cs = new NpgsqlConnectionStringBuilder(postgres.CadenaBase) { Database = nombreDb }.ConnectionString;
        return new FabricaApiPrueba(cs, rol => EmitirJwt(rol), simuladorCalendario);
    }

    private static string EmitirJwt(string rolRealm, Guid? sujeto = null)
    {
        var realmAccessJson = JsonSerializer.Serialize(new { roles = new[] { rolRealm } });
        var claims = new[]
        {
            new Claim(JwtRegisteredClaimNames.Sub, (sujeto ?? Guid.NewGuid()).ToString()),
            new Claim("realm_access", realmAccessJson, JsonClaimValueTypes.Json),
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

    private sealed class FabricaApiPrueba(
        string cadenaDeConexion,
        Func<string, string> emitirJwt,
        Func<HttpRequestMessage, HttpResponseMessage>? simuladorCalendario)
        : WebApplicationFactory<Program>
    {
        protected override void ConfigureWebHost(IWebHostBuilder builder)
        {
            builder.UseEnvironment("Development");
            builder.ConfigureAppConfiguration((_, cfg) =>
            {
                cfg.AddInMemoryCollection(new Dictionary<string, string?>
                {
                    ["ConnectionStrings:GestionDeBecas"] = cadenaDeConexion,
                    ["GestionDeBecas:AplicarMigracionesAlIniciar"] = "true",
                    ["Hangfire:Habilitado"] = "false",
                    ["KEYCLOAK_URL"] = "http://keycloak-test",
                    ["KEYCLOAK_REALM"] = "ascenso",
                    ["KEYCLOAK_AUDIENCIA"] = AudienciaPrueba,
                    ["AREA7_CALENDARIO_URL"] = "http://calendario-test:8080",
                });
            });

            builder.ConfigureServices(services =>
            {
                if (simuladorCalendario is not null)
                {
                    services.AddHttpClient(ConsultaDePeriodosHttp.NombreHttpClient)
                        .ConfigurePrimaryHttpMessageHandler(() => new SimuladorHttpHandler(simuladorCalendario));
                }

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
            });
        }

        public HttpClient crearClienteIntegracion()
        {
            var client = CreateClient();
            client.DefaultRequestHeaders.Authorization =
                new AuthenticationHeaderValue("Bearer", emitirJwt("Integracion"));
            return client;
        }

        protected override void Dispose(bool disposing)
        {
            base.Dispose(disposing);
            if (disposing)
                NpgsqlConnection.ClearPool(new NpgsqlConnection(cadenaDeConexion));
        }
    }

    private sealed class SimuladorHttpHandler(Func<HttpRequestMessage, HttpResponseMessage> responder) : HttpMessageHandler
    {
        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken) =>
            Task.FromResult(responder(request));
    }
}
