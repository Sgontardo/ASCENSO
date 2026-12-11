using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Ascenso.Evaluacion.Api.Controllers;
using Ascenso.Evaluacion.Application.Abstracciones;
using Ascenso.Evaluacion.Application.ListasDeEspera;
using Ascenso.Evaluacion.Domain.Ciclos;
using Ascenso.Evaluacion.Domain.Comun;
using Ascenso.Evaluacion.Domain.Rankings;
using Ascenso.Evaluacion.Infrastructure.Contexto;
using Ascenso.Evaluacion.Integration.Tests.Apoyo;
using MediatR;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using NSubstitute;

namespace Ascenso.Evaluacion.Integration.Tests.Api;

/// <summary>
/// Receptor estándar de eventos internos entre microservicios (POST /internos/eventos): sobre común del Área 2,
/// autorización IntegracionDeEventos, enrutamiento e idempotencia por eventoId (plan de microservicios, criterio 6).
/// </summary>
[Collection(ColeccionBaseDeDatos.Nombre)]
public sealed class EventosInternosApiTests : IDisposable
{
    private static readonly DateTimeOffset Apertura = new(2026, 11, 10, 8, 0, 0, TimeSpan.Zero);
    private static readonly DateOnly Vigencia = DateOnly.FromDateTime(DateTime.UtcNow.AddDays(30));
    private const string Ruta = "/internos/eventos";

    private readonly BaseDeDatosFixture _bd;
    private readonly ApiDePrueba _api;
    private readonly ProgramaId _programa = ProgramaId.Nuevo();
    private readonly CicloId _ciclo;
    private readonly UsuarioId _coordinadorId = UsuarioId.Nuevo();
    private readonly HttpClient _coordinador;
    private readonly HttpClient _sinSegundoFactor;
    private readonly HttpClient _miembro;
    private readonly HttpClient _integracion;

    public EventosInternosApiTests(BaseDeDatosFixture bd)
    {
        _bd = bd;
        _api = new ApiDePrueba(bd);
        _ciclo = bd.Ciclo(_programa, Apertura);
        _coordinador = _api.ConToken(ApiDePrueba.Token(_coordinadorId, ["Coordinador"], [_programa]));
        _sinSegundoFactor = _api.ConToken(
            ApiDePrueba.Token(UsuarioId.Nuevo(), ["Coordinador"], [_programa], conSegundoFactor: false));
        _miembro = _api.ConToken(ApiDePrueba.Token(UsuarioId.Nuevo(), ["MiembroDelComite"], []));
        _integracion = _api.ConToken(ApiDePrueba.Token(UsuarioId.Nuevo(), ["Integracion"], []));
    }

    public void Dispose() => _api.Dispose();

    private string Base => $"/api/evaluacion/programas/{_programa.Valor}/ciclos/{_ciclo.Valor}";

    private object SobreDeLiberacion(Guid eventoId, string tipo, decimal monto = 800m) => new
    {
        eventoId,
        tipo,
        origen = "Ascenso.Programas",
        ocurridoEn = DateTimeOffset.UtcNow,
        correlacion = "corr-1",
        contenido = new { cicloId = _ciclo.Valor, montoLiberado = monto }
    };

