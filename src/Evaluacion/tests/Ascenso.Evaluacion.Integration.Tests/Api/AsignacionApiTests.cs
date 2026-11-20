using System.Net;
using System.Net.Http.Json;
using Ascenso.Evaluacion.Application.Abstracciones;
using Ascenso.Evaluacion.Application.Asignaciones;
using Ascenso.Evaluacion.Application.Rubricas;
using Ascenso.Evaluacion.Domain.Ciclos;
using Ascenso.Evaluacion.Domain.Comites;
using Ascenso.Evaluacion.Domain.Comun;
using Ascenso.Evaluacion.Domain.Evaluaciones;
using Ascenso.Evaluacion.Infrastructure.Persistencia;
using Ascenso.Evaluacion.Integration.Tests.Apoyo;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.DependencyInjection;

namespace Ascenso.Evaluacion.Integration.Tests.Api;

using Evaluacion = Ascenso.Evaluacion.Domain.Evaluaciones.Evaluacion;

/// <summary>HU-16 de punta a punta por HTTP: API → MediatR → dominio → PostgreSQL (CA-16.1 a CA-16.6, RF-37).</summary>
[Collection(ColeccionBaseDeDatos.Nombre)]
public sealed class AsignacionApiTests : IDisposable
{
    private const string Licencia = "Comité reducido por licencia de un miembro";
    private static readonly DateTimeOffset Apertura = new(2026, 11, 10, 8, 0, 0, TimeSpan.Zero);
    private static readonly DateTimeOffset Limite = DateTimeOffset.UtcNow.AddDays(15);

    private readonly BaseDeDatosFixture _bd;
    private readonly ApiDePrueba _api;
    private readonly ProgramaId _programa = ProgramaId.Nuevo();
    private readonly CicloId _ciclo;
    private readonly HttpClient _coordinador;
    private readonly MiembroCandidato _ana;
    private readonly MiembroCandidato _luis;
    private readonly MiembroCandidato _marta;

    public AsignacionApiTests(BaseDeDatosFixture bd)
    {
        _bd = bd;
        _api = new ApiDePrueba(bd);
        _ciclo = bd.Ciclo(_programa, Apertura);
        _coordinador = _api.ComoCoordinador(_programa);
        _ana = bd.Candidato("Ana Pérez", TipoDeMiembro.Interno);
        _luis = bd.Candidato("Luis Gómez", TipoDeMiembro.Externo);
        _marta = bd.Candidato("Marta Ruiz", TipoDeMiembro.Interno);
    }

    public void Dispose() => _api.Dispose();

    private string Base => $"/api/evaluacion/programas/{_programa.Valor}/ciclos/{_ciclo.Valor}";
    private string Asignaciones => $"{Base}/asignaciones";

    /// <summary>Comité con Ana, Luis y Marta y rúbrica Vigente, creados por la API de las HU-14 y HU-15.</summary>
    private async Task Preparar()
    {
        (await _coordinador.PostAsJsonAsync($"/api/evaluacion/programas/{_programa.Valor}/comite/miembros",
            new { usuarioIds = new[] { _ana, _luis, _marta }.Select(m => m.UsuarioId.Valor) }))
            .EnsureSuccessStatusCode();
        (await _coordinador.PutAsJsonAsync($"{Base}/rubrica", new
        {
            criterios = new[] { new { nombre = "Mérito", descripcion = "Promedio", peso = 100m, minimo = 0m, maximo = 10m } },
            umbralDeDiscrepancia = 20m
        })).EnsureSuccessStatusCode();
    }

    private PostulacionEnEvaluacion Postulacion(PostulanteId? postulante = null, string nombre = "María Rodríguez") =>
        _bd.Postulaciones.Registrar(_ciclo, _programa, postulante, nombre);

    private static object Para(PostulacionEnEvaluacion postulacion, string? justificacion, params MiembroCandidato[] evaluadores) =>
        new
        {
            postulacionId = postulacion.PostulacionId.Valor,
            evaluadorIds = evaluadores.Select(m => m.UsuarioId.Valor),
            justificacion
        };

    private Task<HttpResponseMessage> Asignar(HttpClient cliente, DateTimeOffset? fecha, params object[] asignaciones) =>
        cliente.PostAsJsonAsync(Asignaciones, new { fechaLimiteDeRevision = fecha, asignaciones });

    private async Task<BandejaDeAsignacionDto> Bandeja() =>
        (await _coordinador.GetFromJsonAsync<BandejaDeAsignacionDto>(Asignaciones))!;

    private async Task Sembrar(params Evaluacion[] evaluaciones)
    {
        await using var alcance = _api.Services.CreateAsyncScope();
        var db = alcance.ServiceProvider.GetRequiredService<EvaluacionDbContext>();
        db.Evaluaciones.AddRange(evaluaciones);
        await db.SaveChangesAsync();
    }

