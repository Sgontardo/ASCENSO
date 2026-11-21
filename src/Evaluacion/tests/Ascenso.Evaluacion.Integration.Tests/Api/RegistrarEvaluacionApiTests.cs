using System.Net;
using System.Net.Http.Json;
using Ascenso.Evaluacion.Application.Asignaciones;
using Ascenso.Evaluacion.Application.MisEvaluaciones;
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
/// HU-18 de punta a punta por HTTP: el Miembro del comité guarda el borrador y envía su evaluación
/// (CA-18.1 a CA-18.6, FA-1 a FA-6, RD-56, RD-63, RD-69, RD-70).
/// </summary>
[Collection(ColeccionBaseDeDatos.Nombre)]
public sealed class RegistrarEvaluacionApiTests : IDisposable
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

    public RegistrarEvaluacionApiTests(BaseDeDatosFixture bd)
    {
        _bd = bd;
        _api = new ApiDePrueba(bd);
        _ciclo = bd.Ciclo(_programa, Apertura);
        _coordinador = _api.ComoCoordinador(_programa);
        _ana = bd.Candidato("Ana Pérez", TipoDeMiembro.Interno);
        _luis = bd.Candidato("Luis Gómez", TipoDeMiembro.Externo);
        _comoAna = ComoEvaluador(_ana);
        _comoLuis = ComoEvaluador(_luis);
    }

    public void Dispose() => _api.Dispose();

    private string Base => $"/api/evaluacion/programas/{_programa.Valor}/ciclos/{_ciclo.Valor}";

    private HttpClient ComoEvaluador(MiembroCandidato miembro, bool conSegundoFactor = true) =>
        _api.ConToken(ApiDePrueba.Token(miembro.UsuarioId, new[] { "MiembroDelComite" }, Array.Empty<ProgramaId>(),
            conSegundoFactor));

    private sealed record Preparado(Guid DeAna, Guid DeLuis, Guid[] Criterios);

    /// <summary>
    /// Comité, rúbrica de 3 criterios (0–10, pesos 40, 40 y 20, como CA-18.1), una postulación asignada a Ana y Luis
    /// y, si se pide, las declaraciones sin conflicto de ambos.
    /// </summary>
    private async Task<Preparado> Preparar(bool declarar = true)
    {
        (await _coordinador.PostAsJsonAsync($"/api/evaluacion/programas/{_programa.Valor}/comite/miembros",
            new { usuarioIds = new[] { _ana, _luis }.Select(m => m.UsuarioId.Valor) })).EnsureSuccessStatusCode();
        (await _coordinador.PutAsJsonAsync($"{Base}/rubrica", new
        {
            criterios = new[]
            {
                new { nombre = "Mérito académico", descripcion = "Promedio", peso = 40m, minimo = 0m, maximo = 10m },
                new { nombre = "Necesidad socioeconómica", descripcion = "Ingresos", peso = 40m, minimo = 0m, maximo = 10m },
                new { nombre = "Ensayo", descripcion = "Motivación", peso = 20m, minimo = 0m, maximo = 10m }
            },
            umbralDeDiscrepancia = 20m
        })).EnsureSuccessStatusCode();
        var postulacion = _bd.Postulaciones.Registrar(_ciclo, _programa);
        var respuesta = await _coordinador.PostAsJsonAsync($"{Base}/asignaciones", new
        {
            fechaLimiteDeRevision = DateTimeOffset.UtcNow.AddDays(15),
            asignaciones = new[]
            {
                new { postulacionId = postulacion.PostulacionId.Valor, evaluadorIds = new[] { _ana.UsuarioId.Valor, _luis.UsuarioId.Valor } }
            }
        });
        respuesta.EnsureSuccessStatusCode();
        var asignacion = (await respuesta.Content.ReadFromJsonAsync<AsignacionRealizadaDto>())!;
        var deAna = asignacion.Evaluaciones.Single(e => e.EvaluadorId == _ana.UsuarioId.Valor).EvaluacionId;
        var deLuis = asignacion.Evaluaciones.Single(e => e.EvaluadorId == _luis.UsuarioId.Valor).EvaluacionId;

        Guid[] criterios = Array.Empty<Guid>();
        if (declarar)
        {
            (await _comoAna.PostAsync($"{MisEvaluaciones}/{deAna}/declaracion-sin-conflicto", null)).EnsureSuccessStatusCode();
            (await _comoLuis.PostAsync($"{MisEvaluaciones}/{deLuis}/declaracion-sin-conflicto", null)).EnsureSuccessStatusCode();
            criterios = (await Expediente(_comoAna, deAna)).Rubrica!.Criterios.Select(c => c.CriterioId).ToArray();
        }

        return new Preparado(deAna, deLuis, criterios);
    }

    private static async Task<ExpedienteParaEvaluarDto> Expediente(HttpClient cliente, Guid evaluacion) =>
        (await cliente.GetFromJsonAsync<ExpedienteParaEvaluarDto>($"{MisEvaluaciones}/{evaluacion}/expediente"))!;

    private static object Cuerpo(Guid[] criterios, params (decimal? Puntuacion, string? Comentario)[] notas) => new
    {
        notas = criterios.Zip(notas, (c, n) => new { criterioId = c, puntuacion = n.Puntuacion, comentario = n.Comentario })
    };

    private static object Completas(Guid[] criterios, string comentario = "Fundamento") =>
        Cuerpo(criterios, (8m, comentario), (6m, comentario), (10m, comentario));

    private static Task<HttpResponseMessage> GuardarBorrador(HttpClient cliente, Guid evaluacion, object cuerpo) =>
        cliente.PutAsJsonAsync($"{MisEvaluaciones}/{evaluacion}/borrador", cuerpo);

    private static Task<HttpResponseMessage> Enviar(HttpClient cliente, Guid evaluacion, object cuerpo) =>
        cliente.PostAsJsonAsync($"{MisEvaluaciones}/{evaluacion}/envio", cuerpo);

    private static async Task<ProblemDetails> Problema(HttpResponseMessage respuesta) =>
        (await respuesta.Content.ReadFromJsonAsync<ProblemDetails>())!;

    private async Task<T> EnLaBase<T>(Func<EvaluacionDbContext, Task<T>> consulta)
    {
        await using var alcance = _api.Services.CreateAsyncScope();
        return await consulta(alcance.ServiceProvider.GetRequiredService<EvaluacionDbContext>());
    }

    private async Task<int> EnviadasEnBitacora(Guid evaluacion) =>
        (await EnLaBase(db => db.Bitacora.AsNoTracking()
            .Where(b => b.Evento == nameof(EvaluacionEnviada) && b.ProgramaId == _programa.Valor).ToListAsync()))
        .Count(b => b.Datos.Contains(evaluacion.ToString()));

    // ── 5.1 Flujos de la HU ──

    [Fact]
    public async Task FA_1_ElBorrador_SeGuarda_YElExpedienteLoDevuelve()
    {
        var p = await Preparar();

        var respuesta = await GuardarBorrador(_comoAna, p.DeAna, Cuerpo(p.Criterios, (8m, null), (null, "Revisar ingresos")));

        respuesta.StatusCode.Should().Be(HttpStatusCode.OK);
        var mia = (await Expediente(_comoAna, p.DeAna)).MiEvaluacion!;
        mia.Estado.Should().Be("EnBorrador");
        mia.Notas.Should().BeEquivalentTo(new[]
        {
            new NotaDto(p.Criterios[0], 8m, null), new NotaDto(p.Criterios[1], null, "Revisar ingresos")
        });
        mia.Puntaje.Should().BeNull();
    }

    [Fact]
    public async Task CA_18_1_ElEnvioValido_QuedaEnviadoConPuntaje76_YLaBandejaLoMuestra()
    {
        var p = await Preparar();

        var respuesta = await Enviar(_comoAna, p.DeAna, Completas(p.Criterios));

        respuesta.StatusCode.Should().Be(HttpStatusCode.OK);
        var enviada = (await respuesta.Content.ReadFromJsonAsync<EvaluacionEnviadaDto>())!;
        enviada.Should().BeEquivalentTo(new { EvaluacionId = p.DeAna, Estado = "Enviada", Puntaje = 76.00m });
        (await _comoAna.GetFromJsonAsync<List<MiEvaluacionDto>>(MisEvaluaciones))!
            .Should().ContainSingle().Which.Estado.Should().Be("Enviada");
        (await Expediente(_comoAna, p.DeAna)).MiEvaluacion!.Puntaje.Should().Be(76.00m);
    }

    [Fact]
    public async Task CA_18_2_FA_2_CriterioSinPuntuar_Responde422ConLosCriterios_YNoCambia()
    {
        var p = await Preparar();
        (await GuardarBorrador(_comoAna, p.DeAna, Cuerpo(p.Criterios, (8m, "a")))).EnsureSuccessStatusCode();

        var respuesta = await Enviar(_comoAna, p.DeAna, Cuerpo(p.Criterios, (8m, "a"), (6m, "b"), (null, "c")));

        respuesta.StatusCode.Should().Be(HttpStatusCode.UnprocessableEntity);
        var problema = await Problema(respuesta);
        problema.Title.Should().Be(EvaluacionErrors.CodigoNotasIncompletas);
        problema.Detail.Should().Contain("Debe puntuar y comentar todos los criterios antes de enviar").And.Contain("Ensayo");
        var mia = (await Expediente(_comoAna, p.DeAna)).MiEvaluacion!;
        mia.Estado.Should().Be("EnBorrador");
        mia.Notas.Should().ContainSingle();
    }

    [Fact]
    public async Task CA_18_3_FA_3_FueraDeRango_Responde422ConElRango_TambienEnElBorrador()
    {
        var p = await Preparar();

        var envio = await Enviar(_comoAna, p.DeAna, Cuerpo(p.Criterios, (12m, "a"), (6m, "b"), (10m, "c")));
        var borrador = await GuardarBorrador(_comoAna, p.DeAna, Cuerpo(p.Criterios, (12m, null)));

        envio.StatusCode.Should().Be(HttpStatusCode.UnprocessableEntity);
        (await Problema(envio)).Detail.Should().Contain("entre 0 y 10");
        borrador.StatusCode.Should().Be(HttpStatusCode.UnprocessableEntity);
        (await Problema(borrador)).Title.Should().Be(EvaluacionErrors.CodigoPuntuacionFueraDeRango);
    }

    [Fact]
    public async Task CA_18_5_UnaEnviada_NoSeModifica()
    {
        var p = await Preparar();
        (await Enviar(_comoAna, p.DeAna, Completas(p.Criterios))).EnsureSuccessStatusCode();

        var cambio = await GuardarBorrador(_comoAna, p.DeAna, Cuerpo(p.Criterios, (1m, "otro")));
        var reenvio = await Enviar(_comoAna, p.DeAna, Cuerpo(p.Criterios, (1m, "x"), (1m, "x"), (1m, "x")));

        cambio.StatusCode.Should().Be(HttpStatusCode.UnprocessableEntity);
        (await Problema(cambio)).Title.Should().Be(EvaluacionErrors.YaEnviada.Codigo);
        reenvio.StatusCode.Should().Be(HttpStatusCode.UnprocessableEntity);
        (await Expediente(_comoAna, p.DeAna)).MiEvaluacion!.Puntaje.Should().Be(76.00m);
    }

    [Fact]
    public async Task FA_4_ConLaRevisionCerrada_NoSeGuardaNiSeEnvia()
    {
        var p = await Preparar();
        await EnLaBase(db => db.Database.ExecuteSqlInterpolatedAsync(
            $"UPDATE evaluacion.ciclo_de_evaluacion SET estado_periodo = 'Cerrado' WHERE ciclo_id = {_ciclo.Valor}"));

        var envio = await Enviar(_comoAna, p.DeAna, Completas(p.Criterios));
        var borrador = await GuardarBorrador(_comoAna, p.DeAna, Completas(p.Criterios));

        envio.StatusCode.Should().Be(HttpStatusCode.UnprocessableEntity);
        (await Problema(envio)).Detail.Should().Contain("La revisión del ciclo terminó");
        borrador.StatusCode.Should().Be(HttpStatusCode.UnprocessableEntity);
    }

    [Fact]
    public async Task FA_6_UnaEvaluacionAnulada_NoSeEnvia()
    {
        var p = await Preparar();
        await EnLaBase(db => db.Database.ExecuteSqlInterpolatedAsync(
            $"UPDATE evaluacion.evaluacion SET estado = 'Anulada', motivo_de_anulacion = 'MiembroDesactivado' WHERE id = {p.DeAna}"));

        var envio = await Enviar(_comoAna, p.DeAna, Completas(p.Criterios));

        envio.StatusCode.Should().Be(HttpStatusCode.UnprocessableEntity);
        (await Problema(envio)).Title.Should().Be(EvaluacionErrors.Anulada.Codigo);
    }

    [Fact]
    public async Task RD_63_SinDeclarar_NoSeGuardaNiSeEnvia()
    {
        var p = await Preparar(declarar: false);
        var criterio = new[] { Guid.NewGuid() };

        var borrador = await GuardarBorrador(_comoAna, p.DeAna, Cuerpo(criterio, (5m, null)));

        borrador.StatusCode.Should().Be(HttpStatusCode.UnprocessableEntity);
        var problema = await Problema(borrador);
        problema.Title.Should().Be(EvaluacionErrors.DeclaracionPendiente.Codigo);
        problema.Detail.Should().Be(EvaluacionErrors.DeclaracionPendienteParaEvaluar.Descripcion);
    }

    [Fact]
    public async Task UnaSolicitudMalFormada_Responde400()
    {
        var p = await Preparar();

        var repetido = await GuardarBorrador(_comoAna, p.DeAna, new
        {
            notas = new[] { new { criterioId = p.Criterios[0], puntuacion = 1m }, new { criterioId = p.Criterios[0], puntuacion = 2m } }
        });
        var decimales = await GuardarBorrador(_comoAna, p.DeAna, Cuerpo(p.Criterios, (7.125m, null)));

        repetido.StatusCode.Should().Be(HttpStatusCode.BadRequest);
        decimales.StatusCode.Should().Be(HttpStatusCode.BadRequest);
    }

    // ── 5.2 Concurrencia y ceguera ──

    [Fact]
    public async Task FA_5_RD_70_DosEnviosSimultaneos_UnoTieneEfecto_YElOtroInformaQueYaFueEnviada()
    {
        var p = await Preparar();

        var respuestas = await Task.WhenAll(
            Enviar(_comoAna, p.DeAna, Completas(p.Criterios)),
            Enviar(_comoAna, p.DeAna, Completas(p.Criterios)));

        respuestas.Select(r => r.StatusCode).Should()
            .BeEquivalentTo(new[] { HttpStatusCode.OK, HttpStatusCode.UnprocessableEntity });
        var rechazo = respuestas.Single(r => r.StatusCode == HttpStatusCode.UnprocessableEntity);
        (await Problema(rechazo)).Title.Should().Be(EvaluacionErrors.YaEnviada.Codigo);
        (await EnviadasEnBitacora(p.DeAna)).Should().Be(1);
    }

    [Fact]
    public async Task CA_18_6_DosEvaluadoresEnvianALaVez_AmbasQuedanEnviadasConSusNotas()
    {
        var p = await Preparar();

        var respuestas = await Task.WhenAll(
            Enviar(_comoAna, p.DeAna, Cuerpo(p.Criterios, (8m, "Ana"), (6m, "Ana"), (10m, "Ana"))),
            Enviar(_comoLuis, p.DeLuis, Cuerpo(p.Criterios, (5m, "Luis"), (5m, "Luis"), (5m, "Luis"))));

        respuestas.Should().OnlyContain(r => r.StatusCode == HttpStatusCode.OK);
        var deAna = (await Expediente(_comoAna, p.DeAna)).MiEvaluacion!;
        var deLuis = (await Expediente(_comoLuis, p.DeLuis)).MiEvaluacion!;
        deAna.Puntaje.Should().Be(76.00m);
        deAna.Notas.Should().OnlyContain(n => n.Comentario == "Ana");
        deLuis.Puntaje.Should().Be(50.00m);
        deLuis.Notas.Should().OnlyContain(n => n.Comentario == "Luis");
    }

    [Fact]
    public async Task CA_18_4_RD_69_ConUnaEnviada_ElOtroEvaluadorNoVeSusNotasNiSuPuntaje()
    {
        var p = await Preparar();
        (await Enviar(_comoAna, p.DeAna, Completas(p.Criterios, "ComentarioReservadoDeAna"))).EnsureSuccessStatusCode();

        var respuestasDeLuis = new[]
        {
            await _comoLuis.GetStringAsync(MisEvaluaciones),
            await _comoLuis.GetStringAsync($"{MisEvaluaciones}/{p.DeLuis}"),
            await _comoLuis.GetStringAsync($"{MisEvaluaciones}/{p.DeLuis}/expediente")
        };
        var ajena = await _comoLuis.GetAsync($"{MisEvaluaciones}/{p.DeAna}/expediente");
        var delCoordinador = await _coordinador.GetStringAsync($"{Base}/asignaciones");

        respuestasDeLuis.Should().OnlyContain(r =>
            !r.Contains("ComentarioReservadoDeAna") && !r.Contains(p.DeAna.ToString()) && !r.Contains(":76"));
        ajena.StatusCode.Should().Be(HttpStatusCode.NotFound);
        var mia = (await Expediente(_comoLuis, p.DeLuis)).MiEvaluacion!;
        mia.Notas.Should().BeEmpty();
        mia.Puntaje.Should().BeNull();
        delCoordinador.Should().NotContain("ComentarioReservadoDeAna").And.NotContain(":76");
    }

    // ── 5.3 Autorización ──

    [Fact]
    public async Task RD_56_LaEvaluacionDeOtroEvaluador_Responde404_YNoCambia()
    {
        var p = await Preparar();

        var envio = await Enviar(_comoLuis, p.DeAna, Completas(p.Criterios));
        var borrador = await GuardarBorrador(_comoLuis, p.DeAna, Completas(p.Criterios));

        envio.StatusCode.Should().Be(HttpStatusCode.NotFound);
        borrador.StatusCode.Should().Be(HttpStatusCode.NotFound);
        (await Expediente(_comoAna, p.DeAna)).MiEvaluacion!.Estado.Should().Be("Asignada");
    }

    [Fact]
    public async Task SinSegundoFactor_ElCoordinador_YSinToken_NoAcceden()
    {
        var p = await Preparar();
        var cuerpo = Completas(p.Criterios);

        (await GuardarBorrador(ComoEvaluador(_ana, conSegundoFactor: false), p.DeAna, cuerpo)).StatusCode
            .Should().Be(HttpStatusCode.Forbidden);
        (await Enviar(_coordinador, p.DeAna, cuerpo)).StatusCode.Should().Be(HttpStatusCode.Forbidden);
        (await Enviar(_api.CreateClient(), p.DeAna, cuerpo)).StatusCode.Should().Be(HttpStatusCode.Unauthorized);
        (await Expediente(_comoAna, p.DeAna)).MiEvaluacion!.Estado.Should().Be("Asignada");
    }
}
