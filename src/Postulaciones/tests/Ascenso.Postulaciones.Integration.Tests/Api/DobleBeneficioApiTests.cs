using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using Ascenso.Postulaciones.Application.Abstracciones;
using Ascenso.Postulaciones.Application.DobleBeneficio;
using Ascenso.Postulaciones.Domain.Ciclos;
using Ascenso.Postulaciones.Domain.DobleBeneficio;
using Ascenso.Postulaciones.Domain.Postulantes;
using Ascenso.Postulaciones.Infrastructure;
using Ascenso.Postulaciones.Infrastructure.Adaptadores;
using Ascenso.Postulaciones.Infrastructure.Persistencia;
using Ascenso.Postulaciones.Integration.Tests.Apoyo;
using Microsoft.AspNetCore.TestHost;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;

namespace Ascenso.Postulaciones.Integration.Tests.Api;

[Collection(ColeccionBaseDeDatos.Nombre)]
public sealed class DobleBeneficioApiTests(BaseDeDatosFixture bd)
{
    private static readonly Guid BecaId = Guid.NewGuid();
    private static readonly Guid PeriodoId = Guid.NewGuid();

    [Fact]
    public async Task VerificarDobleBeneficio_ConfiguracionReal_LeeCicloPersistido()
    {
        var ciclo = await CrearCicloAsync();
        var cicloFuturo = await CrearCicloAsync(enVentana: false);
        var servicios = new ServiceCollection();
        servicios.AddInfrastructure(bd.Configuracion(), permitirClaveDeCifradoEfimera: true);
        await using var contenedor = servicios.BuildServiceProvider();
        await using var scope = contenedor.CreateAsyncScope();
        var lector = scope.ServiceProvider.GetRequiredService<ICiclosLectura>();

        var resumen = await lector.ObtenerCicloAsync(ciclo);
        resumen.Should().NotBeNull();
        resumen!.PeriodoAcademicoId.Should().Be(PeriodoId);
        resumen.Abierto.Should().BeTrue();
        (await lector.ObtenerCicloAsync(cicloFuturo))!.Abierto.Should().BeFalse();
        (await lector.ObtenerCicloAsync(Guid.NewGuid())).Should().BeNull();
    }

