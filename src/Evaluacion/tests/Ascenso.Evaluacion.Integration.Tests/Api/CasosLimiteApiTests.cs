using System.Net;
using System.Net.Http.Json;
using Ascenso.Evaluacion.Application.Asignaciones;
using Ascenso.Evaluacion.Application.MisEvaluaciones;
using Ascenso.Evaluacion.Application.Rankings;
using Ascenso.Evaluacion.Application.Rankings.CasosLimite;
using Ascenso.Evaluacion.Domain.Comites;
using Ascenso.Evaluacion.Domain.Comun;
using Ascenso.Evaluacion.Domain.Rankings;
using Ascenso.Evaluacion.Integration.Tests.Apoyo;
using Microsoft.AspNetCore.Mvc;
using NSubstitute;

namespace Ascenso.Evaluacion.Integration.Tests.Api;

/// <summary>
/// HU-23 de punta a punta por HTTP: consulta y resolución de casos límite por Coordinador o Jefatura con 2FA,
/// conflicto de interés, validaciones, bloqueo de emisión y emisión posterior (CA-23.1 a CA-23.6, FA-1 a FA-5,
/// RD-96 a RD-101).
/// </summary>
[Collection(ColeccionBaseDeDatos.Nombre)]
public sealed class CasosLimiteApiTests : IDisposable
{
    private const string MisEvaluaciones = "/api/evaluacion/mis-evaluaciones";
    private static readonly DateTimeOffset Apertura = new(2026, 11, 10, 8, 0, 0, TimeSpan.Zero);

    private readonly BaseDeDatosFixture _bd;
    private readonly ApiDePrueba _api;
    private readonly ProgramaId _programa = ProgramaId.Nuevo();
    private readonly CicloId _ciclo;
    private readonly UsuarioId _coordinadorId = UsuarioId.Nuevo();
    private readonly HttpClient _coordinador;
    private readonly MiembroCandidato _ana;
    private readonly MiembroCandidato _luis;
    private readonly MiembroCandidato _carla;
    private readonly HttpClient _comoAna;
    private readonly HttpClient _comoLuis;

    public CasosLimiteApiTests(BaseDeDatosFixture bd)
    {
        _bd = bd;
        _api = new ApiDePrueba(bd);
        _ciclo = bd.Ciclo(_programa, Apertura);
        _coordinador = _api.ConToken(ApiDePrueba.Token(_coordinadorId, ["Coordinador"], [_programa]));
        _ana = bd.Candidato("Ana Jefatura", TipoDeMiembro.Interno);
        _luis = bd.Candidato("Luis Gómez", TipoDeMiembro.Externo);
        _carla = bd.Candidato("Carla Ruiz", TipoDeMiembro.Externo);
        _comoAna = _api.ConToken(ApiDePrueba.Token(_ana.UsuarioId, ["MiembroDelComite"], Array.Empty<ProgramaId>()));
        _comoLuis = _api.ConToken(ApiDePrueba.Token(_luis.UsuarioId, ["MiembroDelComite"], Array.Empty<ProgramaId>()));
    }

    public void Dispose() => _api.Dispose();

    private string Base => $"/api/evaluacion/programas/{_programa.Valor}/ciclos/{_ciclo.Valor}";
    private string RutaCasos => $"{Base}/ranking/casos-limite";

    // ── CA-23.1, CA-23.6 y emisión posterior ──

