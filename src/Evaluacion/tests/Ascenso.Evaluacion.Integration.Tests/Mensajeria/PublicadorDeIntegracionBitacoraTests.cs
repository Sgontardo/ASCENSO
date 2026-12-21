using System.Net;
using System.Net.Http.Json;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using Ascenso.Evaluacion.Application.Abstracciones;
using Ascenso.Evaluacion.Infrastructure.Mensajeria;
using Ascenso.Evaluacion.Infrastructure.Persistencia;
using Ascenso.Evaluacion.Integration.Tests.Apoyo;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;

namespace Ascenso.Evaluacion.Integration.Tests.Mensajeria;

/// <summary>
/// Tarea 4.3: RegistroDeBitacora hacia Reportería (host con reporteria o EVALUACION_BITACORA_DESTINO_URL), con
/// eventoId determinista SHA-256, contenido de la bitácora local saneado RD-25 y sin duplicar filas del outbox.
/// </summary>
public sealed class PublicadorDeIntegracionBitacoraTests
{
    private const string ContenidoConSensibles = """
        {"cicloId":"8a2c5d10-3b4e-4f61-8c70-0000000026a1","identificacion":"V-12345678","ingresoFamiliar":1200,
         "password":"secreto","justificacion":"Motivo de prueba",
         "datos":{"token":"abc","codigoOtp":"123456","anidado":[{"composicionFamiliar":["madre","padre"]}]}}
        """;

    private const string DestinoReporteria = "http://reporteria:8080/internos/eventos";

    private static MensajeDeOutbox Mensaje() => new()
    {
        Id = Guid.NewGuid(),
        Tipo = "OfertaEmitida",
        Contenido = ContenidoConSensibles,
        OcurridoEn = new DateTimeOffset(2026, 12, 20, 15, 0, 0, TimeSpan.Zero),
        Correlacion = "corr-bitacora"
    };

    private static Guid EventoIdDeBitacora(Guid eventoId)
    {
        var hash = SHA256.HashData(Encoding.UTF8.GetBytes($"bitacora:{eventoId:D}"));
        return new Guid(hash.AsSpan(0, 16));
    }

    [Fact]
    public async Task DestinoReporteria_RecibeEventoDeDominioYRegistroDeBitacora_Saneado_SinAlterarOtrosDestinos()
    {
        var manejador = new PublicadorDeIntegracionTests.ManejadorDeHttpFalso(
            _ => new HttpResponseMessage(HttpStatusCode.OK));
        var destinos = new[]
        {
            new Uri("http://a:8080/internos/eventos"),
            new Uri("http://b:8080/internos/eventos"),
            new Uri("http://area6:8080/internos/eventos"),
            new Uri("http://programas:8080/internos/eventos"),
            new Uri(DestinoReporteria)
        };
        var publicador = new PublicadorDeIntegracionHttp(new HttpClient(manejador), destinos);
        var mensaje = Mensaje();

        await publicador.Publicar(mensaje);

        manejador.Solicitudes.Where(s => s.Destino.Host != "reporteria").Should().HaveCount(4)
            .And.OnlyContain(s => s.Destino.AbsolutePath == "/internos/eventos");
        foreach (var solicitud in manejador.Solicitudes.Where(s => s.Destino.Host != "reporteria"))
        {
            using var sobre = JsonDocument.Parse(solicitud.Cuerpo);
            sobre.RootElement.GetProperty("tipo").GetString().Should().Be("OfertaEmitida");
            sobre.RootElement.GetProperty("eventoId").GetGuid().Should().Be(mensaje.Id);
            sobre.RootElement.GetProperty("contenido").GetProperty("identificacion").GetString()
                .Should().Be("V-12345678", "las peticiones a los demás destinos no se alteran");
        }

        var haciaReporteria = manejador.Solicitudes.Where(s => s.Destino.Host == "reporteria").ToList();
        haciaReporteria.Should().HaveCount(2);
        using var dominio = JsonDocument.Parse(haciaReporteria[0].Cuerpo);
        dominio.RootElement.GetProperty("tipo").GetString().Should().Be("OfertaEmitida");

        using var registro = JsonDocument.Parse(haciaReporteria[1].Cuerpo);
        var raiz = registro.RootElement;
        raiz.GetProperty("tipo").GetString().Should().Be("RegistroDeBitacora");
        raiz.GetProperty("origen").GetString().Should().Be("Ascenso.Evaluacion");
        raiz.GetProperty("eventoId").GetGuid().Should().Be(EventoIdDeBitacora(mensaje.Id));
        raiz.GetProperty("correlacion").GetString().Should().Be(mensaje.Correlacion);
        raiz.GetProperty("ocurridoEn").GetDateTimeOffset().Should().Be(mensaje.OcurridoEn);
        var contenido = raiz.GetProperty("contenido");
        contenido.GetProperty("registroId").GetGuid().Should().Be(mensaje.Id);
        contenido.GetProperty("eventoId").GetGuid().Should().Be(mensaje.Id);
        contenido.GetProperty("accion").GetString().Should().Be("OfertaEmitida");
        contenido.GetProperty("evento").GetString().Should().Be("OfertaEmitida");
        contenido.GetProperty("justificacion").GetString().Should().Be("Motivo de prueba");
        contenido.TryGetProperty("actor", out var actor).Should().BeTrue();
        actor.TryGetProperty("tipo", out _).Should().BeTrue();
        actor.TryGetProperty("usuarioId", out _).Should().BeTrue();
        actor.TryGetProperty("rol", out _).Should().BeTrue();
        var datos = contenido.GetProperty("datos");
        datos.GetProperty("cicloId").GetGuid().Should().Be(Guid.Parse("8a2c5d10-3b4e-4f61-8c70-0000000026a1"));
        datos.GetProperty("datos").TryGetProperty("token", out _).Should().BeFalse();
        datos.GetProperty("datos").TryGetProperty("codigoOtp", out _).Should().BeFalse();
        var textoDatos = datos.GetRawText().ToLowerInvariant();
        textoDatos.Should().NotContain("identificacion")
            .And.NotContain("ingresofamiliar").And.NotContain("composicionfamiliar")
            .And.NotContain("password").And.NotContain("token").And.NotContain("codigootp");
    }