    [Theory]
    [InlineData(false, "DobleBeneficio.Bloqueado")]
    [InlineData(true, "DobleBeneficio.VerificacionNoDisponible")]
    public async Task ConsultarHistorial_AdaptadoresHttp_UsaContratoYFallaCerrada(bool respuestaInvalida, string codigo)
    {
        var postulante = await CrearPerfilAsync();
        var programa = Guid.NewGuid();
        var periodo = Guid.NewGuid();
        var ciclo = Guid.NewGuid();
        var configuracion = new ConfigurationBuilder().AddConfiguration(bd.Configuracion()).AddInMemoryCollection(new Dictionary<string, string?>
        {
            ["AREA3_PROGRAMAS_URL"] = "https://programas.example/api/programas",
            ["KEYCLOAK_AUTHORITY"] = "https://identidad.example/realms/ascenso",
            ["POSTULACIONES_CONVENIOS_CLIENT_ID"] = "postulaciones-prueba",
            ["POSTULACIONES_CONVENIOS_CLIENT_SECRET"] = "valor-local-de-prueba"
        }).Build();
        var servicios = new ServiceCollection();
        servicios.AddLogging();
        servicios.AddInfrastructure(configuracion);
        servicios.AddSingleton<ICiclosLectura>(new CicloFijo(new CicloResumenDto(ciclo, programa, "2026-1", periodo)));
        servicios.AddHttpClient("KeycloakConvenios").ConfigurePrimaryHttpMessageHandler(() => new RespuestaHttp(
            request =>
            {
                request.Method.Should().Be(HttpMethod.Post);
                request.RequestUri!.AbsolutePath.Should().EndWith("/protocol/openid-connect/token");
                return Task.FromResult(Ok(new { access_token = "jwt-servicio-prueba", expires_in = 300 }));
            }));
        servicios.AddHttpClient("ProgramasDobleBeneficio").ConfigurePrimaryHttpMessageHandler(() => new RespuestaHttp(
            async request =>
            {
                request.Headers.Authorization!.Parameter.Should().Be("jwt-servicio-prueba");
                if (request.Method == HttpMethod.Get)
                {
                    request.RequestUri!.AbsolutePath.Should().Be($"/api/programas/{programa}/configuracion-para-postular");
                    return Ok(new { id = programa, nombre = "Programa de destino", esCompleta = false,
                        permiteAcumulacion = false, estado = "Vigente" });
                }

                request.Method.Should().Be(HttpMethod.Post);
                request.RequestUri!.AbsolutePath.Should().Be("/api/programas/beneficios-para-postular");
                request.RequestUri.Query.Should().BeEmpty();
                var cuerpo = await request.Content!.ReadFromJsonAsync<JsonElement>();
                cuerpo.GetProperty("identificacion").GetString().Should().Be(
                    $"{postulante.Identificacion.Tipo}{postulante.Identificacion.NumeroNormalizado}");
                return respuestaInvalida ? Ok<object?[]>([null]) : Ok(new[] { new
                {
                    becaId = BecaId, programaId = Guid.NewGuid(), nombrePrograma = "Talento UCAB",
                    periodoAcademicoId = periodo, esCompleta = false, estado = "Suspendida"
                } });
            }));

        await using var contenedor = servicios.BuildServiceProvider();
        await using var alcance = contenedor.CreateAsyncScope();
        var verificador = alcance.ServiceProvider.GetRequiredService<VerificadorDeDobleBeneficio>();
        var resultado = await verificador.VerificarAsync(postulante.Id, ciclo, registrarBloqueo: true);
        resultado.Error.Codigo.Should().Be(codigo);
        if (!respuestaInvalida)
            resultado.Error.Mensaje.Should().Contain("2026-1").And.Contain("Talento UCAB");

        var db = alcance.ServiceProvider.GetRequiredService<PostulacionesDbContext>();
        (await db.Bitacora.CountAsync(b => b.EntidadId == postulante.Id.Valor
            && b.Evento == "PostulacionBloqueadaPorDobleBeneficio")).Should().Be(respuestaInvalida ? 0 : 1);
    }

    [Theory]
    [InlineData("sin-beca", HttpStatusCode.OK)]
    [InlineData("acumula", HttpStatusCode.OK)]
    [InlineData("bloquea", HttpStatusCode.UnprocessableEntity)]
    [InlineData("historial-caido", HttpStatusCode.ServiceUnavailable)]
    public async Task ConsultarDobleBeneficio_ResultadoDeRegla_NoEscribeBitacora(string escenario, HttpStatusCode estadoEsperado)
    {
        using var api = new ApiDePrueba(bd);
        using var apiConDatos = api.WithWebHostBuilder(builder => builder.ConfigureTestServices(services =>
        {
            services.AddSingleton<IHistorialDeBecas>(new Historial(escenario));
            services.AddSingleton<IProgramas>(new Programas(escenario == "acumula"));
        }));
        var postulante = await CrearPerfilAsync();
        var ciclo = await CrearCicloAsync();
        var ruta = $"/ciclos/{ciclo}/verificacion-doble-beneficio";
        using var cliente = apiConDatos.CreateClient();
        using var sinToken = await cliente.GetAsync(ruta);
        sinToken.StatusCode.Should().Be(HttpStatusCode.Unauthorized);
        cliente.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue(
            "Bearer", ApiDePrueba.Token(postulante.CuentaId.Valor, new[] { "Postulante" }));

        using var respuesta = await cliente.GetAsync(ruta);
        respuesta.StatusCode.Should().Be(estadoEsperado);
        var cuerpo = await respuesta.Content.ReadFromJsonAsync<JsonElement>();
        if (estadoEsperado == HttpStatusCode.OK)
        {
            cuerpo.GetProperty("permitido").GetBoolean().Should().BeTrue();
            cuerpo.GetProperty("conAcumulacion").GetBoolean().Should().Be(escenario == "acumula");
            if (escenario == "acumula")
                cuerpo.GetProperty("becaAcumuladaId").GetGuid().Should().Be(BecaId);
        }
        else if (escenario == "bloquea")
        {
            cuerpo.GetProperty("codigo").GetString().Should().Be("DobleBeneficio.Bloqueado");
            cuerpo.GetProperty("mensaje").GetString().Should().Contain("2026-1").And.Contain("Talento UCAB");
            cuerpo.GetProperty("errores").GetProperty("regla")[0].GetString().Should().Be("A");
        }
        else
        {
            cuerpo.GetProperty("codigo").GetString().Should().Be("DobleBeneficio.VerificacionNoDisponible");
        }

        await using var scope = apiConDatos.Services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<PostulacionesDbContext>();
        (await db.Bitacora.AnyAsync(b => b.EntidadId == postulante.Id.Valor
            && b.Evento == "PostulacionBloqueadaPorDobleBeneficio")).Should().BeFalse();
    }