    private async Task PrepararRankingYLista()
    {
        var ahora = DateTimeOffset.UtcNow;
        var ciclo = CicloDeEvaluacion.Abrir(_ciclo, _programa, Apertura);
        var datos = new[] { ("Ana", 1000m, 95m), ("Luis", 1000m, 85m), ("Carla", 700m, 75m), ("Pedro", 500m, 65m) };
        var posts = new List<PostulacionAConsolidar>();
        foreach (var (nombre, monto, puntaje) in datos)
        {
            var post = _bd.Postulaciones.Registrar(_ciclo, _programa, nombre: nombre);
            posts.Add(new PostulacionAConsolidar(
                post.PostulacionId, post.PostulanteId, nombre, post.RecibidaEn,
                Dinero.Crear(monto).Valor, [Puntaje.Crear(puntaje).Valor]));
        }

        ciclo.GuardarRubrica(new DefinicionDeRubrica(
            [new DefinicionDeCriterio("Mérito", "Desc", 100m, 0m, 10m)], 20m, null), ahora);
        ciclo.RegistrarAsignacion(FechaLimite.Crear(ahora.AddDays(15), ahora).Valor, ahora);
        ciclo.CerrarPeriodoDeRevision(AvanceDeRevision.Vacio, _coordinadorId, ahora).EsExito.Should().BeTrue();
        ciclo.LimpiarEventos();

        var presupuesto = Dinero.Sumar(posts.Select(p => p.MontoEstimado)).Sumar(Dinero.Crear(1000m).Valor);
        var ranking = Ranking.Consolidar(ciclo, posts,
            new CondicionesDeOtorgamiento(1, presupuesto),
            new ServicioDeConsolidacion(), new PoliticaDeLineaDeCorte(), ahora).Valor;
        ranking.LimpiarEventos();

        await using var alcance = _api.Services.CreateAsyncScope();
        alcance.ServiceProvider.GetRequiredService<ContextoDeEjecucion>()
            .EstablecerUsuario(_coordinadorId, "Coordinador", [_programa], tiene2FA: true);
        alcance.ServiceProvider.GetRequiredService<ICicloDeEvaluacionRepository>().Agregar(ciclo);
        alcance.ServiceProvider.GetRequiredService<IRankingRepository>().Agregar(ranking);
        var unidad = alcance.ServiceProvider.GetRequiredService<IUnidadDeTrabajo>();
        await using var transaccion = await unidad.IniciarTransaccionAsync();
        await unidad.ConfirmarAsync();
        await transaccion.CompletarAsync();

        var emision = await _coordinador.PostAsJsonAsync($"{Base}/ranking/emision",
            new { vigenciaListaDeEspera = Vigencia });
        emision.StatusCode.Should().Be(HttpStatusCode.OK);
    }

    private async Task<ListaDeEsperaDto> Lista() =>
        (await _coordinador.GetFromJsonAsync<ListaDeEsperaDto>($"{Base}/lista-de-espera"))!;

    [Fact]
    public async Task Autorizacion_401Anonimo_Y403SinLaPoliticaIntegracionDeEventos()
    {
        await PrepararRankingYLista();
        var sobre = () => SobreDeLiberacion(Guid.NewGuid(), "OfertaExpirada");

        (await _api.CreateClient().PostAsJsonAsync(Ruta, sobre())).StatusCode
            .Should().Be(HttpStatusCode.Unauthorized);
        (await _miembro.PostAsJsonAsync(Ruta, sobre())).StatusCode.Should().Be(HttpStatusCode.Forbidden);
        (await _sinSegundoFactor.PostAsJsonAsync(Ruta, sobre())).StatusCode
            .Should().Be(HttpStatusCode.Forbidden);
        (await _integracion.PostAsJsonAsync(Ruta, sobre())).StatusCode.Should().Be(HttpStatusCode.OK);
        (await _coordinador.PostAsJsonAsync(Ruta, sobre())).StatusCode.Should().Be(HttpStatusCode.OK);
    }

    [Fact]
    public async Task SobreInvalidoOPayloadIncompleto_Responde400()
    {
        var sinEventoId = await _integracion.PostAsJsonAsync(Ruta, new
        {
            tipo = "OfertaExpirada",
            contenido = new { cicloId = _ciclo.Valor, montoLiberado = 800m }
        });
        sinEventoId.StatusCode.Should().Be(HttpStatusCode.BadRequest);

        var sinTipo = await _integracion.PostAsJsonAsync(Ruta, new
        {
            eventoId = Guid.NewGuid(),
            contenido = new { cicloId = _ciclo.Valor, montoLiberado = 800m }
        });
        sinTipo.StatusCode.Should().Be(HttpStatusCode.BadRequest);

        var liberacionSinCampos = await _integracion.PostAsJsonAsync(Ruta, new
        {
            eventoId = Guid.NewGuid(),
            tipo = "OfertaExpirada",
            contenido = new { }
        });
        liberacionSinCampos.StatusCode.Should().Be(HttpStatusCode.BadRequest);

        var ofertaSinPostulacion = await _integracion.PostAsJsonAsync(Ruta, new
        {
            eventoId = Guid.NewGuid(),
            tipo = "OfertaEmitida",
            contenido = new { cicloId = _ciclo.Valor }
        });
        ofertaSinPostulacion.StatusCode.Should().Be(HttpStatusCode.BadRequest);
    }