    [Fact]
    public async Task CA_23_1_Y_CA_23_6_CoordinadorConsultaResuelveEmpateYEmiteElRanking()
    {
        await PrepararComun();
        var posts = await RegistrarPosts(("Previo", 8.5m, 8.5m), ("E1", 7.85m, 7.85m),
            ("E2", 7.85m, 7.85m), ("E3", 7.85m, 7.85m));
        _bd.Condiciones.Registrar(_ciclo, cupo: 2, presupuesto: 10000m, montoPorDefecto: 1000m);
        var ranking = await Consolidar();
        var caso = ranking.CasosLimite.Single(c => c.Tipo == "Empate");
        var involucradas = caso.PostulacionesInvolucradas;
        var seleccionada = involucradas[1];
        var esperaPrimera = involucradas[0];
        var esperaSegunda = involucradas[2];

        var detalle = await _coordinador.GetFromJsonAsync<CasoLimiteDetalleDto>($"{RutaCasos}/{caso.CasoLimiteId}");
        detalle!.Tipo.Should().Be("Empate");
        detalle.CuposEnDisputa.Should().Be(1);
        detalle.Involucradas.Should().HaveCount(3);
        detalle.Involucradas.Should().OnlyContain(p => p.PuntajeConsolidado == 78.50m);
        detalle.Involucradas.SelectMany(p => p.Evaluaciones)
            .Should().OnlyContain(e => e.Notas.Any(n => n.Comentario == "Ok"));

        var resolucion = await _coordinador.PostAsJsonAsync($"{RutaCasos}/{caso.CasoLimiteId}/resolucion", new
        {
            seleccionadas = new[] { new { postulacionId = seleccionada, justificacion = "Acta 23" } },
            ordenListaDeEspera = new[] { esperaPrimera, esperaSegunda },
            justificacionGeneral = "Decisión del comité"
        });

        resolucion.StatusCode.Should().Be(HttpStatusCode.OK);
        var actualizado = (await resolucion.Content.ReadFromJsonAsync<RankingDto>())!;
        var resuelto = actualizado.CasosLimite.Single(c => c.CasoLimiteId == caso.CasoLimiteId);
        resuelto.Resuelto.Should().BeTrue();
        resuelto.Resolucion!.Rol.Should().Be("Coordinador");
        resuelto.Resolucion.Seleccionadas.Should().Equal(seleccionada);
        actualizado.Posiciones.Single(p => p.PostulacionId == seleccionada).Ubicacion.Should().Be("DentroDelCorte");
        actualizado.Posiciones.Single(p => p.PostulacionId == seleccionada).Posicion.Should().Be(2);
        actualizado.Posiciones.Single(p => p.PostulacionId == esperaPrimera).Posicion.Should().Be(3);

        var emision = await _coordinador.PostAsJsonAsync($"{Base}/ranking/emision",
            new { vigenciaListaDeEspera = DateOnly.FromDateTime(DateTime.UtcNow.AddDays(30)) });
        emision.StatusCode.Should().Be(HttpStatusCode.OK, "resolver el empate desbloquea la emisión");
    }

    // ── CA-23.5: Jefatura y miembro sin jefatura ──

    [Fact]
    public async Task CA_23_5_JefaturaActivaConsultaRankingYResuelve_200()
    {
        await PrepararComun();
        await RegistrarPosts(("Previo", 8.5m, 8.5m), ("E1", 7.85m, 7.85m),
            ("E2", 7.85m, 7.85m), ("E3", 7.85m, 7.85m));
        _bd.Condiciones.Registrar(_ciclo, cupo: 2, presupuesto: 10000m, montoPorDefecto: 1000m);
        var ranking = await Consolidar();
        var caso = ranking.CasosLimite.Single(c => c.Tipo == "Empate");

        (await _comoAna.GetAsync($"{Base}/ranking")).StatusCode.Should().Be(HttpStatusCode.OK);
        (await _comoAna.GetAsync($"{RutaCasos}/{caso.CasoLimiteId}")).StatusCode.Should().Be(HttpStatusCode.OK);

        var resolucion = await _comoAna.PostAsJsonAsync($"{RutaCasos}/{caso.CasoLimiteId}/resolucion", new
        {
            seleccionadas = new[]
            {
                new { postulacionId = caso.PostulacionesInvolucradas[1], justificacion = "Acta de la Jefatura" }
            },
            ordenListaDeEspera = new[]
            {
                caso.PostulacionesInvolucradas[0], caso.PostulacionesInvolucradas[2]
            },
            justificacionGeneral = (string?)null
        });

        resolucion.StatusCode.Should().Be(HttpStatusCode.OK);
        var actualizado = (await resolucion.Content.ReadFromJsonAsync<RankingDto>())!;
        actualizado.CasosLimite.Single().Resolucion!.Rol.Should().Be("JefaturaDelComite");
    }

