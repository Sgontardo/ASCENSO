using System.Net;
using System.Net.Http.Headers;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using Ascenso.Postulaciones.Application.Abstracciones;
using Ascenso.Postulaciones.Infrastructure.Mensajeria;
using Ascenso.Postulaciones.Infrastructure.Persistencia;
using Ascenso.Postulaciones.Integration.Tests.Apoyo;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace Ascenso.Postulaciones.Integration.Tests.Mensajeria;

[Collection(ColeccionBaseDeDatos.Nombre)]
public sealed class PublicadorDeIntegracionHttpTests(BaseDeDatosFixture bd)
{
    private sealed class Peticion
    {
        public Uri? Destino { get; init; }
        public HttpMethod? Metodo { get; init; }
        public string Cuerpo { get; init; } = string.Empty;
    }

    private sealed class Recolector : HttpMessageHandler
    {
        public List<Peticion> Peticiones { get; } = new();

        protected override async Task<HttpResponseMessage> SendAsync(
            HttpRequestMessage request, CancellationToken cancellationToken)
        {
            var cuerpo = request.Content is null
                ? string.Empty
                : await request.Content.ReadAsStringAsync(cancellationToken);
            Peticiones.Add(new Peticion { Destino = request.RequestUri, Metodo = request.Method, Cuerpo = cuerpo });
            return new HttpResponseMessage(HttpStatusCode.OK) { Content = new StringContent("{}") };
        }
    }

    [Fact]
    public async Task Publica_en_todos_los_destinos_y_envia_RegistroDeBitacora_a_reporteria_con_eventoId_determinista()
    {
        var recolector = new Recolector();
        var destinos = new[]
        {
            new Uri("http://comunicaciones:8080/internos/eventos"),
            new Uri("http://reporteria:8080/internos/eventos"),
            new Uri("http://administracion:8080/internos/eventos")
        };
        var eventoId = Guid.NewGuid();
        var personaId = Guid.NewGuid();
        var actorId = Guid.NewGuid();
        var ahora = new DateTimeOffset(2026, 12, 20, 15, 0, 0, TimeSpan.Zero);
        var datos = JsonSerializer.Serialize(new
        {
            identificacion = "V-12345678",
            telefono = "04121234567",
            ingresoFamiliar = 1234.56m,
            integrantes = 3,
            composicionFamiliar = new[] { 1, 2 },
            contrasena = "secreta",
            token = "token-abc",
            otp = "123456"
        });
        var mensaje = new OutboxRegistro
        {
            EventoId = eventoId,
            Nombre = "PerfilDePostulanteActualizado",
            Version = 1,
            OcurridoEn = ahora,
            Actor = actorId.ToString(),
            ProgramaId = Guid.NewGuid(),
            PersonaId = personaId,
            DatosJson = datos
        };
        var publicador = new PublicadorDeIntegracionHttp(new HttpClient(recolector), destinos);

        await publicador.Publicar(mensaje);

        recolector.Peticiones.Should().HaveCount(4);
        recolector.Peticiones.Where(p => p.Destino!.Host == "comunicaciones")
            .Should().ContainSingle();
        recolector.Peticiones.Where(p => p.Destino!.Host == "administracion")
            .Should().ContainSingle();
        var deReporteria = recolector.Peticiones.Where(p => p.Destino!.Host == "reporteria").ToList();
        deReporteria.Should().HaveCount(2);

        using var dominio = JsonDocument.Parse(deReporteria[0].Cuerpo);
        dominio.RootElement.GetProperty("eventoId").GetGuid().Should().Be(eventoId);
        dominio.RootElement.GetProperty("nombre").GetString().Should().Be("PerfilDePostulanteActualizado");
        dominio.RootElement.GetProperty("datos").GetProperty("identificacion").GetString().Should().Be("V-12345678");

        using var bitacora = JsonDocument.Parse(deReporteria[1].Cuerpo);
        var raiz = bitacora.RootElement;
        var esperado = new Guid(SHA256.HashData(Encoding.UTF8.GetBytes($"bitacora:{eventoId:D}"))[..16]);
        raiz.GetProperty("eventoId").GetGuid().Should().Be(esperado);
        raiz.GetProperty("tipo").GetString().Should().Be("RegistroDeBitacora");
        raiz.GetProperty("origen").GetString().Should().Be("Ascenso.Postulaciones");
        var contenido = raiz.GetProperty("contenido");
        contenido.GetProperty("registroId").GetGuid().Should().Be(eventoId);
        contenido.GetProperty("evento").GetString().Should().Be("PerfilDePostulanteActualizado");
        contenido.GetProperty("agregado").GetString().Should().NotBeNullOrWhiteSpace();
        contenido.GetProperty("actorId").GetGuid().Should().Be(actorId);
        contenido.GetProperty("personaAfectadaId").GetGuid().Should().Be(personaId);
        contenido.GetProperty("programaId").GetGuid().Should().Be(mensaje.ProgramaId!.Value);
        var datosBitacora = contenido.GetProperty("datos");
        datosBitacora.GetProperty("identificacion").GetString().Should().Be("V-12345678");
        foreach (var prohibido in new[]
                 {
                     "ingresoFamiliar", "integrantes", "composicionFamiliar", "contrasena", "token", "otp"
                 })
        {
            datosBitacora.TryGetProperty(prohibido, out _).Should().BeFalse($"no debe filtrar {prohibido}");
        }
        deReporteria[1].Cuerpo.Should().NotContain("1234.56")
            .And.NotContain("secreta")
            .And.NotContain("token-abc")
            .And.NotContain("123456\"");
    }