    [Fact]
    public async Task DestinoBitacoraConfigurado_RecibeSoloElRegistroDeBitacora_AunqueNoSeaHostReporteria()
    {
        var manejador = new PublicadorDeIntegracionTests.ManejadorDeHttpFalso(
            _ => new HttpResponseMessage(HttpStatusCode.OK));
        var destinoBitacora = new Uri("http://bitacora.interna:8080/internos/eventos");
        var publicador = new PublicadorDeIntegracionHttp(
            new HttpClient(manejador), new[] { new Uri("http://a:8080/internos/eventos") },
            destinoBitacora: destinoBitacora);
        var mensaje = Mensaje();

        await publicador.Publicar(mensaje);

        manejador.Solicitudes.Where(s => s.Destino.Host == "a").Should().ContainSingle()
            .Which.Cuerpo.Should().Contain("\"tipo\":\"OfertaEmitida\"");
        var haciaBitacora = manejador.Solicitudes.Where(s => s.Destino.Host == "bitacora.interna")
            .Should().ContainSingle().Subject;
        using var registro = JsonDocument.Parse(haciaBitacora.Cuerpo);
        registro.RootElement.GetProperty("tipo").GetString().Should().Be("RegistroDeBitacora");
        registro.RootElement.GetProperty("eventoId").GetGuid().Should().Be(EventoIdDeBitacora(mensaje.Id));
        registro.RootElement.GetProperty("contenido").GetProperty("datos").GetRawText()
            .ToLowerInvariant().Should().NotContain("identificacion");
    }
}

/// <summary>
/// Integración con el despachador del outbox y PostgreSQL: se envía el RegistroDeBitacora con los datos de la
/// fila local de bitácora, saneados, sin agregar una segunda fila a evaluacion.outbox.
/// </summary>
[Collection(ColeccionBaseDeDatos.Nombre)]
public sealed class RegistroDeBitacoraOutboxTests
{
    private const string DestinoReporteria = "http://reporteria:8080/internos/eventos";

    private const string CuerpoDelEvento = """
        {"cicloId":"8a2c5d10-3b4e-4f61-8c70-0000000026a1","programaId":"8a2c5d10-3b4e-4f61-8c70-00000000c0a1",
         "cantidadDePostulaciones":1,"ultimaPosicionDentro":1,"cantidadDeDiscrepancias":0,"cantidadDeCasosLimite":0,
         "ocurridoEn":"2026-12-20T15:00:00+00:00","identificacion":"V-12345678"}
        """;

    private readonly BaseDeDatosFixture _bd;