    [Fact]
    public async Task CA_23_5_MiembroDelComiteSinJefatura_403EnConsultaYResolucion()
    {
        await PrepararComun();
        await RegistrarPosts(("Previo", 8.5m, 8.5m), ("E1", 7.85m, 7.85m),
            ("E2", 7.85m, 7.85m), ("E3", 7.85m, 7.85m));
        _bd.Condiciones.Registrar(_ciclo, cupo: 2, presupuesto: 10000m, montoPorDefecto: 1000m);
        var ranking = await Consolidar();
        var caso = ranking.CasosLimite.Single(c => c.Tipo == "Empate");

        (await _comoLuis.GetAsync($"{Base}/ranking")).StatusCode.Should().Be(HttpStatusCode.Forbidden);
        (await _comoLuis.GetAsync($"{RutaCasos}/{caso.CasoLimiteId}")).StatusCode.Should().Be(HttpStatusCode.Forbidden);
        (await _comoLuis.PostAsJsonAsync($"{RutaCasos}/{caso.CasoLimiteId}/resolucion", new
        {
            seleccionadas = new[] { new { postulacionId = caso.PostulacionesInvolucradas[0], justificacion = "Acta" } },
            ordenListaDeEspera = Array.Empty<Guid>(),
            justificacionGeneral = (string?)null
        })).StatusCode.Should().Be(HttpStatusCode.Forbidden);

        var sinResolver = await _coordinador.GetFromJsonAsync<RankingDto>($"{Base}/ranking");
        sinResolver!.CasosLimite.Single().Resuelto.Should().BeFalse();
    }

    // ── Autorización: 401, sin 2FA, otro programa, otro ciclo ──

    [Fact]
    public async Task Autorizacion_SinToken401_Sin2FA403_OtroPrograma403_YCicloAjeno404()
    {
        await PrepararComun();
        await RegistrarPosts(("Previo", 8.5m, 8.5m), ("E1", 7.85m, 7.85m),
            ("E2", 7.85m, 7.85m), ("E3", 7.85m, 7.85m));
        _bd.Condiciones.Registrar(_ciclo, cupo: 2, presupuesto: 10000m, montoPorDefecto: 1000m);
        var ranking = await Consolidar();
        var caso = ranking.CasosLimite.Single(c => c.Tipo == "Empate");

        var sin2fa = _api.ConToken(ApiDePrueba.Token(
            UsuarioId.Nuevo(), ["Coordinador"], [_programa], conSegundoFactor: false));
        var otroPrograma = ProgramaId.Nuevo();
        var otroCoordinador = _api.ConToken(ApiDePrueba.Token(
            UsuarioId.Nuevo(), ["Coordinador"], [otroPrograma]));

        (await _api.CreateClient().GetAsync($"{Base}/ranking")).StatusCode.Should().Be(HttpStatusCode.Unauthorized);
        (await _api.CreateClient().GetAsync($"{RutaCasos}/{caso.CasoLimiteId}")).StatusCode
            .Should().Be(HttpStatusCode.Unauthorized);
        (await sin2fa.GetAsync($"{Base}/ranking")).StatusCode.Should().Be(HttpStatusCode.Forbidden);
        (await sin2fa.GetAsync($"{RutaCasos}/{caso.CasoLimiteId}")).StatusCode.Should().Be(HttpStatusCode.Forbidden);
        (await otroCoordinador.GetAsync($"{RutaCasos}/{caso.CasoLimiteId}")).StatusCode
            .Should().Be(HttpStatusCode.Forbidden);
        (await otroCoordinador.PostAsJsonAsync($"{RutaCasos}/{caso.CasoLimiteId}/resolucion", CuerpoVacio()))
            .StatusCode.Should().Be(HttpStatusCode.Forbidden);

        // La Jefatura de otro programa no es jefatura de este: 403 al usar este programa.
        var otroMiembro = _bd.Candidato("Otra Jefa", TipoDeMiembro.Interno);
        var comoOtroMiembro = _api.ConToken(ApiDePrueba.Token(
            otroMiembro.UsuarioId, ["MiembroDelComite"], Array.Empty<ProgramaId>()));
        (await comoOtroMiembro.GetAsync($"{RutaCasos}/{caso.CasoLimiteId}")).StatusCode
            .Should().Be(HttpStatusCode.Forbidden);

        // Ciclo que no pertenece al programa indicado: 404.
        (await _coordinador.GetAsync(
            $"/api/evaluacion/programas/{_programa.Valor}/ciclos/{CicloId.Nuevo().Valor}/ranking/casos-limite/{caso.CasoLimiteId}"))
            .StatusCode.Should().Be(HttpStatusCode.NotFound);
    }

