using System.Net;
using System.Net.Http.Json;
using Ascenso.Evaluacion.Application.Abstracciones;
using Ascenso.Evaluacion.Application.Asignaciones;
using Ascenso.Evaluacion.Application.MisEvaluaciones;
using Ascenso.Evaluacion.Application.Rankings;
using Ascenso.Evaluacion.Domain.Comites;
using Ascenso.Evaluacion.Domain.Comun;
using Ascenso.Evaluacion.Domain.Rankings;
using Ascenso.Evaluacion.Infrastructure.Persistencia;
using Ascenso.Evaluacion.Integration.Tests.Apoyo;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.TestHost;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace Ascenso.Evaluacion.Integration.Tests.Api;

/// <summary>
/// HU-20 de punta a punta por HTTP: consolidación, consulta, emisión, casos límite, inmutabilidad y autorización
/// (CA-20.1 a CA-20.7, FA-1 a FA-6, RD-80 a RD-86).
/// </summary>
[Collection(ColeccionBaseDeDatos.Nombre)]
public sealed class RankingApiTests : IDisposable
{
    private const string MisEvaluaciones = "/api/evaluacion/mis-evaluaciones";
    private static readonly DateTimeOffset Apertura = new(2026, 11, 10, 8, 0, 0, TimeSpan.Zero);

    private readonly BaseDeDatosFixture _bd;
    private readonly ApiDePrueba _api;
    private readonly ProgramaId _programa = ProgramaId.Nuevo();
    private readonly CicloId _ciclo;
    private readonly HttpClient _coordinador;
    private readonly MiembroCandidato _ana;
    private readonly MiembroCandidato _luis;
    private readonly MiembroCandidato _carla;
    private readonly HttpClient _comoAna;
    private readonly HttpClient _comoLuis;
    private readonly HttpClient _comoCarla;

    public RankingApiTests(BaseDeDatosFixture bd)
    {
        _bd = bd;
        _api = new ApiDePrueba(bd);
        _ciclo = bd.Ciclo(_programa, Apertura);
        _coordinador = _api.ComoCoordinador(_programa);
        _ana = bd.Candidato("Ana Pérez", TipoDeMiembro.Interno);
        _luis = bd.Candidato("Luis Gómez", TipoDeMiembro.Externo);
        _carla = bd.Candidato("Carla Ruiz", TipoDeMiembro.Externo);
        _comoAna = _api.ConToken(ApiDePrueba.Token(_ana.UsuarioId, ["MiembroDelComite"], Array.Empty<ProgramaId>()));
        _comoLuis = _api.ConToken(ApiDePrueba.Token(_luis.UsuarioId, ["MiembroDelComite"], Array.Empty<ProgramaId>()));
        _comoCarla = _api.ConToken(ApiDePrueba.Token(_carla.UsuarioId, ["MiembroDelComite"], Array.Empty<ProgramaId>()));
    }

    public void Dispose() => _api.Dispose();

    private string Base => $"/api/evaluacion/programas/{_programa.Valor}/ciclos/{_ciclo.Valor}";

    private Task<List<PostulacionId>> PrepararCiclo(
        bool cerrarRevision,
        decimal? puntajeMinimo,
        params (string Nombre, decimal NotaAna, decimal NotaLuis)[] postulaciones) =>
        PrepararCicloCon(
            cerrarRevision,
            puntajeMinimo,
            postulaciones.Select(p => (p.Nombre, new[] { p.NotaAna, p.NotaLuis })).ToArray());

