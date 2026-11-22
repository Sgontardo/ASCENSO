using System.Net;
using System.Net.Http.Json;
using Ascenso.Evaluacion.Application.Asignaciones;
using Ascenso.Evaluacion.Application.MisEvaluaciones;
using Ascenso.Evaluacion.Application.Revision;
using Ascenso.Evaluacion.Application.Revision.Vencimiento;
using Ascenso.Evaluacion.Domain.Ciclos;
using Ascenso.Evaluacion.Domain.Comites;
using Ascenso.Evaluacion.Domain.Comun;
using Ascenso.Evaluacion.Domain.Evaluaciones;
using Ascenso.Evaluacion.Infrastructure.Contexto;
using Ascenso.Evaluacion.Infrastructure.Persistencia;
using Ascenso.Evaluacion.Integration.Tests.Apoyo;
using MediatR;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace Ascenso.Evaluacion.Integration.Tests.Api;

/// <summary>
/// HU-19 de punta a punta por HTTP: avance, cierre, bloqueos, visibilidad cruzada, alerta de vencimiento,
/// concurrencia paralela y autorización (CA-19.1 a CA-19.6, FA-1 a FA-3, RD-71 a RD-79).
/// </summary>
[Collection(ColeccionBaseDeDatos.Nombre)]
public sealed class CierreDeRevisionApiTests : IDisposable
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

    public CierreDeRevisionApiTests(BaseDeDatosFixture bd)
    {
        _bd = bd;
        _api = new ApiDePrueba(bd);
        _ciclo = bd.Ciclo(_programa, Apertura);
        _coordinador = _api.ComoCoordinador(_programa);
        _ana = bd.Candidato("Ana Pérez", TipoDeMiembro.Interno);
        _luis = bd.Candidato("Luis Gómez", TipoDeMiembro.Externo);
        _carla = bd.Candidato("Carla Ruiz", TipoDeMiembro.Interno);
        _comoAna = ComoEvaluador(_ana);
        _comoLuis = ComoEvaluador(_luis);
        _comoCarla = ComoEvaluador(_carla);
    }

    public void Dispose() => _api.Dispose();

    private string Base => $"/api/evaluacion/programas/{_programa.Valor}/ciclos/{_ciclo.Valor}";

    private HttpClient ComoEvaluador(MiembroCandidato miembro, bool conSegundoFactor = true) =>
        _api.ConToken(ApiDePrueba.Token(miembro.UsuarioId, ["MiembroDelComite"], Array.Empty<ProgramaId>(), conSegundoFactor));

    private sealed record Preparado(PostulacionId Postulacion, Guid DeAna, Guid DeLuis, Guid Criterio);

    private async Task<Preparado> Preparar(bool enviarAna = false, bool enviarLuis = false)
    {
        (await _coordinador.PostAsJsonAsync($"/api/evaluacion/programas/{_programa.Valor}/comite/miembros",
            new { usuarioIds = new[] { _ana, _luis, _carla }.Select(m => m.UsuarioId.Valor) })).EnsureSuccessStatusCode();
        (await _coordinador.PutAsJsonAsync($"{Base}/rubrica", new
        {
            criterios = new[]
            {
                new { nombre = "Mérito académico", descripcion = "Promedio", peso = 100m, minimo = 0m, maximo = 10m }
            },
            umbralDeDiscrepancia = 20m
        })).EnsureSuccessStatusCode();

        var postulacion = _bd.Postulaciones.Registrar(_ciclo, _programa, nombre: "María López");
        var respAsig = await _coordinador.PostAsJsonAsync($"{Base}/asignaciones", new
        {
            fechaLimiteDeRevision = DateTimeOffset.UtcNow.AddDays(15),
            asignaciones = new[]
            {
                new { postulacionId = postulacion.PostulacionId.Valor, evaluadorIds = new[] { _ana.UsuarioId.Valor, _luis.UsuarioId.Valor } }
            }
        });
        respAsig.EnsureSuccessStatusCode();
        var asig = (await respAsig.Content.ReadFromJsonAsync<AsignacionRealizadaDto>())!;
        var deAna = asig.Evaluaciones.Single(e => e.EvaluadorId == _ana.UsuarioId.Valor).EvaluacionId;
        var deLuis = asig.Evaluaciones.Single(e => e.EvaluadorId == _luis.UsuarioId.Valor).EvaluacionId;

        (await _comoAna.PostAsync($"{MisEvaluaciones}/{deAna}/declaracion-sin-conflicto", null)).EnsureSuccessStatusCode();
        (await _comoLuis.PostAsync($"{MisEvaluaciones}/{deLuis}/declaracion-sin-conflicto", null)).EnsureSuccessStatusCode();
        var criterio = (await _comoAna.GetFromJsonAsync<ExpedienteParaEvaluarDto>($"{MisEvaluaciones}/{deAna}/expediente"))!
            .Rubrica!.Criterios[0].CriterioId;

        if (enviarAna)
            await Enviar(_comoAna, deAna, criterio, 8m, "Comentario de Ana");
        if (enviarLuis)
            await Enviar(_comoLuis, deLuis, criterio, 9m, "Comentario de Luis");

        return new Preparado(postulacion.PostulacionId, deAna, deLuis, criterio);
    }

    private static async Task Enviar(HttpClient cliente, Guid evalId, Guid criterio, decimal puntuacion, string comentario)
    {
        var resp = await cliente.PostAsJsonAsync($"{MisEvaluaciones}/{evalId}/envio", new
        {
            notas = new[] { new { criterioId = criterio, puntuacion, comentario } }
        });
        resp.EnsureSuccessStatusCode();
    }

    private static async Task<ProblemDetails> Problema(HttpResponseMessage respuesta) =>
        (await respuesta.Content.ReadFromJsonAsync<ProblemDetails>())!;

    // ── 5.1 Flujos principales, bloqueos, visibilidad y alerta ──

    [Fact]
    public async Task CA_19_6_AvanceAbierto_SinPuntajesNiComentarios()
    {
        var p = await Preparar(enviarAna: true, enviarLuis: false);
        (await _comoLuis.PutAsJsonAsync($"{MisEvaluaciones}/{p.DeLuis}/borrador", new
        {
            notas = new[] { new { criterioId = p.Criterio, puntuacion = 7m, comentario = "Borrador secreto" } }
        })).EnsureSuccessStatusCode();

        var texto = await _coordinador.GetStringAsync($"{Base}/revision");
        texto.Should().NotContain("Comentario de Ana").And.NotContain("Borrador secreto").And.NotContain(":80");

        var avance = (await _coordinador.GetFromJsonAsync<AvanceDeRevisionDto>($"{Base}/revision"))!;
        avance.RevisionCerrada.Should().BeFalse();
        avance.Pendientes.Should().Be(1);
        avance.PuedeCerrarse.Should().BeFalse();
        var item = avance.Postulaciones.Should().ContainSingle().Subject;
        item.Enviadas.Should().Be(1);
        item.EnBorrador.Should().Be(1);
        item.EvaluadoresPendientes.Should().Equal("Luis Gómez");
        item.Evaluaciones.Should().BeNull();
    }

    [Fact]
    public async Task CA_19_2_FA_1_Pendientes_Responde422ConCantidadPostulacionYEvaluador()
    {
        await Preparar(enviarAna: true, enviarLuis: false);

        var resp = await _coordinador.PostAsync($"{Base}/revision/cierre", null);

        resp.StatusCode.Should().Be(HttpStatusCode.UnprocessableEntity);
        var prob = await Problema(resp);
        prob.Title.Should().Be(CicloErrors.CodigoEvaluacionesPendientes);
        prob.Detail.Should().Contain("Existen 1 evaluaciones pendientes de envío")
            .And.Contain("María López")
            .And.Contain("Luis Gómez");
    }

    [Fact]
    public async Task FA_2_BajoMinimoTrasAnulacion_Responde422YAvanceMuestraRequiereReasignacion()
    {
        var p = await Preparar(enviarAna: true, enviarLuis: false);
        (await _comoLuis.PostAsJsonAsync($"{MisEvaluaciones}/{p.DeLuis}/declaracion-de-conflicto", new
        {
            causa = "Parentesco", explicacion = "Familiar cercano"
        })).EnsureSuccessStatusCode();

        var cierre = await _coordinador.PostAsync($"{Base}/revision/cierre", null);
        cierre.StatusCode.Should().Be(HttpStatusCode.UnprocessableEntity);
        (await Problema(cierre)).Detail.Should().Contain("Requiere reasignación");

        var avance = (await _coordinador.GetFromJsonAsync<AvanceDeRevisionDto>($"{Base}/revision"))!;
        avance.Postulaciones.Single().RequiereReasignacion.Should().BeTrue();
    }

    [Fact]
    public async Task RD_73_PostulacionSinEvaluaciones_Responde422YAvanceMuestraSinEvaluaciones()
    {
        await Preparar(enviarAna: true, enviarLuis: true);
        var sinEval = _bd.Postulaciones.Registrar(_ciclo, _programa, nombre: "Sofía Ruiz");

        var cierre = await _coordinador.PostAsync($"{Base}/revision/cierre", null);
        cierre.StatusCode.Should().Be(HttpStatusCode.UnprocessableEntity);
        (await Problema(cierre)).Detail.Should().Contain("Sofía Ruiz").And.Contain("Sin evaluaciones asignadas");

        var avance = (await _coordinador.GetFromJsonAsync<AvanceDeRevisionDto>($"{Base}/revision"))!;
        avance.Postulaciones.Single(x => x.PostulacionId == sinEval.PostulacionId.Valor).SinEvaluaciones.Should().BeTrue();
    }

    [Fact]
    public async Task CA_19_1_RD_74_CA_19_5_CA_19_3_CA_19_4_RD_76_FlujoCompletoDelCierre()
    {
        var p = await Preparar(enviarAna: true, enviarLuis: true);

        // Antes del cierre: puntuaciones cruzadas rechazadas con 422
        var antes = await _comoAna.GetAsync($"{MisEvaluaciones}/{p.DeAna}/puntuaciones-del-comite");
        antes.StatusCode.Should().Be(HttpStatusCode.UnprocessableEntity);
        (await Problema(antes)).Title.Should().Be(EvaluacionErrors.RevisionAbierta.Codigo);

        // CA-19.1: cierre válido -> 200
        var cierre = await _coordinador.PostAsync($"{Base}/revision/cierre", null);
        cierre.StatusCode.Should().Be(HttpStatusCode.OK);
        var cerrado = (await cierre.Content.ReadFromJsonAsync<PeriodoCerradoDto>())!;
        cerrado.EvaluadoresNotificados.Should().Be(2);

        // RD-74: cerrar dos veces -> 422
        var segundoCierre = await _coordinador.PostAsync($"{Base}/revision/cierre", null);
        segundoCierre.StatusCode.Should().Be(HttpStatusCode.UnprocessableEntity);
        (await Problema(segundoCierre)).Title.Should().Be(CicloErrors.PeriodoDeRevisionCerrado.Codigo);

        // CA-19.5: envío y asignación tras el cierre -> 422
        var nuevaPost = _bd.Postulaciones.Registrar(_ciclo, _programa, nombre: "Otro");
        var nuevaAsig = await _coordinador.PostAsJsonAsync($"{Base}/asignaciones", new
        {
            asignaciones = new[] { new { postulacionId = nuevaPost.PostulacionId.Valor, evaluadorIds = new[] { _ana.UsuarioId.Valor, _luis.UsuarioId.Valor } } }
        });
        nuevaAsig.StatusCode.Should().Be(HttpStatusCode.UnprocessableEntity);

        var nuevoEnvio = await _comoAna.PostAsJsonAsync($"{MisEvaluaciones}/{p.DeAna}/envio", new
        {
            notas = new[] { new { criterioId = p.Criterio, puntuacion = 5m, comentario = "Tarde" } }
        });
        nuevoEnvio.StatusCode.Should().Be(HttpStatusCode.UnprocessableEntity);

        // CA-19.3: visibilidad cruzada con nombres y EsPropia
        var cruzadas = (await _comoAna.GetFromJsonAsync<PuntuacionesDelComiteDto>(
            $"{MisEvaluaciones}/{p.DeAna}/puntuaciones-del-comite"))!;
        cruzadas.Evaluaciones.Should().HaveCount(2);
        cruzadas.Evaluaciones.Should().ContainSingle(e => e.Evaluador == "Ana Pérez" && e.EsPropia && e.Puntaje == 80m);
        cruzadas.Evaluaciones.Should().ContainSingle(e => e.Evaluador == "Luis Gómez" && !e.EsPropia && e.Puntaje == 90m);

        // CA-19.4: evaluación ajena -> 404
        (await _comoCarla.GetAsync($"{MisEvaluaciones}/{p.DeAna}/puntuaciones-del-comite")).StatusCode
            .Should().Be(HttpStatusCode.NotFound);

        // RD-76: avance cerrado muestra puntajes al Coordinador
        var avanceCerrado = (await _coordinador.GetFromJsonAsync<AvanceDeRevisionDto>($"{Base}/revision"))!;
        avanceCerrado.RevisionCerrada.Should().BeTrue();
        var item = avanceCerrado.Postulaciones.Single(x => x.PostulacionId == p.Postulacion.Valor);
        item.Evaluaciones.Should().HaveCount(2);
        item.Evaluaciones!.Should().Contain(e => e.Evaluador == "Luis Gómez" && e.Puntaje == 90m);
    }

    [Fact]
    public async Task CA_19_4_PropiaAnulada_Responde403()
    {
        var p = await Preparar(enviarAna: true, enviarLuis: false);
        // Luis declara conflicto -> Anulada; reasignamos a Carla y Carla envía -> cerramos
        (await _comoLuis.PostAsJsonAsync($"{MisEvaluaciones}/{p.DeLuis}/declaracion-de-conflicto", new
        {
            causa = "Parentesco", explicacion = "Familiar"
        })).EnsureSuccessStatusCode();

        var reasigResp = await _coordinador.PostAsJsonAsync($"{Base}/asignaciones", new
        {
            asignaciones = new[] { new { postulacionId = p.Postulacion.Valor, evaluadorIds = new[] { _carla.UsuarioId.Valor } } }
        });
        reasigResp.EnsureSuccessStatusCode();
        var deCarla = (await reasigResp.Content.ReadFromJsonAsync<AsignacionRealizadaDto>())!.Evaluaciones.Single().EvaluacionId;
        (await _comoCarla.PostAsync($"{MisEvaluaciones}/{deCarla}/declaracion-sin-conflicto", null)).EnsureSuccessStatusCode();
        await Enviar(_comoCarla, deCarla, p.Criterio, 7m, "Ok");

        (await _coordinador.PostAsync($"{Base}/revision/cierre", null)).EnsureSuccessStatusCode();

        var respLuis = await _comoLuis.GetAsync($"{MisEvaluaciones}/{p.DeLuis}/puntuaciones-del-comite");
        respLuis.StatusCode.Should().Be(HttpStatusCode.Forbidden);
        (await Problema(respLuis)).Title.Should().Be(EvaluacionErrors.PuntuacionesAccesoDenegado.Codigo);
    }

    [Fact]
    public async Task FA_3_ComandoDeAlerta_RegistraFechaLimiteDeRevisionVencida()
    {
        await Preparar(enviarAna: true, enviarLuis: false);
        await using (var alcance = _api.Services.CreateAsyncScope())
        {
            var db = alcance.ServiceProvider.GetRequiredService<EvaluacionDbContext>();
            await db.Database.ExecuteSqlInterpolatedAsync(
                $"UPDATE evaluacion.ciclo_de_evaluacion SET fecha_limite_revision = {DateTimeOffset.UtcNow.AddHours(-1)} WHERE ciclo_id = {_ciclo.Valor}");
        }

        await using (var alcance = _api.Services.CreateAsyncScope())
        {
            alcance.ServiceProvider.GetRequiredService<ContextoDeEjecucion>().EstablecerSistema("test-fa3");
            var res = await alcance.ServiceProvider.GetRequiredService<ISender>().Send(new AlertarRevisionesVencidas());
            res.EsExito.Should().BeTrue();
            res.Valor.Should().BeGreaterThanOrEqualTo(1);
        }

        await using (var alcance = _api.Services.CreateAsyncScope())
        {
            var db = alcance.ServiceProvider.GetRequiredService<EvaluacionDbContext>();
            (await db.Bitacora.AsNoTracking()
                .AnyAsync(b => b.ProgramaId == _programa.Valor && b.Evento == nameof(FechaLimiteDeRevisionVencida)))
                .Should().BeTrue();
        }
    }

    // ── 5.2 Concurrencia y autorización ──

    [Fact]
    public async Task RD_77_CierreYEnvioEnParalelo_NuncaQuedaCerradoConPendientes()
    {
        var p = await Preparar(enviarAna: true, enviarLuis: false);

        var tareaEnvio = _comoLuis.PostAsJsonAsync($"{MisEvaluaciones}/{p.DeLuis}/envio", new
        {
            notas = new[] { new { criterioId = p.Criterio, puntuacion = 9m, comentario = "Paralelo" } }
        });
        var tareaCierre = _coordinador.PostAsync($"{Base}/revision/cierre", null);

        var respuestas = await Task.WhenAll(tareaEnvio, tareaCierre);
        var respEnvio = respuestas[0];
        var respCierre = respuestas[1];

        var avanceFinal = (await _coordinador.GetFromJsonAsync<AvanceDeRevisionDto>($"{Base}/revision"))!;
        if (avanceFinal.RevisionCerrada)
        {
            avanceFinal.Pendientes.Should().Be(0);
            respEnvio.StatusCode.Should().Be(HttpStatusCode.OK);
            respCierre.StatusCode.Should().Be(HttpStatusCode.OK);
        }
        else
        {
            respCierre.StatusCode.Should().Be(HttpStatusCode.UnprocessableEntity);
        }
    }

    [Fact]
    public async Task Autorizacion_OtroPrograma_MiembroDelComite_Sin2FA_YSinToken_NoAcceden()
    {
        await Preparar(enviarAna: true, enviarLuis: true);

        var otroCoordinador = _api.ComoCoordinador(ProgramaId.Nuevo());
        var sin2fa = _api.ConToken(ApiDePrueba.Token(UsuarioId.Nuevo(), ["Coordinador"], [_programa], conSegundoFactor: false));

        (await otroCoordinador.PostAsync($"{Base}/revision/cierre", null)).StatusCode.Should().Be(HttpStatusCode.Forbidden);
        (await _comoAna.GetAsync($"{Base}/revision")).StatusCode.Should().Be(HttpStatusCode.Forbidden);
        (await sin2fa.GetAsync($"{Base}/revision")).StatusCode.Should().Be(HttpStatusCode.Forbidden);
        (await _api.CreateClient().GetAsync($"{Base}/revision")).StatusCode.Should().Be(HttpStatusCode.Unauthorized);
    }
}