    [Fact]
    public async Task JefaturaActiva_BloqueadaEnConsolidacionEmisionYEndpointsDeHu22_403()
    {
        await PrepararComun();
        await RegistrarPosts(("Previo", 8.5m, 8.5m), ("E1", 8.0m, 8.0m));

        (await _comoAna.PostAsync($"{Base}/ranking/consolidacion", null)).StatusCode
            .Should().Be(HttpStatusCode.Forbidden);
        (await _comoAna.PostAsJsonAsync($"{Base}/ranking/emision",
            new { vigenciaListaDeEspera = DateOnly.FromDateTime(DateTime.UtcNow.AddDays(30)) }))
            .StatusCode.Should().Be(HttpStatusCode.Forbidden);
        (await _comoAna.GetAsync(
            $"{Base}/ranking/postulaciones/{Guid.NewGuid()}/discrepancia")).StatusCode
            .Should().Be(HttpStatusCode.Forbidden);
        (await _comoAna.PostAsJsonAsync(
            $"{Base}/ranking/postulaciones/{Guid.NewGuid()}/confirmacion-puntaje",
            new { justificacion = "Acta" })).StatusCode.Should().Be(HttpStatusCode.Forbidden);
    }

    // ── Validaciones FA-2, FA-3 y FA-5 ──

    [Fact]
    public async Task CA_23_2_Y_FA_3_ResolucionInvalida_422SinResolverElCaso()
    {
        await PrepararComun();
        await RegistrarPosts(("Previo", 8.5m, 8.5m), ("E1", 7.85m, 7.85m),
            ("E2", 7.85m, 7.85m), ("E3", 7.85m, 7.85m));
        _bd.Condiciones.Registrar(_ciclo, cupo: 2, presupuesto: 10000m, montoPorDefecto: 1000m);
        var ranking = await Consolidar();
        var caso = ranking.CasosLimite.Single(c => c.Tipo == "Empate");

        var sinSeleccion = await _coordinador.PostAsJsonAsync($"{RutaCasos}/{caso.CasoLimiteId}/resolucion",
            new { seleccionadas = Array.Empty<object>(), ordenListaDeEspera = Array.Empty<Guid>(), justificacionGeneral = (string?)null });
        sinSeleccion.StatusCode.Should().Be(HttpStatusCode.UnprocessableEntity);
        (await Problema(sinSeleccion)).Title.Should().Be(RankingErrors.CantidadDeSeleccionadasInvalida.Codigo);

        var sinJustificacion = await _coordinador.PostAsJsonAsync($"{RutaCasos}/{caso.CasoLimiteId}/resolucion", new
        {
            seleccionadas = new[] { new { postulacionId = caso.PostulacionesInvolucradas[0], justificacion = "   " } },
            ordenListaDeEspera = Array.Empty<Guid>(),
            justificacionGeneral = (string?)null
        });
        sinJustificacion.StatusCode.Should().Be(HttpStatusCode.UnprocessableEntity);
        var problema = await Problema(sinJustificacion);
        problema.Title.Should().Be(RankingErrors.JustificacionDeDecisionFinalRequerida.Codigo);
        problema.Detail.Should().Be("Es obligatorio justificar la decisión final");

        var sinResolver = await _coordinador.GetFromJsonAsync<RankingDto>($"{Base}/ranking");
        sinResolver!.CasosLimite.Single().Resuelto.Should().BeFalse();
    }

