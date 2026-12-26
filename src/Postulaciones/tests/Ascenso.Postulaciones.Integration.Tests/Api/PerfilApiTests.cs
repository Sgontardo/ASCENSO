using System.Globalization;
using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using Ascenso.Postulaciones.Application.Abstracciones;
using Ascenso.Postulaciones.Domain.Postulantes;
using Ascenso.Postulaciones.Infrastructure.Adaptadores;
using Ascenso.Postulaciones.Infrastructure.Persistencia;
using Ascenso.Postulaciones.Integration.Tests.Apoyo;
using Microsoft.AspNetCore.TestHost;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace Ascenso.Postulaciones.Integration.Tests.Api;

/// <summary>
/// Contrato HTTP de la HU-01 (decisión 5): códigos de la tabla de endpoints, validaciones de campo,
/// reglas de negocio y confidencialidad de los datos socioeconómicos (CA-01.2 a CA-01.5, FA-1 a FA-5, RD-101).
/// </summary>
[Collection(ColeccionBaseDeDatos.Nombre)]
public class PerfilApiTests
{
    private static readonly Guid Universidad = ConveniosSimuladoAdapter.UniversidadDemoId;
    private static readonly Guid Carrera = ConveniosSimuladoAdapter.CarreraDemoId;

    private readonly BaseDeDatosFixture _bd;

    public PerfilApiTests(BaseDeDatosFixture bd) => _bd = bd;

    private static string NuevaIdentificacion() =>
        BitConverter.ToUInt64(Guid.NewGuid().ToByteArray(), 0).ToString(CultureInfo.InvariantCulture);

    private static object Perfil(
        string numero,
        string correo = "ana@correo.com",
        string telefono = "04121234567",
        decimal ingreso = 1234.56m,
        int integrantes = 3,
        Guid? universidad = null,
        Guid? carrera = null) => new
        {
            tipoIdentificacion = "V",
            numeroIdentificacion = numero,
            correo,
            telefono,
            direccion = "Calle 1",
            universidadId = universidad ?? Universidad,
            carreraId = carrera ?? Carrera,
            condicionAcademica = "Matriculado",
            ingresoFamiliar = ingreso,
            integrantes
        };

    private static async Task<JsonDocument> Cuerpo(HttpResponseMessage respuesta) =>
        JsonDocument.Parse(await respuesta.Content.ReadAsStringAsync());

    [Fact]
    public async Task GuardarPerfil_CambioDePeriodo_UsaActualYRegistraCambio()
    {
        using var calendario = new RespuestaDeCalendario { Contenido = "{\"codigo\":\"2026-1\"}" };
        using var api = new ApiDePrueba(_bd);
        using var apiConCalendario = api.WithWebHostBuilder(builder => builder.ConfigureTestServices(services =>
            services.AddSingleton<ICalendarioAcademico>(new CalendarioAcademicoHttpAdapter(
                new HttpClient(calendario, disposeHandler: false) { BaseAddress = new Uri("https://calendario.example/") }))));
        using var cliente = apiConCalendario.CreateClient();
        cliente.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue(
            "Bearer", ApiDePrueba.Token(Guid.NewGuid().ToString(), new[] { "Postulante" }));
        var datos = Perfil(NuevaIdentificacion());

        using var registro = await cliente.PostAsJsonAsync("/perfil", datos);
        registro.StatusCode.Should().Be(HttpStatusCode.Created);
        var perfilInicial = await cliente.GetFromJsonAsync<JsonElement>("/perfil");
        perfilInicial.GetProperty("periodoAcademico").GetString().Should().Be("2026-1");

        calendario.Contenido = "{\"codigo\":\"2026-2\"}";
        using var actualizacion = await cliente.PutAsJsonAsync("/perfil", datos);
        actualizacion.StatusCode.Should().Be(HttpStatusCode.OK);
        var perfilActualizado = await cliente.GetFromJsonAsync<JsonElement>("/perfil");
        perfilActualizado.GetProperty("periodoAcademico").GetString().Should().Be("2026-2");

        await using var scope = apiConCalendario.Services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<PostulacionesDbContext>();
        var id = perfilInicial.GetProperty("id").GetGuid();
        var evento = await db.Bitacora.SingleAsync(x =>
            x.EntidadId == id && x.Evento == nameof(PerfilDePostulanteActualizado));
        evento.DatosJson.Should().Contain("periodoAcademico");
    }