    private async Task<List<PostulacionId>> PrepararCicloCon(
        bool cerrarRevision,
        decimal? puntajeMinimo,
        params (string Nombre, decimal[] Notas)[] postulaciones)
    {
        (await _coordinador.PostAsJsonAsync($"/api/evaluacion/programas/{_programa.Valor}/comite/miembros",
            new { usuarioIds = new[] { _ana.UsuarioId.Valor, _luis.UsuarioId.Valor, _carla.UsuarioId.Valor } }))
            .EnsureSuccessStatusCode();
        (await _coordinador.PutAsJsonAsync($"{Base}/rubrica", new
        {
            criterios = new[] { new { nombre = "Mérito", descripcion = "Promedio", peso = 100m, minimo = 0m, maximo = 10m } },
            umbralDeDiscrepancia = 20m,
            puntajeMinimoDeAprobacion = puntajeMinimo
        })).EnsureSuccessStatusCode();

        var ids = new List<PostulacionId>();
        Guid criterioId = Guid.Empty;

        for (var i = 0; i < postulaciones.Length; i++)
        {
            var (nombre, notas) = postulaciones[i];
            var post = _bd.Postulaciones.Registrar(_ciclo, _programa, nombre: nombre);
            ids.Add(post.PostulacionId);

            var evaluadores = new[] { (_ana, _comoAna), (_luis, _comoLuis), (_carla, _comoCarla) }
                .Take(notas.Length)
                .ToList();

            var respAsig = await _coordinador.PostAsJsonAsync($"{Base}/asignaciones", new
            {
                fechaLimiteDeRevision = i == 0 ? DateTimeOffset.UtcNow.AddDays(15) : (DateTimeOffset?)null,
                asignaciones = new[] { new { postulacionId = post.PostulacionId.Valor, evaluadorIds = evaluadores.Select(e => e.Item1.UsuarioId.Valor).ToArray() } }
            });
            respAsig.EnsureSuccessStatusCode();
            var asig = (await respAsig.Content.ReadFromJsonAsync<AsignacionRealizadaDto>())!;

            foreach (var (evaluador, cliente) in evaluadores)
            {
                var evaluacionId = asig.Evaluaciones.Single(e => e.EvaluadorId == evaluador.UsuarioId.Valor).EvaluacionId;
                (await cliente.PostAsync($"{MisEvaluaciones}/{evaluacionId}/declaracion-sin-conflicto", null))
                    .EnsureSuccessStatusCode();
            }

            var primeraEvaluacion = asig.Evaluaciones.Single(e => e.EvaluadorId == _ana.UsuarioId.Valor).EvaluacionId;
            if (criterioId == Guid.Empty)
                criterioId = (await _comoAna.GetFromJsonAsync<ExpedienteParaEvaluarDto>(
                    $"{MisEvaluaciones}/{primeraEvaluacion}/expediente"))!.Rubrica!.Criterios[0].CriterioId;

            for (var j = 0; j < notas.Length; j++)
            {
                var evaluacionId = asig.Evaluaciones.Single(e => e.EvaluadorId == evaluadores[j].Item1.UsuarioId.Valor).EvaluacionId;
                (await evaluadores[j].Item2.PostAsJsonAsync($"{MisEvaluaciones}/{evaluacionId}/envio",
                    new { notas = new[] { new { criterioId, puntuacion = notas[j], comentario = "Ok" } } }))
                    .EnsureSuccessStatusCode();
            }
        }

        if (cerrarRevision)
            (await _coordinador.PostAsync($"{Base}/revision/cierre", null)).EnsureSuccessStatusCode();

        return ids;
    }

    private static async Task<ProblemDetails> Problema(HttpResponseMessage r) =>
        (await r.Content.ReadFromJsonAsync<ProblemDetails>())!;

    [Fact]
    public async Task FA_1_ConsolidarConRevisionAbierta_Responde422()
    {
        await PrepararCiclo(cerrarRevision: false, puntajeMinimo: null, ("María", 8m, 8m));
        _bd.Condiciones.Registrar(_ciclo, cupo: 2, presupuesto: 5000m);

        var resp = await _coordinador.PostAsync($"{Base}/ranking/consolidacion", null);

        resp.StatusCode.Should().Be(HttpStatusCode.UnprocessableEntity);
        (await Problema(resp)).Title.Should().Be(RankingErrors.RevisionNoCerrada.Codigo);
    }

