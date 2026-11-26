using System.Net;
using System.Net.Http.Json;
using Ascenso.Evaluacion.Application.Asignaciones;
using Ascenso.Evaluacion.Application.Abstracciones;
using Ascenso.Evaluacion.Application.MisEvaluaciones;
using Ascenso.Evaluacion.Application.Rankings.Discrepancias;
using Ascenso.Evaluacion.Domain.Ciclos;
using Ascenso.Evaluacion.Domain.Comites;
using Ascenso.Evaluacion.Domain.Comun;
using Ascenso.Evaluacion.Domain.Evaluaciones;
using Ascenso.Evaluacion.Infrastructure.Persistencia;
using Ascenso.Evaluacion.Integration.Tests.Apoyo;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace Ascenso.Evaluacion.Integration.Tests.Api;

/// <summary>
/// HU-22 de punta a punta por HTTP con el miembro del comité: la excepción de la adicional con revisión Cerrada
/// (RD-91), su fecha propia en la bandeja, la ceguera CA-22.5 y la inmutabilidad de las Enviadas CA-22.4.
/// </summary>
[Collection(ColeccionBaseDeDatos.Nombre)]
public sealed class EvaluacionAdicionalApiTests : IDisposable
{
    private const string MisEvaluaciones = "/api/evaluacion/mis-evaluaciones";
    private static readonly DateTimeOffset Apertura = new(2026, 11, 13, 8, 0, 0, TimeSpan.Zero);

    private readonly BaseDeDatosFixture _bd;
    private readonly ApiDePrueba _api;
    private readonly ProgramaId _programa = ProgramaId.Nuevo();
    private readonly CicloId _ciclo;
    private readonly HttpClient _coordinador;
    private readonly MiembroCandidato _ana;
    private readonly MiembroCandidato _luis;
    private readonly MiembroCandidato _marta;
    private readonly HttpClient _comoMarta;
    private readonly PostulacionEnEvaluacion _maria;
    private Guid _criterio;
    private EvaluacionAdicionalSolicitadaDto _adicional = null!;

    public EvaluacionAdicionalApiTests(BaseDeDatosFixture bd)
    {
        _bd = bd;
        _api = new ApiDePrueba(bd);
        _ciclo = bd.Ciclo(_programa, Apertura);
        _coordinador = _api.ConToken(ApiDePrueba.Token(UsuarioId.Nuevo(), ["Coordinador"], [_programa]));
        _ana = bd.Candidato("Ana Pérez", TipoDeMiembro.Interno);
        _luis = bd.Candidato("Luis Gómez", TipoDeMiembro.Externo);
        _marta = bd.Candidato("Marta Ruiz", TipoDeMiembro.Interno);
        _comoMarta = _api.ConToken(ApiDePrueba.Token(_marta.UsuarioId, ["MiembroDelComite"], Array.Empty<ProgramaId>()));
        _maria = bd.Postulaciones.Registrar(_ciclo, _programa, nombre: "María Rodríguez");
    }

    public void Dispose() => _api.Dispose();

    private string Base => $"/api/evaluacion/programas/{_programa.Valor}/ciclos/{_ciclo.Valor}";

    private static async Task<ProblemDetails> Problema(HttpResponseMessage r) =>
        (await r.Content.ReadFromJsonAsync<ProblemDetails>())!;

    private async Task PrepararConAdicional(DateTimeOffset? fechaLimite = null)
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

        var evaluadores = new[] { (_ana, 8.5m), (_luis, 6.0m) };
        var asignacion = await _coordinador.PostAsJsonAsync($"{Base}/asignaciones", new
        {
            fechaLimiteDeRevision = DateTimeOffset.UtcNow.AddDays(15),
            asignaciones = new[]
            {
                new
                {
                    postulacionId = _maria.PostulacionId.Valor,
                    evaluadorIds = evaluadores.Select(e => e.Item1.UsuarioId.Valor).ToArray()
                }
            }
        });
        asignacion.EnsureSuccessStatusCode();
        var asignadas = (await asignacion.Content.ReadFromJsonAsync<AsignacionRealizadaDto>())!;

        foreach (var (evaluador, nota) in evaluadores)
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

        (await _coordinador.PostAsync($"{Base}/revision/cierre", null)).EnsureSuccessStatusCode();
        _bd.Condiciones.Registrar(_ciclo, cupo: 2, presupuesto: 5000m);
        (await _coordinador.PostAsync($"{Base}/ranking/consolidacion", null)).EnsureSuccessStatusCode();