    [Fact]
    public async Task FA_5_Empate_SeleccionExcedeElPresupuesto_422IndicandoElMonto()
    {
        await PrepararComun();
        var posts = await RegistrarPosts(("Previo", 9.0m, 9.0m), ("Caro", 8.0m, 8.0m),
            ("Medio", 8.0m, 8.0m), ("Barato", 8.0m, 8.0m));
        _bd.Condiciones.Registrar(_ciclo, cupo: 3, presupuesto: 2000m, montoPorDefecto: 1000m,
            montosPorPostulacion: new Dictionary<PostulacionId, decimal>
            {
                [new PostulacionId(posts[0].PostulacionId)] = 500m,
                [new PostulacionId(posts[1].PostulacionId)] = 1000m,
                [new PostulacionId(posts[2].PostulacionId)] = 900m,
                [new PostulacionId(posts[3].PostulacionId)] = 600m
            });
        var ranking = await Consolidar();
        var caso = ranking.CasosLimite.Single(c => c.Tipo == "Empate");
        caso.CuposEnDisputa.Should().Be(2);

        var resp = await _coordinador.PostAsJsonAsync($"{RutaCasos}/{caso.CasoLimiteId}/resolucion", new
        {
            seleccionadas = new[]
            {
                new { postulacionId = posts[1].PostulacionId, justificacion = "Caro" },
                new { postulacionId = posts[2].PostulacionId, justificacion = "Medio" }
            },
            ordenListaDeEspera = Array.Empty<Guid>(),
            justificacionGeneral = (string?)null
        });

        resp.StatusCode.Should().Be(HttpStatusCode.UnprocessableEntity);
        var problema = await Problema(resp);
        problema.Title.Should().Be(RankingErrors.PresupuestoInsuficienteParaSeleccion(1500m).Codigo);
        problema.Detail.Should().Contain("1500.00");
    }

    // ── FA-1 y CA-23.4: presupuesto insuficiente ──

    [Fact]
    public async Task FA_1_Y_CA_23_4_PresupuestoInsuficiente_ConsultaCandidatasYResuelveConPosterior()
    {
        await PrepararComun();
        var posts = await RegistrarPosts(("P1", 9.5m, 9.5m), ("P2", 9.0m, 9.0m),
            ("P3", 8.5m, 8.5m), ("P4", 7.0m, 7.0m));
        _bd.Condiciones.Registrar(_ciclo, cupo: 3, presupuesto: 2800m, montoPorDefecto: 1000m,
            montosPorPostulacion: new Dictionary<PostulacionId, decimal>
            {
                [new PostulacionId(posts[3].PostulacionId)] = 700m
            });
        var ranking = await Consolidar();
        var caso = ranking.CasosLimite.Single(c => c.Tipo == "PresupuestoInsuficiente");

        var detalle = await _coordinador.GetFromJsonAsync<CasoLimiteDetalleDto>($"{RutaCasos}/{caso.CasoLimiteId}");
        detalle!.PresupuestoRestante.Should().Be(800m);
        detalle.Involucradas.Should().ContainSingle().Which.PostulacionId.Should().Be(posts[2].PostulacionId);
        detalle.CandidatasQueCaben.Should().ContainSingle()
            .Which.PostulacionId.Should().Be(posts[3].PostulacionId);

        var resp = await _coordinador.PostAsJsonAsync($"{RutaCasos}/{caso.CasoLimiteId}/resolucion", new
        {
            seleccionadas = new[]
            {
                new { postulacionId = posts[3].PostulacionId, justificacion = "Cabe en el presupuesto" }
            },
            ordenListaDeEspera = Array.Empty<Guid>(),
            justificacionGeneral = (string?)null
        });
        resp.StatusCode.Should().Be(HttpStatusCode.OK);
        var actualizado = (await resp.Content.ReadFromJsonAsync<RankingDto>())!;
        actualizado.CasosLimite.Single().Resuelto.Should().BeTrue();
        actualizado.Posiciones.Single(p => p.PostulacionId == posts[3].PostulacionId).Ubicacion
            .Should().Be("DentroDelCorte");
        actualizado.Posiciones.Where(p => p.Ubicacion == "ListaDeEspera")
            .OrderBy(p => p.Posicion).First().PostulacionId.Should().Be(posts[2].PostulacionId);
    }

