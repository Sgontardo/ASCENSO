using System.Net;
using System.Net.Http.Json;
using System.Text;
using System.Text.Json;
using Ascenso.Programas.Application.Universidades;
using Ascenso.Programas.Domain.Universidades;
using Ascenso.Programas.Infrastructure.Persistence;
using Ascenso.Programas.Infrastructure.Persistence.Entities;
using Ascenso.Programas.Integration.Tests.Apoyo;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.TestHost;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace Ascenso.Programas.Integration.Tests.Api;

/// <summary>HU-34 tareas 4.1 y 5.1: emisión de ofertas de extremo a extremo (CA-34.1 a CA-34.7, FA-6).</summary>
[Collection(ColeccionPostgreSql.Nombre)]
public class ApiOfertasTests : IClassFixture<ApiDePrueba>
{
    private readonly ApiDePrueba _api;

    public ApiOfertasTests(ApiDePrueba api) => _api = api;

    private static async Task<JsonElement> Json(HttpResponseMessage r) => await r.Content.ReadFromJsonAsync<JsonElement>();

    private sealed record Escenario(ApiDePrueba.ProgramaDePrueba Programa, ApiDePrueba.UniversidadDePrueba Universidad, Guid Carrera, Guid Periodo);

    /// <summary>Programa Vigente con la universidad elegible; el periodo es el del costo de 1.200 de Ingeniería Informática.</summary>
    private async Task<Escenario> EscenarioAsync(decimal presupuesto = 5_000m, int cupo = 3, object? cobertura = null, bool acumulacion = false)
    {
        var universidad = await _api.RegistrarUniversidadAsync();
        var programa = await _api.RegistrarProgramaVigenteAsync(presupuesto, cupo, cobertura, acumulacion, universidad);
        var carrera = universidad.Carreras["Ingeniería Informática"];
        var detalle = await _api.Cliente("Direccion").GetFromJsonAsync<JsonElement>($"/api/programas/universidades/{universidad.Id}");
        var periodo = detalle.GetProperty("costos").EnumerateArray().Single(c => c.GetProperty("carreraId").GetGuid() == carrera)
            .GetProperty("periodoAcademicoId").GetGuid();
        return new Escenario(programa, universidad, carrera, periodo);
    }

    private static object Seleccionada(Escenario e, Guid? postulacion = null, Guid? postulante = null, Guid? periodo = null) => new
    {
        postulacionId = postulacion ?? Guid.NewGuid(),
        postulanteId = postulante ?? Guid.NewGuid(),
        nombreDelPostulante = "Ana Pérez",
        identificacion = "V-12345678",
        universidadId = e.Universidad.Id,
        carreraId = e.Carrera,
        periodoAcademicoId = periodo ?? e.Periodo
    };

    private async Task EnviarEventoAsync(string tipo, object contenido)
    {
        var r = await _api.Cliente("Integracion", con2FA: false).PostAsJsonAsync("/internos/eventos", new
        {
            eventoId = Guid.NewGuid(), tipo, origen = "Ascenso.Evaluacion", ocurridoEn = DateTimeOffset.UtcNow, correlacion = "hu34", contenido
        });
        r.IsSuccessStatusCode.Should().BeTrue();
    }

    private Task RankingAsync(Escenario e, params object[] seleccionadas)
        => EnviarEventoAsync("RankingEmitido", new { cicloId = Guid.NewGuid(), programaId = e.Programa.Id, seleccionadas });

    private HttpClient Coordinador(Escenario e) => _api.Cliente("Coordinador", usuarioId: e.Programa.CoordinadorId);

    private async Task<JsonElement> EmitirAsync(Escenario e, params Guid[] postulaciones)
    {
        var r = await Coordinador(e).PostAsJsonAsync($"/api/programas/{e.Programa.Id}/ofertas", new { postulacionIds = postulaciones });
        r.StatusCode.Should().Be(HttpStatusCode.OK);
        return await Json(r);
    }

    private static Guid IdDe(object seleccionada) => (Guid)seleccionada.GetType().GetProperty("postulacionId")!.GetValue(seleccionada)!;

