using System.Net;
using System.Net.Http.Json;
using Ascenso.Evaluacion.Application.Asignaciones;
using Ascenso.Evaluacion.Application.Abstracciones;
using Ascenso.Evaluacion.Application.MisEvaluaciones;
using Ascenso.Evaluacion.Application.Rankings;
using Ascenso.Evaluacion.Application.Rankings.Discrepancias;
using Ascenso.Evaluacion.Domain.Ciclos;
using Ascenso.Evaluacion.Domain.Comites;
using Ascenso.Evaluacion.Domain.Comun;
using Ascenso.Evaluacion.Domain.Evaluaciones;
using Ascenso.Evaluacion.Domain.Rankings;
using Ascenso.Evaluacion.Infrastructure.Persistencia;
using Ascenso.Evaluacion.Integration.Tests.Apoyo;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using NSubstitute;

namespace Ascenso.Evaluacion.Integration.Tests.Api;

/// <summary>
/// HU-22 de punta a punta por HTTP: consulta de la discrepancia y las dos formas de resolución del Coordinador
/// (paso 1, CA-22.2, CA-22.3, FA-1, FA-3, RD-93), con autorización, 2FA y alcance.
/// </summary>
[Collection(ColeccionBaseDeDatos.Nombre)]
public sealed class DiscrepanciaApiTests : IDisposable
{
    private const string MisEvaluaciones = "/api/evaluacion/mis-evaluaciones";
    private static readonly DateTimeOffset Apertura = new(2026, 11, 12, 8, 0, 0, TimeSpan.Zero);

    private readonly BaseDeDatosFixture _bd;
    private readonly ApiDePrueba _api;
    private readonly ProgramaId _programa = ProgramaId.Nuevo();
    private readonly CicloId _ciclo;
    private readonly UsuarioId _coordinadorId = UsuarioId.Nuevo();
    private readonly HttpClient _coordinador;
    private readonly MiembroCandidato _ana;
    private readonly MiembroCandidato _luis;
    private readonly MiembroCandidato _marta;
    private readonly PostulacionEnEvaluacion _maria;
    private PostulacionId _pedro;
    private Guid _criterio;

    public DiscrepanciaApiTests(BaseDeDatosFixture bd)
    {
        _bd = bd;
        _api = new ApiDePrueba(bd);
        _ciclo = bd.Ciclo(_programa, Apertura);
        _coordinador = _api.ConToken(ApiDePrueba.Token(_coordinadorId, ["Coordinador"], [_programa]));
        _ana = bd.Candidato("Ana Pérez", TipoDeMiembro.Interno);
        _luis = bd.Candidato("Luis Gómez", TipoDeMiembro.Externo);
        _marta = bd.Candidato("Marta Ruiz", TipoDeMiembro.Interno);
        _maria = bd.Postulaciones.Registrar(_ciclo, _programa, nombre: "María Rodríguez");
    }

    public void Dispose() => _api.Dispose();

    private string Base => $"/api/evaluacion/programas/{_programa.Valor}/ciclos/{_ciclo.Valor}";

    private string RutaDiscrepancia(string postulacion) => $"{Base}/ranking/postulaciones/{postulacion}/discrepancia";
    private string Adicionales(string postulacion) => $"{Base}/ranking/postulaciones/{postulacion}/evaluaciones-adicionales";
    private string Confirmacion(string postulacion) => $"{Base}/ranking/postulaciones/{postulacion}/confirmacion-puntaje";