    [Fact]
    public async Task LaEmisionConservaElPreliminarHastaQuePostulacionesConfirmaLaReserva()
    {
        var ids = await PrepararCiclo(cerrarRevision: true, puntajeMinimo: null, ("Ana", 9m, 9m));
        _bd.Condiciones.Registrar(_ciclo, cupo: 1, presupuesto: 5000m);
        (await _coordinador.PostAsync($"{Base}/ranking/consolidacion", null)).EnsureSuccessStatusCode();
        var reserva = new ReservaControlada();
        using var host = _api.WithWebHostBuilder(builder => builder.ConfigureTestServices(s => s.AddSingleton<ICoordinacionDeEmision>(reserva)));
        using var coordinador = host.CreateClient();
        coordinador.DefaultRequestHeaders.Authorization = _coordinador.DefaultRequestHeaders.Authorization;
        using var postulaciones = host.CreateClient();
        postulaciones.DefaultRequestHeaders.Authorization = new("Bearer",
            ApiDePrueba.Token(UsuarioId.Nuevo(), ["ServicioInterno"], [], conSegundoFactor: false,
                clienteAutorizado: "postulaciones-prueba"));
        var verificar = $"/api/evaluacion/ciclos/{_ciclo.Valor}/ranking/emitido";
        (await coordinador.GetAsync(verificar)).StatusCode.Should().Be(HttpStatusCode.Forbidden);
        var solicitud = new { vigenciaListaDeEspera = DateOnly.FromDateTime(DateTime.UtcNow.AddDays(30)) };
        var fallo = await coordinador.PostAsJsonAsync($"{Base}/ranking/emision", solicitud);
        fallo.StatusCode.Should().Be(HttpStatusCode.Conflict);
        reserva.Postulaciones.Should().Equal(ids.Select(id => id.Valor));
        var preliminar = await coordinador.GetFromJsonAsync<RankingDto>($"{Base}/ranking");
        preliminar!.Estado.Should().Be("Preliminar");
        (await postulaciones.GetFromJsonAsync<bool>(verificar)).Should().BeFalse();
        reserva.Autorizada = true;
        (await coordinador.PostAsJsonAsync($"{Base}/ranking/emision", solicitud)).StatusCode.Should().Be(HttpStatusCode.OK);
        (await postulaciones.GetFromJsonAsync<bool>(verificar)).Should().BeTrue();
    }

    private sealed class ReservaControlada : ICoordinacionDeEmision
    {
        public bool Autorizada { get; set; }
        public IReadOnlyList<Guid> Postulaciones { get; private set; } = [];

        public Task<Result> ReservarAsync(Guid programa, Guid ciclo, IReadOnlyList<Guid> postulaciones, CancellationToken ct)
        {
            Postulaciones = postulaciones;
            return Task.FromResult(Autorizada ? Result.Exito() : Result.Fallo(new Error(
                "Concurrencia.EmisionNoDisponible", "El ciclo tiene expedientes pendientes.")));
        }
    }

    [Fact]
    public async Task FlujoCompleto_CA_20_1_A_CA_20_7_ConsolidarConsultarEmitirEInmutabilidad()
    {
        await PrepararCiclo(cerrarRevision: true, puntajeMinimo: 60m,
            ("Ana", 9.0m, 9.0m),     // 90 -> DentroDelCorte
            ("Luis", 7.6m, 8.2m),    // 79 -> ListaDeEspera
            ("Carla", 5.0m, 6.0m));  // 55 -> BajoPuntajeMinimo
        _bd.Condiciones.Registrar(_ciclo, cupo: 1, presupuesto: 5000m, montoPorDefecto: 1000m);

        var cons = await _coordinador.PostAsync($"{Base}/ranking/consolidacion", null);
        cons.StatusCode.Should().Be(HttpStatusCode.OK);
        var preliminar = (await cons.Content.ReadFromJsonAsync<RankingDto>())!;
        preliminar.Estado.Should().Be("Preliminar");
        preliminar.PuedeEmitirse.Should().BeTrue();
        preliminar.Posiciones.Select(p => (p.NombreDelPostulante, p.PuntajeConsolidado, p.Ubicacion))
            .Should().Equal(
                ("Ana", 90.00m, "DentroDelCorte"),
                ("Luis", 79.00m, "ListaDeEspera"),
                ("Carla", 55.00m, "BajoPuntajeMinimo"));

        var get = await _coordinador.GetFromJsonAsync<RankingDto>($"{Base}/ranking");
        get!.Posiciones.Should().HaveCount(3);

        var vigencia = DateOnly.FromDateTime(DateTime.UtcNow.AddDays(30));
        var em = await _coordinador.PostAsJsonAsync($"{Base}/ranking/emision", new { vigenciaListaDeEspera = vigencia });
        em.StatusCode.Should().Be(HttpStatusCode.OK);
        var emitido = (await em.Content.ReadFromJsonAsync<RankingEmitidoDto>())!;
        emitido.Seleccionadas.Should().Be(1);
        emitido.EnListaDeEspera.Should().Be(1);
        emitido.RechazadasPorMinimo.Should().Be(1);

        // CA-20.7: recalcular y reemitir -> 422
        (await _coordinador.PostAsync($"{Base}/ranking/consolidacion", null)).StatusCode.Should().Be(HttpStatusCode.UnprocessableEntity);
        (await _coordinador.PostAsJsonAsync($"{Base}/ranking/emision", new { vigenciaListaDeEspera = vigencia }))
            .StatusCode.Should().Be(HttpStatusCode.UnprocessableEntity);

        // Bitácora
        await using var alcance = _api.Services.CreateAsyncScope();
        var db = alcance.ServiceProvider.GetRequiredService<EvaluacionDbContext>();
        var eventos = await db.Bitacora.AsNoTracking()
            .Where(b => b.ProgramaId == _programa.Valor).Select(b => b.Evento).ToListAsync();
        eventos.Should().Contain(nameof(RankingEmitido)).And.Contain(nameof(PostulacionRechazada));
    }