    [Fact]
    public async Task OfertaEmitida_DesdeGestion_RetiraSeleccionYReenviaUnaSolaVez()
    {
        var e = await EscenarioAsync();
        var postulacionId = Guid.NewGuid();
        var postulanteId = Guid.NewGuid();
        var cicloId = Guid.NewGuid();
        var programaId = e.Programa.Id;
        var ofertaId = Guid.NewGuid();
        await EnviarEventoAsync("RankingEmitido", new { cicloId, programaId,
            seleccionadas = new[] { Seleccionada(e, postulacionId, postulanteId) } });
        using var host = _api.WithWebHostBuilder(b => b
            .UseSetting("GESTION_BECAS_PROGRAMAS_CLIENT_ID", "gestion")
            .UseSetting("GESTION_BECAS_PRESUPUESTO_CLIENT_ID", "presupuesto")
            .UseSetting("Otorgamiento:EscrituraPausada", "true"));
        using var cliente = host.CreateClient();
        void Como(string id) => cliente.DefaultRequestHeaders.Authorization =
            new("Bearer", ApiDePrueba.Token("Integracion", cliente: id));
        var preparacion = $"/internos/otorgamiento/programas/{programaId}/postulaciones/{postulacionId}/preparacion";
        var actor = new { actorId = e.Programa.CoordinadorId, rol = "Coordinador" };
        Como("presupuesto");
        (await cliente.PostAsJsonAsync(preparacion, actor)).StatusCode.Should().Be(HttpStatusCode.OK);
        (await cliente.PostAsJsonAsync(preparacion, new { actorId = Guid.NewGuid(), actor.rol }))
            .StatusCode.Should().Be(HttpStatusCode.Forbidden);
        var evento = new { eventoId = ofertaId, tipo = "OfertaEmitida", origen = "Ascenso.GestionDeBecas",
            ocurridoEn = DateTimeOffset.UtcNow, contenido = new { ofertaId, postulacionId, programaId, cicloId, postulanteId } };
        (await cliente.PostAsJsonAsync("/internos/eventos", evento)).StatusCode.Should().Be(HttpStatusCode.Forbidden);
        Como("gestion");
        foreach (var primera in new[] { true, false })
        {
            var respuesta = await cliente.PostAsJsonAsync("/internos/eventos", evento);
            (await Json(respuesta)).GetProperty("procesado").GetBoolean().Should().Be(primera);
        }
        using var scope = host.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<BecasDbContext>();
        (await db.PostulacionesSeleccionadas.SingleAsync(p => p.PostulacionId == postulacionId)).AtendidaEn.Should().NotBeNull();
        (await db.Outbox.SingleAsync(m => m.Id == ofertaId)).Tipo.Should().Be("OfertaEmitida");
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task SeleccionDeEvaluacion_SinDatosAcademicos_ReintentaHastaObtenerLosDatos(bool desdeListaDeEspera)
    {
        var escenario = await EscenarioAsync();
        var eventoId = Guid.NewGuid();
        var cicloId = Guid.NewGuid();
        var postulacionId = Guid.NewGuid();
        var postulanteId = Guid.NewGuid();
        // Cuerpo capturado del publicador HTTP y SerializadorDeEventos de Evaluación (7caba17)
        // con un evento de prueba. Solo se sustituyen los IDs que corresponden al escenario local.
        var json = """
            {
              "eventoId": "96b227a4-2206-4bce-8fce-d4757ad59014",
              "tipo": "RankingEmitido",
              "origen": "Ascenso.Evaluacion",
              "ocurridoEn": "2026-12-01T15:00:00\u002B00:00",
              "correlacion": "hu34-ranking",
              "contenido": {
                "cicloId": "773f1031-3ab0-4493-9961-043155f36d5b",
                "programaId": "670491ec-cc8e-4697-8910-9acab62ca84e",
                "coordinadorId": "22893f69-9146-43ce-9347-86a2360a48fa",
                "ultimaPosicionDentro": 1,
                "cupoUsado": 1,
                "presupuestoUsado": 1200,
                "seleccionadas": ["6b54736b-7aca-4df4-8976-4fb9af155c60"],
                "listaDeEspera": [],
                "rechazadasPorMinimo": [],
                "vigenciaListaDeEspera": "2026-12-15",
                "ocurridoEn": "2026-12-01T15:00:00\u002B00:00",
                "eventoId": "6f8e1f7f-5935-46bd-9864-1b6f2970bdeb"
              }
            }
            """
            .Replace("96b227a4-2206-4bce-8fce-d4757ad59014", eventoId.ToString())
            .Replace("773f1031-3ab0-4493-9961-043155f36d5b", cicloId.ToString())
            .Replace("6b54736b-7aca-4df4-8976-4fb9af155c60", postulacionId.ToString())
            .Replace("670491ec-cc8e-4697-8910-9acab62ca84e", escenario.Programa.Id.ToString())
            .Replace("22893f69-9146-43ce-9347-86a2360a48fa", escenario.Programa.CoordinadorId.ToString());
        if (desdeListaDeEspera)
            json = JsonSerializer.Serialize(new
            {
                eventoId, tipo = "PostulanteDeListaDeEsperaPropuesto", origen = "Ascenso.Evaluacion",
                ocurridoEn = DateTimeOffset.UtcNow, correlacion = "hu24-lista-de-espera",
                contenido = new { cicloId, programaId = escenario.Programa.Id, postulacionId, postulanteId, nombreDelPostulante = "Ana Pérez" }
            });
        using var cuerpo = new StringContent(json, Encoding.UTF8, "application/json");
        using var integracion = _api.Cliente("Integracion", con2FA: false);

        // En desarrollo la API devuelve la excepción del receptor en texto con este encabezado.
        integracion.DefaultRequestHeaders.Accept.ParseAdd("text/plain");
        using var respuesta = await integracion.PostAsync("/internos/eventos", cuerpo);
        var detalle = await respuesta.Content.ReadAsStringAsync();
        respuesta.StatusCode.Should().Be(HttpStatusCode.InternalServerError, "el receptor devolvió {0}", detalle);

        using var coordinador = Coordinador(escenario);
        var bandeja = await coordinador.GetFromJsonAsync<JsonElement>(
            $"/api/programas/{escenario.Programa.Id}/postulaciones-seleccionadas");
        bandeja.GetArrayLength().Should().Be(0);

        using var scope = _api.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<BecasDbContext>();
        (await db.EventosProcesados.AnyAsync(e => e.EventoId == eventoId)).Should().BeFalse();

        var datos = new
        {
            cicloId, postulacionId,
            programaId = escenario.Programa.Id,
            postulanteId,
            universidadId = escenario.Universidad.Id,
            carreraId = escenario.Carrera,
            periodoAcademicoId = escenario.Periodo,
            identificacion = "V-12345678"
        };
        using var proveedor = _api.WithWebHostBuilder(builder => builder
            .UseSetting("AREA1_CICLOS_URL", "https://postulaciones.prueba")
            .UseSetting("PROGRAMAS_POSTULACIONES_CLIENT_ID", "programas-prueba")
            .UseSetting("PROGRAMAS_POSTULACIONES_CLIENT_SECRET", "valor-de-prueba")
            .ConfigureTestServices(services => services.AddHttpClient("DatosDeSeleccion")
                .ConfigurePrimaryHttpMessageHandler(() => new PostulacionesDeSeleccionDePrueba(postulacionId, datos))));
        using var cliente = proveedor.CreateClient();
        cliente.DefaultRequestHeaders.Authorization = new("Bearer", ApiDePrueba.Token("Integracion", con2FA: false));
        using var reintento = new StringContent(json, Encoding.UTF8, "application/json");
        using var recibida = await cliente.PostAsync("/internos/eventos", reintento);
        recibida.EnsureSuccessStatusCode();
        var actualizada = await coordinador.GetFromJsonAsync<JsonElement>(
            $"/api/programas/{escenario.Programa.Id}/postulaciones-seleccionadas");
        var seleccionada = Assert.Single(actualizada.EnumerateArray());
        Assert.Equal(postulacionId, seleccionada.GetProperty("postulacionId").GetGuid());
        Assert.Equal(desdeListaDeEspera ? "Ana Pérez" : datos.identificacion,
            seleccionada.GetProperty("nombreDelPostulante").GetString());
        (await db.EventosProcesados.AnyAsync(e => e.EventoId == eventoId)).Should().BeTrue();
    }

    private sealed class PostulacionesDeSeleccionDePrueba(Guid postulacionId, object datos) : HttpMessageHandler
    {
        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage solicitud, CancellationToken ct)
        {
            if (solicitud.Method == HttpMethod.Post)
                return Task.FromResult(new HttpResponseMessage(HttpStatusCode.OK)
                    { Content = JsonContent.Create(new { access_token = "token-de-prueba" }) });

            Assert.Equal($"/integracion/postulaciones/{postulacionId}/datos-de-seleccion", solicitud.RequestUri!.AbsolutePath);
            Assert.Equal("token-de-prueba", solicitud.Headers.Authorization?.Parameter);
            return Task.FromResult(new HttpResponseMessage(HttpStatusCode.OK) { Content = JsonContent.Create(datos) });
        }
    }