    private async Task<List<PostulacionId>> Preparar(bool martaEnMaria = false)
    {
        (await _coordinador.PostAsJsonAsync($"/api/evaluacion/programas/{_programa.Valor}/comite/miembros",
            new { usuarioIds = new[] { _ana.UsuarioId.Valor, _luis.UsuarioId.Valor, _marta.UsuarioId.Valor } }))
            .EnsureSuccessStatusCode();
        (await _coordinador.PutAsJsonAsync($"{Base}/rubrica", new
        {
            criterios = new[] { new { nombre = "Mérito", descripcion = "Promedio", peso = 100m, minimo = 0m, maximo = 10m } },
            umbralDeDiscrepancia = 20m,
            puntajeMinimoDeAprobacion = (decimal?)null
        })).EnsureSuccessStatusCode();

        var ids = new List<PostulacionId>();
        var nuestra = martaEnMaria
            ? new[] { (_ana, 8.5m), (_luis, 6.0m), (_marta, 7.0m) }
            : new[] { (_ana, 8.5m), (_luis, 6.0m) };
        var pedro = _bd.Postulaciones.Registrar(_ciclo, _programa, nombre: "Pedro Díaz");
        _pedro = pedro.PostulacionId;

        for (var i = 0; i < 2; i++)
        {
            var postulacion = i == 0 ? _maria : pedro;
            var notas = i == 0 ? nuestra : new[] { (_ana, 8.0m), (_luis, 7.0m) };
            ids.Add(postulacion.PostulacionId);

            var asignacion = await _coordinador.PostAsJsonAsync($"{Base}/asignaciones", new
            {
                fechaLimiteDeRevision = i == 0 ? DateTimeOffset.UtcNow.AddDays(15) : (DateTimeOffset?)null,
                asignaciones = new[]
                {
                    new
                    {
                        postulacionId = postulacion.PostulacionId.Valor,
                        evaluadorIds = notas.Select(n => n.Item1.UsuarioId.Valor).ToArray()
                    }
                }
            });
            asignacion.EnsureSuccessStatusCode();
            var asignadas = (await asignacion.Content.ReadFromJsonAsync<AsignacionRealizadaDto>())!;

            foreach (var (evaluador, nota) in notas)
            {
                var cliente = _api.ConToken(ApiDePrueba.Token(evaluador.UsuarioId, ["MiembroDelComite"], Array.Empty<ProgramaId>()));
                var evaluacionId = asignadas.Evaluaciones.Single(e => e.EvaluadorId == evaluador.UsuarioId.Valor).EvaluacionId;
                (await cliente.PostAsync($"{MisEvaluaciones}/{evaluacionId}/declaracion-sin-conflicto", null))
                    .EnsureSuccessStatusCode();

                if (_criterio == Guid.Empty)
                    _criterio = (await cliente.GetFromJsonAsync<ExpedienteParaEvaluarDto>(
                        $"{MisEvaluaciones}/{evaluacionId}/expediente"))!.Rubrica!.Criterios[0].CriterioId;

                (await cliente.PostAsJsonAsync($"{MisEvaluaciones}/{evaluacionId}/envio",
                    new { notas = new[] { new { criterioId = _criterio, puntuacion = nota, comentario = "Ok" } } }))
                    .EnsureSuccessStatusCode();
            }
        }

        (await _coordinador.PostAsync($"{Base}/revision/cierre", null)).EnsureSuccessStatusCode();
        _bd.Condiciones.Registrar(_ciclo, cupo: 2, presupuesto: 5000m);
        (await _coordinador.PostAsync($"{Base}/ranking/consolidacion", null)).EnsureSuccessStatusCode();
        return ids;
    }

    private static async Task<ProblemDetails> Problema(HttpResponseMessage r) =>
        (await r.Content.ReadFromJsonAsync<ProblemDetails>())!;

    private async Task<HttpResponseMessage> Pedir(string postulacion, Guid evaluador, DateTimeOffset fecha) =>
        await _coordinador.PostAsJsonAsync(Adicionales(postulacion), new { evaluadorId = evaluador, fechaLimite = fecha });

    // ── Paso 1 ──

    [Fact]
    public async Task Paso1_GetDiscrepancia_DevuelveEvaluacionesConsolidadoDiferenciaYUmbral()
    {
        await Preparar();

        var resp = await _coordinador.GetAsync(RutaDiscrepancia(_maria.PostulacionId.Valor.ToString()));

        resp.StatusCode.Should().Be(HttpStatusCode.OK);
        var dto = (await resp.Content.ReadFromJsonAsync<DiscrepanciaDto>())!;
        dto.NombreDelPostulante.Should().Be("María Rodríguez");
        dto.PuntajeConsolidado.Should().Be(72.50m);
        dto.Diferencia.Should().Be(25.00m);
        dto.Umbral.Should().Be(20.00m);
        dto.EnDiscrepancia.Should().BeTrue();
        dto.Evaluaciones.Should().HaveCount(2);
        dto.Evaluaciones.Select(e => e.NombreDelEvaluador).Should().BeEquivalentTo("Ana Pérez", "Luis Gómez");
        dto.MiembrosElegibles.Should().Contain(m => m.UsuarioId == _marta.UsuarioId.Valor);
        dto.Acciones.PedirEvaluacionAdicional.Should().BeTrue();
        dto.Acciones.ConfirmarPuntaje.Should().BeTrue();
    }

