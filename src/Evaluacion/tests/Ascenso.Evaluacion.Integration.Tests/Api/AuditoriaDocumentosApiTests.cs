using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text;
using Ascenso.Evaluacion.Application.Abstracciones;
using Ascenso.Evaluacion.Application.Asignaciones;
using Ascenso.Evaluacion.Application.MisEvaluaciones;
using Ascenso.Evaluacion.Application.Rankings;
using Ascenso.Evaluacion.Domain.Comites;
using Ascenso.Evaluacion.Domain.Comun;
using Ascenso.Evaluacion.Integration.Tests.Apoyo;
using Microsoft.AspNetCore.Mvc;

namespace Ascenso.Evaluacion.Integration.Tests.Api;

/// <summary>
/// Tarea 5.3: GET /internos/auditoria/documentos/{documentoId} sirve el acta del ranking emitido y la decisión de
/// caso límite resuelto como PDF, protegido con JWT M2M Integracion y azp configurado, sin datos sensibles (RD-25).
/// </summary>
[Collection(ColeccionBaseDeDatos.Nombre)]
public sealed class AuditoriaDocumentosApiTests : IDisposable
{
    private const string Ruta = "/internos/auditoria/documentos";
    private const string MisEvaluaciones = "/api/evaluacion/mis-evaluaciones";
    private static readonly DateTimeOffset Apertura = new(2026, 11, 10, 8, 0, 0, TimeSpan.Zero);

    private readonly BaseDeDatosFixture _bd;
    private readonly ApiDePrueba _api;

    public AuditoriaDocumentosApiTests(BaseDeDatosFixture bd)
    {
        _bd = bd;
        _api = new ApiDePrueba(bd);
    }

    public void Dispose() => _api.Dispose();

    private HttpClient Reporteria(string? azp = null) =>
        _api.ConToken(ApiDePrueba.Token(
            UsuarioId.Nuevo(), ["Integracion"], Array.Empty<ProgramaId>(), conSegundoFactor: false,
            clienteAutorizado: azp ?? ApiDePrueba.ClienteAuditoria));

    private sealed record Escenario(ProgramaId Programa, CicloId Ciclo, RankingDto Ranking, Guid CasoLimiteId);