    [Fact]
    public async Task VerificarDobleBeneficio_HistorialActualizado_ReevaluaVigencia()
    {
        var ciclo = await CrearCicloAsync();
        var postulante = await CrearPerfilAsync();
        var periodoAnterior = Guid.NewGuid();
        var programaAnterior = Guid.NewGuid();
        string? estadoVigente = "Activa";
        var beneficiosConsultados = 0;
        using var http = new HttpClient(new RespuestaHttp(request =>
        {
            request.RequestUri!.AbsolutePath.Should().Be("/api/programas/beneficios-para-postular");
            request.Method.Should().Be(HttpMethod.Post);
            beneficiosConsultados++;
            // Programas devuelve la beca mientras está vigente y la retira del historial consultable al concluir.
            return Task.FromResult(estadoVigente is string estado
                ? Ok(new[] { new { becaId = BecaId, programaId = programaAnterior, nombrePrograma = "Beca anterior",
                    periodoAcademicoId = periodoAnterior, esCompleta = true, estado } })
                : Ok(Array.Empty<object>()));
        })) { BaseAddress = new Uri("https://programas.example/api/programas/") };
        using var api = new ApiDePrueba(bd);
        using var host = api.WithWebHostBuilder(builder => builder.ConfigureTestServices(services =>
        {
            services.AddSingleton<IHistorialDeBecas>(new HistorialDeBecasHttpAdapter(http));
            services.AddSingleton<IProgramas>(new Programas(true, TipoCobertura.Completa));
        }));
        using var cliente = host.CreateClient();
        cliente.DefaultRequestHeaders.Authorization = new("Bearer", ApiDePrueba.Token(postulante.CuentaId.Valor, ["Postulante"]));
        var ruta = $"/ciclos/{ciclo}/verificacion-doble-beneficio";

        foreach (var estado in new[] { "Activa", "Suspendida" })
        {
            estadoVigente = estado;
            using var bloqueado = await cliente.GetAsync(ruta);
            bloqueado.StatusCode.Should().Be(HttpStatusCode.UnprocessableEntity);
            var problema = await bloqueado.Content.ReadFromJsonAsync<JsonElement>();
            problema.GetProperty("errores").GetProperty("regla")[0].GetString().Should().Be("B");
        }

        estadoVigente = null;
        var resultado = await cliente.GetFromJsonAsync<VerificacionDobleBeneficioDto>(ruta);
        resultado.Should().Be(new VerificacionDobleBeneficioDto(true, false, null));
        beneficiosConsultados.Should().Be(3);
    }

    [Fact]
    public async Task Iniciar_DobleBeneficioBloqueado_PersisteDetalleDeRegla()
    {
        using var api = new ApiDePrueba(bd);
        using var apiConDatos = api.WithWebHostBuilder(builder => builder.ConfigureTestServices(services =>
            services.AddSingleton<IHistorialDeBecas>(new Historial("bloquea"))));
        var postulante = await CrearPerfilAsync();
        await using var scope = apiConDatos.Services.CreateAsyncScope();
        var verificador = scope.ServiceProvider.GetRequiredService<VerificadorDeDobleBeneficio>();
        var ciclo = await CrearCicloAsync();

        var resultado = await verificador.VerificarAsync(postulante.Id, ciclo, registrarBloqueo: true);

        resultado.Error.Codigo.Should().Be("DobleBeneficio.Bloqueado");
        var db = scope.ServiceProvider.GetRequiredService<PostulacionesDbContext>();
        var entrada = await db.Bitacora.SingleAsync(b => b.EntidadId == postulante.Id.Valor
            && b.Evento == "PostulacionBloqueadaPorDobleBeneficio");
        entrada.Actor.Should().Be(postulante.CuentaId.Valor);
        using var datos = JsonDocument.Parse(entrada.DatosJson);
        datos.RootElement.GetProperty("cicloId").GetGuid().Should().Be(ciclo);
        datos.RootElement.GetProperty("becaCausanteId").GetGuid().Should().Be(BecaId);
        datos.RootElement.GetProperty("programaId").GetGuid().Should().NotBeEmpty();
        datos.RootElement.GetProperty("regla").GetString().Should().Be("A");
    }