    private Evaluacion Existente(PostulacionEnEvaluacion postulacion, MiembroCandidato evaluador,
        EstadoEvaluacion estado, MotivoDeAnulacion? motivo = null) =>
        Evaluacion.Restaurar(EvaluacionId.Nuevo(), _ciclo, _programa, postulacion.PostulacionId,
            evaluador.UsuarioId, estado, postulacion.PostulanteId, motivo);

    private static async Task<ProblemDetails> Problema(HttpResponseMessage respuesta) =>
        (await respuesta.Content.ReadFromJsonAsync<ProblemDetails>())!;

    [Fact]
    public async Task CA_16_1_DosEvaluadores_CreaDosEvaluacionesAsignadas_YLaBandejaLasCuenta()
    {
        await Preparar();
        var p1 = Postulacion();
        (await Bandeja()).EsPrimeraAsignacion.Should().BeTrue();

        var respuesta = await Asignar(_coordinador, Limite, Para(p1, null, _ana, _luis));

        respuesta.StatusCode.Should().Be(HttpStatusCode.OK);
        var asignacion = (await respuesta.Content.ReadFromJsonAsync<AsignacionRealizadaDto>())!;
        asignacion.Evaluaciones.Select(e => e.EvaluadorId)
            .Should().BeEquivalentTo(new[] { _ana.UsuarioId.Valor, _luis.UsuarioId.Valor });
        asignacion.FechaLimiteDeRevision.Should().BeCloseTo(Limite, TimeSpan.FromMilliseconds(1));

        var bandeja = await Bandeja();
        bandeja.EsPrimeraAsignacion.Should().BeFalse();
        bandeja.FechaLimiteDeRevision.Should().BeCloseTo(Limite, TimeSpan.FromMilliseconds(1));
        bandeja.Postulaciones.Single(p => p.PostulacionId == p1.PostulacionId.Valor)
            .Should().BeEquivalentTo(new { Validas = 2, Anuladas = 0, Minimo = 2, RequiereReasignacion = false });
    }

    [Fact]
    public async Task CA_16_2_UnSoloEvaluadorSinJustificacion_Responde422_YNoAsigna()
    {
        await Preparar();
        var p1 = Postulacion();

        var respuesta = await Asignar(_coordinador, Limite, Para(p1, null, _ana));

        respuesta.StatusCode.Should().Be(HttpStatusCode.UnprocessableEntity);
        var problema = await Problema(respuesta);
        problema.Title.Should().Be(AsignacionErrors.CodigoJustificacionRequerida);
        problema.Detail.Should().Contain("Debe justificar la excepción de evaluador único");
        (await Bandeja()).Postulaciones.Single().Validas.Should().Be(0);
    }

    [Fact]
    public async Task CA_16_3_UnEvaluadorConJustificacion_Asigna_YElMinimoPasaAUno()
    {
        await Preparar();
        var p1 = Postulacion();

        var respuesta = await Asignar(_coordinador, Limite, Para(p1, Licencia, _ana));

        respuesta.StatusCode.Should().Be(HttpStatusCode.OK);
        (await Bandeja()).Postulaciones.Single().Should()
            .BeEquivalentTo(new { Validas = 1, Minimo = 1, TieneExcepcion = true });
    }

    [Fact]
    public async Task CA_16_4_ElMiembroConConflicto_NoSeOfrece_YEnviadoDirectoSeRechaza()
    {
        await Preparar();
        var postulante = PostulanteId.Nuevo();
        var anterior = Postulacion(postulante, "José Silva");
        var p1 = Postulacion(postulante, "José Silva");
        await Sembrar(Existente(anterior, _luis, EstadoEvaluacion.Anulada, MotivoDeAnulacion.Conflicto));

        var disponibles = await _coordinador.GetFromJsonAsync<EvaluadoresDisponiblesDto>(
            $"{Asignaciones}/postulaciones/{p1.PostulacionId.Valor}/evaluadores-disponibles");
        var directo = await Asignar(_coordinador, Limite, Para(p1, null, _ana, _luis));

        disponibles!.Evaluadores.Select(e => e.Nombre).Should().Equal("Ana Pérez", "Marta Ruiz");
        directo.StatusCode.Should().Be(HttpStatusCode.UnprocessableEntity);
        (await Problema(directo)).Title.Should().Be(AsignacionErrors.CodigoEvaluadorNoDisponible);
    }

    [Fact]
    public async Task CA_16_5_LaPrimeraAsignacion_CongelaLaRubrica()
    {
        await Preparar();
        var p1 = Postulacion();

        (await Asignar(_coordinador, Limite, Para(p1, null, _ana, _luis))).EnsureSuccessStatusCode();

        (await _coordinador.GetFromJsonAsync<RubricaDto>($"{Base}/rubrica"))!.Estado.Should().Be("Congelada");
    }

