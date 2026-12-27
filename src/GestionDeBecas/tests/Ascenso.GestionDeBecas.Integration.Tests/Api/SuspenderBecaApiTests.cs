using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using Ascenso.GestionDeBecas.Application.Abstracciones;
using Ascenso.GestionDeBecas.Application.CicloDeVida;
using Ascenso.GestionDeBecas.Infrastructure.Autorizacion;
using Ascenso.GestionDeBecas.Infrastructure.Mensajeria;
using Ascenso.GestionDeBecas.Infrastructure.Persistencia;
using Microsoft.AspNetCore.Hosting;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;
using Microsoft.Extensions.DependencyInjection;

namespace Ascenso.GestionDeBecas.Integration.Tests.Api;

public partial class GestionDeBecasApiTests
{
    [Fact]
    public async Task ReactivarBeca_SinToken_Devuelve401()
    {
        await using var host = await CrearHostAsync();
        using var cliente = host.CreateClient();
        using var respuesta = await cliente.PostAsJsonAsync($"/api/seguimiento/becas/{Guid.NewGuid()}/reactivar",
            new { justificacion = "Revisión", origenVerificacion = "Proveedor" });
        respuesta.StatusCode.Should().Be(HttpStatusCode.Unauthorized);
    }

    [Fact]
    public async Task PosponerRevision_SinToken_Devuelve401()
    {
        await using var host = await CrearHostAsync();
        using var cliente = host.CreateClient();
        using var respuesta = await cliente.PostAsJsonAsync(
            $"/api/seguimiento/becas/{Guid.NewGuid()}/suspension/posponer-revision",
            new { nuevaFecha = new DateOnly(2027, 1, 16), justificacion = "Revisar informe" });
        respuesta.StatusCode.Should().Be(HttpStatusCode.Unauthorized);
    }

