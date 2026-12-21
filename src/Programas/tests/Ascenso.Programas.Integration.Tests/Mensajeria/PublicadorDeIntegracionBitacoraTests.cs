using System.Net;
using System.Net.Http.Json;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using Ascenso.Programas.Application.Abstractions;
using Ascenso.Programas.Infrastructure;
using Ascenso.Programas.Infrastructure.Mensajeria;
using Ascenso.Programas.Infrastructure.Persistence;
using Ascenso.Programas.Infrastructure.Persistence.Entities;
using Ascenso.Programas.Integration.Tests.Apoyo;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;

namespace Ascenso.Programas.Integration.Tests.Mensajeria;

/// <summary>
/// Tarea 4.3: RegistroDeBitacora hacia Reportería, eventoId determinista SHA-256, saneamiento RD-25 y sin
/// duplicar filas en programas.outbox.
/// </summary>
[Collection(ColeccionPostgreSql.Nombre)]
public sealed class PublicadorDeIntegracionBitacoraTests
{
    private const string DestinoReporteria = "http://reporteria:8080/internos/eventos";
    private readonly BaseDeDatosFixture _bd;

    public PublicadorDeIntegracionBitacoraTests(BaseDeDatosFixture bd) => _bd = bd;
    private const string ContenidoConSensibles = """
        {"programaId":"8a2c5d10-3b4e-4f61-8c70-0000000026a1","identificacion":"V-12345678",
         "correo":"ana@correo.com","telefono":"04121234567","numeroDeCuenta":"01050123450000001234",
         "cuentaBancaria":"123","ingreso":1200,"ingresoFamiliar":1200,"composicionFamiliar":["madre"],
         "contrasena":"x","password":"secreto","otp":"123456","token":"abc","secreto":"s",
         "justificacion":"Motivo de prueba","anidado":{"token":"abc","datos":[{"telefono":"0412"}]}}
        """;

    private static MensajeDeOutbox Mensaje() => new()
    {
        Id = Guid.NewGuid(),
        Tipo = "ProgramaDeBecaAprobado",
        Contenido = ContenidoConSensibles,
        OcurridoEn = new DateTimeOffset(2026, 12, 20, 15, 0, 0, TimeSpan.Zero),
        Correlacion = "corr-bitacora"
    };

    private static Guid EventoIdDeBitacora(Guid eventoId)
        => new(SHA256.HashData(Encoding.UTF8.GetBytes($"bitacora:{eventoId:D}")).AsSpan(0, 16));

    private static JsonDocument Parse(string cuerpo) => JsonDocument.Parse(cuerpo);

    [Fact]
    public async Task DestinoReporteria_RecibeEventoDeDominioYRegistroDeBitacora_Saneado_SinAlterarOtrosDestinos()
    {
        var manejador = new ManejadorFalso();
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
            using var sobre = Parse(solicitud.Cuerpo);
            sobre.RootElement.GetProperty("tipo").GetString().Should().Be("ProgramaDeBecaAprobado");
            sobre.RootElement.GetProperty("eventoId").GetGuid().Should().Be(mensaje.Id);
            sobre.RootElement.GetProperty("contenido").GetProperty("identificacion").GetString()
                .Should().Be("V-12345678", "las peticiones a los demás destinos no se alteran");
        }

        var haciaReporteria = manejador.Solicitudes.Where(s => s.Destino.Host == "reporteria").ToList();
        haciaReporteria.Should().HaveCount(2);
        using var dominio = Parse(haciaReporteria[0].Cuerpo);
        dominio.RootElement.GetProperty("tipo").GetString().Should().Be("ProgramaDeBecaAprobado");