    [Theory]
    [InlineData(HttpStatusCode.OK, "{}")]
    [InlineData(HttpStatusCode.OK, "no-es-json")]
    [InlineData(HttpStatusCode.ServiceUnavailable, "{}")]
    public async Task ActualizarPerfil_CalendarioSinPeriodoValido_Devuelve503YConservaPerfil(HttpStatusCode estado, string contenido)
    {
        using var calendario = new RespuestaDeCalendario { Contenido = "{\"codigo\":\"2026-1\"}" };
        using var api = new ApiDePrueba(_bd);
        using var apiConCalendario = api.WithWebHostBuilder(builder => builder.ConfigureTestServices(services =>
            services.AddSingleton<ICalendarioAcademico>(new CalendarioAcademicoHttpAdapter(
                new HttpClient(calendario, disposeHandler: false) { BaseAddress = new Uri("https://calendario.example/") }))));
        using var cliente = apiConCalendario.CreateClient();
        cliente.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue(
            "Bearer", ApiDePrueba.Token(Guid.NewGuid().ToString(), new[] { "Postulante" }));
        var numero = NuevaIdentificacion();
        using var registro = await cliente.PostAsJsonAsync("/perfil", Perfil(numero));
        registro.StatusCode.Should().Be(HttpStatusCode.Created);

        calendario.Estado = estado;
        calendario.Contenido = contenido;
        using var actualizacion = await cliente.PutAsJsonAsync("/perfil", Perfil(numero, telefono: "04141234567"));
        actualizacion.StatusCode.Should().Be(HttpStatusCode.ServiceUnavailable);
        using var error = await Cuerpo(actualizacion);
        error.RootElement.GetProperty("codigo").GetString().Should().Be("Area7.NoDisponible");
        var perfil = await cliente.GetFromJsonAsync<JsonElement>("/perfil");
        perfil.GetProperty("telefono").GetString().Should().Be("04121234567");
        perfil.GetProperty("periodoAcademico").GetString().Should().Be("2026-1");

        using var otroCliente = apiConCalendario.CreateClient();
        otroCliente.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue(
            "Bearer", ApiDePrueba.Token(Guid.NewGuid().ToString(), new[] { "Postulante" }));
        using var intento = await otroCliente.PostAsJsonAsync("/perfil", Perfil(NuevaIdentificacion()));
        intento.StatusCode.Should().Be(HttpStatusCode.ServiceUnavailable);
        using var perfilInexistente = await otroCliente.GetAsync("/perfil");
        perfilInexistente.StatusCode.Should().Be(HttpStatusCode.NotFound);
    }

    private sealed class RespuestaDeCalendario : HttpMessageHandler
    {
        public HttpStatusCode Estado { get; set; } = HttpStatusCode.OK;
        public string Contenido { get; set; } = "{}";

        protected override Task<HttpResponseMessage> SendAsync(
            HttpRequestMessage solicitud, CancellationToken cancellationToken)
        {
            solicitud.RequestUri!.AbsolutePath.Should().Be("/api/calendario/periodo-actual");
            return Task.FromResult(new HttpResponseMessage(Estado)
            {
                Content = new StringContent(Contenido, System.Text.Encoding.UTF8, "application/json")
            });
        }
    }

    [Fact]
    public async Task PostPerfil_ConTodosLosCamposFaltantes_Retorna400YSeñalaCadaCampo_CA012_FA1()
    {
        using var api = new ApiDePrueba(_bd);
        using var cliente = api.ComoPostulante($"sub-vacio-{Guid.NewGuid():N}");

        var respuesta = await cliente.PostAsJsonAsync("/perfil", new { });

        respuesta.StatusCode.Should().Be(HttpStatusCode.BadRequest);
        var texto = await respuesta.Content.ReadAsStringAsync();
        using var cuerpo = JsonDocument.Parse(texto);
        cuerpo.RootElement.TryGetProperty("errores", out var nodoErrores)
            .Should().BeTrue($"el cuerpo del 400 debe listar los campos: {texto}");
        var errores = nodoErrores.EnumerateObject().Select(p => p.Name).ToArray();

        errores.Should().Contain(new[]
        {
            nameof(RegistrarPerfilCommandShape.TipoIdentificacion),
            nameof(RegistrarPerfilCommandShape.NumeroIdentificacion),
            nameof(RegistrarPerfilCommandShape.Correo),
            nameof(RegistrarPerfilCommandShape.Telefono),
            nameof(RegistrarPerfilCommandShape.Direccion),
            nameof(RegistrarPerfilCommandShape.UniversidadId),
            nameof(RegistrarPerfilCommandShape.CarreraId),
            nameof(RegistrarPerfilCommandShape.CondicionAcademica),
            nameof(RegistrarPerfilCommandShape.IngresoFamiliar),
            nameof(RegistrarPerfilCommandShape.Integrantes)
        });
    }