    [Fact]
    public async Task FA_1_DejarElCupoSinAsignar_ConJustificacionGeneral_200()
    {
        await PrepararComun();
        var posts = await RegistrarPosts(("P1", 9.5m, 9.5m), ("P2", 9.0m, 9.0m),
            ("P3", 8.5m, 8.5m), ("P4", 7.0m, 7.0m));
        _bd.Condiciones.Registrar(_ciclo, cupo: 3, presupuesto: 2800m, montoPorDefecto: 1000m,
            montosPorPostulacion: new Dictionary<PostulacionId, decimal>
            {
                [new PostulacionId(posts[3].PostulacionId)] = 700m
            });
        var ranking = await Consolidar();
        var caso = ranking.CasosLimite.Single(c => c.Tipo == "PresupuestoInsuficiente");

        var resp = await _coordinador.PostAsJsonAsync($"{RutaCasos}/{caso.CasoLimiteId}/resolucion", new
        {
            seleccionadas = Array.Empty<object>(),
            ordenListaDeEspera = Array.Empty<Guid>(),
            justificacionGeneral = "Ninguna candidata cumple el perfil"
        });

        resp.StatusCode.Should().Be(HttpStatusCode.OK);
        var actualizado = (await resp.Content.ReadFromJsonAsync<RankingDto>())!;
        var resuelto = actualizado.CasosLimite.Single();
        resuelto.Resuelto.Should().BeTrue();
        resuelto.Resolucion!.Seleccionadas.Should().BeEmpty();
        resuelto.Resolucion.JustificacionGeneral.Should().Be("Ninguna candidata cumple el perfil");
    }

    // ── Caso ya resuelto, FA-4 y 422 ──

    [Fact]
    public async Task CasoYaResuelto_Y_ConflictoDelCoordinador_SeRechazan()
    {
        await PrepararComun();
        var posts = await RegistrarPosts(("Previo", 8.5m, 8.5m), ("E1", 7.85m, 7.85m),
            ("E2", 7.85m, 7.85m), ("E3", 7.85m, 7.85m));
        _bd.Condiciones.Registrar(_ciclo, cupo: 2, presupuesto: 10000m, montoPorDefecto: 1000m);
        var ranking = await Consolidar();
        var caso = ranking.CasosLimite.Single(c => c.Tipo == "Empate");

        var cuerpo = new
        {
            seleccionadas = new[]
            {
                new { postulacionId = caso.PostulacionesInvolucradas[1], justificacion = "Acta" }
            },
            ordenListaDeEspera = new[]
            {
                caso.PostulacionesInvolucradas[0], caso.PostulacionesInvolucradas[2]
            },
            justificacionGeneral = (string?)null
        };

        (await _coordinador.PostAsJsonAsync($"{RutaCasos}/{caso.CasoLimiteId}/resolucion", cuerpo))
            .StatusCode.Should().Be(HttpStatusCode.OK);

        var segunda = await _coordinador.PostAsJsonAsync($"{RutaCasos}/{caso.CasoLimiteId}/resolucion", cuerpo);
        segunda.StatusCode.Should().Be(HttpStatusCode.UnprocessableEntity);
        (await Problema(segunda)).Title.Should().Be(RankingErrors.CasoLimiteYaResuelto.Codigo);
    }