        using var registro = Parse(haciaReporteria[1].Cuerpo);
        var raiz = registro.RootElement;
        raiz.GetProperty("tipo").GetString().Should().Be("RegistroDeBitacora");
        raiz.GetProperty("origen").GetString().Should().Be("Ascenso.Programas");
        raiz.GetProperty("eventoId").GetGuid().Should().Be(EventoIdDeBitacora(mensaje.Id));
        raiz.GetProperty("correlacion").GetString().Should().Be(mensaje.Correlacion);
        raiz.GetProperty("ocurridoEn").GetDateTimeOffset().Should().Be(mensaje.OcurridoEn);
        var contenido = raiz.GetProperty("contenido");
        contenido.GetProperty("registroId").GetGuid().Should().Be(mensaje.Id);
        contenido.GetProperty("eventoId").GetGuid().Should().Be(mensaje.Id);
        contenido.GetProperty("accion").GetString().Should().Be("ProgramaDeBecaAprobado");
        contenido.GetProperty("evento").GetString().Should().Be("ProgramaDeBecaAprobado");
        contenido.GetProperty("justificacion").GetString().Should().Be("Motivo de prueba");
        contenido.TryGetProperty("actor", out var actor).Should().BeTrue();
        actor.TryGetProperty("tipo", out _).Should().BeTrue();
        actor.TryGetProperty("usuarioId", out _).Should().BeTrue();
        actor.TryGetProperty("rol", out _).Should().BeTrue();
        var datos = contenido.GetProperty("datos");
        datos.GetProperty("programaId").GetGuid().Should().Be(Guid.Parse("8a2c5d10-3b4e-4f61-8c70-0000000026a1"));
        var texto = datos.GetRawText().ToLowerInvariant();
        texto.Should().NotContain("identificacion")
            .And.NotContain("correo").And.NotContain("telefono")
            .And.NotContain("numerodecuenta").And.NotContain("cuentabancaria")
            .And.NotContain("ingresofamiliar").And.NotContain("composicionfamiliar")
            .And.NotContain("contrasena").And.NotContain("password")
            .And.NotContain("otp").And.NotContain("token").And.NotContain("secreto");
    }

    [Fact]
    public async Task DestinoBitacoraConfigurado_RecibeSoloRegistroDeBitacora_AunqueNoSeaHostReporteria()
    {
        var manejador = new ManejadorFalso();
        var destinoBitacora = new Uri("http://bitacora.interna:8080/internos/eventos");
        var publicador = new PublicadorDeIntegracionHttp(
            new HttpClient(manejador), new[] { new Uri("http://a:8080/internos/eventos") },
            destinoBitacora: destinoBitacora);
        var mensaje = Mensaje();

        await publicador.Publicar(mensaje);

        manejador.Solicitudes.Where(s => s.Destino.Host == "a").Should().ContainSingle()
            .Which.Cuerpo.Should().Contain("\"tipo\":\"ProgramaDeBecaAprobado\"");
        var haciaBitacora = manejador.Solicitudes.Where(s => s.Destino.Host == "bitacora.interna")
            .Should().ContainSingle().Subject;
        using var registro = Parse(haciaBitacora.Cuerpo);
        registro.RootElement.GetProperty("tipo").GetString().Should().Be("RegistroDeBitacora");
        registro.RootElement.GetProperty("eventoId").GetGuid().Should().Be(EventoIdDeBitacora(mensaje.Id));
        registro.RootElement.GetProperty("contenido").GetProperty("datos").GetRawText()
            .ToLowerInvariant().Should().NotContain("identificacion").And.NotContain("telefono");
    }

    [Fact]
    public async Task Despachador_EnviaRegistroConJustificacionDeBitacoraLocal_SinDuplicarOutbox()
    {
        await _bd.LimpiarAsync();
        var manejador = new ManejadorFalso();
        var configuracion = new ConfigurationBuilder().AddInMemoryCollection(new Dictionary<string, string?>
        {
            ["ConnectionStrings:Programas"] = _bd.CadenaDeConexion,
            ["PROGRAMAS_CLAVE_CIFRADO"] = BaseDeDatosFixture.ClaveDeCifrado,
            ["Hangfire:Habilitado"] = "false",
            ["EVENTOS_DESTINOS"] = DestinoReporteria
        }).Build();
        var servicios = new ServiceCollection();
        servicios.AddInfrastructure(configuracion);
        servicios.RemoveAll<IPublicadorDeIntegracion>();
        servicios.AddSingleton<IPublicadorDeIntegracion>(sp => new PublicadorDeIntegracionHttp(
            new HttpClient(manejador), new[] { new Uri(DestinoReporteria) },
            sp.GetRequiredService<IServiceScopeFactory>()));
        await using var proveedor = servicios.BuildServiceProvider();
        var reloj = Substitute.For<IReloj>();
        var ahora = new DateTimeOffset(2026, 12, 20, 15, 0, 0, TimeSpan.Zero);
        reloj.Ahora.Returns(ahora);
        var eventoId = Guid.NewGuid();
        var actorId = Guid.NewGuid();
        var programaId = Guid.NewGuid();
        await using (var alcance = proveedor.CreateAsyncScope())
        {
            var db = alcance.ServiceProvider.GetRequiredService<BecasDbContext>();
            db.Outbox.Add(new MensajeDeOutbox
            {
                Id = eventoId, Tipo = "ProgramaDeBecaAprobado", Contenido = ContenidoConSensibles,
                OcurridoEn = ahora, Correlacion = "corr-outbox"
            });
            db.Bitacora.Add(new BitacoraEntryEntity
            {
                Id = Guid.NewGuid(), Evento = "ProgramaDeBecaAprobado", ActorId = actorId, ActorRol = "Direccion",
                FechaHora = ahora, AgregadoId = programaId, Justificacion = "Aprobado por Dirección",
                Datos = """{"programaId":"8a2c5d10-3b4e-4f61-8c70-0000000026a1","identificacion":"V-12345678","justificacion":"Aprobado por Dirección"}"""
            });
            await db.SaveChangesAsync();
        }

        await using (var alcance = proveedor.CreateAsyncScope())
        {
            var db = alcance.ServiceProvider.GetRequiredService<BecasDbContext>();
            var publicador = alcance.ServiceProvider.GetRequiredService<IPublicadorDeIntegracion>();
            await new DespachadorDeOutbox(db, publicador, reloj,
                Microsoft.Extensions.Logging.Abstractions.NullLogger<DespachadorDeOutbox>.Instance)
                .DespacharPendientesAsync();
        }

        var haciaReporteria = manejador.Solicitudes.Where(s => s.Destino.Host == "reporteria").ToList();
        haciaReporteria.Should().HaveCount(2);
        using var registro = Parse(haciaReporteria[1].Cuerpo);
        var contenido = registro.RootElement.GetProperty("contenido");
        contenido.GetProperty("justificacion").GetString().Should().Be("Aprobado por Dirección");
        contenido.GetProperty("datos").GetRawText().ToLowerInvariant().Should().NotContain("identificacion");
        await using var consulta = proveedor.CreateAsyncScope();
        var dbConsulta = consulta.ServiceProvider.GetRequiredService<BecasDbContext>();
        (await dbConsulta.Outbox.AsNoTracking().CountAsync(o => o.Id == eventoId)).Should().Be(1);
        (await dbConsulta.Outbox.AsNoTracking().CountAsync(o => o.Tipo == "RegistroDeBitacora")).Should().Be(0);
    }

    private sealed class ManejadorFalso : HttpMessageHandler
    {
        public List<(Uri Destino, string Cuerpo)> Solicitudes { get; } = [];

        protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken ct)
        {
            Solicitudes.Add((request.RequestUri!, await request.Content!.ReadAsStringAsync(ct)));
            return new HttpResponseMessage(HttpStatusCode.OK);
        }
    }
}