    [Theory]
    [InlineData(-100, 3)]
    [InlineData(100, 0)]
    public async Task PostPerfil_ConDatosSocioeconomicosInvalidos_Retorna400_FA2(int ingreso, int integrantes)
    {
        using var api = new ApiDePrueba(_bd);
        using var cliente = api.ComoPostulante($"sub-fa2-{Guid.NewGuid():N}");

        var respuesta = await cliente.PostAsJsonAsync(
            "/perfil",
            Perfil(NuevaIdentificacion(), ingreso: ingreso, integrantes: integrantes));

        respuesta.StatusCode.Should().Be(HttpStatusCode.BadRequest);
    }

    [Fact]
    public async Task PostPerfil_ConUnaCuentaQueYaTienePerfil_Retorna409_RD101()
    {
        using var api = new ApiDePrueba(_bd);
        var sub = $"sub-doble-{Guid.NewGuid():N}";
        using var cliente = api.ComoPostulante(sub);

        var primero = await cliente.PostAsJsonAsync("/perfil", Perfil(NuevaIdentificacion()));
        primero.StatusCode.Should().Be(HttpStatusCode.Created);

        var segundo = await cliente.PostAsJsonAsync("/perfil", Perfil(NuevaIdentificacion()));

        segundo.StatusCode.Should().Be(HttpStatusCode.Conflict);
        using var cuerpo = await Cuerpo(segundo);
        cuerpo.RootElement.GetProperty("codigo").GetString().Should().Be("Perfil.CuentaYaTienePerfil");
    }

    [Fact]
    public async Task PostPerfil_ConUniversidadNoElegible_Retorna422_RD105()
    {
        using var api = new ApiDePrueba(_bd);
        using var cliente = api.ComoPostulante($"sub-no-elegible-{Guid.NewGuid():N}");

        var respuesta = await cliente.PostAsJsonAsync(
            "/perfil", Perfil(NuevaIdentificacion(), universidad: Guid.NewGuid()));

        respuesta.StatusCode.Should().Be(HttpStatusCode.UnprocessableEntity);
        using var cuerpo = await Cuerpo(respuesta);
        cuerpo.RootElement.GetProperty("codigo").GetString().Should().Be("Perfil.UniversidadOCarreraNoElegible");
        cuerpo.RootElement.GetProperty("mensaje").GetString()
            .Should().Contain("universidades aliadas").And.Contain("convenio vigente");
    }

    [Fact]
    public async Task PostPerfil_ConCarreraFueraDelConvenio_Retorna422_CA013()
    {
        using var api = new ApiDePrueba(_bd);
        using var cliente = api.ComoPostulante($"sub-carrera-{Guid.NewGuid():N}");

        var respuesta = await cliente.PostAsJsonAsync(
            "/perfil", Perfil(NuevaIdentificacion(), carrera: Guid.NewGuid()));

        respuesta.StatusCode.Should().Be(HttpStatusCode.UnprocessableEntity);
    }

    [Fact]
    public async Task PostPerfil_ConIdentificacionDuplicada_Retorna422SinDatosDelOtroPerfil_CA014_FA3()
    {
        using var api = new ApiDePrueba(_bd);
        var numero = NuevaIdentificacion();
        var correoDelPrimero = $"primero-{Guid.NewGuid():N}@correo.com";

        using var primero = api.ComoPostulante($"sub-primero-{Guid.NewGuid():N}");
        var alta = await primero.PostAsJsonAsync(
            "/perfil", Perfil(numero, correo: correoDelPrimero, telefono: "04141112233"));
        alta.StatusCode.Should().Be(HttpStatusCode.Created);

        using var segundo = api.ComoPostulante($"sub-segundo-{Guid.NewGuid():N}");
        var respuesta = await segundo.PostAsJsonAsync("/perfil", Perfil(numero));

        respuesta.StatusCode.Should().Be(HttpStatusCode.UnprocessableEntity);
        var texto = await respuesta.Content.ReadAsStringAsync();
        texto.Should().NotContain(correoDelPrimero, "no debe revelar datos del perfil existente");
        texto.Should().NotContain("04141112233");
        using var cuerpo = JsonDocument.Parse(texto);
        cuerpo.RootElement.GetProperty("codigo").GetString().Should().Be("Perfil.IdentificacionDuplicada");
    }

