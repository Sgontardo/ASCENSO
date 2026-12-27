using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Ascenso.Postulaciones.Application.Abstracciones;
using Ascenso.Postulaciones.Application.Postulantes.Consultas;
using Ascenso.Postulaciones.Domain.Ciclos;
using Ascenso.Postulaciones.Domain.Comun;
using Ascenso.Postulaciones.Domain.Postulaciones;
using Ascenso.Postulaciones.Domain.Postulantes;
using Ascenso.Postulaciones.Infrastructure.Persistencia;
using Ascenso.Postulaciones.Integration.Tests.Apoyo;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using NSubstitute;

namespace Ascenso.Postulaciones.Integration.Tests.Api;

[Collection(ColeccionBaseDeDatos.Nombre)]
public sealed class EndpointsInternosApiTests(BaseDeDatosFixture bd)
{
    private static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web);

    private async Task<Guid> RegistrarPerfilAsync(string cuentaId, string? numero = null, string telefono = "04121234567")
    {
        await using var servicios = bd.CrearServicios();
        await using var alcance = servicios.ComoPostulante(cuentaId);
        var postulante = DatosDePrueba.NuevoPerfil(cuentaId, numero, telefono);
        await alcance.ServiceProvider.GetRequiredService<IRepositorioDePostulantes>().AgregarAsync(postulante);
        await alcance.ServiceProvider.GetRequiredService<IUnidadDeTrabajo>().GuardarCambiosAsync();
        return postulante.Id.Valor;
    }

    private static string NuevoNumero() =>
        BitConverter.ToUInt64(Guid.NewGuid().ToByteArray(), 0).ToString()[..8].PadLeft(8, '1');

    // ── GET /internos/personas/{personaId}/contacto ─────────────────────────

    [Fact]
    public async Task Contacto_devuelve_nombre_de_area7_sin_direccion_ni_socioeconomicos()
    {
        var cuentaId = Guid.NewGuid();
        var numero = NuevoNumero();
        var personaId = await RegistrarPerfilAsync(cuentaId.ToString(), numero, telefono: "04140001122");
        var nombres = Substitute.For<INombreDeCuentaPort>();
        nombres.Obtener(cuentaId, Arg.Any<CancellationToken>())
            .Returns(Result.Exito(new NombreDePersonaDto("María Fernanda Rojas")));
        using var api = new ApiDePrueba(bd);
        using var host = api.WithWebHostBuilder(b => b.ConfigureTestServices(s =>
        {
            s.RemoveAll<INombreDeCuentaPort>();
            s.AddSingleton(nombres);
        }));
        using var cliente = host.CreateClient();
        cliente.DefaultRequestHeaders.Authorization = new("Bearer",
            ApiDePrueba.Token("servicio-contacto", ["ServicioInterno"]));

        using var respuesta = await cliente.GetAsync($"/internos/personas/{personaId}/contacto");

        respuesta.StatusCode.Should().Be(HttpStatusCode.OK);
        var texto = await respuesta.Content.ReadAsStringAsync();
        using var cuerpo = JsonDocument.Parse(texto);
        cuerpo.RootElement.GetProperty("personaId").GetGuid().Should().Be(personaId);
        cuerpo.RootElement.GetProperty("cuentaId").GetGuid().Should().Be(cuentaId);
        cuerpo.RootElement.GetProperty("nombre").GetString().Should().Be("María Fernanda Rojas");
        cuerpo.RootElement.GetProperty("correo").GetString().Should().Be("ana@correo.com");
        cuerpo.RootElement.GetProperty("telefono").GetString().Should().Be("04140001122");
        cuerpo.RootElement.TryGetProperty("identificacion", out _).Should().BeFalse();
        cuerpo.RootElement.TryGetProperty("direccion", out _).Should().BeFalse();
        texto.Should().NotContain("Calle 1")
            .And.NotContain("direccion")
            .And.NotContain("ingresoFamiliar")
            .And.NotContain("integrantes");
    }

    [Fact]
    public async Task Contacto_con_id_vacio_devuelve_400()
    {
        using var api = new ApiDePrueba(bd);
        using var cliente = api.ConToken(ApiDePrueba.Token("servicio-contacto", ["ServicioInterno"]));

        var respuesta = await cliente.GetAsync($"/internos/personas/{Guid.Empty}/contacto");

        respuesta.StatusCode.Should().Be(HttpStatusCode.BadRequest);
    }

    [Fact]
    public async Task Contacto_inexistente_devuelve_404()
    {
        using var api = new ApiDePrueba(bd);
        using var cliente = api.ConToken(ApiDePrueba.Token("servicio-contacto", ["ServicioInterno"]));

        var respuesta = await cliente.GetAsync($"/internos/personas/{Guid.NewGuid()}/contacto");

        respuesta.StatusCode.Should().Be(HttpStatusCode.NotFound);
    }

    [Fact]
    public async Task Contacto_si_area7_falla_devuelve_503()
    {
        var cuentaId = Guid.NewGuid();
        var personaId = await RegistrarPerfilAsync(cuentaId.ToString());
        var nombres = Substitute.For<INombreDeCuentaPort>();
        nombres.Obtener(cuentaId, Arg.Any<CancellationToken>())
            .Returns(Result.Fallo<NombreDePersonaDto>(
                Error.ServicioNoDisponible("Perfil.NombreNoDisponible", "No se pudo obtener el nombre.")));
        using var api = new ApiDePrueba(bd);
        using var host = api.WithWebHostBuilder(b => b.ConfigureTestServices(s =>
        {
            s.RemoveAll<INombreDeCuentaPort>();
            s.AddSingleton(nombres);
        }));
        using var cliente = host.CreateClient();
        cliente.DefaultRequestHeaders.Authorization = new("Bearer",
            ApiDePrueba.Token("servicio-contacto", ["ServicioInterno"]));

        var respuesta = await cliente.GetAsync($"/internos/personas/{personaId}/contacto");

        respuesta.StatusCode.Should().Be(HttpStatusCode.ServiceUnavailable);
        (await respuesta.Content.ReadAsStringAsync()).Should().NotContain("Calle 1").And.NotContain("ana@correo.com");
    }

    [Fact]
    public async Task Contacto_sin_servicio_interno_devuelve_401_o_403()
    {
        var personaId = Guid.NewGuid();
        using var api = new ApiDePrueba(bd);
        using var anonimo = api.CreateClient();
        using var coordinador = api.ConToken(ApiDePrueba.Token(
            Guid.NewGuid().ToString(), ["Coordinador"], segundoFactor: true));

        (await anonimo.GetAsync($"/internos/personas/{personaId}/contacto"))
            .StatusCode.Should().Be(HttpStatusCode.Unauthorized);
        (await coordinador.GetAsync($"/internos/personas/{personaId}/contacto"))
            .StatusCode.Should().Be(HttpStatusCode.Forbidden);
    }

    // ── GET /internos/postulantes/buscar ────────────────────────────────────

    private sealed class SemillaBusqueda
    {
        public Guid ProgramaId { get; } = Guid.NewGuid();
        public Guid OtroProgramaId { get; } = Guid.NewGuid();
        public Dictionary<Guid, string> Nombres { get; } = new();
        public List<Guid> PersonaIds { get; } = new();
    }

    private async Task<SemillaBusqueda> SembrarBusquedaAsync(int cantidad, string prefijoNombre, string? numeroFijo = null)
    {
        var semilla = new SemillaBusqueda();
        await using var servicios = bd.CrearServicios();
        await using var alcance = servicios.CreateAsyncScope();
        var db = alcance.ServiceProvider.GetRequiredService<PostulacionesDbContext>();
        var ahora = new DateTimeOffset(2026, 5, 1, 12, 0, 0, TimeSpan.Zero);
        var ciclo = new CicloRegistro
        {
            Id = Guid.NewGuid(), ProgramaId = semilla.ProgramaId, PeriodoAcademico = "2045-1",
            Apertura = ahora, Cierre = ahora.AddDays(30), LimiteSubsanacion = ahora.AddDays(31), Cupo = 25,
            Documentos = "[]", Elegibilidad = """{"nombrePrograma":"Programa Excelencia"}"""
        };
        db.Ciclos.Add(ciclo);
        for (var i = 0; i < cantidad; i++)
        {
            var cuenta = Guid.NewGuid();
            var personaId = Guid.NewGuid();
            var numero = cantidad == 1 && numeroFijo is not null ? numeroFijo : NuevoNumero();
            semilla.Nombres[cuenta] = $"{prefijoNombre} {i + 1}";
            semilla.PersonaIds.Add(personaId);
            db.Postulantes.Add(new PostulanteRegistro
            {
                Id = personaId, CuentaId = cuenta.ToString(), TipoIdentificacion = "V", NumeroIdentificacion = numero,
                Correo = $"buscado{i}@correo.com", Telefono = "04120000000", Direccion = "Calle Secreta",
                UniversidadId = Guid.NewGuid(), CarreraId = Guid.NewGuid(), PeriodoAcademico = "2026-1",
                CondicionAcademica = "Matriculado", IngresoFamiliarCifrado = "x", IntegrantesCifrado = "x",
                CreadoEn = ahora, ActualizadoEn = ahora
            });
            db.Postulaciones.Add(new PostulacionRegistro
            {
                Id = Guid.NewGuid(), PostulanteId = personaId, CicloId = ciclo.Id, ProgramaId = semilla.ProgramaId,
                Estado = EstadoPostulacion.EnVerificacion, RecibidaEn = ahora,
                Numero = $"B-{Guid.NewGuid():N}"[..15], CreadaEn = ahora
            });
        }
        await db.SaveChangesAsync();
        return semilla;
    }

    private static WebApplicationFactory<Program> HostConNombres(
        ApiDePrueba api, Dictionary<Guid, string> nombres)
    {
        var port = Substitute.For<INombreDeCuentaPort>();
        port.Obtener(Arg.Any<Guid>(), Arg.Any<CancellationToken>())
            .Returns(ci =>
            {
                var id = ci.Arg<Guid>();
                return Task.FromResult(Result.Exito(new NombreDePersonaDto(nombres.GetValueOrDefault(id, "Sin nombre"))));
            });
        return api.WithWebHostBuilder(b => b.ConfigureTestServices(s =>
        {
            s.RemoveAll<INombreDeCuentaPort>();
            s.AddSingleton(port);
        }));
    }

    [Fact]
    public async Task Buscar_por_cedula_y_por_nombre_devuelve_solo_campos_minimos()
    {
        var semilla = await SembrarBusquedaAsync(1, "María Fernanda Rojas", numeroFijo: "12345678");
        using var api = new ApiDePrueba(bd);
        using var host = HostConNombres(api, semilla.Nombres);
        using var cliente = host.CreateClient();
        cliente.DefaultRequestHeaders.Authorization = new("Bearer",
            ApiDePrueba.Token("servicio-busca", ["ServicioInterno"]));

        using var porCedula = await cliente.GetAsync("/internos/postulantes/buscar?termino=V-12345678");
        porCedula.StatusCode.Should().Be(HttpStatusCode.OK);
        var texto = await porCedula.Content.ReadAsStringAsync();
        using var cuerpo = JsonDocument.Parse(texto);
        cuerpo.RootElement.GetArrayLength().Should().Be(1);
        var fila = cuerpo.RootElement[0];
        fila.GetProperty("personaId").GetGuid().Should().Be(semilla.PersonaIds[0]);
        fila.GetProperty("nombre").GetString().Should().Be("María Fernanda Rojas 1");
        fila.GetProperty("identificacion").GetString().Should().Be("V-12345678");
        fila.GetProperty("programaId").GetGuid().Should().Be(semilla.ProgramaId);
        fila.GetProperty("nombrePrograma").GetString().Should().Be("Programa Excelencia");
        fila.GetProperty("postulacionId").GetGuid().Should().NotBeEmpty();
        texto.Should().NotContain("ingresoFamiliar")
            .And.NotContain("integrantes")
            .And.NotContain("composicionFamiliar")
            .And.NotContain("correo")
            .And.NotContain("telefono")
            .And.NotContain("direccion")
            .And.NotContain("Calle Secreta")
            .And.NotContain("buscado");

        using var porNombre = await cliente.GetAsync(
            $"/internos/postulantes/buscar?termino={Uri.EscapeDataString("maría fernanda")}");
        porNombre.StatusCode.Should().Be(HttpStatusCode.OK);
        var filasNombre = await porNombre.Content.ReadFromJsonAsync<JsonElement>();
        filasNombre.EnumerateArray().Should().Contain(f => f.GetProperty("personaId").GetGuid() == semilla.PersonaIds[0]);
    }

    [Fact]
    public async Task Buscar_con_termino_menor_a_dos_caracteres_devuelve_400()
    {
        using var api = new ApiDePrueba(bd);
        using var cliente = api.ConToken(ApiDePrueba.Token("servicio-busca", ["ServicioInterno"]));

        (await cliente.GetAsync("/internos/postulantes/buscar?termino=a")).StatusCode
            .Should().Be(HttpStatusCode.BadRequest);
        (await cliente.GetAsync("/internos/postulantes/buscar?termino=%20%20")).StatusCode
            .Should().Be(HttpStatusCode.BadRequest);
        (await cliente.GetAsync("/internos/postulantes/buscar")).StatusCode
            .Should().Be(HttpStatusCode.BadRequest);
    }

    [Fact]
    public async Task Buscar_sin_permiso_o_fuera_de_alcance_devuelve_403_uniforme()
    {
        var semilla = await SembrarBusquedaAsync(1, "Conflicto Uno", numeroFijo: "23456789");
        using var api = new ApiDePrueba(bd);
        using var host = HostConNombres(api, semilla.Nombres);
        using var sinPermiso = host.CreateClient();
        sinPermiso.DefaultRequestHeaders.Authorization = new("Bearer", ApiDePrueba.Token(
            Guid.NewGuid().ToString(), ["MiembroDelComite"], segundoFactor: true));
        using var fueraDeAlcance = host.CreateClient();
        fueraDeAlcance.DefaultRequestHeaders.Authorization = new("Bearer", ApiDePrueba.Token(
            Guid.NewGuid().ToString(), ["Coordinador"], programas: [semilla.OtroProgramaId], segundoFactor: true));

        using var respuestaSinPermiso = await sinPermiso.GetAsync("/internos/postulantes/buscar?termino=Conflicto");
        using var respuestaFuera = await fueraDeAlcance.GetAsync(
            $"/internos/postulantes/buscar?termino=V-23456789&programaId={semilla.ProgramaId}");

        respuestaSinPermiso.StatusCode.Should().Be(HttpStatusCode.Forbidden);
        respuestaFuera.StatusCode.Should().Be(HttpStatusCode.Forbidden);
        (await respuestaSinPermiso.Content.ReadAsStringAsync()).Should().Be(await respuestaFuera.Content.ReadAsStringAsync());
    }

    [Fact]
    public async Task Buscar_si_autorizacion_no_esta_disponible_devuelve_503()
    {
        using var api = new ApiDePrueba(bd);
        var autorizacion = Substitute.For<IAutorizacion>();
        autorizacion.ObtenerAsync(Arg.Any<Guid>(), Arg.Any<string>(), Arg.Any<CancellationToken>())
            .Returns(Result.Fallo<ContextoDeAutorizacion>(
                Error.ServicioNoDisponible("Area7.AutorizacionNoDisponible", "No disponible")));
        using var host = api.WithWebHostBuilder(b => b.ConfigureTestServices(s =>
        {
            s.RemoveAll<IAutorizacion>();
            s.AddSingleton(autorizacion);
        }));
        using var cliente = host.CreateClient();
        cliente.DefaultRequestHeaders.Authorization = new("Bearer", ApiDePrueba.Token(
            Guid.NewGuid().ToString(), ["Coordinador"], segundoFactor: true));

        var respuesta = await cliente.GetAsync("/internos/postulantes/buscar?termino=alguien");

        respuesta.StatusCode.Should().Be(HttpStatusCode.ServiceUnavailable);
    }

    [Fact]
    public async Task Buscar_devuelve_maximo_20_resultados()
    {
        var prefijo = $"Masivo{Guid.NewGuid():N}"[..20];
        var semilla = await SembrarBusquedaAsync(25, prefijo);
        using var api = new ApiDePrueba(bd);
        using var host = HostConNombres(api, semilla.Nombres);
        using var cliente = host.CreateClient();
        cliente.DefaultRequestHeaders.Authorization = new("Bearer",
            ApiDePrueba.Token("servicio-busca", ["ServicioInterno"]));

        var respuesta = await cliente.GetFromJsonAsync<JsonElement>(
            $"/internos/postulantes/buscar?termino={Uri.EscapeDataString(prefijo)}");

        respuesta.GetArrayLength().Should().Be(20);
    }

    // ── GET /postulantes/buscar (ruta pública HU-79) ────────────────────────

    [Fact]
    public async Task BuscarPublico_PersonalConSegundoFactor_DevuelveProyeccionMinima200()
    {
        // Arrange
        var numero = NuevoNumero();
        var semilla = await SembrarBusquedaAsync(1, "Lucía Paredes", numeroFijo: numero);
        using var api = new ApiDePrueba(bd);
        using var host = HostConNombres(api, semilla.Nombres);
        using var cliente = host.CreateClient();
        cliente.DefaultRequestHeaders.Authorization = new("Bearer", ApiDePrueba.Token(
            Guid.NewGuid().ToString(), ["Coordinador"], programas: [semilla.ProgramaId], segundoFactor: true));

        // Act
        using var respuesta = await cliente.GetAsync($"/postulantes/buscar?termino=V-{numero}");

        // Assert
        respuesta.StatusCode.Should().Be(HttpStatusCode.OK);
        var texto = await respuesta.Content.ReadAsStringAsync();
        using var cuerpo = JsonDocument.Parse(texto);
        cuerpo.RootElement.GetArrayLength().Should().Be(1);
        var fila = cuerpo.RootElement[0];
        fila.GetProperty("personaId").GetGuid().Should().Be(semilla.PersonaIds[0]);
        fila.GetProperty("nombre").GetString().Should().Be("Lucía Paredes 1");
        fila.GetProperty("identificacion").GetString().Should().Be($"V-{numero}");
        fila.GetProperty("programaId").GetGuid().Should().Be(semilla.ProgramaId);
        fila.GetProperty("nombrePrograma").GetString().Should().Be("Programa Excelencia");
        fila.GetProperty("postulacionId").GetGuid().Should().NotBeEmpty();
        texto.Should().NotContain("ingresoFamiliar")
            .And.NotContain("integrantes")
            .And.NotContain("composicionFamiliar")
            .And.NotContain("correo")
            .And.NotContain("telefono")
            .And.NotContain("direccion")
            .And.NotContain("Calle Secreta")
            .And.NotContain("buscado");
    }

    [Fact]
    public async Task BuscarPublico_PostulanteOSinSegundoFactor_Devuelve403()
    {
        // Arrange
        using var api = new ApiDePrueba(bd);
        using var postulante = api.ConToken(ApiDePrueba.Token(
            Guid.NewGuid().ToString(), ["Postulante"], correoVerificado: true));
        using var sinSegundoFactor = api.ConToken(ApiDePrueba.Token(
            Guid.NewGuid().ToString(), ["Coordinador"], segundoFactor: false));
        using var servicioInterno = api.ConToken(ApiDePrueba.Token(
            "servicio-busca", ["ServicioInterno"]));

        // Act
        var respPostulante = await postulante.GetAsync("/postulantes/buscar?termino=V-123");
        var respSin2Fa = await sinSegundoFactor.GetAsync("/postulantes/buscar?termino=V-123");
        var respServicio = await servicioInterno.GetAsync("/postulantes/buscar?termino=V-123");

        // Assert
        respPostulante.StatusCode.Should().Be(HttpStatusCode.Forbidden);
        respSin2Fa.StatusCode.Should().Be(HttpStatusCode.Forbidden);
        respServicio.StatusCode.Should().Be(HttpStatusCode.Forbidden);
    }

    [Fact]
    public async Task BuscarPublico_SinToken_Devuelve401()
    {
        // Arrange
        using var api = new ApiDePrueba(bd);
        using var anonimo = api.CreateClient();

        // Act
        var respuesta = await anonimo.GetAsync("/postulantes/buscar?termino=V-123");

        // Assert
        respuesta.StatusCode.Should().Be(HttpStatusCode.Unauthorized);
    }

    // ── GET /internos/periodos/{codigo}/en-uso ──────────────────────────────

    [Fact]
    public async Task Periodo_en_uso_devuelve_true_si_existe_ciclo_y_false_si_no()
    {
        var anio = Random.Shared.Next(3000, 8999);
        var enUso = $"{anio}-1";
        var libre = $"{anio}-2";
        await using (var servicios = bd.CrearServicios())
        await using (var alcance = servicios.CreateAsyncScope())
        {
            var db = alcance.ServiceProvider.GetRequiredService<PostulacionesDbContext>();
            var ahora = new DateTimeOffset(2026, 5, 1, 12, 0, 0, TimeSpan.Zero);
            db.Ciclos.Add(new CicloRegistro
            {
                Id = Guid.NewGuid(), ProgramaId = Guid.NewGuid(), PeriodoAcademico = enUso,
                Apertura = ahora, Cierre = ahora.AddDays(10), LimiteSubsanacion = ahora.AddDays(11), Cupo = 5,
                Documentos = "[]", Elegibilidad = "{}"
            });
            await db.SaveChangesAsync();
        }
        using var api = new ApiDePrueba(bd);
        using var cliente = api.ConToken(ApiDePrueba.Token("administracion-calendario", ["ServicioInterno"]));

        using var conUso = await cliente.GetAsync($"/internos/periodos/{enUso}/en-uso");
        using var sinUso = await cliente.GetAsync($"/internos/periodos/{libre}/en-uso");

        conUso.StatusCode.Should().Be(HttpStatusCode.OK);
        sinUso.StatusCode.Should().Be(HttpStatusCode.OK);
        using var cuerpoConUso = JsonDocument.Parse(await conUso.Content.ReadAsStringAsync());
        cuerpoConUso.RootElement.GetProperty("codigo").GetString().Should().Be(enUso);
        cuerpoConUso.RootElement.GetProperty("enUso").GetBoolean().Should().BeTrue();
        cuerpoConUso.RootElement.GetProperty("motivo").GetString().Should().NotBeNullOrWhiteSpace();
        using var cuerpoSinUso = JsonDocument.Parse(await sinUso.Content.ReadAsStringAsync());
        cuerpoSinUso.RootElement.GetProperty("codigo").GetString().Should().Be(libre);
        cuerpoSinUso.RootElement.GetProperty("enUso").GetBoolean().Should().BeFalse();
    }

    [Theory]
    [InlineData("2026-3")]
    [InlineData("2026-0")]
    [InlineData("2026-01")]
    [InlineData("26-1")]
    [InlineData("2026-I")]
    [InlineData("abc")]
    public async Task Periodo_con_formato_invalido_devuelve_400(string codigo)
    {
        using var api = new ApiDePrueba(bd);
        using var cliente = api.ConToken(ApiDePrueba.Token("administracion-calendario", ["ServicioInterno"]));

        var respuesta = await cliente.GetAsync($"/internos/periodos/{codigo}/en-uso");

        respuesta.StatusCode.Should().Be(HttpStatusCode.BadRequest);
    }

    [Fact]
    public async Task Periodo_sin_servicio_interno_devuelve_401_o_403()
    {
        using var api = new ApiDePrueba(bd);
        using var anonimo = api.CreateClient();
        using var coordinador = api.ConToken(ApiDePrueba.Token(
            Guid.NewGuid().ToString(), ["Coordinador"], segundoFactor: true));

        (await anonimo.GetAsync("/internos/periodos/2026-1/en-uso")).StatusCode
            .Should().Be(HttpStatusCode.Unauthorized);
        (await coordinador.GetAsync("/internos/periodos/2026-1/en-uso")).StatusCode
            .Should().Be(HttpStatusCode.Forbidden);
    }
}