    [Fact]
    public async Task CA_16_6_UnaAnuladaPorConflictoYUnaValida_ApareceComoRequiereReasignacion()
    {
        await Preparar();
        (await Asignar(_coordinador, Limite, Para(Postulacion(), null, _ana, _luis))).EnsureSuccessStatusCode();
        var p2 = Postulacion(nombre: "José Silva");
        await Sembrar(
            Existente(p2, _ana, EstadoEvaluacion.Anulada, MotivoDeAnulacion.Conflicto),
            Existente(p2, _luis, EstadoEvaluacion.Asignada));

        var bandeja = await Bandeja();

        bandeja.Postulaciones.First().Should().BeEquivalentTo(new
        {
            PostulacionId = p2.PostulacionId.Valor, Validas = 1, Anuladas = 1, RequiereReasignacion = true
        });
        bandeja.Postulaciones.Last().RequiereReasignacion.Should().BeFalse();

        (await Asignar(_coordinador, null, Para(p2, null, _marta))).EnsureSuccessStatusCode();
        (await Bandeja()).Postulaciones.Should().OnlyContain(p => !p.RequiereReasignacion);
    }

    [Fact]
    public async Task FA_4_SinEvaluadoresDisponibles_InformaQueIncorporeUnMiembroOAutoriceLaExcepcion()
    {
        await Preparar();
        var p1 = Postulacion();
        await Sembrar(
            Existente(p1, _ana, EstadoEvaluacion.Anulada, MotivoDeAnulacion.Conflicto),
            Existente(p1, _luis, EstadoEvaluacion.Anulada, MotivoDeAnulacion.Conflicto),
            Existente(p1, _marta, EstadoEvaluacion.Asignada));

        var disponibles = await _coordinador.GetFromJsonAsync<EvaluadoresDisponiblesDto>(
            $"{Asignaciones}/postulaciones/{p1.PostulacionId.Valor}/evaluadores-disponibles");

        disponibles!.Evaluadores.Should().BeEmpty();
        disponibles.Mensaje.Should().Be(EvaluadoresDisponiblesDto.MensajeSinDisponibles);
    }

    [Fact]
    public async Task RD_47_PrimeraAsignacionSinFechaLimite_Responde422()
    {
        await Preparar();

        var respuesta = await Asignar(_coordinador, null, Para(Postulacion(), null, _ana, _luis));

        respuesta.StatusCode.Should().Be(HttpStatusCode.UnprocessableEntity);
        (await Problema(respuesta)).Title.Should().Be(CicloErrors.FechaLimiteRequerida.Codigo);
    }

    [Fact]
    public async Task FA_5_ConLaRubricaEnBorrador_Responde422()
    {
        var respuesta = await Asignar(_coordinador, Limite, Para(Postulacion(), null, _ana, _luis));

        respuesta.StatusCode.Should().Be(HttpStatusCode.UnprocessableEntity);
        (await Problema(respuesta)).Title.Should().Be(CicloErrors.RubricaNoVigente.Codigo);
    }

    [Fact]
    public async Task RD_46_CicloDeOtroPrograma_Responde404()
    {
        var otroPrograma = ProgramaId.Nuevo();
        var cliente = _api.ComoCoordinador(otroPrograma);

        var respuesta = await cliente.GetAsync($"/api/evaluacion/programas/{otroPrograma.Valor}/ciclos/{_ciclo.Valor}/asignaciones");

        respuesta.StatusCode.Should().Be(HttpStatusCode.NotFound);
    }

    [Fact]
    public async Task SinAsignaciones_Responde400()
    {
        var respuesta = await _coordinador.PostAsJsonAsync(Asignaciones, new { fechaLimiteDeRevision = Limite });

        respuesta.StatusCode.Should().Be(HttpStatusCode.BadRequest);
    }

    // ── 5.2 Autorización (RF-37, D-A2-06) ──

    public static TheoryData<string> AccesosNegados => new() { "OtroCoordinador", "MiembroDelComite", "Sin2FA" };

    [Theory]
    [MemberData(nameof(AccesosNegados))]
    public async Task SoloElCoordinadorResponsableCon2FA_PuedeAsignar(string caso)
    {
        await Preparar();
        var p1 = Postulacion();
        var token = caso switch
        {
            "OtroCoordinador" => ApiDePrueba.Token(UsuarioId.Nuevo(), new[] { "Coordinador" }, new[] { ProgramaId.Nuevo() }),
            "MiembroDelComite" => ApiDePrueba.Token(_ana.UsuarioId, new[] { "MiembroDelComite" }, new[] { _programa }),
            _ => ApiDePrueba.Token(UsuarioId.Nuevo(), new[] { "Coordinador" }, new[] { _programa }, conSegundoFactor: false)
        };
        var cliente = _api.ConToken(token);

        var asignar = await Asignar(cliente, Limite, Para(p1, null, _ana, _luis));
        var bandeja = await cliente.GetAsync(Asignaciones);

        asignar.StatusCode.Should().Be(HttpStatusCode.Forbidden);
        bandeja.StatusCode.Should().Be(HttpStatusCode.Forbidden);
        (await Bandeja()).Postulaciones.Single().Validas.Should().Be(0);
    }
}