        var resp = await _coordinador.PostAsJsonAsync(
            $"{Base}/ranking/postulaciones/{_maria.PostulacionId.Valor}/evaluaciones-adicionales",
            new { evaluadorId = _marta.UsuarioId.Valor, fechaLimite = fechaLimite ?? DateTimeOffset.UtcNow.AddDays(5) });
        resp.EnsureSuccessStatusCode();
        _adicional = (await resp.Content.ReadFromJsonAsync<EvaluacionAdicionalSolicitadaDto>())!;
    }

    private async Task<List<MiEvaluacionDto>> Bandeja() =>
        (await _comoMarta.GetFromJsonAsync<List<MiEvaluacionDto>>(MisEvaluaciones))!;

    [Fact]
    public async Task RD_91_LaBandeja_MuestraLaAdicionalConSuFechaPropiaSinReabrirLaRevision()
    {
        await PrepararConAdicional();

        var fila = (await Bandeja()).Single(m => m.EvaluacionId == _adicional.EvaluacionId);

        fila.EsAdicional.Should().BeTrue();
        fila.Estado.Should().Be("Asignada");
        fila.FechaLimiteAdicional.Should().BeCloseTo(_adicional.FechaLimite, TimeSpan.FromSeconds(1));
        fila.FechaLimiteDeRevision.Should().BeCloseTo(_adicional.FechaLimite, TimeSpan.FromSeconds(1));
        fila.PuedeActuar.Should().BeTrue();
    }

    [Fact]
    public async Task RD_91_LaAdicional_DeclaraGuardaBorraYEnviaConRevisionCerrada()
    {
        await PrepararConAdicional();

        (await _comoMarta.PostAsync($"{MisEvaluaciones}/{_adicional.EvaluacionId}/declaracion-sin-conflicto", null))
            .EnsureSuccessStatusCode();
        (await _comoMarta.PutAsJsonAsync($"{MisEvaluaciones}/{_adicional.EvaluacionId}/borrador",
            new { notas = new[] { new { criterioId = _criterio, puntuacion = 5m, comentario = "Borrador" } } }))
            .EnsureSuccessStatusCode();
        var envio = await _comoMarta.PostAsJsonAsync($"{MisEvaluaciones}/{_adicional.EvaluacionId}/envio",
            new { notas = new[] { new { criterioId = _criterio, puntuacion = 7m, comentario = "Final" } } });

        envio.StatusCode.Should().Be(HttpStatusCode.OK);
        var dto = (await envio.Content.ReadFromJsonAsync<EvaluacionEnviadaDto>())!;
        dto.Estado.Should().Be("Enviada");
        dto.Puntaje.Should().Be(70.00m);

        // CA-22.1: al enviarse, el ranking se recalcula y la marca desaparece con consolidado 71,67.
        var ranking = await _coordinador.GetFromJsonAsync<Application.Rankings.RankingDto>($"{Base}/ranking");
        var posicion = ranking!.Posiciones.Single(p => p.PostulacionId == _maria.PostulacionId.Valor);
        posicion.PuntajeConsolidado.Should().Be(71.67m);
        posicion.EnDiscrepancia.Should().BeFalse();
        posicion.DiscrepanciaResuelta.Should().BeTrue();
    }

    [Fact]
    public async Task CA_22_5_ElAdicional_NoRecibePuntuacionesPreviasNiTrasEnviar()
    {
        await PrepararConAdicional();
        (await _comoMarta.PostAsync($"{MisEvaluaciones}/{_adicional.EvaluacionId}/declaracion-sin-conflicto", null))
            .EnsureSuccessStatusCode();

        var expediente = (await _comoMarta.GetFromJsonAsync<ExpedienteParaEvaluarDto>(
            $"{MisEvaluaciones}/{_adicional.EvaluacionId}/expediente"))!;
        expediente.MiEvaluacion!.Notas.Should().BeEmpty("solo ve sus propias notas y aún no tiene");

        (await _comoMarta.PostAsJsonAsync($"{MisEvaluaciones}/{_adicional.EvaluacionId}/envio",
            new { notas = new[] { new { criterioId = _criterio, puntuacion = 7m, comentario = "Final" } } }))
            .EnsureSuccessStatusCode();

        var cruzadas = await _comoMarta.GetAsync($"{MisEvaluaciones}/{_adicional.EvaluacionId}/puntuaciones-del-comite");

        cruzadas.StatusCode.Should().Be(HttpStatusCode.Forbidden);
        (await Problema(cruzadas)).Title.Should().Be(EvaluacionErrors.PuntuacionesAccesoDenegado.Codigo);
    }

    [Fact]
    public async Task AdicionalVencida_RechazaDeclararYEnviarSinCambiarNada()
    {
        await PrepararConAdicional();
        (await _comoMarta.PostAsync($"{MisEvaluaciones}/{_adicional.EvaluacionId}/declaracion-sin-conflicto", null))
            .EnsureSuccessStatusCode();
        await Vencer(_adicional.EvaluacionId);

        var declaracion = await _comoMarta.PostAsync(
            $"{MisEvaluaciones}/{_adicional.EvaluacionId}/declaracion-sin-conflicto", null);
        var envio = await _comoMarta.PostAsJsonAsync($"{MisEvaluaciones}/{_adicional.EvaluacionId}/envio",
            new { notas = new[] { new { criterioId = _criterio, puntuacion = 7m, comentario = "Final" } } });

        declaracion.StatusCode.Should().Be(HttpStatusCode.UnprocessableEntity);
        (await Problema(declaracion)).Title.Should().Be(EvaluacionErrors.AdicionalVencida.Codigo);
        envio.StatusCode.Should().Be(HttpStatusCode.UnprocessableEntity);
        (await Problema(envio)).Title.Should().Be(EvaluacionErrors.AdicionalVencida.Codigo);
    }

    [Fact]
    public async Task CA_22_4_UnaEnviadaNoSeModificaNiSeExcluye()
    {
        await PrepararConAdicional();
        (await _comoMarta.PostAsync($"{MisEvaluaciones}/{_adicional.EvaluacionId}/declaracion-sin-conflicto", null))
            .EnsureSuccessStatusCode();
        (await _comoMarta.PostAsJsonAsync($"{MisEvaluaciones}/{_adicional.EvaluacionId}/envio",
            new { notas = new[] { new { criterioId = _criterio, puntuacion = 7m, comentario = "Final" } } }))
            .EnsureSuccessStatusCode();

        var modificar = await _comoMarta.PutAsJsonAsync($"{MisEvaluaciones}/{_adicional.EvaluacionId}/borrador",
            new { notas = new[] { new { criterioId = _criterio, puntuacion = 2m, comentario = "Cambio" } } });

        modificar.StatusCode.Should().Be(HttpStatusCode.UnprocessableEntity);
        (await Problema(modificar)).Title.Should().Be(EvaluacionErrors.YaEnviada.Codigo);
    }

    [Fact]
    public async Task EnvioAdicionalFrenteAConsolidacion_RankingFinalCoherente()
    {
        await PrepararConAdicional();
        (await _comoMarta.PostAsync($"{MisEvaluaciones}/{_adicional.EvaluacionId}/declaracion-sin-conflicto", null))
            .EnsureSuccessStatusCode();

        var respuestas = await Task.WhenAll(
            _comoMarta.PostAsJsonAsync($"{MisEvaluaciones}/{_adicional.EvaluacionId}/envio",
                new { notas = new[] { new { criterioId = _criterio, puntuacion = 7m, comentario = "Final" } } }),
            _coordinador.PostAsync($"{Base}/ranking/consolidacion", null),
            _coordinador.PostAsJsonAsync($"{Base}/ranking/emision",
                new { vigenciaListaDeEspera = DateOnly.FromDateTime(DateTime.UtcNow.AddDays(30)) }));

        respuestas.Take(2).Should().OnlyContain(r => r.StatusCode == HttpStatusCode.OK);
        respuestas[2].StatusCode.Should().BeOneOf(HttpStatusCode.OK, HttpStatusCode.UnprocessableEntity);

        var ranking = await _coordinador.GetFromJsonAsync<Application.Rankings.RankingDto>($"{Base}/ranking");
        var posicion = ranking!.Posiciones.Single(p => p.PostulacionId == _maria.PostulacionId.Valor);
        posicion.PuntajeConsolidado.Should().Be(71.67m, "el envío siempre aporta el tercer puntaje");
        if (ranking.Estado == "Emitido")
            ranking.Posiciones.Should().NotContain(p => p.EnDiscrepancia,
                "nunca se emite con una marca pendiente");
        else
            ranking.Estado.Should().Be("Preliminar");
    }

    private async Task Vencer(Guid evaluacionId)
    {
        await using var alcance = _api.Services.CreateAsyncScope();
        var db = alcance.ServiceProvider.GetRequiredService<EvaluacionDbContext>();
        await db.Database.ExecuteSqlInterpolatedAsync($"""
            UPDATE evaluacion.evaluacion
            SET fecha_limite_adicional = now() - interval '1 day'
            WHERE id = {evaluacionId}
            """);
    }
}
