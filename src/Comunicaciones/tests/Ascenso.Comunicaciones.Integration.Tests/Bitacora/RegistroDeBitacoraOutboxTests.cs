using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using System.Text.Json.Nodes;
using Ascenso.Comunicaciones.Application.Abstracciones;
using Ascenso.Comunicaciones.Domain.Recordatorios;
using Ascenso.Comunicaciones.Infrastructure.Mensajeria;
using Ascenso.Comunicaciones.Infrastructure.Persistencia;
using Ascenso.Comunicaciones.Integration.Tests.Apoyo;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.TestHost;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using NSubstitute;

namespace Ascenso.Comunicaciones.Integration.Tests.Bitacora;

/// <summary>
/// HU-70 / contrato §10.1 y §10.2: por cada evento de dominio confirmado, la unidad de trabajo encola en la misma
/// transacción el evento de dominio y exactamente un RegistroDeBitacora con el eventoId de origen; el despachador
/// publica ese mensaje a Reportería sin deserializarlo como evento local.
/// </summary>
public sealed class RegistroDeBitacoraOutboxTests : IClassFixture<ApiDePrueba>
{
    private readonly ApiDePrueba _api;

    public RegistroDeBitacoraOutboxTests(ApiDePrueba api) => _api = api;

    [Fact]
    public async Task Decision_confirmada_encola_evento_de_dominio_y_un_RegistroDeBitacora_en_la_misma_transaccion()
    {
        var programa = Guid.NewGuid();
        var actor = ApiDePrueba.UsuarioDeDireccion;
        var cliente = _api.ClienteDe("Direccion", sujeto: actor);

        var respuesta = await cliente.PutAsJsonAsync(
            $"api/comunicaciones/programas/{programa}/politica-de-comunicacion/antelaciones", new { dias = new[] { 4 } });
        respuesta.StatusCode.Should().Be(HttpStatusCode.OK, await respuesta.Content.ReadAsStringAsync());

        await using var alcance = _api.Services.CreateAsyncScope();
        var db = alcance.ServiceProvider.GetRequiredService<ComunicacionesDbContext>();
        var eventos = (await db.Outbox.AsNoTracking()
                .Where(o => o.Tipo == nameof(AntelacionesDelProgramaCambiadas))
                .ToListAsync())
            .Where(o => o.Contenido.Contains(programa.ToString()))
            .ToList();
        var delEvento = eventos.Should().ContainSingle().Subject;

        var registros = (await db.Outbox.AsNoTracking()
                .Where(o => o.Tipo == "RegistroDeBitacora")
                .ToListAsync())
            .Where(o => o.Contenido.Contains(programa.ToString()))
            .ToList();
        var registro = registros.Should().ContainSingle().Subject;

        registro.Id.Should().NotBe(delEvento.Id);
        registro.OcurridoEn.Should().Be(delEvento.OcurridoEn);
        registro.Correlacion.Should().Be(delEvento.Correlacion);

        using var documento = JsonDocument.Parse(registro.Contenido);
        var raiz = documento.RootElement;
        raiz.GetProperty("eventoId").GetGuid().Should().Be(delEvento.Id);
        raiz.GetProperty("evento").GetString().Should().Be(nameof(AntelacionesDelProgramaCambiadas));
        raiz.GetProperty("agregado").GetString().Should().Be(nameof(PoliticaDeComunicacion));
        raiz.GetProperty("actorId").GetGuid().Should().Be(actor);
        raiz.GetProperty("actorRol").GetString().Should().Be("Direccion");
        raiz.GetProperty("ocurridoEn").GetDateTimeOffset().Should().Be(delEvento.OcurridoEn);

        var datos = raiz.GetProperty("datos");
        using var documentoDeDatos = datos.ValueKind == JsonValueKind.String
            ? JsonDocument.Parse(datos.GetString()!)
            : JsonDocument.Parse(datos.GetRawText());
        using var documentoDelEvento = JsonDocument.Parse(delEvento.Contenido);
        JsonNode.DeepEquals(JsonNode.Parse(documentoDeDatos.RootElement.GetRawText()),
            JsonNode.Parse(documentoDelEvento.RootElement.GetRawText())).Should().BeTrue();
    }

    [Fact]
    public async Task Despachador_publica_RegistroDeBitacora_sin_deserializarlo_como_evento_local()
    {
        var programa = Guid.NewGuid();
        var cliente = _api.ClienteDe("Direccion", sujeto: ApiDePrueba.UsuarioDeDireccion);
        (await cliente.PutAsJsonAsync(
                $"api/comunicaciones/programas/{programa}/politica-de-comunicacion/antelaciones", new { dias = new[] { 3 } }))
            .StatusCode.Should().Be(HttpStatusCode.OK);

        Guid registroId;
        await using (var alcance = _api.Services.CreateAsyncScope())
        {
            var db = alcance.ServiceProvider.GetRequiredService<ComunicacionesDbContext>();
            var registro = (await db.Outbox.AsNoTracking()
                    .Where(o => o.Tipo == "RegistroDeBitacora")
                    .ToListAsync())
                .Single(o => o.Contenido.Contains(programa.ToString()));
            registroId = registro.Id;
        }

        var publicador = Substitute.For<IPublicadorDeIntegracion>();
        publicador.Publicar(Arg.Any<MensajeDeOutbox>(), Arg.Any<CancellationToken>()).Returns(Task.CompletedTask);

        using var apiConEspia = _api.WithWebHostBuilder(builder => builder.ConfigureTestServices(servicios =>
        {
            servicios.RemoveAll<IPublicadorDeIntegracion>();
            servicios.AddSingleton(publicador);
        }));

        var despachador = apiConEspia.Services.GetRequiredService<DespachadorDeOutbox>();
        (await despachador.ProcesarAsync(registroId)).Should().BeTrue();

        await publicador.Received(1).Publicar(
            Arg.Is<MensajeDeOutbox>(m => m.Id == registroId && m.Tipo == "RegistroDeBitacora"),
            Arg.Any<CancellationToken>());

        await using var otroAlcance = apiConEspia.Services.CreateAsyncScope();
        var otroDb = otroAlcance.ServiceProvider.GetRequiredService<ComunicacionesDbContext>();
        (await otroDb.Outbox.AsNoTracking().SingleAsync(o => o.Id == registroId)).ProcesadoEn.Should().NotBeNull();
    }
}