    private async Task<Escenario> PrepararEscenario(bool resolverCaso, bool emitirRanking)
    {
        var programa = ProgramaId.Nuevo();
        var ciclo = _bd.Ciclo(programa, Apertura);
        var coordinador = _api.ComoCoordinador(programa);
        var baseCiclo = $"/api/evaluacion/programas/{programa.Valor}/ciclos/{ciclo.Valor}";
        var ana = _bd.Candidato("Ana Auditoría", TipoDeMiembro.Interno);
        var luis = _bd.Candidato("Luis Auditoría", TipoDeMiembro.Externo);
        var comoAna = _api.ConToken(ApiDePrueba.Token(ana.UsuarioId, ["MiembroDelComite"], []));
        var comoLuis = _api.ConToken(ApiDePrueba.Token(luis.UsuarioId, ["MiembroDelComite"], []));

        (await coordinador.PostAsJsonAsync($"/api/evaluacion/programas/{programa.Valor}/comite/miembros",
            new { usuarioIds = new[] { ana.UsuarioId.Valor, luis.UsuarioId.Valor } })).EnsureSuccessStatusCode();
        (await coordinador.PutAsJsonAsync($"{baseCiclo}/rubrica", new
        {
            criterios = new[]
            {
                new { nombre = "Mérito", descripcion = "Promedio", peso = 100m, minimo = 0m, maximo = 10m }
            },
            umbralDeDiscrepancia = 20m
        })).EnsureSuccessStatusCode();

        var datos = new[] { ("Previo", 9.0m), ("EmpateA", 7.8m), ("EmpateB", 7.8m) };
        Guid criterioId = Guid.Empty;

        for (var i = 0; i < datos.Length; i++)
        {
            var (nombre, nota) = datos[i];
            var postulacion = _bd.Postulaciones.Registrar(ciclo, programa, nombre: nombre);
            var respuestaAsignacion = await coordinador.PostAsJsonAsync($"{baseCiclo}/asignaciones", new
            {
                fechaLimiteDeRevision = i == 0 ? DateTimeOffset.UtcNow.AddDays(15) : (DateTimeOffset?)null,
                asignaciones = new[]
                {
                    new
                    {
                        postulacionId = postulacion.PostulacionId.Valor,
                        evaluadorIds = new[] { ana.UsuarioId.Valor, luis.UsuarioId.Valor }
                    }
                }
            });
            respuestaAsignacion.EnsureSuccessStatusCode();
            var asignacion = (await respuestaAsignacion.Content.ReadFromJsonAsync<AsignacionRealizadaDto>())!;
            var evaluacionAna = asignacion.Evaluaciones.Single(e => e.EvaluadorId == ana.UsuarioId.Valor).EvaluacionId;
            var evaluacionLuis = asignacion.Evaluaciones.Single(e => e.EvaluadorId == luis.UsuarioId.Valor).EvaluacionId;

            (await comoAna.PostAsync($"{MisEvaluaciones}/{evaluacionAna}/declaracion-sin-conflicto", null))
                .EnsureSuccessStatusCode();
            (await comoLuis.PostAsync($"{MisEvaluaciones}/{evaluacionLuis}/declaracion-sin-conflicto", null))
                .EnsureSuccessStatusCode();

            if (criterioId == Guid.Empty)
            {
                criterioId = (await comoAna.GetFromJsonAsync<ExpedienteParaEvaluarDto>(
                    $"{MisEvaluaciones}/{evaluacionAna}/expediente"))!.Rubrica!.Criterios[0].CriterioId;
            }

            (await comoAna.PostAsJsonAsync($"{MisEvaluaciones}/{evaluacionAna}/envio", new
            {
                notas = new[] { new { criterioId, puntuacion = nota, comentario = "Ok" } }
            })).EnsureSuccessStatusCode();
            (await comoLuis.PostAsJsonAsync($"{MisEvaluaciones}/{evaluacionLuis}/envio", new
            {
                notas = new[] { new { criterioId, puntuacion = nota, comentario = "Ok" } }
            })).EnsureSuccessStatusCode();
        }

        (await coordinador.PostAsync($"{baseCiclo}/revision/cierre", null)).EnsureSuccessStatusCode();
        _bd.Condiciones.Registrar(ciclo, cupo: 2, presupuesto: 10000m, montoPorDefecto: 1000m);
        var consolidacion = await coordinador.PostAsync($"{baseCiclo}/ranking/consolidacion", null);
        consolidacion.EnsureSuccessStatusCode();
        var ranking = (await consolidacion.Content.ReadFromJsonAsync<RankingDto>())!;
        var caso = ranking.CasosLimite.Single(c => c.Tipo == "Empate");

        if (resolverCaso)
        {
            var resolucion = await coordinador.PostAsJsonAsync(
                $"{baseCiclo}/ranking/casos-limite/{caso.CasoLimiteId}/resolucion", new
                {
                    seleccionadas = new[]
                    {
                        new
                        {
                            postulacionId = caso.PostulacionesInvolucradas[0],
                            justificacion = "Seleccion por trayectoria"
                        }
                    },
                    ordenListaDeEspera = Array.Empty<Guid>(),
                    justificacionGeneral = "Acta del comite"
                });
            resolucion.EnsureSuccessStatusCode();
            ranking = (await resolucion.Content.ReadFromJsonAsync<RankingDto>())!;
        }

        if (emitirRanking)
        {
            var emision = await coordinador.PostAsJsonAsync($"{baseCiclo}/ranking/emision", new
            {
                vigenciaListaDeEspera = DateOnly.FromDateTime(DateTime.UtcNow.AddDays(30))
            });
            emision.EnsureSuccessStatusCode();
        }

        return new Escenario(programa, ciclo, ranking, caso.CasoLimiteId);
    }