    [Fact]
    public async Task FA_3_SinMiembrosElegibles_OfreceConfirmarEIncorporarUnMiembro()
    {
        await Preparar(martaEnMaria: true);

        var resp = await _coordinador.GetAsync(RutaDiscrepancia(_maria.PostulacionId.Valor.ToString()));

        var dto = (await resp.Content.ReadFromJsonAsync<DiscrepanciaDto>())!;
        dto.MiembrosElegibles.Should().BeEmpty();
        dto.Acciones.PedirEvaluacionAdicional.Should().BeFalse();
        dto.Acciones.ConfirmarPuntaje.Should().BeTrue();
        dto.Acciones.IncorporarMiembro.Should().BeTrue();
    }

    // ── Solicitud de la adicional ──

    [Fact]
    public async Task SolicitudValida_CreaLaAdicionalAsignadaConSuFechaPropia()
    {
        await Preparar();
        var fecha = DateTimeOffset.UtcNow.AddDays(3);

        var resp = await Pedir(_maria.PostulacionId.Valor.ToString(), _marta.UsuarioId.Valor, fecha);

        resp.StatusCode.Should().Be(HttpStatusCode.OK);
        var dto = (await resp.Content.ReadFromJsonAsync<EvaluacionAdicionalSolicitadaDto>())!;
        dto.Estado.Should().Be("Asignada");
        dto.EvaluadorId.Should().Be(_marta.UsuarioId.Valor);
        dto.FechaLimite.Should().BeCloseTo(fecha, TimeSpan.FromSeconds(1));
    }

    [Fact]
    public async Task MiembroNoElegible_Responde422()
    {
        await Preparar();

        var resp = await Pedir(_maria.PostulacionId.Valor.ToString(), _ana.UsuarioId.Valor, DateTimeOffset.UtcNow.AddDays(3));

        resp.StatusCode.Should().Be(HttpStatusCode.UnprocessableEntity);
        (await Problema(resp)).Title.Should().Be(AsignacionErrors.CodigoEvaluadorNoDisponible);
    }

    [Fact]
    public async Task FechaNoFutura_Responde422()
    {
        await Preparar();

        var resp = await Pedir(_maria.PostulacionId.Valor.ToString(), _marta.UsuarioId.Valor, DateTimeOffset.UtcNow.AddDays(-1));

        resp.StatusCode.Should().Be(HttpStatusCode.UnprocessableEntity);
        (await Problema(resp)).Title.Should().Be(CicloErrors.FechaLimiteNoFutura.Codigo);
    }

    [Fact]
    public async Task UnaSegundaSolicitudConAdicionalVigente_Responde422()
    {
        await Preparar();
        (await Pedir(_maria.PostulacionId.Valor.ToString(), _marta.UsuarioId.Valor, DateTimeOffset.UtcNow.AddDays(3)))
            .EnsureSuccessStatusCode();

        var resp = await Pedir(_maria.PostulacionId.Valor.ToString(), _luis.UsuarioId.Valor, DateTimeOffset.UtcNow.AddDays(3));

        resp.StatusCode.Should().Be(HttpStatusCode.UnprocessableEntity);
        (await Problema(resp)).Title.Should().Be(RankingErrors.EvaluacionAdicionalVigente.Codigo);
    }

    // ── Confirmación justificada ──

    [Fact]
    public async Task CA_22_2_Confirmar_QuitaLaMarcaSinCambiarElConsolidado()
    {
        await Preparar();

        var resp = await _coordinador.PostAsJsonAsync(
            Confirmacion(_maria.PostulacionId.Valor.ToString()),
            new { justificacion = "Los comentarios explican la diferencia de criterio" });

        resp.StatusCode.Should().Be(HttpStatusCode.OK);
        var dto = (await resp.Content.ReadFromJsonAsync<DiscrepanciaResueltaDto>())!;
        dto.Forma.Should().Be(Discrepancia.FormaDecisionJustificada);
        dto.PuntajeConsolidado.Should().Be(72.50m);
        dto.Diferencia.Should().Be(25.00m);

        var get = await _coordinador.GetFromJsonAsync<DiscrepanciaDto>(RutaDiscrepancia(_maria.PostulacionId.Valor.ToString()));
        get!.EnDiscrepancia.Should().BeFalse();
        get.PuntajeConsolidado.Should().Be(72.50m);
        get.FormaDeResolucion.Should().Be(Discrepancia.FormaDecisionJustificada);
    }