    private sealed class ReceptorDePrueba(Func<HttpRequestMessage, Task<HttpResponseMessage>> recibir) : HttpMessageHandler
    {
        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken ct) => recibir(request);
    }

    private sealed class RelojEnMedianoche(bool medianocheExacta) : IReloj
    {
        public DateTimeOffset Ahora => new DateTimeOffset(2027, 1, 15, 4, 0, 0, TimeSpan.Zero)
            .AddSeconds(medianocheExacta ? 0 : -1);
    }

    [Theory]
    [InlineData("sinOtp", HttpStatusCode.Forbidden)]
    [InlineData("fueraDeAlcance", HttpStatusCode.Forbidden)]
    [InlineData("conflicto", HttpStatusCode.Forbidden)]
    [InlineData("personaDesconocida", HttpStatusCode.Forbidden)]
    [InlineData("baseAmbigua", HttpStatusCode.Conflict)]
    [InlineData("medianocheExacta", HttpStatusCode.BadRequest)]
    [InlineData("fechaLocalActual", HttpStatusCode.BadRequest)]
    [InlineData("otorgada", HttpStatusCode.BadRequest)]
    [InlineData("migrada", HttpStatusCode.OK)]
    [InlineData("fallaBitacora", HttpStatusCode.InternalServerError)]
    public async Task Suspension_directa_verifica_recurso_y_confirma_atomicamente(string caso, HttpStatusCode esperado)
    {
        var persona = Guid.NewGuid();
        var postulante = Guid.NewGuid();
        var programa = Guid.NewGuid();
        var beca = Guid.NewGuid();
        var actor = Guid.NewGuid();
        var periodoId = Guid.NewGuid();
        var consultas = 0;
        var entregas = new List<JsonElement>();
        await using var fabrica = await CrearHostAsync();
        await using var host = fabrica.WithWebHostBuilder(builder =>
        {
            builder.UseSetting("AREA7_CALENDARIO_URL", "http://calendario");
            builder.UseSetting("EVENTOS_DESTINOS", "http://receptor/internos/eventos");
            builder.UseSetting("Fundacion:ZonaHoraria", "America/Caracas");
            builder.ConfigureServices(services =>
            {
                services.AddHttpClient(Infrastructure.Calendario.ConsultaDePeriodosHttp.NombreHttpClient)
                    .ConfigurePrimaryHttpMessageHandler(() => new ReceptorDePrueba(req =>
                        Task.FromResult(new HttpResponseMessage(HttpStatusCode.OK)
                        {
                            Content = JsonContent.Create(new { id = periodoId, codigo = "2026-2" })
                        })));
                services.AddSingleton<IReloj>(new RelojEnMedianoche(caso == "medianocheExacta"));
                services.AddHttpClient<IAutorizacionDeSuspension, AutorizacionDeSuspensionHttp>(http =>
                    http.BaseAddress = new Uri("http://administracion/"))
                    .ConfigurePrimaryHttpMessageHandler(() => new ReceptorDePrueba(async req =>
                    {
                        consultas++;
                        req.RequestUri!.AbsolutePath.Should().Be("/internos/autorizacion/decidir");
                        var datos = await req.Content!.ReadFromJsonAsync<JsonElement>();
                        datos.GetProperty("personaId").GetGuid().Should().Be(persona);
                        datos.GetProperty("programaId").GetGuid().Should().Be(programa);
                        datos.GetProperty("usuarioId").GetGuid().Should().Be(actor);
                        datos.GetProperty("permiso").GetString().Should().Be("SuspenderBecas");
                        var conflicto = caso == "conflicto" && datos.GetProperty("personaId").GetGuid() == persona;
                        return new HttpResponseMessage(HttpStatusCode.OK)
                        {
                            Content = JsonContent.Create(new { permitido = caso != "fueraDeAlcance" && !conflicto })
                        };
                    }));
                services.AddHttpClient(DespachadorDeOutbox.NombreHttpClient)
                    .ConfigurePrimaryHttpMessageHandler(() => new ReceptorDePrueba(async req =>
                    {
                        entregas.Add(await req.Content!.ReadFromJsonAsync<JsonElement>());
                        return new HttpResponseMessage(HttpStatusCode.Accepted);
                    }));
            });
        });
        using var client = host.CreateClient();
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", EmitirJwt("Integracion"));
        var oferta = new
        {
            eventoId = Guid.NewGuid(), tipo = "OfertaAceptada", origen = "Ascenso.Programas",
            contenido = new
            {
                becaId = beca, ofertaId = Guid.NewGuid(), programaId = programa, personaId = persona,
                postulanteId = postulante, becarioId = Guid.NewGuid(), universidadId = Guid.NewGuid(),
                periodoAcademicoId = periodoId, periodo = "2026-2", montoPorPeriodo = 600m,
                duracionEnPeriodos = 2, exigeCompromiso = caso == "otorgada"
            }
        };
        (await client.PostAsJsonAsync("/internos/eventos", oferta)).StatusCode.Should().Be(HttpStatusCode.OK);
        await using var scope = host.Services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<GestionDeBecasDbContext>();
        var migrador = db.GetService<IMigrator>();
        await migrador.MigrateAsync("20261207201557_Inicial");
        if (caso == "baseAmbigua")
            await db.Database.ExecuteSqlRawAsync("UPDATE becas SET version_de_estado = 5");
        await migrador.MigrateAsync();
        if (caso == "personaDesconocida")
            await db.Database.ExecuteSqlInterpolatedAsync($"UPDATE becas SET persona_id = {Guid.Empty}");
        if (caso == "fallaBitacora")
            await db.Database.ExecuteSqlRawAsync("ALTER TABLE bitacora ADD CHECK (tipo_de_evento <> 'BecaSuspendida')");
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer",
            EmitirJwt("Coordinador", sujeto: actor, otp: caso != "sinOtp"));
        var respuesta = await client.PostAsJsonAsync($"/api/seguimiento/becas/{beca}/suspender", new
        {
            motivo = "Revisión", accionEsperada = "Entregar informe",
            fechaDeRevision = caso == "fechaLocalActual" ? "2027-01-14" : "2027-01-15"
        });
        respuesta.StatusCode.Should().Be(esperado);
        consultas.Should().Be(caso is "sinOtp" or "personaDesconocida" ? 0 : 1);
        var fila = await db.Becas.AsNoTracking().SingleAsync();
        var exito = esperado == HttpStatusCode.OK;
        fila.Estado.Should().Be(exito ? "Suspendida" : caso == "otorgada" ? "Otorgada" : "Activa");
        fila.VersionFinanciera.Should().Be(caso == "baseAmbigua" ? null : caso == "otorgada" ? 1L : exito ? 3L : 2L);
        (await db.Bitacora.CountAsync(b => b.TipoDeEvento == "BecaSuspendida")).Should().Be(exito ? 1 : 0);
        (await db.OutboxMensajes.CountAsync(b => b.Tipo == "BecaSuspendida")).Should().Be(exito ? 1 : 0);
        if (exito)
        {
            await scope.ServiceProvider.GetRequiredService<DespachadorDeOutbox>().DespacharPendientesAsync();
            var sobre = entregas.Single(e => e.GetProperty("tipo").GetString() == "BecaSuspendida");
            sobre.GetProperty("origen").GetString().Should().Be("Ascenso.GestionDeBecas");
            var contenido = sobre.GetProperty("contenido");
            contenido.GetProperty("versionFinancieraAnterior").GetInt64().Should().Be(2);
            contenido.GetProperty("versionDeEstado").GetInt64().Should().Be(3);
            contenido.GetProperty("suspensionId").GetGuid().Should().Be(fila.SuspensionId!.Value);

            const string nuevaFecha = "2027-01-20";
            var ruta = $"/api/seguimiento/becas/{beca}/suspension/posponer-revision";
            var solicitud = new { nuevaFecha, justificacion = "El informe aún no está disponible" };
            client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer",
                EmitirJwt("Coordinador", sujeto: actor, otp: false));
            (await client.PostAsJsonAsync(ruta, solicitud)).StatusCode.Should().Be(HttpStatusCode.Forbidden);
            client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer",
                EmitirJwt("Coordinador", sujeto: actor, otp: true));
            (await client.PostAsJsonAsync(ruta, solicitud)).StatusCode.Should().Be(HttpStatusCode.OK);
            var actualizada = await db.Becas.AsNoTracking().SingleAsync();
            actualizada.Estado.Should().Be("Suspendida");
            actualizada.VersionFinanciera.Should().Be(3);
            actualizada.VersionDeEstado.Should().Be(4);
            actualizada.FechaDeRevision.Should().Be(new DateOnly(2027, 1, 20));
            (await db.Bitacora.CountAsync(b => b.TipoDeEvento == "FechaDeRevisionModificada")).Should().Be(1);
            await scope.ServiceProvider.GetRequiredService<DespachadorDeOutbox>().DespacharPendientesAsync();
            var modificacion = entregas.Single(e => e.GetProperty("tipo").GetString() == "FechaDeRevisionModificada")
                .GetProperty("contenido");
            modificacion.GetProperty("suspensionId").GetGuid().Should().Be(fila.SuspensionId.Value);
            modificacion.GetProperty("nuevaFecha").GetString().Should().Be(nuevaFecha);

            var certificados = scope.ServiceProvider.GetRequiredService<ReportesAcademicosCertificados>();
            (await certificados.RegistrarAsync(beca, periodoId, new(1, fila.UniversidadId, 15, 20, 3, 0, true,
                "documento-47", new Dictionary<string, Domain.CicloDeVida.Becas.ValorAcademico>(), "Inscrito"), default))
                .Should().BeTrue();
            var reactivar = $"/api/seguimiento/becas/{beca}/reactivar";
            var evidencia = new { origenVerificacion = "Constancia", referenciaConstancia = "documento-47",
                justificacion = "Matrícula verificada" };
            (await client.PostAsJsonAsync(reactivar, evidencia with { referenciaConstancia = "ajena" }))
                .StatusCode.Should().Be(HttpStatusCode.BadRequest);
            (await client.PostAsJsonAsync(reactivar, evidencia)).StatusCode.Should().Be(HttpStatusCode.OK);
            var activa = await db.Becas.AsNoTracking().SingleAsync();
            activa.Estado.Should().Be("Activa");
            activa.SuspensionId.Should().BeNull();
            activa.VersionFinanciera.Should().Be(5);
            (await db.Bitacora.CountAsync(b => b.TipoDeEvento == "BecaReactivada")).Should().Be(1);
            await scope.ServiceProvider.GetRequiredService<DespachadorDeOutbox>().DespacharPendientesAsync();
            var evento = entregas.Single(e => e.GetProperty("tipo").GetString() == "BecaReactivada").GetProperty("contenido");
            evento.GetProperty("versionFinancieraAnterior").GetInt64().Should().Be(3);
            evento.GetProperty("periodoVigente").GetString().Should().Be("2026-2");
            evento.GetProperty("periodoAcademicoId").GetGuid().Should().Be(periodoId);
        }
    }
}