    [Fact]
    public async Task CA_21_1_A_CA_21_3_ConsolidarYConsultar_ExponenDiscrepanciaYEnDiscrepancia()
    {
        await PrepararCicloCon(cerrarRevision: true, puntajeMinimo: null,
            ("María", [8.5m, 6.0m]),       // 85 y 60 → 25 (CA-21.1)
            ("Pedro", [8.0m, 6.0m]),       // 80 y 60 → igual al umbral (CA-21.2)
            ("Carla", [7.0m, 7.5m, 9.5m])); // 70, 75 y 95 → 25 (CA-21.3)
        _bd.Condiciones.Registrar(_ciclo, cupo: 3, presupuesto: 5000m);

        var consolidacion = await _coordinador.PostAsync($"{Base}/ranking/consolidacion", null);
        consolidacion.StatusCode.Should().Be(HttpStatusCode.OK);
        var preliminar = (await consolidacion.Content.ReadFromJsonAsync<RankingDto>())!;
        var consultado = (await _coordinador.GetFromJsonAsync<RankingDto>($"{Base}/ranking"))!;

        foreach (var dto in new[] { preliminar, consultado })
        {
            dto.Posiciones.Select(p => (p.NombreDelPostulante, p.Discrepancia, p.EnDiscrepancia))
                .Should().BeEquivalentTo(new (string, decimal?, bool)[]
                {
                    ("María", 25.00m, true),
                    ("Pedro", null, false),
                    ("Carla", 25.00m, true)
                });
            dto.PuedeEmitirse.Should().BeFalse("hay discrepancias sin resolver");
        }

        // CA-21.5: la marca En discrepancia no cambia el estado; las postulaciones siguen En evaluación.
        (await _bd.Postulaciones.ObtenerEnEvaluacion(_ciclo)).Should().HaveCount(3);

        var emision = await _coordinador.PostAsJsonAsync($"{Base}/ranking/emision",
            new { vigenciaListaDeEspera = DateOnly.FromDateTime(DateTime.UtcNow.AddDays(30)) });
        emision.StatusCode.Should().Be(HttpStatusCode.UnprocessableEntity);
        (await Problema(emision)).Title.Should().Be(RankingErrors.CodigoDiscrepanciasPendientes);
    }

    [Fact]
    public async Task AutorizacionDelRanking_401SinToken_403Sin2FASinAlcance_404CicloAjeno()
    {
        var otroCoord = _api.ComoCoordinador(ProgramaId.Nuevo());
        var sin2fa = _api.ConToken(ApiDePrueba.Token(UsuarioId.Nuevo(), ["Coordinador"], [_programa], conSegundoFactor: false));
        var cicloInexistente = $"api/evaluacion/programas/{_programa.Valor}/ciclos/{CicloId.Nuevo().Valor}/ranking";

        (await _api.CreateClient().GetAsync($"{Base}/ranking")).StatusCode.Should().Be(HttpStatusCode.Unauthorized);
        (await otroCoord.GetAsync($"{Base}/ranking")).StatusCode.Should().Be(HttpStatusCode.Forbidden);
        (await sin2fa.GetAsync($"{Base}/ranking")).StatusCode.Should().Be(HttpStatusCode.Forbidden);
        (await _comoAna.GetAsync($"{Base}/ranking")).StatusCode.Should().Be(HttpStatusCode.Forbidden);
        (await _coordinador.GetAsync(cicloInexistente)).StatusCode.Should().Be(HttpStatusCode.NotFound);
    }

