using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using Ascenso.Comunicaciones.Application.Abstracciones;
using Ascenso.Comunicaciones.Application.Consultas;
using Ascenso.Comunicaciones.Domain.Comun;
using Ascenso.Comunicaciones.Integration.Tests.Apoyo;
using Ascenso.Comunicaciones.Infrastructure.Autorizacion;
using Ascenso.Comunicaciones.Infrastructure.Mensajeria;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;

namespace Ascenso.Comunicaciones.Integration.Tests.Seguridad;

/// <summary>
/// HU-76 / HU-77 de punta a punta: autorización dinámica por permiso, tipo, alcance y conflictos en políticas y
/// consultas; revocación inmediata; 404 para externos en consultas ajenas y 503 cuando el servicio de autorización falla.
/// </summary>
public sealed class AutorizacionDinamicaTests : IClassFixture<ApiDePrueba>
{
    private readonly ApiDePrueba _api;

    public AutorizacionDinamicaTests(ApiDePrueba api) => _api = api;

    private AutorizacionSimulada Simulada => _api.Services.GetRequiredService<AutorizacionSimulada>();

    [Fact]
    public async Task PersonalInterno_con_dos_factores_opera_solo_en_su_programa_en_politica_y_consultas()
    {
        var programaA = Guid.NewGuid();
        var programaB = Guid.NewGuid();
        var personal = Guid.NewGuid();
        Simulada.Configurar(personal, new ContextoDeAcceso(true, "AuditorDeComunicaciones",
            new HashSet<string>
            {
                PermisosDeComunicaciones.ConfigurarComunicacionesDelPrograma,
                PermisosDeComunicaciones.ResponderConsultas
            },
            false, new[] { programaA }));

        var cliente = _api.ClienteDe("PersonalInterno", sujeto: personal);
        var rutaA = $"api/comunicaciones/programas/{programaA}/politica-de-comunicacion";
        var rutaB = $"api/comunicaciones/programas/{programaB}/politica-de-comunicacion";

        (await cliente.GetAsync(rutaA)).StatusCode.Should().Be(HttpStatusCode.OK);
        (await cliente.PutAsJsonAsync($"{rutaA}/antelaciones", new { dias = new[] { 5 } }))
            .StatusCode.Should().Be(HttpStatusCode.OK);
        (await cliente.GetAsync(rutaB)).StatusCode.Should().Be(HttpStatusCode.Forbidden);
        (await cliente.PutAsJsonAsync($"{rutaB}/antelaciones", new { dias = new[] { 5 } }))
            .StatusCode.Should().Be(HttpStatusCode.Forbidden);

        var (_, consultaA) = await ConsultaAbierta(programaA);
        var (_, consultaB) = await ConsultaAbierta(programaB);

        var bandeja = await Bandeja_(cliente);
        bandeja.Should().Contain(c => c.Id == consultaA.Id).And.NotContain(c => c.Id == consultaB.Id);

        (await cliente.PostAsync($"api/comunicaciones/consultas/{consultaA.Id}/respuestas",
                Formulario(("texto", "Respuesta del auditor"))))
            .StatusCode.Should().Be(HttpStatusCode.OK);
        (await cliente.PostAsync($"api/comunicaciones/consultas/{consultaB.Id}/respuestas",
                Formulario(("texto", "No debería poder"))))
            .StatusCode.Should().Be(HttpStatusCode.Forbidden);
        (await cliente.GetAsync($"api/comunicaciones/consultas/{consultaB.Id}"))
            .StatusCode.Should().Be(HttpStatusCode.Forbidden);

        var sinSegundoFactor = _api.ClienteDe("PersonalInterno", conSegundoFactor: false, sujeto: personal);
        (await sinSegundoFactor.GetAsync(rutaA)).StatusCode.Should().Be(HttpStatusCode.Unauthorized);
    }

