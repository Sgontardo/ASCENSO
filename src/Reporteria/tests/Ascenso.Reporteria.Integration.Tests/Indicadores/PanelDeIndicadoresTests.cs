using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Ascenso.Reporteria.Api.TiempoReal;
using Ascenso.Reporteria.Application.Indicadores;
using Ascenso.Reporteria.Infrastructure.Mensajeria;
using Ascenso.Reporteria.Integration.Tests.Apoyo;
using Ascenso.Reporteria.Integration.Tests.Bitacora;
using Microsoft.AspNetCore.Http.Connections;
using Microsoft.AspNetCore.SignalR.Client;
using Microsoft.Extensions.DependencyInjection;

namespace Ascenso.Reporteria.Integration.Tests.Indicadores;

/// <summary>HU-80 de punta a punta: eventos → proyección → panel, detalle y aviso en tiempo real.</summary>
public sealed class PanelDeIndicadoresTests : IClassFixture<ApiDePrueba>
{
    private static readonly JsonSerializerOptions Web = new(JsonSerializerDefaults.Web);
    private static readonly DateTimeOffset EnElPeriodo = new(2026, 8, 10, 14, 0, 0, TimeSpan.Zero);

    private readonly ApiDePrueba _api;

    public PanelDeIndicadoresTests(ApiDePrueba api) => _api = api;

    [Fact]
    public async Task CA_80_1_LosCuatroIndicadoresDelPrograma()
    {
        var (programa, ciclo, universidad) = (Guid.NewGuid(), Guid.NewGuid(), Guid.NewGuid());
        var postulaciones = Enumerable.Range(0, 6).Select(_ => Guid.NewGuid()).ToList();
        foreach (var p in postulaciones)
            await PublicarPostulacion("PostulacionRecibida", new
            {
                postulacionId = p, programaId = programa, cicloId = ciclo, universidadId = universidad, nombrePrograma = "Becas Talento",
                recibidaEn = EnElPeriodo
            });
        await PublicarPostulacion("PostulacionOtorgada", new { postulacionId = postulaciones[0], programaId = programa }, EnElPeriodo.AddDays(9));
        await PublicarPostulacion("PostulacionRechazada", new { postulacionId = postulaciones[1], programaId = programa }, EnElPeriodo.AddDays(9));
        await PublicarPostulacion("PostulacionRetirada", new { postulacionId = postulaciones[2], programaId = programa }, EnElPeriodo.AddDays(9));
        await Publicar("PresupuestoDelProgramaActualizado", new
        {
            programaId = programa, presupuestoTotal = 100_000m, comprometido = 60_000m, desembolsado = 25_000m, disponible = 40_000m
        });
        var (beca, _) = await Beca(programa, universidad);
        await Publicar("PermanenciaIncumplida", new { becaId = beca });
        await Procesar();

        var panel = await Panel($"periodo=2026-2&programaId={programa}");

        panel.PostulantesActivos.Should().Be(3);
        panel.ActivosPorCiclo.Should().ContainSingle().Which.Should().Be(new CicloDto(ciclo, programa, "Becas Talento", 3));
        (panel.TasaDeAprobacion.Otorgadas, panel.TasaDeAprobacion.ConDecisionFinal, panel.TasaDeAprobacion.Porcentaje).Should().Be((1, 2, 50m));
        var presupuesto = panel.Presupuesto.Should().ContainSingle().Subject;
        (presupuesto.Desembolsado, presupuesto.Comprometido, presupuesto.Disponible).Should().Be((25_000m, 60_000m, 40_000m));
        panel.BecariosEnRiesgo.Should().Be(1);
        panel.ActualizadoEn.Should().NotBeNull();
        panel.Aviso.Should().BeNull();
    }

    [Fact]
    public async Task Consultar_SinPeriodo_UsaElActual()
    {
        var panel = await Panel($"programaId={Guid.NewGuid()}");

        panel.Periodo.Should().MatchRegex(@"^\d{4}-[12]$");
    }