    [Theory]
    [InlineData("OfertaRechazada")]
    [InlineData("OfertaExpirada")]
    public async Task CierreDeOfertaConCicloVacio_Responde400(string tipo)
    {
        var respuesta = await _integracion.PostAsJsonAsync(Ruta, new
        {
            eventoId = Guid.NewGuid(),
            tipo,
            origen = "Ascenso.Programas",
            ocurridoEn = DateTimeOffset.UtcNow,
            correlacion = "corr-1",
            contenido = new { cicloId = Guid.Empty, montoLiberado = 0m }
        });

        respuesta.StatusCode.Should().Be(HttpStatusCode.BadRequest);
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task OfertaEmitidaConIdentificadorVacio_Responde400(bool cicloVacio)
    {
        var respuesta = await _integracion.PostAsJsonAsync(Ruta, new
        {
            eventoId = Guid.NewGuid(),
            tipo = "OfertaEmitida",
            origen = "Ascenso.Programas",
            ocurridoEn = DateTimeOffset.UtcNow,
            correlacion = "corr-1",
            contenido = new
            {
                cicloId = cicloVacio ? Guid.Empty : _ciclo.Valor,
                postulacionId = cicloVacio ? Guid.NewGuid() : Guid.Empty
            }
        });

        respuesta.StatusCode.Should().Be(HttpStatusCode.BadRequest);
    }

    [Theory]
    [InlineData("OfertaRechazada")]
    [InlineData("OfertaExpirada")]
    public async Task CierreSinNuevaLiberacion_DejaRegistroInformativoConTipoYEventoId(string tipo)
    {
        var eventoId = Guid.NewGuid();
        var registro = new RegistroCapturado();
        var controlador = new EventosInternosController(Substitute.For<ISender>(), registro, new ConfigurationBuilder().Build());
        var sobre = new SobreRecibido(
            eventoId, tipo, "Ascenso.Programas", DateTimeOffset.UtcNow, "corr-1",
            JsonDocument.Parse($$"""{"cicloId":"{{_ciclo.Valor}}","montoLiberado":0}""").RootElement);

        var resultado = await controlador.Recibir(sobre, default);

        resultado.Should().BeOfType<OkObjectResult>();
        registro.Entradas.Should().ContainSingle(e =>
            e.Nivel == LogLevel.Information
            && e.Mensaje.Contains(tipo)
            && e.Mensaje.Contains(eventoId.ToString()));
    }

    private sealed class RegistroCapturado : ILogger<EventosInternosController>
    {
        public List<(LogLevel Nivel, string Mensaje)> Entradas { get; } = new();

        public IDisposable? BeginScope<TState>(TState state) where TState : notnull => null;

        public bool IsEnabled(LogLevel logLevel) => true;

        public void Log<TState>(
            LogLevel logLevel, EventId eventId, TState state, Exception? exception,
            Func<TState, Exception?, string> formatter) =>
            Entradas.Add((logLevel, formatter(state, exception)));
    }

    [Fact]
    public async Task TipoNoManejado_SeIgnoraCon200Ok_SinMutarEstado()
    {
        await PrepararRankingYLista();
        var antes = await Lista();

        var respuesta = await _integracion.PostAsJsonAsync(Ruta, new
        {
            eventoId = Guid.NewGuid(),
            tipo = "ProgramaDeBecaAprobado",
            origen = "Ascenso.Programas",
            ocurridoEn = DateTimeOffset.UtcNow,
            correlacion = "corr-1",
            contenido = new { programaId = _programa.Valor }
        });

        respuesta.StatusCode.Should().Be(HttpStatusCode.OK);
        var cuerpo = await respuesta.Content.ReadFromJsonAsync<JsonElement>();
        cuerpo.GetProperty("ignorado").GetBoolean().Should().BeTrue();
        cuerpo.GetProperty("procesado").GetBoolean().Should().BeFalse();
        cuerpo.GetProperty("tipo").GetString().Should().Be("ProgramaDeBecaAprobado");
        (await Lista()).Entradas.Should().BeEquivalentTo(antes.Entradas);
    }

    [Theory]
    [InlineData("OfertaRechazada")]
    [InlineData("OfertaExpirada")]
    [InlineData("BecaRevocada")]
    public async Task LiberacionDeCupo_ProponeLaSiguienteEntrada(string tipo)
    {
        await PrepararRankingYLista();

        var respuesta = await _integracion.PostAsJsonAsync(Ruta, SobreDeLiberacion(Guid.NewGuid(), tipo));

        respuesta.StatusCode.Should().Be(HttpStatusCode.OK);
        var lista = await Lista();
        lista.Entradas.Should().ContainSingle(e => e.Estado == "Propuesta" && e.Posicion == 2);
    }

    [Theory]
    [InlineData("OfertaRechazada")]
    [InlineData("OfertaExpirada")]
    public async Task CierreDeOferta_SinNuevaLiberacion_SeIgnora(string tipo)
    {
        await PrepararRankingYLista();
        var antes = await Lista();

        using var respuesta = await _integracion.PostAsJsonAsync(Ruta, SobreDeLiberacion(Guid.NewGuid(), tipo, monto: 0m));

        respuesta.StatusCode.Should().Be(HttpStatusCode.OK);
        var cuerpo = await respuesta.Content.ReadFromJsonAsync<JsonElement>();
        cuerpo.GetProperty("ignorado").GetBoolean().Should().BeTrue();
        (await Lista()).Entradas.Should().BeEquivalentTo(antes.Entradas);
    }

    [Fact]
    public async Task LiberacionDeCupo_ConElMismoEventoId_EsIdempotente()
    {
        await PrepararRankingYLista();
        var eventoId = Guid.NewGuid();

        var primera = await _integracion.PostAsJsonAsync(Ruta, SobreDeLiberacion(eventoId, "OfertaRechazada"));
        var repetida = await _integracion.PostAsJsonAsync(Ruta, SobreDeLiberacion(eventoId, "OfertaRechazada"));

        primera.StatusCode.Should().Be(HttpStatusCode.OK);
        repetida.StatusCode.Should().Be(HttpStatusCode.OK);
        var lista = await Lista();
        lista.Entradas.Where(e => e.Estado == "Propuesta").Should().HaveCount(1,
            "el mismo eventoId no vuelve a proponer a otra postulación");
    }

    [Fact]
    public async Task OfertaEmitida_RetiraLaPostulacionDeLasPendientes()
    {
        await PrepararRankingYLista();
        var antes = await Lista();
        var llamada = antes.Entradas.Single(e => e.Posicion == 1);

        var respuesta = await _integracion.PostAsJsonAsync(Ruta, new
        {
            eventoId = Guid.NewGuid(),
            tipo = "OfertaEmitida",
            origen = "Ascenso.Programas",
            ocurridoEn = DateTimeOffset.UtcNow,
            correlacion = "corr-1",
            contenido = new { cicloId = _ciclo.Valor, postulacionId = llamada.PostulacionId }
        });

        respuesta.StatusCode.Should().Be(HttpStatusCode.OK);
        var despues = await Lista();
        despues.Entradas.Should().NotContain(e => e.PostulacionId == llamada.PostulacionId);
        despues.Llamadas.Should().ContainSingle(e => e.PostulacionId == llamada.PostulacionId);
    }
}