    [Fact]
    public async Task Revocacion_de_permisos_o_desactivacion_aplica_en_la_siguiente_operacion_sin_nueva_sesion()
    {
        var programa = Guid.NewGuid();
        var personal = Guid.NewGuid();
        var permisos = new HashSet<string>
        {
            PermisosDeComunicaciones.ConfigurarComunicacionesDelPrograma,
            PermisosDeComunicaciones.ResponderConsultas
        };
        Simulada.Configurar(personal, new ContextoDeAcceso(true, "AuditorDeComunicaciones", permisos, false,
            new[] { programa }));

        var cliente = _api.ClienteDe("PersonalInterno", sujeto: personal);
        var ruta = $"api/comunicaciones/programas/{programa}/politica-de-comunicacion";

        (await cliente.PutAsJsonAsync($"{ruta}/antelaciones", new { dias = new[] { 5 } }))
            .StatusCode.Should().Be(HttpStatusCode.OK);
        var (_, consulta) = await ConsultaAbierta(programa);
        (await cliente.PostAsync($"api/comunicaciones/consultas/{consulta.Id}/respuestas",
                Formulario(("texto", "Primera respuesta"))))
            .StatusCode.Should().Be(HttpStatusCode.OK);

        // Se revoca ResponderConsultas: la siguiente operación en consultas se rechaza con el mismo JWT.
        Simulada.Configurar(personal, new ContextoDeAcceso(true, "AuditorDeComunicaciones",
            new HashSet<string> { PermisosDeComunicaciones.ConfigurarComunicacionesDelPrograma }, false,
            new[] { programa }));
        (await cliente.GetAsync("api/comunicaciones/consultas/bandeja")).StatusCode.Should().Be(HttpStatusCode.Forbidden);

        // Se desactiva la cuenta: la siguiente operación de política también se rechaza.
        Simulada.Configurar(personal, ContextoDeAcceso.SinAcceso);
        (await cliente.GetAsync(ruta)).StatusCode.Should().Be(HttpStatusCode.Forbidden);
        (await cliente.PutAsJsonAsync($"{ruta}/antelaciones", new { dias = new[] { 3 } }))
            .StatusCode.Should().Be(HttpStatusCode.Forbidden);
    }

    [Fact]
    public async Task AdministradorFinanciero_solo_ve_y_atiende_derivadas_y_no_puede_rederivar()
    {
        var (_, consulta) = await ConsultaAbierta(ApiDePrueba.ProgramaConCoordinador);
        var financiero = _api.ClienteDe("AdministradorFinanciero", sujeto: ApiDePrueba.AdministradorFinanciero);
        var coordinador = _api.ClienteDe("Coordinador", sujeto: ApiDePrueba.CoordinadorDelPrograma);

        (await Bandeja_(financiero)).Should().NotContain(c => c.Id == consulta.Id);
        (await financiero.PostAsync($"api/comunicaciones/consultas/{consulta.Id}/respuestas",
                Formulario(("texto", "No derivada"))))
            .StatusCode.Should().Be(HttpStatusCode.Forbidden);

        (await coordinador.PostAsJsonAsync($"api/comunicaciones/consultas/{consulta.Id}/derivacion",
                new { rol = "AdministradorFinanciero" }))
            .StatusCode.Should().Be(HttpStatusCode.OK);

        (await Bandeja_(financiero)).Should().Contain(c => c.Id == consulta.Id && c.DerivadaA == "AdministradorFinanciero");
        (await financiero.PostAsync($"api/comunicaciones/consultas/{consulta.Id}/respuestas",
                Formulario(("texto", "Respuesta financiera"))))
            .StatusCode.Should().Be(HttpStatusCode.OK);
        (await financiero.PostAsJsonAsync($"api/comunicaciones/consultas/{consulta.Id}/derivacion",
                new { rol = "AdministradorFinanciero" }))
            .StatusCode.Should().Be(HttpStatusCode.Forbidden);
    }

    [Fact]
    public async Task Externos_reciben_404_en_consultas_ajenas_y_personal_sin_permiso_403()
    {
        var (_, consulta) = await ConsultaAbierta(Guid.NewGuid());
        var mensaje = consulta.Mensajes.First();

        foreach (var rol in new[] { "Postulante", "Becario", "BecarioA" })
        {
            var ajeno = _api.ClienteDe(rol, sujeto: Guid.NewGuid());
            (await ajeno.GetAsync($"api/comunicaciones/consultas/{consulta.Id}"))
                .StatusCode.Should().Be(HttpStatusCode.NotFound);
            (await ajeno.GetAsync($"api/comunicaciones/consultas/{consulta.Id}/mensajes/{mensaje.Id}/adjunto"))
                .StatusCode.Should().Be(HttpStatusCode.NotFound);
        }

        var personal = _api.ClienteDe("PersonalInterno", sujeto: Guid.NewGuid());
        (await personal.GetAsync($"api/comunicaciones/consultas/{consulta.Id}"))
            .StatusCode.Should().Be(HttpStatusCode.Forbidden);
    }

    [Fact]
    public async Task Autorizacion_no_disponible_responde_503_y_los_externos_no_la_invocan()
    {
        var (_, consulta) = await ConsultaAbierta(Guid.NewGuid());
        using var fabrica = _api.WithWebHostBuilder(builder => builder.ConfigureTestServices(servicios =>
        {
            servicios.RemoveAll<IAutorizacion>();
            servicios.AddSingleton<IAutorizacion>(new AutorizacionQueFalla());
        }));

        using var direccion = fabrica.CreateClient();
        direccion.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer",
            ApiDePrueba.Token(new[] { "Direccion" }, sujeto: ApiDePrueba.UsuarioDeDireccion));

