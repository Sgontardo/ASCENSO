using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Ascenso.Postulaciones.Application.Abstracciones;
using Ascenso.Postulaciones.Domain.Comun;
using Ascenso.Postulaciones.Domain.Postulaciones;
using Ascenso.Postulaciones.Domain.Postulantes;
using Ascenso.Postulaciones.Infrastructure.Adaptadores;
using Ascenso.Postulaciones.Infrastructure.Persistencia;
using Ascenso.Postulaciones.Integration.Tests.Apoyo;
using Microsoft.AspNetCore.TestHost;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using NSubstitute;

namespace Ascenso.Postulaciones.Integration.Tests.Api;

[Collection(ColeccionBaseDeDatos.Nombre)]
public sealed class AutorizacionPostulacionesApiTests(BaseDeDatosFixture bd)
{
    private async Task<(Guid PersonaId, Guid ProgramaId, PostulacionesDbContext Db)> SembrarPerfilConPostulacionAsync(
        Guid? programaId = null, decimal ingreso = 500m, int integrantes = 3)
    {
        var programa = programaId ?? Guid.NewGuid();
        var cuenta = Guid.NewGuid().ToString();
        Postulante postulante;
        await using (var servicios = bd.CrearServicios())
        await using (var alcance = servicios.ComoPostulante(cuenta))
        {
            postulante = Postulante.Registrar(
                CuentaId.Crear(cuenta).Valor,
                new DatosPerfilPostulante(
                    Identificacion.Crear("V", BitConverter.ToUInt64(Guid.NewGuid().ToByteArray(), 0).ToString()).Valor,
                    DatosDeContacto.Crear("privado@correo.com", "04121234567", "Calle Privada").Valor,
                    DatosAcademicos.Crear(new UniversidadId(Guid.NewGuid()), new CarreraId(Guid.NewGuid()),
                        "2026-1", CondicionAcademica.Matriculado).Valor,
                    DatosSocioeconomicos.Crear(ingreso, integrantes).Valor),
                DatosDePrueba.Ahora).Valor;
            await alcance.ServiceProvider.GetRequiredService<IRepositorioDePostulantes>().AgregarAsync(postulante);
            await alcance.ServiceProvider.GetRequiredService<IUnidadDeTrabajo>().GuardarCambiosAsync();
        }
        var serviciosDb = bd.CrearServicios();
        var db = serviciosDb.CreateAsyncScope().ServiceProvider.GetRequiredService<PostulacionesDbContext>();
        var ciclo = new CicloRegistro
        {
            Id = Guid.NewGuid(), ProgramaId = programa, PeriodoAcademico = "2046-1",
            Apertura = DatosDePrueba.Ahora, Cierre = DatosDePrueba.Ahora.AddDays(10),
            LimiteSubsanacion = DatosDePrueba.Ahora.AddDays(11), Cupo = 5, Documentos = "[]", Elegibilidad = "{}"
        };
        db.Ciclos.Add(ciclo);
        db.Postulaciones.Add(new PostulacionRegistro
        {
            Id = Guid.NewGuid(), PostulanteId = postulante.Id.Valor, CicloId = ciclo.Id, ProgramaId = programa,
            Estado = EstadoPostulacion.EnVerificacion, RecibidaEn = DatosDePrueba.Ahora,
            Numero = $"A-{Guid.NewGuid():N}"[..15], CreadaEn = DatosDePrueba.Ahora
        });
        await db.SaveChangesAsync();
        return (postulante.Id.Valor, programa, db);
    }

    [Fact]
    public async Task Administrador_financiero_y_direccion_ven_el_perfil_sin_datos_socioeconomicos_CA77_3()
    {
        var (personaId, _, _) = await SembrarPerfilConPostulacionAsync();
        using var api = new ApiDePrueba(bd);
        using var financiero = api.ConToken(ApiDePrueba.Token(
            Guid.NewGuid().ToString(), ["AdministradorFinanciero"], segundoFactor: true));
        using var direccion = api.ConToken(ApiDePrueba.Token(
            Guid.NewGuid().ToString(), ["Direccion"], segundoFactor: true));

        foreach (var cliente in new[] { financiero, direccion })
        {
            using var respuesta = await cliente.GetAsync($"/postulantes/{personaId}");
            respuesta.StatusCode.Should().Be(HttpStatusCode.OK);
            var texto = await respuesta.Content.ReadAsStringAsync();
            using var cuerpo = JsonDocument.Parse(texto);
            cuerpo.RootElement.GetProperty("ingresoFamiliar").ValueKind.Should().Be(JsonValueKind.Null);
            cuerpo.RootElement.GetProperty("integrantes").ValueKind.Should().Be(JsonValueKind.Null);
        }
    }