    public RegistroDeBitacoraOutboxTests(BaseDeDatosFixture bd) => _bd = bd;

    private ServiceProvider Servicios(HttpMessageHandler manejador) => _bd.CrearServicios(services =>
    {
        services.RemoveAll<IPublicadorDeIntegracion>();
        services.AddSingleton<IPublicadorDeIntegracion>(sp => new PublicadorDeIntegracionHttp(
            new HttpClient(manejador), new[] { new Uri(DestinoReporteria) },
            sp.GetRequiredService<IServiceScopeFactory>()));
    });

    [Fact]
    public async Task Despachar_EnviaRegistroConDatosDeBitacoraSaneados_SinDuplicarOutbox()
    {
        var manejador = new PublicadorDeIntegracionTests.ManejadorDeHttpFalso(
            _ => new HttpResponseMessage(HttpStatusCode.OK));
        await using var servicios = Servicios(manejador);
        var eventoId = Guid.NewGuid();
        var actorId = Guid.NewGuid();
        var programaId = Guid.NewGuid();

        await using (var alcance = servicios.CreateAsyncScope())
        {
            var db = alcance.ServiceProvider.GetRequiredService<EvaluacionDbContext>();
            db.Outbox.Add(new MensajeDeOutbox
            {
                Id = eventoId,
                Tipo = "RankingConsolidado",
                Contenido = CuerpoDelEvento,
                OcurridoEn = new DateTimeOffset(2026, 12, 20, 15, 0, 0, TimeSpan.Zero),
                Correlacion = "corr-outbox-bitacora"
            });
            db.Bitacora.Add(new RegistroDeBitacora
            {
                EventoId = eventoId,
                Evento = "RankingConsolidado",
                Agregado = "Ranking",
                ProgramaId = programaId,
                ActorId = actorId,
                ActorRol = "Coordinador",
                Datos = """{"cicloId":"8a2c5d10-3b4e-4f61-8c70-0000000026a1","identificacion":"V-12345678","ingresoFamiliar":900,"password":"x","justificacion":"Cierre de acta"}""",
                OcurridoEn = new DateTimeOffset(2026, 12, 20, 15, 0, 0, TimeSpan.Zero),
                RegistradoEn = new DateTimeOffset(2026, 12, 20, 15, 0, 1, TimeSpan.Zero),
                Correlacion = "corr-outbox-bitacora"
            });
            await db.SaveChangesAsync();
        }

        var exito = await servicios.GetRequiredService<DespachadorDeOutbox>().ProcesarAsync(eventoId);

        exito.Should().BeTrue();
        var haciaReporteria = manejador.Solicitudes.Where(s => s.Destino.Host == "reporteria").ToList();
        haciaReporteria.Should().HaveCount(2);
        using var registro = JsonDocument.Parse(haciaReporteria[1].Cuerpo);
        var contenido = registro.RootElement.GetProperty("contenido");
        contenido.GetProperty("registroId").GetGuid().Should().Be(eventoId);
        contenido.GetProperty("eventoId").GetGuid().Should().Be(eventoId);
        contenido.GetProperty("agregado").GetString().Should().Be("Ranking");
        contenido.GetProperty("programaId").GetGuid().Should().Be(programaId);
        contenido.GetProperty("actorId").GetGuid().Should().Be(actorId);
        contenido.GetProperty("actorRol").GetString().Should().Be("Coordinador");
        contenido.GetProperty("justificacion").GetString().Should().Be("Cierre de acta");
        var datos = contenido.GetProperty("datos");
        datos.GetRawText().ToLowerInvariant().Should().NotContain("identificacion")
            .And.NotContain("ingresofamiliar").And.NotContain("password");
        datos.GetProperty("cicloId").GetGuid().Should().Be(Guid.Parse("8a2c5d10-3b4e-4f61-8c70-0000000026a1"));

        await using var consulta = servicios.CreateAsyncScope();
        var dbConsulta = consulta.ServiceProvider.GetRequiredService<EvaluacionDbContext>();
        (await dbConsulta.Outbox.AsNoTracking().CountAsync(o => o.Id == eventoId)).Should().Be(1);
        var mensaje = await dbConsulta.Outbox.AsNoTracking().SingleAsync(o => o.Id == eventoId);
        mensaje.ProcesadoEn.Should().NotBeNull();
        (await dbConsulta.Outbox.AsNoTracking().CountAsync(o => o.Tipo == "RegistroDeBitacora")).Should().Be(0);
    }
}
