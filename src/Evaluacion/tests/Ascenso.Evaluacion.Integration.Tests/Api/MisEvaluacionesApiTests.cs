using System.Net;
using System.Net.Http.Json;
using Ascenso.Evaluacion.Application.Abstracciones;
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

using Evaluacion = Ascenso.Evaluacion.Domain.Evaluaciones.Evaluacion;

/// <summary>HU-17 de punta a punta por HTTP: el Miembro del comité declara conflicto antes de evaluar (CA-17.1 a CA-17.6).</summary>
[Collection(ColeccionBaseDeDatos.Nombre)]
public sealed class MisEvaluacionesApiTests : IDisposable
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
    private readonly MiembroCandidato _marta;
    private readonly HttpClient _comoAna;

    public MisEvaluacionesApiTests(BaseDeDatosFixture bd)
    {
        _bd = bd;
        _api = new ApiDePrueba(bd);
        _ciclo = bd.Ciclo(_programa, Apertura);
        _coordinador = _api.ComoCoordinador(_programa);
        _ana = bd.Candidato("Ana Pérez", TipoDeMiembro.Interno);
        _luis = bd.Candidato("Luis Gómez", TipoDeMiembro.Externo);
        _marta = bd.Candidato("Marta Ruiz", TipoDeMiembro.Interno);
        _comoAna = ComoEvaluador(_ana);
    }

    public void Dispose() => _api.Dispose();

    private string Base => $"/api/evaluacion/programas/{_programa.Valor}/ciclos/{_ciclo.Valor}";

    private HttpClient ComoEvaluador(MiembroCandidato miembro, bool conSegundoFactor = true) =>
        _api.ConToken(ApiDePrueba.Token(miembro.UsuarioId, new[] { "MiembroDelComite" }, Array.Empty<ProgramaId>(),
            conSegundoFactor));

    /// <summary>Comité, rúbrica y una postulación asignada a Ana y Luis (HU-14 a HU-16). Devuelve la evaluación de Ana.</summary>
    private async Task<(Guid EvaluacionDeAna, PostulacionEnEvaluacion Postulacion)> Preparar()
    {
        (await _coordinador.PostAsJsonAsync($"/api/evaluacion/programas/{_programa.Valor}/comite/miembros",
            new { usuarioIds = new[] { _ana, _luis, _marta }.Select(m => m.UsuarioId.Valor) })).EnsureSuccessStatusCode();
        (await _coordinador.PutAsJsonAsync($"{Base}/rubrica", new
        {
            criterios = new[] { new { nombre = "Mérito", descripcion = "Promedio", peso = 100m, minimo = 0m, maximo = 10m } },
            umbralDeDiscrepancia = 20m
        })).EnsureSuccessStatusCode();
        var postulacion = _bd.Postulaciones.Registrar(_ciclo, _programa, nombre: "María Rodríguez",
            universidad: "UCAB", carrera: "Ingeniería Informática");
        var asignacion = await Asignar(postulacion, DateTimeOffset.UtcNow.AddDays(15), _ana, _luis);
        return (asignacion.Evaluaciones.Single(e => e.EvaluadorId == _ana.UsuarioId.Valor).EvaluacionId, postulacion);
    }

    private async Task<AsignacionRealizadaDto> Asignar(
        PostulacionEnEvaluacion postulacion, DateTimeOffset? fecha, params MiembroCandidato[] evaluadores)
    {
        var respuesta = await _coordinador.PostAsJsonAsync($"{Base}/asignaciones", new
        {
            fechaLimiteDeRevision = fecha,
            asignaciones = new[]
            {
                new { postulacionId = postulacion.PostulacionId.Valor, evaluadorIds = evaluadores.Select(m => m.UsuarioId.Valor) }
            }
        });
        respuesta.EnsureSuccessStatusCode();
        return (await respuesta.Content.ReadFromJsonAsync<AsignacionRealizadaDto>())!;
    }

    private static Task<HttpResponseMessage> DeclararSinConflicto(HttpClient cliente, Guid evaluacion) =>
        cliente.PostAsync($"{MisEvaluaciones}/{evaluacion}/declaracion-sin-conflicto", null);

    private static Task<HttpResponseMessage> DeclararConflicto(
        HttpClient cliente, Guid evaluacion, string? causa, string? explicacion) =>
        cliente.PostAsJsonAsync($"{MisEvaluaciones}/{evaluacion}/declaracion-de-conflicto", new { causa, explicacion });

    private async Task<List<MiEvaluacionDto>> BandejaDe(HttpClient cliente) =>
        (await cliente.GetFromJsonAsync<List<MiEvaluacionDto>>(MisEvaluaciones))!;

    private async Task<BandejaDeAsignacionDto> BandejaDelCoordinador() =>
        (await _coordinador.GetFromJsonAsync<BandejaDeAsignacionDto>($"{Base}/asignaciones"))!;

    private static async Task<ProblemDetails> Problema(HttpResponseMessage respuesta) =>
        (await respuesta.Content.ReadFromJsonAsync<ProblemDetails>())!;

    private async Task EnLaBase(Func<EvaluacionDbContext, Task> accion)
    {
        await using var alcance = _api.Services.CreateAsyncScope();
        await accion(alcance.ServiceProvider.GetRequiredService<EvaluacionDbContext>());
    }

    // ── 4.1 Flujos de la HU ──

    [Fact]
    public async Task CA_17_1_AntesDeDeclarar_LaBandejaSoloIdentificaAlPostulante_YElExpedienteSeRechaza()
    {
        var (evaluacion, postulacion) = await Preparar();

        var bandeja = await BandejaDe(_comoAna);
        var expediente = await _comoAna.GetAsync($"{MisEvaluaciones}/{evaluacion}/expediente");

        bandeja.Should().ContainSingle().Which.Should().BeEquivalentTo(new
        {
            EvaluacionId = evaluacion, PostulacionId = postulacion.PostulacionId.Valor,
            NombreDelPostulante = "María Rodríguez", Universidad = "UCAB", Carrera = "Ingeniería Informática",
            Estado = "Asignada", Declaracion = EstadoDeLaDeclaracion.Pendiente, PuedeVerExpediente = false
        });
        expediente.StatusCode.Should().Be(HttpStatusCode.UnprocessableEntity);
        (await Problema(expediente)).Title.Should().Be(EvaluacionErrors.DeclaracionPendiente.Codigo);
    }

    [Fact]
    public async Task CA_17_2_SinConflicto_RegistraLaDeclaracion_YMuestraElExpedienteYLaRubrica()
    {
        var (evaluacion, _) = await Preparar();

        var declaracion = await DeclararSinConflicto(_comoAna, evaluacion);
        var expediente = await _comoAna.GetFromJsonAsync<ExpedienteParaEvaluarDto>($"{MisEvaluaciones}/{evaluacion}/expediente");
        var detalle = await _comoAna.GetFromJsonAsync<MiEvaluacionDto>($"{MisEvaluaciones}/{evaluacion}");

        declaracion.StatusCode.Should().Be(HttpStatusCode.OK);
        (await declaracion.Content.ReadFromJsonAsync<DeclaracionRegistradaDto>())!
            .Declaracion.Should().Be(EstadoDeLaDeclaracion.SinConflicto);
        expediente!.Expediente.Documentos.Should().NotBeEmpty();
        expediente.Rubrica!.Estado.Should().Be("Congelada");
        expediente.Rubrica.Criterios.Should().ContainSingle().Which.Nombre.Should().Be("Mérito");
        detalle!.PuedeVerExpediente.Should().BeTrue();
        detalle.DeclaradaEn.Should().NotBeNull();
    }

    [Fact]
    public async Task CA_17_3_ConConflicto_AnulaLaEvaluacion_SaleDeLaBandeja_YElCoordinadorDebeReasignar()
    {
        var (evaluacion, postulacion) = await Preparar();

        var respuesta = await DeclararConflicto(_comoAna, evaluacion, "Parentesco", "Es mi sobrina");

        respuesta.StatusCode.Should().Be(HttpStatusCode.OK);
        (await respuesta.Content.ReadFromJsonAsync<DeclaracionRegistradaDto>())!.Estado.Should().Be("Anulada");
        (await BandejaDe(_comoAna)).Should().BeEmpty();
        (await _comoAna.GetAsync($"{MisEvaluaciones}/{evaluacion}/expediente")).StatusCode
            .Should().Be(HttpStatusCode.UnprocessableEntity);
        (await BandejaDelCoordinador()).Postulaciones.Single(p => p.PostulacionId == postulacion.PostulacionId.Valor)
            .Should().BeEquivalentTo(new { Validas = 1, Anuladas = 1, RequiereReasignacion = true });
    }

    [Fact]
    public async Task CA_17_4_ConflictoTrasEnviar_AnulaLaEvaluacion_YNoCuentaComoValida()
    {
        await Preparar();
        var segunda = _bd.Postulaciones.Registrar(_ciclo, _programa);
        var enviada = Evaluacion.Restaurar(EvaluacionId.Nuevo(), _ciclo, _programa, segunda.PostulacionId,
            _ana.UsuarioId, EstadoEvaluacion.Enviada, segunda.PostulanteId,
            declaracion: DeclaracionDeConflicto.SinConflicto(DateTimeOffset.UtcNow.AddDays(-1)));
        await EnLaBase(async db => { db.Evaluaciones.Add(enviada); await db.SaveChangesAsync(); });
        await Asignar(segunda, null, _luis);

        var respuesta = await DeclararConflicto(_comoAna, enviada.Id.Valor, "RelacionAcademica", "Fue mi tesista");

        respuesta.StatusCode.Should().Be(HttpStatusCode.OK);
        (await BandejaDelCoordinador()).Postulaciones.Single(p => p.PostulacionId == segunda.PostulacionId.Valor)
            .Should().BeEquivalentTo(new { Validas = 1, Anuladas = 1, RequiereReasignacion = true });
    }

    [Fact]
    public async Task CA_17_5_TrasDeclararConflicto_ElMiembroNoSeOfreceParaOtraPostulacionDelPostulante()
    {
        var (evaluacion, postulacion) = await Preparar();
        await DeclararConflicto(_comoAna, evaluacion, "Parentesco", "Es mi sobrina");
        var otra = _bd.Postulaciones.Registrar(_ciclo, _programa, postulacion.PostulanteId);

        var disponibles = await _coordinador.GetFromJsonAsync<EvaluadoresDisponiblesDto>(
            $"{Base}/asignaciones/postulaciones/{otra.PostulacionId.Valor}/evaluadores-disponibles");

        disponibles!.Evaluadores.Select(m => m.UsuarioId).Should().NotContain(_ana.UsuarioId.Valor)
            .And.Contain(new[] { _luis.UsuarioId.Valor, _marta.UsuarioId.Valor });
    }

    [Fact]
    public async Task FA_3_ExplicacionVacia_Responde422_YNoAnula()
    {
        var (evaluacion, _) = await Preparar();

        var respuesta = await DeclararConflicto(_comoAna, evaluacion, "RelacionLaboral", "   ");

        respuesta.StatusCode.Should().Be(HttpStatusCode.UnprocessableEntity);
        (await Problema(respuesta)).Title.Should().Be(EvaluacionErrors.ExplicacionRequerida.Codigo);
        (await BandejaDe(_comoAna)).Should().ContainSingle().Which.Estado.Should().Be("Asignada");
    }

    [Fact]
    public async Task CausaFueraDeLaLista_Responde400()
    {
        var (evaluacion, _) = await Preparar();

        (await DeclararConflicto(_comoAna, evaluacion, "Enemistad", "Explicación")).StatusCode
            .Should().Be(HttpStatusCode.BadRequest);
    }

    [Fact]
    public async Task RD_58_TrasElConflicto_NoSePuedeVolverADeclararSinConflicto()
    {
        var (evaluacion, _) = await Preparar();
        await DeclararConflicto(_comoAna, evaluacion, "Parentesco", "Es mi sobrina");

        var respuesta = await DeclararSinConflicto(_comoAna, evaluacion);

        respuesta.StatusCode.Should().Be(HttpStatusCode.UnprocessableEntity);
        (await Problema(respuesta)).Title.Should().Be(EvaluacionErrors.Anulada.Codigo);
    }

    [Fact]
    public async Task FA_5_ConLaRevisionCerrada_Responde422_YSugiereAvisarAlCoordinador()
    {
        var (evaluacion, _) = await Preparar();
        await EnLaBase(db => db.Database.ExecuteSqlInterpolatedAsync(
            $"UPDATE evaluacion.ciclo_de_evaluacion SET estado_periodo = 'Cerrado' WHERE ciclo_id = {_ciclo.Valor}"));

        var respuesta = await DeclararConflicto(_comoAna, evaluacion, "Parentesco", "Es mi sobrina");

        respuesta.StatusCode.Should().Be(HttpStatusCode.UnprocessableEntity);
        var problema = await Problema(respuesta);
        problema.Title.Should().Be(EvaluacionErrors.RevisionCerrada.Codigo);
        problema.Detail.Should().Contain("informe al Coordinador");
    }

    // ── 4.2 Autorización (RD-56, D-A2-06) ──

    [Fact]
    public async Task RD_56_LaEvaluacionDeOtroEvaluador_Responde404_SinCambios()
    {
        var (evaluacionDeAna, _) = await Preparar();
        var comoLuis = ComoEvaluador(_luis);

        var declarar = await DeclararConflicto(comoLuis, evaluacionDeAna, "Otra", "Intento ajeno");
        var expediente = await comoLuis.GetAsync($"{MisEvaluaciones}/{evaluacionDeAna}/expediente");
        var detalle = await comoLuis.GetAsync($"{MisEvaluaciones}/{evaluacionDeAna}");

        declarar.StatusCode.Should().Be(HttpStatusCode.NotFound);
        expediente.StatusCode.Should().Be(HttpStatusCode.NotFound);
        detalle.StatusCode.Should().Be(HttpStatusCode.NotFound);
        (await BandejaDe(_comoAna)).Single().Estado.Should().Be("Asignada");
    }

    [Fact]
    public async Task SinVerificacionEnDosPasos_Responde403()
    {
        var (evaluacion, _) = await Preparar();

        (await DeclararSinConflicto(ComoEvaluador(_ana, conSegundoFactor: false), evaluacion)).StatusCode
            .Should().Be(HttpStatusCode.Forbidden);
    }

    [Fact]
    public async Task ElCoordinador_NoAbreLaBandejaDelEvaluador_NiDeclara()
    {
        var (evaluacion, _) = await Preparar();

        (await _coordinador.GetAsync(MisEvaluaciones)).StatusCode.Should().Be(HttpStatusCode.Forbidden);
        (await DeclararConflicto(_coordinador, evaluacion, "Otra", "Intento del coordinador")).StatusCode
            .Should().Be(HttpStatusCode.Forbidden);
        (await BandejaDe(_comoAna)).Single().Estado.Should().Be("Asignada");
    }

    [Fact]
    public async Task SinToken_Responde401() =>
        (await _api.CreateClient().GetAsync(MisEvaluaciones)).StatusCode.Should().Be(HttpStatusCode.Unauthorized);
}