    [Fact]
    public async Task Coordinador_con_VerDatosSocioeconomicos_y_alcance_ve_valores()
    {
        var (personaId, programa, db) = await SembrarPerfilConPostulacionAsync(ingreso: 1234.56m, integrantes: 3);
        await using (db) { }
        using var api = new ApiDePrueba(bd);
        using var coordinador = api.ConToken(ApiDePrueba.Token(
            Guid.NewGuid().ToString(), ["Coordinador"], programas: [programa], segundoFactor: true));

        using var respuesta = await coordinador.GetAsync($"/postulantes/{personaId}");

        respuesta.StatusCode.Should().Be(HttpStatusCode.OK);
        using var cuerpo = JsonDocument.Parse(await respuesta.Content.ReadAsStringAsync());
        cuerpo.RootElement.GetProperty("ingresoFamiliar").GetDecimal().Should().Be(1234.56m);
        cuerpo.RootElement.GetProperty("integrantes").GetInt32().Should().Be(3);
    }

    [Fact]
    public async Task Coordinador_fuera_de_alcance_no_ve_datos_socioeconomicos()
    {
        var (personaId, _, _) = await SembrarPerfilConPostulacionAsync(ingreso: 777.77m, integrantes: 4);
        using var api = new ApiDePrueba(bd);
        using var coordinador = api.ConToken(ApiDePrueba.Token(
            Guid.NewGuid().ToString(), ["Coordinador"], programas: [Guid.NewGuid()], segundoFactor: true));

        using var respuesta = await coordinador.GetAsync($"/postulantes/{personaId}");

        respuesta.StatusCode.Should().Be(HttpStatusCode.OK);
        using var cuerpo = JsonDocument.Parse(await respuesta.Content.ReadAsStringAsync());
        cuerpo.RootElement.GetProperty("ingresoFamiliar").ValueKind.Should().Be(JsonValueKind.Null);
        cuerpo.RootElement.GetProperty("integrantes").ValueKind.Should().Be(JsonValueKind.Null);
    }

    [Fact]
    public async Task Tipo_personalizado_sin_VerDatosSocioeconomicos_ve_campos_en_null()
    {
        var (personaId, _, _) = await SembrarPerfilConPostulacionAsync(ingreso: 888.88m, integrantes: 5);
        using var api = new ApiDePrueba(bd);
        var usuarioId = Guid.NewGuid();
        api.Services.GetRequiredService<AutorizacionSimulada>().Configurar(usuarioId,
            new ContextoDeAutorizacion(true, "AuditorDePostulaciones",
                new HashSet<string> { "VerificarPostulaciones" }, true, new HashSet<Guid>()));
        using var cliente = api.ConToken(ApiDePrueba.Token(
            usuarioId.ToString(), ["PersonalInterno"], segundoFactor: true));

        using var respuesta = await cliente.GetAsync($"/postulantes/{personaId}");

        respuesta.StatusCode.Should().Be(HttpStatusCode.OK);
        using var cuerpo = JsonDocument.Parse(await respuesta.Content.ReadAsStringAsync());
        cuerpo.RootElement.GetProperty("ingresoFamiliar").ValueKind.Should().Be(JsonValueKind.Null);
        cuerpo.RootElement.GetProperty("integrantes").ValueKind.Should().Be(JsonValueKind.Null);
    }

    [Fact]
    public async Task Usuario_inactivo_devuelve_403()
    {
        var (personaId, _, _) = await SembrarPerfilConPostulacionAsync();
        using var api = new ApiDePrueba(bd);
        var usuarioId = Guid.NewGuid();
        api.Services.GetRequiredService<AutorizacionSimulada>().Configurar(usuarioId,
            new ContextoDeAutorizacion(false, "Coordinador",
                new HashSet<string> { PermisosDePostulaciones.VerDatosSocioeconomicos }, true, new HashSet<Guid>()));
        using var cliente = api.ConToken(ApiDePrueba.Token(
            usuarioId.ToString(), ["Coordinador"], segundoFactor: true));

        using var respuesta = await cliente.GetAsync($"/postulantes/{personaId}");

        respuesta.StatusCode.Should().Be(HttpStatusCode.Forbidden);
    }

    [Fact]
    public async Task Si_autorizacion_falla_devuelve_503()
    {
        var (personaId, _, _) = await SembrarPerfilConPostulacionAsync();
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

        using var respuesta = await cliente.GetAsync($"/postulantes/{personaId}");

        respuesta.StatusCode.Should().Be(HttpStatusCode.ServiceUnavailable);
    }

    [Fact]
    public async Task Sin_segundo_factor_devuelve_403()
    {
        var (personaId, _, _) = await SembrarPerfilConPostulacionAsync();
        using var api = new ApiDePrueba(bd);
        using var cliente = api.ConToken(ApiDePrueba.Token(
            Guid.NewGuid().ToString(), ["Direccion"], segundoFactor: false));

        using var respuesta = await cliente.GetAsync($"/postulantes/{personaId}");

        respuesta.StatusCode.Should().Be(HttpStatusCode.Forbidden);
    }

    [Fact]
    public async Task Direccion_puede_buscar_conflicto_con_2fa_y_sin_programa_devuelve_200()
    {
        using var api = new ApiDePrueba(bd);
        using var cliente = api.ConToken(ApiDePrueba.Token(
            Guid.NewGuid().ToString(), ["Direccion"], segundoFactor: true));

        using var respuesta = await cliente.GetAsync("/internos/postulantes/buscar?termino=xx");

        respuesta.StatusCode.Should().Be(HttpStatusCode.OK);
    }
}