    [Fact]
    public async Task CA341_CA342_EmisionValida_ConCartaEnFirebase_YReserva()
    {
        var e = await EscenarioAsync(cobertura: new { Tipo = 2, Porcentaje = 50 });
        var s = Seleccionada(e);
        await RankingAsync(e, s);

        var bandeja = await Json(await Coordinador(e).GetAsync($"/api/programas/{e.Programa.Id}/postulaciones-seleccionadas"));
        bandeja.EnumerateArray().Should().ContainSingle(p => p.GetProperty("postulacionId").GetGuid() == IdDe(s));

        var resultado = await EmitirAsync(e, IdDe(s));

        resultado.GetProperty("totalEmitidas").GetInt32().Should().Be(1);
        var emitida = resultado.GetProperty("emitidas")[0];
        emitida.GetProperty("montoPorPeriodo").GetDecimal().Should().Be(600m);
        var cifras = await Json(await _api.Cliente("Direccion").GetAsync($"/api/programas/{e.Programa.Id}/reservas"));
        cifras.GetProperty("comprometido").GetDecimal().Should().Be(600m);

        using var scope = _api.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<BecasDbContext>();
        var oferta = await db.Ofertas.AsNoTracking().SingleAsync(o => o.PostulacionId == IdDe(s));
        oferta.Condiciones.Should().ContainSingle(c => c.Contains("Promedio mínimo"));
        var pdf = await File.ReadAllBytesAsync(Path.Combine(Path.GetTempPath(), "ascenso-pruebas-documentos", oferta.Carta.Ruta));
        var texto = Encoding.Latin1.GetString(pdf);
        texto.Should().StartWith("%PDF-1.4");
        texto.Should().Contain("Ana Pérez").And.Contain("V-12345678").And.Contain("Monto por periodo: 600,00").And.Contain("Duración: 4")
            .And.Contain("Promedio mínimo").And.Contain("Fecha límite para responder");
        (await db.Set<MensajeDeOutbox>().AsNoTracking().Where(m => m.Tipo == "OfertaEmitida").Select(m => m.Contenido).ToListAsync())
            .Should().Contain(c => c.Contains(IdDe(s).ToString()));
        (await Json(await Coordinador(e).GetAsync($"/api/programas/{e.Programa.Id}/postulaciones-seleccionadas"))).GetArrayLength().Should().Be(0);
    }