        var politica = await direccion.GetAsync(
            $"api/comunicaciones/programas/{Guid.NewGuid()}/politica-de-comunicacion");
        politica.StatusCode.Should().Be(HttpStatusCode.ServiceUnavailable);
        (await politica.Content.ReadFromJsonAsync<ProblemDetails>())!.Title.Should().Be("Integracion.AutorizacionNoDisponible");

        (await direccion.GetAsync("api/comunicaciones/consultas/bandeja")).StatusCode
            .Should().Be(HttpStatusCode.ServiceUnavailable);

        using var externo = fabrica.CreateClient();
        externo.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer",
            ApiDePrueba.Token(new[] { "Postulante" }, sujeto: Guid.NewGuid()));
        (await externo.GetAsync($"api/comunicaciones/consultas/{consulta.Id}"))
            .StatusCode.Should().Be(HttpStatusCode.NotFound);
    }

    [Theory]
    [InlineData("Autorizacion:UsarSimulado")]
    [InlineData("DirectorioDeDestinatarios:UsarSimulado")]
    [InlineData("AlmacenDeArchivos:UsarSimulado")]
    public void Simulado_fuera_de_development_rechaza_el_arranque(string clave)
    {
        using var fabrica = new FabricaConSimuladoEnProduccion(clave);
        Action crear = () => fabrica.CreateClient();

        crear.Should().Throw<InvalidOperationException>().WithMessage($"*{clave}*");
    }

    private async Task<(Guid Cuenta, ConsultaDto Consulta)> ConsultaAbierta(Guid programa)
    {
        var cuenta = Guid.NewGuid();
        var postulacion = Guid.NewGuid();
        var sobre = new
        {
            eventoId = Guid.NewGuid(), nombre = "PostulacionRecibida", version = 1, origen = "Ascenso.Postulaciones",
            ocurridoEn = DateTimeOffset.UtcNow, actor = cuenta, programaId = programa, personaId = cuenta,
            datos = new { postulacionId = postulacion }
        };
        (await _api.ClienteDeServicio().PostAsJsonAsync("internos/eventos", sobre)).StatusCode.Should().Be(HttpStatusCode.OK);
        await _api.Services.GetRequiredService<ProcesadorDeEventosRecibidos>().ProcesarPendientes();

        var postulante = _api.ClienteDe("Postulante", sujeto: cuenta);
        var respuesta = await postulante.PostAsync("api/comunicaciones/consultas", Formulario(
            ("tipoDeExpediente", "Postulacion"), ("expedienteId", postulacion.ToString()),
            ("asunto", "Consulta de prueba"), ("texto", "Hola")));
        respuesta.IsSuccessStatusCode.Should().BeTrue(await respuesta.Content.ReadAsStringAsync());
        var consulta = (await respuesta.Content.ReadFromJsonAsync<ConsultaDto>(ApiJson.Opciones))!;
        return (cuenta, consulta);
    }

    private static async Task<List<ResumenDeConsultaDto>> Bandeja_(HttpClient cliente)
    {
        var respuesta = await cliente.GetAsync("api/comunicaciones/consultas/bandeja");
        respuesta.StatusCode.Should().Be(HttpStatusCode.OK, await respuesta.Content.ReadAsStringAsync());
        return (await respuesta.Content.ReadFromJsonAsync<List<ResumenDeConsultaDto>>(ApiJson.Opciones))!;
    }

    private static MultipartFormDataContent Formulario(params (string Nombre, string Valor)[] campos)
    {
        var formulario = new MultipartFormDataContent();
        foreach (var (nombre, valor) in campos) formulario.Add(new StringContent(valor), nombre);
        return formulario;
    }

    private sealed class AutorizacionQueFalla : IAutorizacion
    {
        public Task<Result<ContextoDeAcceso>> ObtenerAsync(UsuarioId usuario, string rol, CancellationToken ct = default) =>
            Task.FromResult(Result.Fallo<ContextoDeAcceso>(AutorizacionErrors.NoDisponible));
    }

    /// <summary>Arranca la API real en Production con un modo simulado habilitado para verificar el rechazo.</summary>
    private sealed class FabricaConSimuladoEnProduccion : WebApplicationFactory<Program>
    {
        private readonly string _clave;

        public FabricaConSimuladoEnProduccion(string clave) => _clave = clave;

        protected override void ConfigureWebHost(IWebHostBuilder builder)
        {
            builder.UseEnvironment("Production");
            builder.UseSetting("ConnectionStrings:Comunicaciones",
                "Host=localhost;Port=5432;Database=comunicaciones;Username=prueba;Password=prueba");
            builder.UseSetting("Hangfire:Habilitado", "false");
            builder.UseSetting("KEYCLOAK_URL", "http://keycloak.prueba");
            builder.UseSetting("KEYCLOAK_REALM", "ascenso");
            builder.UseSetting("KEYCLOAK_AUDIENCIA", "comunicaciones-api");
            builder.UseSetting(_clave, "true");
        }
    }
}