    [Fact]
    public async Task FA_4_CoordinadorConConflicto_ConsultaYResolucion403()
    {
        await PrepararComun();
        var posts = await RegistrarPosts(("Previo", 8.5m, 8.5m), ("E1", 7.85m, 7.85m),
            ("E2", 7.85m, 7.85m), ("E3", 7.85m, 7.85m));
        _bd.Condiciones.Registrar(_ciclo, cupo: 2, presupuesto: 10000m, montoPorDefecto: 1000m);
        var ranking = await Consolidar();
        var caso = ranking.CasosLimite.Single(c => c.Tipo == "Empate");

        _bd.ConflictosDelCoordinador.Obtener(_coordinadorId, new PostulanteId(posts[1].PostulanteId),
                Arg.Any<CancellationToken>())
            .Returns(Result.Exito(new ConflictosDelDecisor(new PostulanteId(posts[1].PostulanteId))));

        (await _coordinador.GetAsync($"{RutaCasos}/{caso.CasoLimiteId}")).StatusCode
            .Should().Be(HttpStatusCode.Forbidden);
        (await _coordinador.PostAsJsonAsync($"{RutaCasos}/{caso.CasoLimiteId}/resolucion", new
        {
            seleccionadas = new[]
            {
                new { postulacionId = caso.PostulacionesInvolucradas[1], justificacion = "Acta" }
            },
            ordenListaDeEspera = Array.Empty<Guid>(),
            justificacionGeneral = (string?)null
        })).StatusCode.Should().Be(HttpStatusCode.Forbidden);

        var sinCambios = await _coordinador.GetFromJsonAsync<RankingDto>($"{Base}/ranking");
        sinCambios!.CasosLimite.Single().Resuelto.Should().BeFalse();
    }

    [Fact]
    public async Task FA_4_ConflictoConLaPosteriorSeleccionada_Resolucion403()
    {
        await PrepararComun();
        var posts = await RegistrarPosts(("P1", 9.5m, 9.5m), ("P2", 9.0m, 9.0m),
            ("P3", 8.5m, 8.5m), ("P4", 7.0m, 7.0m));
        _bd.Condiciones.Registrar(_ciclo, cupo: 3, presupuesto: 2800m, montoPorDefecto: 1000m,
            montosPorPostulacion: new Dictionary<PostulacionId, decimal>
            {
                [new PostulacionId(posts[3].PostulacionId)] = 700m
            });
        var ranking = await Consolidar();
        var caso = ranking.CasosLimite.Single(c => c.Tipo == "PresupuestoInsuficiente");

        _bd.ConflictosDelCoordinador.Obtener(_coordinadorId, new PostulanteId(posts[3].PostulanteId),
                Arg.Any<CancellationToken>())
            .Returns(Result.Exito(new ConflictosDelDecisor(new PostulanteId(posts[3].PostulanteId))));

        var resp = await _coordinador.PostAsJsonAsync($"{RutaCasos}/{caso.CasoLimiteId}/resolucion", new
        {
            seleccionadas = new[]
            {
                new { postulacionId = posts[3].PostulacionId, justificacion = "Cabe en el presupuesto" }
            },
            ordenListaDeEspera = Array.Empty<Guid>(),
            justificacionGeneral = (string?)null
        });

        resp.StatusCode.Should().Be(HttpStatusCode.Forbidden,
            "RD-100 prohíbe decidir con conflicto sobre cualquier postulación seleccionada");
        var sinCambios = await _coordinador.GetFromJsonAsync<RankingDto>($"{Base}/ranking");
        sinCambios!.CasosLimite.Single().Resuelto.Should().BeFalse();
    }

    // ── Apoyo ──

    private static object CuerpoVacio() => new
    {
        seleccionadas = Array.Empty<object>(),
        ordenListaDeEspera = Array.Empty<Guid>(),
        justificacionGeneral = (string?)null
    };

    private static async Task<ProblemDetails> Problema(HttpResponseMessage r) =>
        (await r.Content.ReadFromJsonAsync<ProblemDetails>())!;