    [Fact]
    public async Task CA_80_4_YFA_1_DetalleDeRiesgoSinConcluidasYSinDatosSocioeconomicos()
    {
        var (programa, universidad) = (Guid.NewGuid(), Guid.NewGuid());
        var (activa, _) = await Beca(programa, universidad);
        var (concluida, _) = await Beca(programa, universidad);
        var (resuelta, _) = await Beca(programa, universidad);
        await Publicar("PermanenciaIncumplida", new { becaId = activa });
        await Publicar("PermanenciaIncumplida", new { becaId = concluida });
        await Publicar("BecaConcluida", new { becaId = concluida });
        await Publicar("ReporteAcademicoNoEntregado", new { becaId = resuelta });
        await Publicar("ReporteAcademicoRecibido", new { becaId = resuelta }, EnElPeriodo.AddDays(1));
        await Procesar();

        var respuesta = await Direccion().GetAsync($"api/reporteria/panel-de-indicadores/becarios-en-riesgo?periodo=2026-2&programaId={programa}");

        respuesta.StatusCode.Should().Be(HttpStatusCode.OK, await respuesta.Content.ReadAsStringAsync());
        var json = await respuesta.Content.ReadAsStringAsync();
        var detalle = JsonSerializer.Deserialize<DetalleDeIndicadorDto>(json, Web)!;
        detalle.Elementos.Should().ContainSingle().Which.Id.Should().Be(activa);
        detalle.Elementos[0].Motivos.Should().Equal("Permanencia no cumple");
        json.Should().NotContainAny("ingreso", "socioeconomic", "familia");
    }

    [Fact]
    public async Task FA_3_UniversidadSinBecariosMuestraCeroYElAviso()
    {
        var panel = await Panel($"periodo=2026-2&universidadId={Guid.NewGuid()}");

        (panel.PostulantesActivos, panel.BecariosEnRiesgo, panel.Presupuesto.Count).Should().Be((0, 0, 0));
        panel.Aviso.Should().Be("Sin datos para este filtro");
    }

    [Fact]
    public async Task FA_4_UnCoordinadorRecibe403()
    {
        (await _api.ClienteDe("Coordinador", Guid.NewGuid()).GetAsync("api/reporteria/panel-de-indicadores?periodo=2026-2"))
            .StatusCode.Should().Be(HttpStatusCode.Forbidden);
    }

    [Fact]
    public async Task Detalle_IndicadorInexistente_Responde400()
    {
        (await Direccion().GetAsync("api/reporteria/panel-de-indicadores/felicidad?periodo=2026-2")).StatusCode.Should().Be(HttpStatusCode.BadRequest);
    }

    [Fact]
    public async Task CA_80_2_UnPagoActualizaElPanelAbiertoSinRecargar()
    {
        var programa = Guid.NewGuid();
        await Publicar("PresupuestoDelProgramaActualizado", new { programaId = programa, presupuestoTotal = 50_000m, comprometido = 20_000m, desembolsado = 0m });
        await Procesar();
        var emisor = _api.Services.GetRequiredService<EmisorDelPanel>();
        await emisor.RevisarAsync();

        await using var conexion = Conexion("Direccion");
        var aviso = new TaskCompletionSource<JsonElement>(TaskCreationOptions.RunContinuationsAsynchronously);
        conexion.On<JsonElement>(HubDeIndicadores.MetodoIndicadoresActualizados, datos => aviso.TrySetResult(datos));
        await conexion.StartAsync();
        await EsperarGrupo();

        await Publicar("PresupuestoDelProgramaActualizado", new { programaId = programa, presupuestoTotal = 50_000m, comprometido = 20_000m, desembolsado = 5_000m },
            EnElPeriodo.AddDays(1));
        await Procesar();
        (await emisor.RevisarAsync()).Should().BeTrue();

        var datos = await aviso.Task.WaitAsync(TimeSpan.FromSeconds(5));
        datos.GetProperty("actualizadoEn").GetDateTimeOffset().Should().BeCloseTo(DateTimeOffset.UtcNow, TimeSpan.FromMinutes(1));
        var panel = await Panel($"periodo=2026-2&programaId={programa}");
        panel.Presupuesto.Single().Desembolsado.Should().Be(5_000m);
    }