    [Fact]
    public async Task CA314_EmisionRechazadaPorPresupuesto_PermiteCorregirMatricula()
    {
        var escenario = await EscenarioAsync(presupuesto: 500m);
        var seleccion = Seleccionada(escenario);
        await RankingAsync(escenario, seleccion);

        var emision = await EmitirAsync(escenario, IdDe(seleccion));
        emision.GetProperty("totalEmitidas").GetInt32().Should().Be(0);

        using var correccion = await CorregirMatriculaAsync(escenario);
        correccion.StatusCode.Should().Be(HttpStatusCode.NoContent);
    }

    [Theory]
    [InlineData(1, HttpStatusCode.Conflict)]
    [InlineData(2, HttpStatusCode.Conflict)]
    [InlineData(3, HttpStatusCode.NoContent)]
    public async Task CA314_SoloLaOfertaCalculadaConMatriculaImpideCorregirSuCosto(int tipo, HttpStatusCode esperado)
    {
        var escenario = await EscenarioAsync(cobertura: new { Tipo = tipo, Porcentaje = 50, MontoFijo = 750m });
        var seleccion = Seleccionada(escenario);
        await RankingAsync(escenario, seleccion);
        var emision = await EmitirAsync(escenario, IdDe(seleccion));
        emision.GetProperty("totalEmitidas").GetInt32().Should().Be(1);

        using var correccion = await CorregirMatriculaAsync(escenario);

        correccion.StatusCode.Should().Be(esperado);
        if (esperado == HttpStatusCode.Conflict)
            (await Json(correccion)).GetProperty("title").GetString().Should().Be("Costo.YaUsadoEnCalculos");
    }

    private Task<HttpResponseMessage> CorregirMatriculaAsync(Escenario escenario) =>
        _api.Cliente("Direccion").PutAsJsonAsync(
            $"/api/programas/universidades/{escenario.Universidad.Id}/costos/{escenario.Carrera}/{escenario.Periodo}",
            new { Monto = 1_400m, Justificacion = "Error de transcripción" });