    private async Task PrepararComun()
    {
        (await _coordinador.PostAsJsonAsync($"/api/evaluacion/programas/{_programa.Valor}/comite/miembros",
            new { usuarioIds = new[] { _ana.UsuarioId.Valor, _luis.UsuarioId.Valor, _carla.UsuarioId.Valor } }))
            .EnsureSuccessStatusCode();
        (await _coordinador.PutAsJsonAsync($"/api/evaluacion/programas/{_programa.Valor}/comite/jefatura",
            new { usuarioId = _ana.UsuarioId.Valor })).EnsureSuccessStatusCode();
        (await _coordinador.PutAsJsonAsync($"{Base}/rubrica", new
        {
            criterios = new[] { new { nombre = "Mérito", descripcion = "Promedio", peso = 100m, minimo = 0m, maximo = 10m } },
            umbralDeDiscrepancia = 20m,
            puntajeMinimoDeAprobacion = (decimal?)null
        })).EnsureSuccessStatusCode();
    }

    private async Task<List<(Guid PostulacionId, Guid PostulanteId)>> RegistrarPosts(
        params (string Nombre, decimal NotaAna, decimal NotaLuis)[] postulaciones)
    {
        var resultado = new List<(Guid, Guid)>();
        Guid criterioId = Guid.Empty;

        for (var i = 0; i < postulaciones.Length; i++)
        {
            var (nombre, notaAna, notaLuis) = postulaciones[i];
            var post = _bd.Postulaciones.Registrar(_ciclo, _programa, nombre: nombre);

            var respAsig = await _coordinador.PostAsJsonAsync($"{Base}/asignaciones", new
            {
                fechaLimiteDeRevision = i == 0 ? DateTimeOffset.UtcNow.AddDays(15) : (DateTimeOffset?)null,
                asignaciones = new[]
                {
                    new
                    {
                        postulacionId = post.PostulacionId.Valor,
                        evaluadorIds = new[] { _ana.UsuarioId.Valor, _luis.UsuarioId.Valor }
                    }
                }
            });
            respAsig.EnsureSuccessStatusCode();
            var asig = (await respAsig.Content.ReadFromJsonAsync<AsignacionRealizadaDto>())!;

            foreach (var (usuarioId, cliente) in new[] { (_ana.UsuarioId, _comoAna), (_luis.UsuarioId, _comoLuis) })
            {
                var evaluacionId = asig.Evaluaciones.Single(e => e.EvaluadorId == usuarioId.Valor).EvaluacionId;
                (await cliente.PostAsync(
                    $"{MisEvaluaciones}/{evaluacionId}/declaracion-sin-conflicto", null)).EnsureSuccessStatusCode();
            }

            var primera = asig.Evaluaciones.Single(e => e.EvaluadorId == _ana.UsuarioId.Valor).EvaluacionId;
            if (criterioId == Guid.Empty)
            {
                criterioId = (await _comoAna.GetFromJsonAsync<ExpedienteParaEvaluarDto>(
                    $"{MisEvaluaciones}/{primera}/expediente"))!.Rubrica!.Criterios[0].CriterioId;
            }

            foreach (var (usuarioId, cliente, nota) in new[]
                     { (_ana.UsuarioId, _comoAna, notaAna), (_luis.UsuarioId, _comoLuis, notaLuis) })
            {
                var evaluacionId = asig.Evaluaciones.Single(e => e.EvaluadorId == usuarioId.Valor).EvaluacionId;
                (await cliente.PostAsJsonAsync($"{MisEvaluaciones}/{evaluacionId}/envio", new
                {
                    notas = new[] { new { criterioId, puntuacion = nota, comentario = "Ok" } }
                })).EnsureSuccessStatusCode();
            }

            resultado.Add((post.PostulacionId.Valor, post.PostulanteId.Valor));
        }

        (await _coordinador.PostAsync($"{Base}/revision/cierre", null)).EnsureSuccessStatusCode();
        return resultado;
    }

    private async Task<RankingDto> Consolidar()
    {
        var resp = await _coordinador.PostAsync($"{Base}/ranking/consolidacion", null);
        resp.EnsureSuccessStatusCode();
        return (await resp.Content.ReadFromJsonAsync<RankingDto>())!;
    }
}