    [Fact]
    public async Task CA_20_5_DiscrepanciaSinResolver_BloqueaEmisionCon422()
    {
        await PrepararCiclo(cerrarRevision: true, puntajeMinimo: null, ("María", 9.0m, 6.0m)); // dif 30 > 20
        _bd.Condiciones.Registrar(_ciclo, cupo: 2, presupuesto: 5000m);

        var cons = (await (await _coordinador.PostAsync($"{Base}/ranking/consolidacion", null))
            .Content.ReadFromJsonAsync<RankingDto>())!;
        cons.PuedeEmitirse.Should().BeFalse();

        var em = await _coordinador.PostAsJsonAsync($"{Base}/ranking/emision",
            new { vigenciaListaDeEspera = DateOnly.FromDateTime(DateTime.UtcNow.AddDays(30)) });
        em.StatusCode.Should().Be(HttpStatusCode.UnprocessableEntity);
        (await Problema(em)).Title.Should().Be(RankingErrors.CodigoDiscrepanciasPendientes);
    }

    [Fact]
    public async Task FA_3_EmpateEnCorte_BloqueaEmisionCon422_Y_FA_4_PresupuestoInsuficienteNoBloquea()
    {
        await PrepararCiclo(cerrarRevision: true, puntajeMinimo: null,
            ("Ana", 8.0m, 8.0m),
            ("Luis", 8.0m, 8.0m));
        _bd.Condiciones.Registrar(_ciclo, cupo: 1, presupuesto: 5000m);

        (await _coordinador.PostAsync($"{Base}/ranking/consolidacion", null)).EnsureSuccessStatusCode();
        var emEmpate = await _coordinador.PostAsJsonAsync($"{Base}/ranking/emision",
            new { vigenciaListaDeEspera = DateOnly.FromDateTime(DateTime.UtcNow.AddDays(30)) });
        emEmpate.StatusCode.Should().Be(HttpStatusCode.UnprocessableEntity);
        (await Problema(emEmpate)).Title.Should().Be(RankingErrors.CodigoEmpatesEnLineaDeCorte);

        // Recalcular sin cupo (FA-5) -> corte en 0 con alerta, sí se puede emitir
        _bd.Condiciones.Registrar(_ciclo, cupo: 0, presupuesto: 5000m);
        var fa5 = (await (await _coordinador.PostAsync($"{Base}/ranking/consolidacion", null))
            .Content.ReadFromJsonAsync<RankingDto>())!;
        fa5.LineaDeCorte.UltimaPosicionDentro.Should().Be(0);
        fa5.Alerta.Should().Contain("Sin cupo o presupuesto disponible");
        fa5.PuedeEmitirse.Should().BeTrue();
    }

    [Fact]
    public async Task Autorizacion_OtroPrograma_MiembroDelComite_Sin2FA_YSinToken_NoAcceden()
    {
        var otroCoord = _api.ComoCoordinador(ProgramaId.Nuevo());
        var sin2fa = _api.ConToken(ApiDePrueba.Token(UsuarioId.Nuevo(), ["Coordinador"], [_programa], conSegundoFactor: false));

        (await otroCoord.PostAsync($"{Base}/ranking/consolidacion", null)).StatusCode.Should().Be(HttpStatusCode.Forbidden);
        (await _comoAna.PostAsync($"{Base}/ranking/consolidacion", null)).StatusCode.Should().Be(HttpStatusCode.Forbidden);
        (await sin2fa.PostAsync($"{Base}/ranking/consolidacion", null)).StatusCode.Should().Be(HttpStatusCode.Forbidden);
        (await _api.CreateClient().GetAsync($"{Base}/ranking")).StatusCode.Should().Be(HttpStatusCode.Unauthorized);
    }
}