    [Fact]
    public async Task CA314_EmisionYCorreccionConcurrentes_ConservanElCálculoConfirmado()
    {
        var escenario = await EscenarioAsync();
        var seleccion = Seleccionada(escenario);
        await RankingAsync(escenario, seleccion);

        var emisionPendiente = EmitirAsync(escenario, IdDe(seleccion));
        var correccionPendiente = CorregirMatriculaAsync(escenario);
        await Task.WhenAll(emisionPendiente, correccionPendiente);

        var emision = await emisionPendiente;
        using var correccion = await correccionPendiente;
        emision.GetProperty("totalEmitidas").GetInt32().Should().Be(1);
        correccion.StatusCode.Should().BeOneOf(HttpStatusCode.Conflict, HttpStatusCode.NoContent);
        var montoEsperado = correccion.StatusCode == HttpStatusCode.Conflict ? 1_200m : 1_400m;
        emision.GetProperty("emitidas")[0].GetProperty("montoPorPeriodo").GetDecimal().Should().Be(montoEsperado);
    }

    [Fact]
    public async Task CA343_CA344_NoSeleccionada_YOfertaRepetida()
    {
        var e = await EscenarioAsync();
        var s = Seleccionada(e);
        await RankingAsync(e, s);
        await EmitirAsync(e, IdDe(s));

        var r = await EmitirAsync(e, Guid.NewGuid(), IdDe(s));

        r.GetProperty("totalEmitidas").GetInt32().Should().Be(0);
        r.GetProperty("noEmitidas").EnumerateArray().Select(x => x.GetProperty("motivo").GetString())
            .Should().Equal("Oferta.PostulacionNoSeleccionada", "Oferta.PostulacionNoSeleccionada");
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task CA345_DobleBeneficio_NoEmite_YPublicaElRechazo(bool aceptarPrimera)
    {
        var postulante = Guid.NewGuid();
        var primero = await EscenarioAsync();
        var s1 = Seleccionada(primero, postulante: postulante);
        await RankingAsync(primero, s1);
        var emision = await EmitirAsync(primero, IdDe(s1));
        if (aceptarPrimera)
        {
            var ofertaId = emision.GetProperty("emitidas")[0].GetProperty("ofertaId").GetGuid();
            using var usuario = _api.Cliente("Postulante", con2FA: false, usuarioId: postulante);
            using var aceptacion = await usuario.PostAsync($"/api/programas/ofertas/{ofertaId}/aceptacion", null);
            aceptacion.EnsureSuccessStatusCode();
        }

        var segundo = await EscenarioAsync(acumulacion: true);
        var s2 = Seleccionada(segundo, postulante: postulante);
        await RankingAsync(segundo, s2);

        var r = await EmitirAsync(segundo, IdDe(s2));

        r.GetProperty("noEmitidas")[0].GetProperty("motivo").GetString().Should().Be("NoDobleBeneficio");
        using var scope = _api.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<BecasDbContext>();
        (await db.Set<MensajeDeOutbox>().AsNoTracking().Where(m => m.Tipo == "PostulacionRechazadaPorDobleBeneficio").Select(m => m.Contenido).ToListAsync())
            .Should().Contain(c => c.Contains(IdDe(s2).ToString()));
    }

    [Fact]
    public async Task FA6_EmisionMultiple_UnaSinPresupuesto_YFA3_SinCosto()
    {
        var e = await EscenarioAsync(presupuesto: 2_500m, cupo: 5);
        var s1 = Seleccionada(e);
        var s2 = Seleccionada(e);
        var s3 = Seleccionada(e);
        var sinCosto = Seleccionada(e, periodo: Guid.NewGuid());
        await RankingAsync(e, s1, s2, s3, sinCosto);

        var r = await EmitirAsync(e, IdDe(s1), IdDe(s2), IdDe(s3), IdDe(sinCosto));

        r.GetProperty("totalEmitidas").GetInt32().Should().Be(2);
        var no = r.GetProperty("noEmitidas").EnumerateArray().ToDictionary(x => x.GetProperty("postulacionId").GetGuid());
        no[IdDe(s3)].GetProperty("motivo").GetString().Should().Be("PresupuestoInsuficiente");
        no[IdDe(s3)].GetProperty("disponible").GetDecimal().Should().Be(100m);
        no[IdDe(sinCosto)].GetProperty("motivo").GetString().Should().Be("CostoDeMatriculaFaltante");
    }

    [Fact]
    public async Task CA347_FallaAlGuardarLaCarta_NoHayOfertaNiReserva()
    {
        var e = await EscenarioAsync();
        var s = Seleccionada(e);
        await RankingAsync(e, s);
        var conFalla = _api.WithWebHostBuilder(b => b.ConfigureTestServices(sv => sv.AddSingleton<IAlmacenDeDocumentos, AlmacenQueFalla>()));
        var cliente = conFalla.CreateClient();
        cliente.DefaultRequestHeaders.Authorization = Coordinador(e).DefaultRequestHeaders.Authorization;

        var r = await Json(await cliente.PostAsJsonAsync($"/api/programas/{e.Programa.Id}/ofertas", new { postulacionIds = new[] { IdDe(s) } }));

        r.GetProperty("noEmitidas")[0].GetProperty("motivo").GetString().Should().Be("Oferta.CartaNoGuardada");
        using var scope = _api.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<BecasDbContext>();
        (await db.Ofertas.AnyAsync(o => o.PostulacionId == IdDe(s))).Should().BeFalse();
        (await db.Programas.Where(p => p.Id == e.Programa.Id).SelectMany(p => p.Reservas).AnyAsync()).Should().BeFalse();
        (await Json(await Coordinador(e).GetAsync($"/api/programas/{e.Programa.Id}/postulaciones-seleccionadas"))).GetArrayLength().Should().Be(1);
    }

    [Fact]
    public async Task ListaDeEsperaPropuesta_EntraALaBandeja_YEventosRepetidosNoDuplican()
    {
        var e = await EscenarioAsync();
        var s = Seleccionada(e);
        var propuesta = new Dictionary<string, object>
        {
            ["cicloId"] = Guid.NewGuid(), ["programaId"] = e.Programa.Id, ["postulacionId"] = IdDe(s), ["postulanteId"] = Guid.NewGuid(),
            ["nombreDelPostulante"] = "Luis Rojas", ["identificacion"] = "V-87654321", ["universidadId"] = e.Universidad.Id,
            ["carreraId"] = e.Carrera, ["periodoAcademicoId"] = e.Periodo
        };

        await EnviarEventoAsync("PostulanteDeListaDeEsperaPropuesto", propuesta);
        await EnviarEventoAsync("PostulanteDeListaDeEsperaPropuesto", propuesta);

        var bandeja = await Json(await Coordinador(e).GetAsync($"/api/programas/{e.Programa.Id}/postulaciones-seleccionadas"));
        bandeja.GetArrayLength().Should().Be(1);
        bandeja[0].GetProperty("origen").GetInt32().Should().Be(1);                                    // ListaDeEspera
        (await EmitirAsync(e, IdDe(s))).GetProperty("totalEmitidas").GetInt32().Should().Be(1);
    }

    [Fact]
    public async Task Autorizacion_YValidacion()
    {
        var e = await EscenarioAsync();

        (await _api.Cliente("Coordinador").GetAsync($"/api/programas/{e.Programa.Id}/postulaciones-seleccionadas")).StatusCode.Should().Be(HttpStatusCode.Forbidden);
        (await _api.Cliente("AdministradorFinanciero").PostAsJsonAsync($"/api/programas/{e.Programa.Id}/ofertas", new { postulacionIds = new[] { Guid.NewGuid() } }))
            .StatusCode.Should().Be(HttpStatusCode.Forbidden);
        (await Coordinador(e).PostAsJsonAsync($"/api/programas/{e.Programa.Id}/ofertas", new { postulacionIds = Array.Empty<Guid>() }))
            .StatusCode.Should().Be(HttpStatusCode.BadRequest);

        var s = Seleccionada(e);
        await RankingAsync(e, s);
        var r = await Json(await _api.Cliente("Coordinador").PostAsJsonAsync($"/api/programas/{e.Programa.Id}/ofertas", new { postulacionIds = new[] { IdDe(s) } }));
        r.GetProperty("noEmitidas")[0].GetProperty("motivo").GetString().Should().Be("Programa.AccesoDenegado");
    }

    private sealed class AlmacenQueFalla : IAlmacenDeDocumentos
    {
        public Task<ReferenciaDeArchivo> GuardarAsync(byte[] contenido, string nombre, string tipoMime, CancellationToken ct = default)
            => throw new IOException("Firebase no responde");

        public Task<byte[]?> LeerAsync(string ruta, CancellationToken ct = default) => Task.FromResult<byte[]?>(null);

        public Task EliminarAsync(string ruta, CancellationToken ct = default) => Task.CompletedTask;
    }
}