    [Fact]
    public async Task PutPerfil_RegistraElEventoConLosCamposCambiadosSinValoresSocioeconomicos_FA5_RD104()
    {
        using var api = new ApiDePrueba(_bd);
        var sub = $"sub-put-{Guid.NewGuid():N}";
        using var cliente = api.ComoPostulante(sub);
        var numero = NuevaIdentificacion();

        var alta = await cliente.PostAsJsonAsync("/perfil", Perfil(numero));
        alta.StatusCode.Should().Be(HttpStatusCode.Created);

        var actualizacion = await cliente.PutAsJsonAsync(
            "/perfil", Perfil(numero, telefono: "04149998877", ingreso: 999.99m));

        actualizacion.StatusCode.Should().Be(HttpStatusCode.OK);

        await using var servicios = _bd.CrearServicios();
        await using var alcance = servicios.CreateAsyncScope();
        var db = alcance.ServiceProvider.GetRequiredService<PostulacionesDbContext>();
        var postulanteId = await db.Postulantes.AsNoTracking()
            .Where(p => p.CuentaId == sub).Select(p => p.Id).SingleAsync();

        var evento = await db.Bitacora.AsNoTracking()
            .SingleAsync(b => b.EntidadId == postulanteId &&
                              b.Evento == nameof(PerfilDePostulanteActualizado));

        evento.DatosJson.Should().Contain("telefono").And.Contain("ingresoFamiliar");
        evento.DatosJson.Should().NotContain("999.99");
        evento.DatosJson.Should().NotContain("04149998877");
        evento.DatosJson.Should().NotContain("composicionFamiliar");
        evento.DatosJson.Should().Contain($"V-{numero}");
    }

    [Fact]
    public async Task RegistrarPerfil_IdentificacionConFormato_EmiteIdentificacionNormalizada()
    {
        using var api = new ApiDePrueba(_bd);
        var sub = $"sub-alta-id-{Guid.NewGuid():N}";
        using var cliente = api.ComoPostulante(sub);
        var numero = NuevaIdentificacion();

        var alta = await cliente.PostAsJsonAsync("/perfil", Perfil(numero));
        alta.StatusCode.Should().Be(HttpStatusCode.Created);

        await using var servicios = _bd.CrearServicios();
        await using var alcance = servicios.CreateAsyncScope();
        var db = alcance.ServiceProvider.GetRequiredService<PostulacionesDbContext>();
        var evento = await db.Bitacora.AsNoTracking()
            .SingleAsync(b => b.Evento == nameof(PerfilDePostulanteRegistrado) &&
                              b.EntidadId == db.Postulantes.Where(p => p.CuentaId == sub).Select(p => p.Id).Single());
        evento.DatosJson.Should().Contain($"V-{numero}");
        evento.DatosJson.Should().NotContain("ana@correo.com");
        evento.DatosJson.Should().NotContain("04121234567");
        evento.DatosJson.Should().NotContain("Calle 1");
        evento.DatosJson.Should().NotContain("ingresoFamiliar");
        evento.DatosJson.Should().NotContain("integrantes");
    }

    [Fact]
    public async Task PostPerfil_ConLaIdentificacionEscritaEnOtroFormato_Retorna422_RD102()
    {
        using var api = new ApiDePrueba(_bd);
        var numero = NuevaIdentificacion();

        using var primero = api.ComoPostulante($"sub-formato-1-{Guid.NewGuid():N}");
        (await primero.PostAsJsonAsync("/perfil", Perfil(numero)))
            .StatusCode.Should().Be(HttpStatusCode.Created);

        using var segundo = api.ComoPostulante($"sub-formato-2-{Guid.NewGuid():N}");
        var respuesta = await segundo.PostAsJsonAsync(
            "/perfil",
            new
            {
                tipoIdentificacion = "v",
                numeroIdentificacion = $" {numero[..2]}.{numero[2..]} ",
                correo = "otro@correo.com",
                telefono = "04141234567",
                direccion = "Calle 2",
                universidadId = Universidad,
                carreraId = Carrera,
                condicionAcademica = "Matriculado",
                ingresoFamiliar = 500m,
                integrantes = 2
            });

        respuesta.StatusCode.Should().Be(HttpStatusCode.UnprocessableEntity);
        using var cuerpo = await Cuerpo(respuesta);
        cuerpo.RootElement.GetProperty("codigo").GetString().Should().Be("Perfil.IdentificacionDuplicada");
    }