    [Fact]
    public async Task ActaEmitidaYCasoLimiteResuelto_SeDescarganComoPdfValido_SinDatosSensibles()
    {
        var escenario = await PrepararEscenario(resolverCaso: true, emitirRanking: true);
        var cliente = Reporteria();

        var acta = await cliente.GetAsync($"{Ruta}/{escenario.Ciclo.Valor}");
        acta.StatusCode.Should().Be(HttpStatusCode.OK);
        acta.Content.Headers.ContentType!.MediaType.Should().Be("application/pdf");
        acta.Content.Headers.GetValues("Content-Disposition").Single()
            .Should().StartWith("attachment").And.Contain($"acta-comite-{escenario.Ciclo.Valor:D}.pdf");
        var textoActa = Encoding.Latin1.GetString(await acta.Content.ReadAsByteArrayAsync());
        textoActa.Should().StartWith("%PDF-1.4").And.Contain(escenario.Ciclo.Valor.ToString("D"))
            .And.Contain(escenario.Programa.Valor.ToString("D"))
            .And.Contain(escenario.Ranking.Posiciones[0].PostulacionId.ToString("D"));
        textoActa.ToLowerInvariant().Should().NotContain("identificacion")
            .And.NotContain("ingresofamiliar").And.NotContain("composicionfamiliar");

        var caso = await cliente.GetAsync($"{Ruta}/{escenario.CasoLimiteId}");
        caso.StatusCode.Should().Be(HttpStatusCode.OK);
        caso.Content.Headers.ContentType!.MediaType.Should().Be("application/pdf");
        caso.Content.Headers.GetValues("Content-Disposition").Single()
            .Should().StartWith("attachment").And.Contain($"caso-limite-{escenario.CasoLimiteId:D}.pdf");
        var textoCaso = Encoding.Latin1.GetString(await caso.Content.ReadAsByteArrayAsync());
        textoCaso.Should().StartWith("%PDF-1.4").And.Contain(escenario.CasoLimiteId.ToString("D"))
            .And.Contain("Empate").And.Contain("Seleccion por trayectoria").And.Contain("Acta del comite");
        textoCaso.ToLowerInvariant().Should().NotContain("identificacion")
            .And.NotContain("ingresofamiliar").And.NotContain("composicionfamiliar");
    }

    [Fact]
    public async Task RankingPreliminarOCasoLimitePendienteOIdInexistente_Responde404()
    {
        var escenario = await PrepararEscenario(resolverCaso: false, emitirRanking: false);
        var cliente = Reporteria();

        (await cliente.GetAsync($"{Ruta}/{escenario.Ciclo.Valor}")).StatusCode
            .Should().Be(HttpStatusCode.NotFound);
        (await cliente.GetAsync($"{Ruta}/{escenario.CasoLimiteId}")).StatusCode
            .Should().Be(HttpStatusCode.NotFound);
        (await cliente.GetAsync($"{Ruta}/{Guid.NewGuid()}")).StatusCode
            .Should().Be(HttpStatusCode.NotFound);
    }

    [Fact]
    public async Task Autorizacion_401SinToken_403RolOAzpIncorrecto_400GuidVacio()
    {
        var ruta = $"{Ruta}/{Guid.NewGuid()}";

        (await _api.CreateClient().GetAsync(ruta)).StatusCode.Should().Be(HttpStatusCode.Unauthorized);

        var rolIncorrecto = _api.ConToken(ApiDePrueba.Token(
            UsuarioId.Nuevo(), ["Coordinador"], [ProgramaId.Nuevo()]));
        (await rolIncorrecto.GetAsync(ruta)).StatusCode.Should().Be(HttpStatusCode.Forbidden);

        var azpIncorrecto = Reporteria("otro-cliente");
        (await azpIncorrecto.GetAsync(ruta)).StatusCode.Should().Be(HttpStatusCode.Forbidden);

        var valido = Reporteria();
        var vacio = await valido.GetAsync($"{Ruta}/{Guid.Empty}");
        vacio.StatusCode.Should().Be(HttpStatusCode.BadRequest);
        (await vacio.Content.ReadFromJsonAsync<ProblemDetails>()).Should().NotBeNull();
    }
}