    [Fact]
    public async Task FA_4_ElHubCierraLaConexionDeUnCoordinador()
    {
        await using var conexion = Conexion("Coordinador");
        var cerrada = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        conexion.Closed += _ => { cerrada.TrySetResult(); return Task.CompletedTask; };

        try { await conexion.StartAsync(); } catch (Exception) { cerrada.TrySetResult(); }

        await cerrada.Task.WaitAsync(TimeSpan.FromSeconds(10));
        conexion.State.Should().Be(HubConnectionState.Disconnected);
    }

    private HubConnection Conexion(string rol)
    {
        var token = ApiDePrueba.Token(new[] { rol }, Guid.NewGuid());
        return new HubConnectionBuilder()
            .WithUrl(new Uri(_api.Server.BaseAddress, HubDeIndicadores.Ruta.TrimStart('/')), opciones =>
            {
                opciones.Transports = HttpTransportType.LongPolling;
                opciones.HttpMessageHandlerFactory = _ => _api.Server.CreateHandler();
                opciones.AccessTokenProvider = () => Task.FromResult<string?>(token);
            })
            .Build();
    }

    /// <summary>OnConnectedAsync agrega al grupo después de consultar la autorización: se le da un momento.</summary>
    private static Task EsperarGrupo() => Task.Delay(300);

    private HttpClient Direccion() => _api.ClienteDe("Direccion", Guid.NewGuid());

    private async Task<PanelDto> Panel(string filtros)
    {
        var respuesta = await Direccion().GetAsync($"api/reporteria/panel-de-indicadores?{filtros}");
        respuesta.StatusCode.Should().Be(HttpStatusCode.OK, await respuesta.Content.ReadAsStringAsync());
        return (await respuesta.Content.ReadFromJsonAsync<PanelDto>(Web))!;
    }

    private async Task<(Guid Beca, Guid Oferta)> Beca(Guid programa, Guid universidad)
    {
        var (oferta, beca) = (Guid.NewGuid(), Guid.NewGuid());
        await Publicar("OfertaEmitida", new { ofertaId = oferta, programaId = programa, universidadId = universidad, carreraId = Guid.NewGuid() });
        await Publicar("OfertaAceptada", new { ofertaId = oferta, programaId = programa, becaId = beca, becarioId = Guid.NewGuid(), postulanteId = Guid.NewGuid() });
        await Procesar();
        return (beca, oferta);
    }

    private async Task PublicarPostulacion(string nombre, object datos, DateTimeOffset? cuando = null)
    {
        var respuesta = await _api.ClienteDeServicio().PostAsJsonAsync("internos/eventos", new
        {
            eventoId = Guid.NewGuid(), nombre, version = 1, origen = "Ascenso.Postulaciones", ocurridoEn = cuando ?? EnElPeriodo,
            actor = "prueba", datos
        });
        respuesta.IsSuccessStatusCode.Should().BeTrue(await respuesta.Content.ReadAsStringAsync());
    }

    private async Task Publicar(string tipo, object contenido, DateTimeOffset? cuando = null)
    {
        var sobre = new SobreDePrueba(Guid.NewGuid(), tipo, "Ascenso.Programas", cuando ?? EnElPeriodo, "prueba", contenido);
        var respuesta = await _api.ClienteDeServicio().PostAsJsonAsync("internos/eventos", sobre);
        respuesta.IsSuccessStatusCode.Should().BeTrue(await respuesta.Content.ReadAsStringAsync());
    }

    private async Task Procesar()
    {
        while (await _api.Services.GetRequiredService<ProcesadorDeEventosRecibidos>().ProcesarPendientes() > 0) { }
    }
}
