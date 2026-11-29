using System.Net;
using System.Net.Http.Json;
using Ascenso.Evaluacion.Application.Abstracciones;
using Ascenso.Evaluacion.Application.ListasDeEspera;
using Ascenso.Evaluacion.Domain.Ciclos;
using Ascenso.Evaluacion.Domain.Comun;
using Ascenso.Evaluacion.Domain.Rankings;
using Ascenso.Evaluacion.Infrastructure.Contexto;
using Ascenso.Evaluacion.Infrastructure.Mensajeria;
using Ascenso.Evaluacion.Infrastructure.Persistencia;
using Ascenso.Evaluacion.Integration.Tests.Apoyo;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace Ascenso.Evaluacion.Integration.Tests.Api;

/// <summary>
/// HU-24 de punta a punta por HTTP: conformación al emitir, consulta del Coordinador, eventos de integración
/// idempotentes y autorización por rol y segundo factor (CA-24.1 a CA-24.6, FA-1 a FA-5, RD-102 a RD-107).
/// </summary>
[Collection(ColeccionBaseDeDatos.Nombre)]
public sealed class ListaDeEsperaApiTests : IDisposable
{
    private static readonly DateTimeOffset Apertura = new(2026, 11, 10, 8, 0, 0, TimeSpan.Zero);
    private static readonly DateOnly Vigencia = DateOnly.FromDateTime(DateTime.UtcNow.AddDays(30));

    private readonly BaseDeDatosFixture _bd;
    private readonly ApiDePrueba _api;
    private readonly ProgramaId _programa = ProgramaId.Nuevo();
    private readonly CicloId _ciclo;
    private readonly UsuarioId _coordinadorId = UsuarioId.Nuevo();
    private readonly HttpClient _coordinador;
    private readonly HttpClient _sinSegundoFactor;
    private readonly HttpClient _miembro;
    private readonly HttpClient _integracion;

    public ListaDeEsperaApiTests(BaseDeDatosFixture bd)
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
    private const string Integracion = "/api/evaluacion/integracion/eventos";

    /// <summary>Ciclo cerrado y ranking Preliminar con las postulaciones dadas, listos para emitirse por HTTP.</summary>
    private async Task PrepararRanking(int cupo, params (string Nombre, decimal Monto, decimal Puntaje)[] datos)
    {
        var ahora = DateTimeOffset.UtcNow;
        var ciclo = CicloDeEvaluacion.Abrir(_ciclo, _programa, Apertura);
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
            new CondicionesDeOtorgamiento(cupo, presupuesto),
            new ServicioDeConsolidacion(), new PoliticaDeLineaDeCorte(), ahora).Valor;
        ranking.LimpiarEventos();