    [Fact]
    public void DestinosDesde_lee_listas_con_punto_y_coma_y_usa_respaldo_sin_duplicados()
    {
        var destinos = PublicadorDeIntegracionHttp.DestinosDesde(
            "http://comunicaciones:8080/internos/eventos;http://reporteria:8080/internos/eventos, http://comunicaciones:8080/internos/eventos",
            "http://respaldo:8080/internos/eventos");

        destinos.Select(d => d.Host).Should().Equal("comunicaciones", "reporteria");
        var respaldo = PublicadorDeIntegracionHttp.DestinosDesde(null, "http://respaldo:8080/internos/eventos");
        respaldo.Should().ContainSingle(d => d.Host == "respaldo");
    }

    [Fact]
    public async Task Publicar_no_crea_una_segunda_fila_en_el_outbox()
    {
        await using var servicios = bd.CrearServicios();
        var cuenta = $"sub-publicador-{Guid.NewGuid():N}";
        Guid postulanteId;
        await using (var alcance = servicios.ComoPostulante(cuenta))
        {
            var postulante = DatosDePrueba.NuevoPerfil(cuenta);
            postulanteId = postulante.Id.Valor;
            await alcance.ServiceProvider.GetRequiredService<IRepositorioDePostulantes>().AgregarAsync(postulante);
            await alcance.ServiceProvider.GetRequiredService<IUnidadDeTrabajo>().GuardarCambiosAsync();
        }

        OutboxRegistro mensaje;
        await using (var consulta = servicios.CreateAsyncScope())
        {
            var db = consulta.ServiceProvider.GetRequiredService<PostulacionesDbContext>();
            mensaje = await db.Outbox.AsNoTracking().SingleAsync(o => o.PersonaId == postulanteId);
        }

        var recolector = new Recolector();
        var publicador = new PublicadorDeIntegracionHttp(
            new HttpClient(recolector),
            new[] { new Uri("http://reporteria:8080/internos/eventos") },
            servicios.GetRequiredService<IServiceScopeFactory>());

        await publicador.Publicar(mensaje);

        await using var verificacion = servicios.CreateAsyncScope();
        var dbVerificacion = verificacion.ServiceProvider.GetRequiredService<PostulacionesDbContext>();
        (await dbVerificacion.Outbox.AsNoTracking().CountAsync(o => o.PersonaId == postulanteId))
            .Should().Be(1);
        (await dbVerificacion.Outbox.AsNoTracking().SingleAsync(o => o.PersonaId == postulanteId))
            .EventoId.Should().Be(mensaje.EventoId);
    }
}