    [Fact]
    public async Task CA_22_3_JustificacionSoloEspacios_NoResuelveLaMarca()
    {
        await Preparar();

        var resp = await _coordinador.PostAsJsonAsync(
            Confirmacion(_maria.PostulacionId.Valor.ToString()), new { justificacion = "   " });

        resp.StatusCode.Should().Be(HttpStatusCode.BadRequest, "la forma de la solicitud exige una justificación");
        var get = await _coordinador.GetFromJsonAsync<DiscrepanciaDto>(RutaDiscrepancia(_maria.PostulacionId.Valor.ToString()));
        get!.EnDiscrepancia.Should().BeTrue();
    }

    [Fact]
    public async Task JustificacionVacia_Responde400()
    {
        await Preparar();

        var resp = await _coordinador.PostAsJsonAsync(
            Confirmacion(_maria.PostulacionId.Valor.ToString()), new { justificacion = "" });

        resp.StatusCode.Should().Be(HttpStatusCode.BadRequest);
        (await Problema(resp)).Title.Should().StartWith("Validacion.");
    }

    [Fact]
    public async Task PosicionSinMarca_Responde422()
    {
        await Preparar();

        var resp = await _coordinador.PostAsJsonAsync(
            Confirmacion(_pedro.Valor.ToString()), new { justificacion = "Acta" });

        resp.StatusCode.Should().Be(HttpStatusCode.UnprocessableEntity);
        (await Problema(resp)).Title.Should().Be(RankingErrors.SinDiscrepanciaPendiente.Codigo);
    }

    [Fact]
    public async Task RankingEmitido_Responde422()
    {
        await Preparar();
        (await _coordinador.PostAsJsonAsync(
                Confirmacion(_maria.PostulacionId.Valor.ToString()), new { justificacion = "Acta" }))
            .EnsureSuccessStatusCode();
        var vigencia = DateOnly.FromDateTime(DateTime.UtcNow.AddDays(30));
        (await _coordinador.PostAsJsonAsync($"{Base}/ranking/emision", new { vigenciaListaDeEspera = vigencia }))
            .EnsureSuccessStatusCode();

        var resp = await Pedir(_maria.PostulacionId.Valor.ToString(), _marta.UsuarioId.Valor, DateTimeOffset.UtcNow.AddDays(3));

        resp.StatusCode.Should().Be(HttpStatusCode.UnprocessableEntity);
        (await Problema(resp)).Title.Should().Be(RankingErrors.YaEmitido.Codigo);
    }

    // ── Autorización y alcance ──

    [Fact]
    public async Task CoordinadorConConflicto_Responde403SinDatos()
    {
        await Preparar();
        var postulante = _maria.PostulanteId;
        _bd.ConflictosDelCoordinador.Obtener(_coordinadorId, postulante, Arg.Any<CancellationToken>())
            .Returns(Result.Exito(new ConflictosDelDecisor(postulante)));

        var get = await _coordinador.GetAsync(RutaDiscrepancia(_maria.PostulacionId.Valor.ToString()));
        var post = await Pedir(_maria.PostulacionId.Valor.ToString(), _marta.UsuarioId.Valor, DateTimeOffset.UtcNow.AddDays(3));

        get.StatusCode.Should().Be(HttpStatusCode.Forbidden);
        post.StatusCode.Should().Be(HttpStatusCode.Forbidden);
    }

    [Fact]
    public async Task SinToken_Responde401()
    {
        await Preparar();

        var anonimo = _api.CreateClient();

        (await anonimo.GetAsync(RutaDiscrepancia(_maria.PostulacionId.Valor.ToString())))
            .StatusCode.Should().Be(HttpStatusCode.Unauthorized);
    }