    [Fact]
    public async Task PutPerfil_ConLaIdentificacionDeOtroPerfil_NoGuardaElCambio_FA5()
    {
        using var api = new ApiDePrueba(_bd);
        var numeroOriginal = NuevaIdentificacion();
        var numeroAjeno = NuevaIdentificacion();

        using var otro = api.ComoPostulante($"sub-invalido-otro-{Guid.NewGuid():N}");
        (await otro.PostAsJsonAsync("/perfil", Perfil(numeroAjeno)))
            .StatusCode.Should().Be(HttpStatusCode.Created);

        var sub = $"sub-invalido-{Guid.NewGuid():N}";
        using var cliente = api.ComoPostulante(sub);
        (await cliente.PostAsJsonAsync("/perfil", Perfil(numeroOriginal)))
            .StatusCode.Should().Be(HttpStatusCode.Created);

        var respuesta = await cliente.PutAsJsonAsync(
            "/perfil", Perfil(numeroAjeno, telefono: "04149998877"));

        respuesta.StatusCode.Should().Be(HttpStatusCode.UnprocessableEntity);

        var perfil = await cliente.GetAsync("/perfil");
        perfil.StatusCode.Should().Be(HttpStatusCode.OK);
        using var cuerpo = await Cuerpo(perfil);
        cuerpo.RootElement.GetProperty("numeroIdentificacion").GetString().Should().Be(numeroOriginal);
        cuerpo.RootElement.GetProperty("telefono").GetString().Should().Be("04121234567");
    }

    [Fact]
    public async Task GetMiPerfil_MuestraLosDatosSocioeconomicosAlDueno_RD103()
    {
        using var api = new ApiDePrueba(_bd);
        var sub = $"sub-dueno-{Guid.NewGuid():N}";
        using var cliente = api.ComoPostulante(sub);

        (await cliente.PostAsJsonAsync("/perfil", Perfil(NuevaIdentificacion())))
            .StatusCode.Should().Be(HttpStatusCode.Created);

        var respuesta = await cliente.GetAsync("/perfil");

        respuesta.StatusCode.Should().Be(HttpStatusCode.OK);
        using var cuerpo = await Cuerpo(respuesta);
        cuerpo.RootElement.GetProperty("ingresoFamiliar").GetDecimal().Should().Be(1234.56m);
        cuerpo.RootElement.GetProperty("integrantes").GetInt32().Should().Be(3);
    }

    [Fact]
    public async Task GetPerfilDePostulante_UnCoordinadorAjenoNoVeLosDatosSocioeconomicos_CA015()
    {
        using var api = new ApiDePrueba(_bd);
        var sub = $"sub-ajeno-{Guid.NewGuid():N}";
        using var cliente = api.ComoPostulante(sub);

        var alta = await cliente.PostAsJsonAsync("/perfil", Perfil(NuevaIdentificacion()));
        alta.StatusCode.Should().Be(HttpStatusCode.Created);
        using var altaCuerpo = await Cuerpo(alta);
        var postulanteId = altaCuerpo.RootElement.GetProperty("id").GetGuid();

        using var coordinador = api.ComoCoordinador($"coord-{Guid.NewGuid():N}", Guid.NewGuid());
        var respuesta = await coordinador.GetAsync($"/postulantes/{postulanteId}");

        respuesta.StatusCode.Should().Be(HttpStatusCode.OK);
        using var cuerpo = await Cuerpo(respuesta);
        cuerpo.RootElement.GetProperty("ingresoFamiliar").ValueKind.Should().Be(JsonValueKind.Null);
        cuerpo.RootElement.GetProperty("integrantes").ValueKind.Should().Be(JsonValueKind.Null);
        (await respuesta.Content.ReadAsStringAsync()).Should().NotContain("1234.56");
    }

    [Fact]
    public async Task GetPerfilDePostulante_Inexistente_Retorna404()
    {
        using var api = new ApiDePrueba(_bd);
        using var coordinador = api.ComoCoordinador($"coord-{Guid.NewGuid():N}", Guid.NewGuid());

        var respuesta = await coordinador.GetAsync($"/postulantes/{Guid.NewGuid()}");

        respuesta.StatusCode.Should().Be(HttpStatusCode.NotFound);
    }

    /// <summary>Nombres de los campos del comando, usados para comprobar las claves de la respuesta 400.</summary>
    private static class RegistrarPerfilCommandShape
    {
        public const string TipoIdentificacion = "TipoIdentificacion";
        public const string NumeroIdentificacion = "NumeroIdentificacion";
        public const string Correo = "Correo";
        public const string Telefono = "Telefono";
        public const string Direccion = "Direccion";
        public const string UniversidadId = "UniversidadId";
        public const string CarreraId = "CarreraId";
        public const string CondicionAcademica = "CondicionAcademica";
        public const string IngresoFamiliar = "IngresoFamiliar";
        public const string Integrantes = "Integrantes";
    }
}