    private async Task<Postulante> CrearPerfilAsync()
    {
        var postulante = DatosDePrueba.NuevoPerfil(Guid.NewGuid().ToString());
        await using var servicios = bd.CrearServicios();
        await using var scope = servicios.ComoPostulante(postulante.CuentaId.Valor);
        await scope.ServiceProvider.GetRequiredService<IRepositorioDePostulantes>().AgregarAsync(postulante);
        await scope.ServiceProvider.GetRequiredService<IUnidadDeTrabajo>().GuardarCambiosAsync();
        return postulante;
    }

    private async Task<Guid> CrearCicloAsync(bool enVentana = true)
    {
        var ahora = DateTimeOffset.UtcNow;
        var ciclo = new CicloRegistro
        {
            Id = Guid.NewGuid(), ProgramaId = Guid.NewGuid(), PeriodoAcademicoId = PeriodoId,
            PeriodoAcademico = "2026-1", Apertura = ahora.AddHours(enVentana ? -1 : 1),
            Cierre = ahora.AddHours(2), LimiteSubsanacion = ahora.AddHours(3),
            Cupo = 1, Estado = EstadoCiclo.Programado, Documentos = "[]",
            Elegibilidad = """{"universidadesIds":[],"carrerasIds":[],"cobertura":"Parcial","duracion":"1 periodo"}"""
        };
        await using var servicios = bd.CrearServicios();
        await using var scope = servicios.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<PostulacionesDbContext>();
        db.Ciclos.Add(ciclo);
        await db.SaveChangesAsync();
        return ciclo.Id;
    }

    private sealed class Historial(string escenario) : IHistorialDeBecas
    {
        public Task<IReadOnlyList<BecaExistente>> BecasPorIdentificacionAsync(
            Identificacion identificacion, CancellationToken cancellationToken = default)
        {
            if (escenario == "historial-caido")
                throw new HttpRequestException("Historial no disponible.");

            IReadOnlyList<BecaExistente> becas = escenario == "sin-beca" ? [] :
                [new(BecaId, Guid.NewGuid(), "Talento UCAB", string.Empty, TipoCobertura.Parcial, EstadoBeca.Activa, PeriodoId)];
            return Task.FromResult(becas);
        }
    }

    private sealed class Programas(bool acumula, TipoCobertura cobertura = TipoCobertura.Parcial) : IProgramas
    {
        public Task<ProgramaResumenDto?> ObtenerProgramaAsync(Guid programaId, CancellationToken cancellationToken = default) =>
            Task.FromResult<ProgramaResumenDto?>(new(programaId, "Programa de prueba", cobertura, acumula, "Vigente"));
    }

    private static HttpResponseMessage Ok<T>(T contenido) =>
        new(HttpStatusCode.OK) { Content = JsonContent.Create(contenido) };

    private sealed class CicloFijo(CicloResumenDto ciclo) : ICiclosLectura
    {
        public Task<CicloResumenDto?> ObtenerCicloAsync(Guid cicloId, CancellationToken cancellationToken = default) =>
            Task.FromResult<CicloResumenDto?>(cicloId == ciclo.Id ? ciclo : null);
    }

    private sealed class RespuestaHttp(Func<HttpRequestMessage, Task<HttpResponseMessage>> enviar) : HttpMessageHandler
    {
        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken) =>
            enviar(request);
    }
}