    [Fact]
    public async Task RolIncorrectoOSinSegundoFactor_Responde403()
    {
        await Preparar();
        var actor = _api.ConToken(ApiDePrueba.Token(UsuarioId.Nuevo(), ["MiembroDelComite"], [_programa]));
        var sinOtp = _api.ConToken(ApiDePrueba.Token(UsuarioId.Nuevo(), ["Coordinador"], [_programa], conSegundoFactor: false));

        (await actor.GetAsync(RutaDiscrepancia(_maria.PostulacionId.Valor.ToString())))
            .StatusCode.Should().Be(HttpStatusCode.Forbidden);
        (await sinOtp.GetAsync(RutaDiscrepancia(_maria.PostulacionId.Valor.ToString())))
            .StatusCode.Should().Be(HttpStatusCode.Forbidden);
    }

    [Fact]
    public async Task ProgramaFueraDelAlcance_Responde403()
    {
        await Preparar();
        var ajeno = _api.ConToken(ApiDePrueba.Token(UsuarioId.Nuevo(), ["Coordinador"], [ProgramaId.Nuevo()]));

        (await ajeno.GetAsync(RutaDiscrepancia(_maria.PostulacionId.Valor.ToString())))
            .StatusCode.Should().Be(HttpStatusCode.Forbidden);
    }

    [Fact]
    public async Task CicloDeOtroPrograma_Responde404()
    {
        await Preparar();
        var otroPrograma = ProgramaId.Nuevo();
        var otro = _api.ConToken(ApiDePrueba.Token(UsuarioId.Nuevo(), ["Coordinador"], [otroPrograma]));

        var resp = await otro.GetAsync(
            $"/api/evaluacion/programas/{otroPrograma.Valor}/ciclos/{_ciclo.Valor}/ranking/postulaciones/{_maria.PostulacionId.Valor}/discrepancia");

        resp.StatusCode.Should().Be(HttpStatusCode.NotFound);
    }

    // ── Carrera ──

    [Fact]
    public async Task DosSolicitudesSimultaneasConEvaluadoresDistintos_SoloUnaCreaLaAdicional()
    {
        await Preparar();
        var fecha = DateTimeOffset.UtcNow.AddDays(3);

        var respuestas = await Task.WhenAll(
            Pedir(_maria.PostulacionId.Valor.ToString(), _marta.UsuarioId.Valor, fecha),
            Pedir(_maria.PostulacionId.Valor.ToString(), _luis.UsuarioId.Valor, fecha));

        respuestas.Count(r => r.StatusCode == HttpStatusCode.OK).Should().Be(1);
        respuestas.Count(r => r.StatusCode is HttpStatusCode.Conflict or HttpStatusCode.UnprocessableEntity)
            .Should().Be(1);

        await using var alcance = _api.Services.CreateAsyncScope();
        var db = alcance.ServiceProvider.GetRequiredService<EvaluacionDbContext>();
        (await db.Evaluaciones.AsNoTracking().CountAsync(e =>
            e.PostulacionId == _maria.PostulacionId && e.EsAdicional)).Should().Be(1);
    }

    [Fact]
    public async Task SolicitudFrenteAConfirmacion_SoloUnaViaTieneEfecto()
    {
        await Preparar();
        var post = _maria.PostulacionId.Valor.ToString();

        var respuestas = await Task.WhenAll(
            Pedir(post, _marta.UsuarioId.Valor, DateTimeOffset.UtcNow.AddDays(2)),
            _coordinador.PostAsJsonAsync(Confirmacion(post), new { justificacion = "Acta" }));

        respuestas.Count(r => r.StatusCode == HttpStatusCode.OK).Should().Be(1);

        await using var alcance = _api.Services.CreateAsyncScope();
        var db = alcance.ServiceProvider.GetRequiredService<EvaluacionDbContext>();
        var hayAdicional = await db.Evaluaciones.AsNoTracking()
            .AnyAsync(e => e.PostulacionId == _maria.PostulacionId && e.EsAdicional);
        var get = await _coordinador.GetFromJsonAsync<DiscrepanciaDto>(RutaDiscrepancia(post));

        (hayAdicional).Should().Be(get!.EnDiscrepancia,
            "o se crea la adicional y la marca sigue, o se confirma y no hay adicional");
    }
}