        await using var alcance = _api.Services.CreateAsyncScope();
        alcance.ServiceProvider.GetRequiredService<ContextoDeEjecucion>()
            .EstablecerUsuario(_coordinadorId, "Coordinador", [_programa], tiene2FA: true);
        var repoCiclos = alcance.ServiceProvider.GetRequiredService<ICicloDeEvaluacionRepository>();
        var repoRankings = alcance.ServiceProvider.GetRequiredService<IRankingRepository>();
        repoCiclos.Agregar(ciclo);
        repoRankings.Agregar(ranking);
        var unidad = alcance.ServiceProvider.GetRequiredService<IUnidadDeTrabajo>();
        await using var transaccion = await unidad.IniciarTransaccionAsync();
        await unidad.ConfirmarAsync();
        await transaccion.CompletarAsync();
    }

    private async Task Emitir(DateOnly? vigencia = null)
    {
        var respuesta = await _coordinador.PostAsJsonAsync($"{Base}/ranking/emision",
            new { vigenciaListaDeEspera = vigencia ?? Vigencia });
        respuesta.StatusCode.Should().Be(HttpStatusCode.OK);
    }

    [Fact]
    public async Task CA_24_1_Y_FA_4_EmitirRankingYConsultarLaLista_DevuelvePosicionesVigenciaYPuntaje()
    {
        await PrepararRanking(10, Enumerable.Range(0, 16)
            .Select(i => ($"P{i + 1}", 1000m, 90m - i))
            .ToArray());
        await Emitir();

        var respuesta = await _coordinador.GetAsync($"{Base}/lista-de-espera");

        respuesta.StatusCode.Should().Be(HttpStatusCode.OK);
        var lista = (await respuesta.Content.ReadFromJsonAsync<ListaDeEsperaDto>())!;
        lista.CicloId.Should().Be(_ciclo.Valor);
        lista.ProgramaId.Should().Be(_programa.Valor);
        lista.Estado.Should().Be("Vigente");
        lista.VigenciaHasta.Should().Be(Vigencia);
        lista.Entradas.Should().HaveCount(6);
        lista.Entradas.Select(e => e.Posicion).Should().Equal(1, 2, 3, 4, 5, 6);
        lista.Entradas.Should().OnlyContain(e =>
            e.Estado == "EnEspera" && e.MontoEstimado == 1000m && e.PuntajeConsolidado > 0m
            && !string.IsNullOrWhiteSpace(e.NombreDelPostulante));
        lista.Llamadas.Should().BeEmpty();
    }

    [Fact]
    public async Task CA_24_3_A_CA_24_5_Y_RD_104_EventosDeIntegracion_IdempotenciaYRetiroConservandoOrden()
    {
        await PrepararRanking(1,
            ("Ana", 1000m, 95m), ("Luis", 1000m, 85m), ("Carla", 700m, 75m), ("Pedro", 500m, 65m));
        await Emitir();

        // CA-24.4: 800 no alcanza a la posición 1 (1000) y propone la 2 (700).
        var primeraLiberacion = new { eventoId = Guid.NewGuid(), cicloId = _ciclo.Valor, montoLiberado = 800m, motivo = "OfertaExpirada" };
        var primera = await _coordinador.PostAsJsonAsync($"{Integracion}/cupo-liberado", primeraLiberacion);
        primera.StatusCode.Should().Be(HttpStatusCode.OK);
        var resultado = (await primera.Content.ReadFromJsonAsync<ResultadoDeLiberacionDto>())!;
        resultado.Resultado.Should().Be("PropuestaEmitida");
        resultado.Posicion.Should().Be(2);
        resultado.YaProcesado.Should().BeFalse();

        // RD-106: el mismo EventoId no propone una segunda postulación ni duplica registros.
        var repetida = await _coordinador.PostAsJsonAsync($"{Integracion}/cupo-liberado", primeraLiberacion);
        repetida.StatusCode.Should().Be(HttpStatusCode.OK);
        (await repetida.Content.ReadFromJsonAsync<ResultadoDeLiberacionDto>())!.YaProcesado.Should().BeTrue();

        // CA-24.5/FA-5: una segunda liberación solo evalúa EnEspera; la Propuesta se conserva.
        var segunda = await _coordinador.PostAsJsonAsync($"{Integracion}/cupo-liberado", new
        {
            eventoId = Guid.NewGuid(), cicloId = _ciclo.Valor, montoLiberado = 1000m, motivo = "BecaRevocada"
        });
        segunda.StatusCode.Should().Be(HttpStatusCode.OK);
        (await segunda.Content.ReadFromJsonAsync<ResultadoDeLiberacionDto>())!.Posicion.Should().Be(1);

        var antesDelRetiro = (await _coordinador.GetFromJsonAsync<ListaDeEsperaDto>($"{Base}/lista-de-espera"))!;
        antesDelRetiro.Entradas.Select(e => (e.Posicion, e.Estado))
            .Should().Equal((1, "Propuesta"), (2, "Propuesta"), (3, "EnEspera"));

        // RD-104: la oferta emitida para la posición 2 la retira sin renumerar las demás.
        var posicionDos = antesDelRetiro.Entradas.Single(e => e.Posicion == 2);
        var retiro = await _coordinador.PostAsJsonAsync($"{Integracion}/oferta-emitida", new
        {
            eventoId = Guid.NewGuid(), cicloId = _ciclo.Valor, postulacionId = posicionDos.PostulacionId
        });
        retiro.StatusCode.Should().Be(HttpStatusCode.OK);
        var retirada = (await retiro.Content.ReadFromJsonAsync<ResultadoDeRetiroDto>())!;
        retirada.Procesado.Should().BeTrue();
        retirada.Retirada.Should().BeTrue();

        var despues = (await _coordinador.GetFromJsonAsync<ListaDeEsperaDto>($"{Base}/lista-de-espera"))!;
        despues.Entradas.Select(e => (e.Posicion, e.Estado))
            .Should().Equal((1, "Propuesta"), (3, "EnEspera"));
        despues.Llamadas.Should().ContainSingle().Which.Posicion.Should().Be(2);
    }

    [Fact]
    public async Task FA_1_ListaVacia_RespondeCupoReintegrado()
    {
        await PrepararRanking(2, ("Ana", 1000m, 90m), ("Luis", 1000m, 80m));
        await Emitir();

        var respuesta = await _coordinador.PostAsJsonAsync($"{Integracion}/cupo-liberado", new
        {
            eventoId = Guid.NewGuid(), cicloId = _ciclo.Valor, montoLiberado = 1000m, motivo = "OfertaExpirada"
        });

        respuesta.StatusCode.Should().Be(HttpStatusCode.OK);
        (await respuesta.Content.ReadFromJsonAsync<ResultadoDeLiberacionDto>())!.Resultado.Should().Be("ListaVacia");
    }

    [Fact]
    public async Task FA_2_PresupuestoInsuficiente_RespondeSinProponer()
    {
        await PrepararRanking(1, ("Ana", 1000m, 90m), ("Luis", 1000m, 80m));
        await Emitir();

        var respuesta = await _coordinador.PostAsJsonAsync($"{Integracion}/cupo-liberado", new
        {
            eventoId = Guid.NewGuid(), cicloId = _ciclo.Valor, montoLiberado = 800m, motivo = "OfertaRechazada"
        });

        respuesta.StatusCode.Should().Be(HttpStatusCode.OK);
        (await respuesta.Content.ReadFromJsonAsync<ResultadoDeLiberacionDto>())!.Resultado
            .Should().Be("PresupuestoInsuficiente");
    }

    [Fact]
    public async Task FA_3_ListaVencidaEnBase_NoProponeA_nadie()
    {
        var manana = DateOnly.FromDateTime(DateTime.UtcNow.AddDays(1));
        await PrepararRanking(1, ("Ana", 1000m, 90m), ("Luis", 1000m, 80m));
        await Emitir(manana);

        await using (var alcance = _api.Services.CreateAsyncScope())
        {
            var db = alcance.ServiceProvider.GetRequiredService<EvaluacionDbContext>();
            await db.Database.ExecuteSqlInterpolatedAsync(
                $"UPDATE evaluacion.lista_de_espera SET vigencia_hasta = CURRENT_DATE - 1 WHERE ciclo_id = {_ciclo.Valor}");
        }

        var respuesta = await _coordinador.PostAsJsonAsync($"{Integracion}/cupo-liberado", new
        {
            eventoId = Guid.NewGuid(), cicloId = _ciclo.Valor, montoLiberado = 1000m, motivo = "OfertaExpirada"
        });

        respuesta.StatusCode.Should().Be(HttpStatusCode.OK);
        (await respuesta.Content.ReadFromJsonAsync<ResultadoDeLiberacionDto>())!.Resultado
            .Should().Be("ListaVencidaOCerrada");
        var lista = (await _coordinador.GetFromJsonAsync<ListaDeEsperaDto>($"{Base}/lista-de-espera"))!;
        lista.Estado.Should().Be("Vencida");
        lista.Entradas.Single().Estado.Should().Be("EnEspera");
    }

    [Fact]
    public async Task CA_25_1_A_CA_25_4_Y_RD_112_TrasElCierre_ConsultaCerradaYBloqueaLosLlamados()
    {
        await PrepararRanking(0,
            ("Ana", 1000m, 95m), ("Luis", 1000m, 85m), ("Carla", 700m, 75m));
        await Emitir();

        var antes = (await _coordinador.GetFromJsonAsync<ListaDeEsperaDto>($"{Base}/lista-de-espera"))!;
        var llamada = antes.Entradas.Single(e => e.Posicion == 1);
        var oferta = await _coordinador.PostAsJsonAsync($"{Integracion}/oferta-emitida", new
        {
            eventoId = Guid.NewGuid(), cicloId = _ciclo.Valor, postulacionId = llamada.PostulacionId
        });
        oferta.StatusCode.Should().Be(HttpStatusCode.OK);

        // FA-3: el mismo día de Vigencia.Hasta (hoy >= Hasta) el proceso programado cierra la lista.
        await using (var alcance = _api.Services.CreateAsyncScope())
        {
            var db = alcance.ServiceProvider.GetRequiredService<EvaluacionDbContext>();
            await db.Database.ExecuteSqlInterpolatedAsync(
                $"UPDATE evaluacion.lista_de_espera SET vigencia_hasta = CURRENT_DATE WHERE ciclo_id = {_ciclo.Valor}");
        }

        await _api.Services.GetRequiredService<TrabajoCerrarListasDeEsperaVencidas>().Ejecutar();

        var despues = (await _coordinador.GetFromJsonAsync<ListaDeEsperaDto>($"{Base}/lista-de-espera"))!;
        despues.Estado.Should().Be("Cerrada");
        despues.Entradas.Should().BeEmpty();
        despues.Llamadas.Should().ContainSingle().Which.Posicion.Should().Be(1);
        despues.Rechazadas.Should().HaveCount(2);
        despues.Rechazadas.Should().OnlyContain(e => e.Estado == "Rechazada");
        despues.Rechazadas.Select(e => e.Posicion).Should().BeEquivalentTo(new[] { 2, 3 });

        // CA-25.4: una liberación posterior no propone a nadie.
        var liberacion = await _coordinador.PostAsJsonAsync($"{Integracion}/cupo-liberado", new
        {
            eventoId = Guid.NewGuid(), cicloId = _ciclo.Valor, montoLiberado = 1000m, motivo = "OfertaExpirada"
        });
        liberacion.StatusCode.Should().Be(HttpStatusCode.OK);
        (await liberacion.Content.ReadFromJsonAsync<ResultadoDeLiberacionDto>())!.Resultado
            .Should().Be("ListaVencidaOCerrada");
    }

    [Fact]
    public async Task Autorizacion_DeLaConsulta_E_Integracion_401SinToken_403Rol_404OtroPrograma()
    {
        await PrepararRanking(1, ("Ana", 1000m, 90m), ("Luis", 1000m, 80m));
        await Emitir();

        // GET /lista-de-espera: solo el Coordinador responsable con amr: otp.
        (await _api.CreateClient().GetAsync($"{Base}/lista-de-espera")).StatusCode
            .Should().Be(HttpStatusCode.Unauthorized);
        (await _sinSegundoFactor.GetAsync($"{Base}/lista-de-espera")).StatusCode
            .Should().Be(HttpStatusCode.Forbidden);
        (await _miembro.GetAsync($"{Base}/lista-de-espera")).StatusCode
            .Should().Be(HttpStatusCode.Forbidden);
        var otroPrograma = _api.ConToken(ApiDePrueba.Token(UsuarioId.Nuevo(), ["Coordinador"], [ProgramaId.Nuevo()]));
        (await otroPrograma.GetAsync($"{Base}/lista-de-espera")).StatusCode
            .Should().Be(HttpStatusCode.NotFound);
        (await _coordinador.GetAsync($"{Base}/lista-de-espera")).StatusCode
            .Should().Be(HttpStatusCode.OK);

        // Endpoints de integración: rol Integracion o Coordinador con amr: otp; nunca anónimo.
        var liberacion = () => new
        {
            eventoId = Guid.NewGuid(), cicloId = _ciclo.Valor, montoLiberado = 800m, motivo = "OfertaExpirada"
        };
        (await _api.CreateClient().PostAsJsonAsync($"{Integracion}/cupo-liberado", liberacion())).StatusCode
            .Should().Be(HttpStatusCode.Unauthorized);
        (await _miembro.PostAsJsonAsync($"{Integracion}/cupo-liberado", liberacion())).StatusCode
            .Should().Be(HttpStatusCode.Forbidden);
        (await _integracion.PostAsJsonAsync($"{Integracion}/cupo-liberado", liberacion())).StatusCode
            .Should().Be(HttpStatusCode.OK);
        (await _coordinador.PostAsJsonAsync($"{Integracion}/cupo-liberado", liberacion())).StatusCode
            .Should().Be(HttpStatusCode.OK);

        var oferta = () => new { eventoId = Guid.NewGuid(), cicloId = _ciclo.Valor, postulacionId = Guid.NewGuid() };
        (await _api.CreateClient().PostAsJsonAsync($"{Integracion}/oferta-emitida", oferta())).StatusCode
            .Should().Be(HttpStatusCode.Unauthorized);
        (await _miembro.PostAsJsonAsync($"{Integracion}/oferta-emitida", oferta())).StatusCode
            .Should().Be(HttpStatusCode.Forbidden);
        (await _integracion.PostAsJsonAsync($"{Integracion}/oferta-emitida", oferta())).StatusCode
            .Should().Be(HttpStatusCode.OK);
    }
}
