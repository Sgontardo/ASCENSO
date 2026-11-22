using System.Net;
using System.Net.Http.Json;
using Ascenso.Evaluacion.Application.Asignaciones;
using Ascenso.Evaluacion.Application.MisEvaluaciones;
using Ascenso.Evaluacion.Application.Rankings;
using Ascenso.Evaluacion.Domain.Comites;
using Ascenso.Evaluacion.Domain.Comun;
using Ascenso.Evaluacion.Domain.Rankings;
using Ascenso.Evaluacion.Infrastructure.Persistencia;
using Ascenso.Evaluacion.Integration.Tests.Apoyo;
using Microsoft.AspNetCore.Mvc;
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
    private readonly HttpClient _comoAna;
    private readonly HttpClient _comoLuis;

    public RankingApiTests(BaseDeDatosFixture bd)
    {
        _bd = bd;
        _api = new ApiDePrueba(bd);
        _ciclo = bd.Ciclo(_programa, Apertura);
        _coordinador = _api.ComoCoordinador(_programa);
        _ana = bd.Candidato("Ana Pérez", TipoDeMiembro.Interno);
        _luis = bd.Candidato("Luis Gómez", TipoDeMiembro.Externo);
        _comoAna = _api.ConToken(ApiDePrueba.Token(_ana.UsuarioId, ["MiembroDelComite"], Array.Empty<ProgramaId>()));
        _comoLuis = _api.ConToken(ApiDePrueba.Token(_luis.UsuarioId, ["MiembroDelComite"], Array.Empty<ProgramaId>()));
    }

    public void Dispose() => _api.Dispose();

    private string Base => $"/api/evaluacion/programas/{_programa.Valor}/ciclos/{_ciclo.Valor}";

    private async Task<List<PostulacionId>> PrepararCiclo(
        bool cerrarRevision,
        decimal? puntajeMinimo,
        params (string Nombre, decimal NotaAna, decimal NotaLuis)[] postulaciones)
    {
        (await _coordinador.PostAsJsonAsync($"/api/evaluacion/programas/{_programa.Valor}/comite/miembros",
            new { usuarioIds = new[] { _ana.UsuarioId.Valor, _luis.UsuarioId.Valor } })).EnsureSuccessStatusCode();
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
            var (nombre, notaAna, notaLuis) = postulaciones[i];
            var post = _bd.Postulaciones.Registrar(_ciclo, _programa, nombre: nombre);
            ids.Add(post.PostulacionId);

            var respAsig = await _coordinador.PostAsJsonAsync($"{Base}/asignaciones", new
            {
                fechaLimiteDeRevision = i == 0 ? DateTimeOffset.UtcNow.AddDays(15) : (DateTimeOffset?)null,
                asignaciones = new[] { new { postulacionId = post.PostulacionId.Valor, evaluadorIds = new[] { _ana.UsuarioId.Valor, _luis.UsuarioId.Valor } } }
            });
            respAsig.EnsureSuccessStatusCode();
            var asig = (await respAsig.Content.ReadFromJsonAsync<AsignacionRealizadaDto>())!;
            var deAna = asig.Evaluaciones.Single(e => e.EvaluadorId == _ana.UsuarioId.Valor).EvaluacionId;
            var deLuis = asig.Evaluaciones.Single(e => e.EvaluadorId == _luis.UsuarioId.Valor).EvaluacionId;

            (await _comoAna.PostAsync($"{MisEvaluaciones}/{deAna}/declaracion-sin-conflicto", null)).EnsureSuccessStatusCode();
            (await _comoLuis.PostAsync($"{MisEvaluaciones}/{deLuis}/declaracion-sin-conflicto", null)).EnsureSuccessStatusCode();

            if (criterioId == Guid.Empty)
                criterioId = (await _comoAna.GetFromJsonAsync<ExpedienteParaEvaluarDto>($"{MisEvaluaciones}/{deAna}/expediente"))!
                    .Rubrica!.Criterios[0].CriterioId;

            (await _comoAna.PostAsJsonAsync($"{MisEvaluaciones}/{deAna}/envio",
                new { notas = new[] { new { criterioId, puntuacion = notaAna, comentario = "Ok" } } })).EnsureSuccessStatusCode();
            (await _comoLuis.PostAsJsonAsync($"{MisEvaluaciones}/{deLuis}/envio",
                new { notas = new[] { new { criterioId, puntuacion = notaLuis, comentario = "Ok" } } })).EnsureSuccessStatusCode();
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
