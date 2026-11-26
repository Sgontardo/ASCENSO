using System.Text.Json;
using System.Text.Json.Serialization;
using Ascenso.Evaluacion.Application.Abstracciones;
using Ascenso.Evaluacion.Application.Rankings;
using Ascenso.Evaluacion.Application.Rankings.CasosLimite;
using Ascenso.Evaluacion.Application.Tests.Apoyo;
using Ascenso.Evaluacion.Domain.Ciclos;
using Ascenso.Evaluacion.Domain.Comites;
using Ascenso.Evaluacion.Domain.Comun;
using Ascenso.Evaluacion.Domain.Evaluaciones;
using Ascenso.Evaluacion.Domain.Rankings;
using NSubstitute;

namespace Ascenso.Evaluacion.Application.Tests.Rankings;

using Evaluacion = Ascenso.Evaluacion.Domain.Evaluaciones.Evaluacion;

/// <summary>
/// HU-23: consulta del caso límite y comando de resolución con <c>ResolutorDeDecisor</c> (CA-23.1 a CA-23.6,
/// FA-1 a FA-5, RD-96 a RD-101) vistos desde la capa de aplicación.
/// </summary>
public class CasosLimiteApplicationTests
{
    private static readonly DateTimeOffset Ahora = RelojFijo.Momento;
    private static readonly DateOnly Hoy = DateOnly.FromDateTime(Ahora.UtcDateTime);

    private readonly ProgramaId _programa = ProgramaId.Nuevo();
    private readonly CicloId _cicloId = CicloId.Nuevo();
    private readonly UsuarioId _coordinador = UsuarioId.Nuevo();
    private readonly UsuarioId _jefatura = UsuarioId.Nuevo();
    private readonly UsuarioId _miembro = UsuarioId.Nuevo();

    private readonly ICatalogoDeCiclos _catalogoDeCiclos = Substitute.For<ICatalogoDeCiclos>();
    private readonly ICicloDeEvaluacionRepository _ciclos = Substitute.For<ICicloDeEvaluacionRepository>();
    private readonly IRankingRepository _rankings = Substitute.For<IRankingRepository>();
    private readonly IEvaluacionRepository _evaluaciones = Substitute.For<IEvaluacionRepository>();
    private readonly IDirectorioDeEvaluadores _directorio = Substitute.For<IDirectorioDeEvaluadores>();
    private readonly IConflictosDelCoordinador _conflictos = Substitute.For<IConflictosDelCoordinador>();
    private readonly IComiteEvaluadorRepository _comites = Substitute.For<IComiteEvaluadorRepository>();
    private readonly IUsuarioActual _usuario = Substitute.For<IUsuarioActual>();

    private readonly CicloDeEvaluacion _ciclo;
    private readonly ComiteEvaluador _comite;
    private Ranking _ranking = null!;
    private CasoLimite _caso = null!;
    private IReadOnlyList<Evaluacion> _evaluacionesDelCaso = Array.Empty<Evaluacion>();
    private Caso _e1 = null!;
    private Caso _e2 = null!;
    private Caso _e3 = null!;
    private Caso _p3 = null!;
    private Caso _p4 = null!;

    public CasosLimiteApplicationTests()
    {
        _ciclo = CicloDeEvaluacion.Abrir(_cicloId, _programa, Ahora.AddDays(-10));
        _ciclo.GuardarRubrica(new DefinicionDeRubrica(
            [new DefinicionDeCriterio("Mérito", "Desc", 100m, 0m, 10m)], 20m, null), Ahora.AddDays(-5));
        _ciclo.RegistrarAsignacion(FechaLimite.Crear(Ahora.AddDays(5), Ahora.AddDays(-4)).Valor, Ahora.AddDays(-4));
        _ciclo.CerrarPeriodoDeRevision(AvanceDeRevision.Vacio, _coordinador, Ahora.AddDays(-1));
        _ciclo.LimpiarEventos();

        _comite = ComiteEvaluador.Conformar(_programa);
        _comite.AgregarMiembro(new MiembroCandidato(_jefatura, "Jefa del comité", TipoDeMiembro.Interno), Ahora);
        _comite.AgregarMiembro(new MiembroCandidato(_miembro, "Miembro común", TipoDeMiembro.Externo), Ahora);
        _comite.DesignarJefatura(_jefatura, Ahora).EsExito.Should().BeTrue();

        _usuario.Id.Returns(_coordinador);
        _usuario.Rol.Returns("Coordinador");
        _usuario.ProgramasACargo.Returns(new HashSet<ProgramaId> { _programa });
        _usuario.Tiene2FA.Returns(true);

        _catalogoDeCiclos.Obtener(_cicloId, Arg.Any<CancellationToken>())
            .Returns(new CicloDePostulacion(_cicloId, _programa, Ahora.AddDays(-10)));
        _ciclos.ObtenerParaModificar(_cicloId, Arg.Any<CancellationToken>()).Returns(_ => _ciclo);
        _comites.ObtenerDelPrograma(_programa, Arg.Any<CancellationToken>()).Returns(_comite);
        _rankings.ObtenerDelCiclo(_cicloId, Arg.Any<CancellationToken>()).Returns(_ => _ranking);
        _evaluaciones.ObtenerDeLasPostulaciones(Arg.Any<IReadOnlyCollection<PostulacionId>>(), Arg.Any<CancellationToken>())
            .Returns(_ => _evaluacionesDelCaso);
        _evaluaciones.MiembrosConConflictoCon(Arg.Any<PostulanteId>(), _cicloId, Arg.Any<CancellationToken>())
            .Returns(new HashSet<UsuarioId>());
        _conflictos.Obtener(Arg.Any<UsuarioId>(), Arg.Any<PostulanteId>(), Arg.Any<CancellationToken>())
            .Returns(Result.Exito(new ConflictosDelDecisor()));
        _directorio.Obtener(Arg.Any<UsuarioId>(), Arg.Any<CancellationToken>())
            .Returns(ci => new MiembroCandidato(ci.Arg<UsuarioId>(), "Evaluador", TipoDeMiembro.Interno));
    }

    // ── 3.1 Consulta del caso límite ──

    [Fact]
    public async Task CA_23_1_ConsultaDeEmpate_DevuelveEmpatadosConEvaluacionesMontoYCuposEnDisputa()
    {
        UsarEmpate();

        var resultado = await Consulta().Handle(
            new ObtenerCasoLimite(_programa.Valor, _cicloId.Valor, _caso.Id.Valor), default);

        resultado.EsExito.Should().BeTrue();
        var dto = resultado.Valor;
        dto.CasoLimiteId.Should().Be(_caso.Id.Valor);
        dto.Tipo.Should().Be("Empate");
        dto.CuposEnDisputa.Should().Be(1);
        dto.PresupuestoRestante.Should().Be(9000m);
        dto.Resuelto.Should().BeFalse();
        dto.Involucradas.Should().HaveCount(3);
        dto.Involucradas.Should().OnlyContain(p => p.PuntajeConsolidado == 78.50m && p.MontoEstimado == 1000m);

        var primera = dto.Involucradas.Single(p => p.PostulacionId == _e1.Id.Valor);
        primera.NombreDelPostulante.Should().Be("E1");
        primera.Evaluaciones.Should().ContainSingle()
            .Which.NombreDelEvaluador.Should().Be("Evaluador");
        primera.Evaluaciones.Single().Notas.Should().ContainSingle()
            .Which.Comentario.Should().Be("Comentario 1");
        dto.CandidatasQueCaben.Should().BeEmpty();
    }

    [Fact]
    public async Task FA_1_ConsultaDePresupuestoInsuficiente_DevuelveLaQueNoCabeRestanteYLasQueSiCaben()
    {
        UsarPresupuestoInsuficiente();

        var resultado = await Consulta().Handle(
            new ObtenerCasoLimite(_programa.Valor, _cicloId.Valor, _caso.Id.Valor), default);

        resultado.EsExito.Should().BeTrue();
        var dto = resultado.Valor;
        dto.Tipo.Should().Be("PresupuestoInsuficiente");
        dto.CuposEnDisputa.Should().BeNull();
        dto.PresupuestoRestante.Should().Be(800m);
        dto.Involucradas.Should().ContainSingle().Which.PostulacionId.Should().Be(_p3.Id.Valor);
        dto.Involucradas.Single().MontoEstimado.Should().Be(1000m);
        var candidata = dto.CandidatasQueCaben.Should().ContainSingle().Subject;
        candidata.PostulacionId.Should().Be(_p4.Id.Valor);
        candidata.MontoEstimado.Should().Be(700m);
        candidata.CabeEnPresupuestoRestante.Should().BeTrue();
    }

    [Fact]
    public async Task RD_46_CicloDeOtroPrograma_DevuelveNoEncontrado()
    {
        UsarEmpate();

        var resultado = await Consulta().Handle(
            new ObtenerCasoLimite(ProgramaId.Nuevo().Valor, _cicloId.Valor, _caso.Id.Valor), default);

        resultado.Error.Should().Be(CicloErrors.NoEncontrado);
    }

    [Fact]
    public async Task CasoLimiteInexistente_DevuelveNoEncontrado()
    {
        UsarEmpate();

        var resultado = await Consulta().Handle(
            new ObtenerCasoLimite(_programa.Valor, _cicloId.Valor, Guid.NewGuid()), default);

        resultado.Error.Should().Be(RankingErrors.CasoLimiteNoEncontrado);
    }

    [Fact]
    public async Task FA_4_CoordinadorConConflictoEnArea7_ConsultaDenegadaSinRevelarDatos()
    {
        UsarEmpate();
        _conflictos.Obtener(_coordinador, _e1.Postulante, Arg.Any<CancellationToken>())
            .Returns(Result.Exito(new ConflictosDelDecisor(_e1.Postulante)));

        var resultado = await Consulta().Handle(
            new ObtenerCasoLimite(_programa.Valor, _cicloId.Valor, _caso.Id.Valor), default);

        resultado.Error.Should().Be(Error.AccesoDenegado);
        await _evaluaciones.DidNotReceiveWithAnyArgs()
            .ObtenerDeLasPostulaciones(default!, default);
    }

    [Fact]
    public async Task FA_4_JefaturaConConflictoEnElCiclo_ConsultaDenegada()
    {
        UsarEmpate();
        ComoJefatura();
        _evaluaciones.MiembrosConConflictoCon(_e2.Postulante, _cicloId, Arg.Any<CancellationToken>())
            .Returns(new HashSet<UsuarioId> { _jefatura });

        var resultado = await Consulta().Handle(
            new ObtenerCasoLimite(_programa.Valor, _cicloId.Valor, _caso.Id.Valor), default);

        resultado.Error.Should().Be(Error.AccesoDenegado);
    }

    [Fact]
    public async Task CA_23_5_MiembroDelComiteSinJefatura_ConsultaDenegada()
    {
        UsarEmpate();
        ComoMiembroSinJefatura();

        var resultado = await Consulta().Handle(
            new ObtenerCasoLimite(_programa.Valor, _cicloId.Valor, _caso.Id.Valor), default);

        resultado.Error.Should().Be(Error.AccesoDenegado);
    }

    // ── 3.2 Resolución del caso límite ──

    [Fact]
    public async Task CA_23_1_CoordinadorResponsable_ResuelveYDevuelveElRankingActualizado()
    {
        UsarEmpate();

        var resultado = await Resolucion().Handle(
            new ResolverCasoLimite(_programa.Valor, _cicloId.Valor, _caso.Id.Valor,
                [new SeleccionDelCasoLimiteSolicitada(_e2.Id.Valor, "Acta 23")],
                [_e3.Id.Valor, _e1.Id.Valor], null), default);

        resultado.EsExito.Should().BeTrue();
        var dto = resultado.Valor;
        var caso = dto.CasosLimite.Single(c => c.CasoLimiteId == _caso.Id.Valor);
        caso.Resuelto.Should().BeTrue();
        caso.BloqueaEmision.Should().BeFalse();
        caso.Resolucion!.Rol.Should().Be("Coordinador");
        caso.Resolucion.DecisorId.Should().Be(_coordinador.Valor);
        caso.Resolucion.Seleccionadas.Should().Equal(_e2.Id.Valor);
        dto.Posiciones.Single(p => p.PostulacionId == _e2.Id.Valor).Ubicacion.Should().Be("DentroDelCorte");
        dto.Posiciones.Single(p => p.PostulacionId == _e2.Id.Valor).Posicion.Should().Be(2);
        dto.Posiciones.Single(p => p.PostulacionId == _e3.Id.Valor).Posicion.Should().Be(3);
        dto.Posiciones.Single(p => p.PostulacionId == _e1.Id.Valor).Posicion.Should().Be(4);
        dto.LineaDeCorte.UltimaPosicionDentro.Should().Be(2);
    }

    [Fact]
    public async Task CA_23_5_JefaturaActivaDelComite_ResuelveConSuRol()
    {
        UsarEmpate();
        ComoJefatura();

        var resultado = await Resolucion().Handle(
            new ResolverCasoLimite(_programa.Valor, _cicloId.Valor, _caso.Id.Valor,
                [new SeleccionDelCasoLimiteSolicitada(_e2.Id.Valor, "Acta de la Jefatura")], [], null), default);

        resultado.EsExito.Should().BeTrue();
        var resolucion = resultado.Valor.CasosLimite.Single().Resolucion!;
        resolucion.DecisorId.Should().Be(_jefatura.Valor);
        resolucion.Rol.Should().Be("JefaturaDelComite");
    }

    [Fact]
    public async Task CA_23_5_MiembroSinJefatura_ResolucionDenegadaSinBloquearElCiclo()
    {
        UsarEmpate();
        ComoMiembroSinJefatura();

        var resultado = await Resolucion().Handle(
            new ResolverCasoLimite(_programa.Valor, _cicloId.Valor, _caso.Id.Valor,
                [new SeleccionDelCasoLimiteSolicitada(_e2.Id.Valor, "Acta")], [], null), default);

        resultado.Error.Should().Be(Error.AccesoDenegado);
        _caso.Resuelto.Should().BeFalse();
        await _ciclos.DidNotReceiveWithAnyArgs().ObtenerParaModificar(default!, default);
    }

    [Fact]
    public async Task CA_23_5_CoordinadorDeOtroPrograma_ResolucionDenegada()
    {
        UsarEmpate();
        _usuario.ProgramasACargo.Returns(new HashSet<ProgramaId>());

        var resultado = await Resolucion().Handle(
            new ResolverCasoLimite(_programa.Valor, _cicloId.Valor, _caso.Id.Valor,
                [new SeleccionDelCasoLimiteSolicitada(_e2.Id.Valor, "Acta")], [], null), default);

        resultado.Error.Should().Be(Error.AccesoDenegado);
        await _ciclos.DidNotReceiveWithAnyArgs().ObtenerParaModificar(default!, default);
    }

    [Fact]
    public async Task FA_4_ConflictoDelCoordinador_ResolucionDenegada()
    {
        UsarEmpate();
        _conflictos.Obtener(Arg.Any<UsuarioId>(), _e2.Postulante, Arg.Any<CancellationToken>())
            .Returns(Result.Exito(new ConflictosDelDecisor(_e2.Postulante)));

        var resultado = await Resolucion().Handle(
            new ResolverCasoLimite(_programa.Valor, _cicloId.Valor, _caso.Id.Valor,
                [new SeleccionDelCasoLimiteSolicitada(_e2.Id.Valor, "Acta")], [], null), default);

        resultado.Error.Should().Be(Error.AccesoDenegado);
        _caso.Resuelto.Should().BeFalse();
    }

    [Fact]
    public async Task FA_4_ConflictoDeLaJefatura_ResolucionDenegada()
    {
        UsarEmpate();
        ComoJefatura();
        _evaluaciones.MiembrosConConflictoCon(_e1.Postulante, _cicloId, Arg.Any<CancellationToken>())
            .Returns(new HashSet<UsuarioId> { _jefatura });

        var resultado = await Resolucion().Handle(
            new ResolverCasoLimite(_programa.Valor, _cicloId.Valor, _caso.Id.Valor,
                [new SeleccionDelCasoLimiteSolicitada(_e2.Id.Valor, "Acta")], [], null), default);

        resultado.Error.Should().Be(Error.AccesoDenegado);
        _caso.Resuelto.Should().BeFalse();
    }

    [Fact]
    public async Task FA_4_ConflictoDelCoordinadorConPosteriorSeleccionada_ResolucionDenegada()
    {
        UsarPresupuestoInsuficiente();
        _conflictos.Obtener(Arg.Any<UsuarioId>(), _p4.Postulante, Arg.Any<CancellationToken>())
            .Returns(Result.Exito(new ConflictosDelDecisor(_p4.Postulante)));

        var resultado = await Resolucion().Handle(
            new ResolverCasoLimite(_programa.Valor, _cicloId.Valor, _caso.Id.Valor,
                [new SeleccionDelCasoLimiteSolicitada(_p4.Id.Valor, "Cabe en el presupuesto")], [], null), default);

        resultado.Error.Should().Be(Error.AccesoDenegado,
            "el decisor no puede tener conflicto con una posterior que selecciona (RD-100)");
        _caso.Resuelto.Should().BeFalse();
    }

    [Fact]
    public async Task FA_4_ConflictoDeLaJefaturaConPosteriorSeleccionada_ResolucionDenegada()
    {
        UsarPresupuestoInsuficiente();
        ComoJefatura();
        _evaluaciones.MiembrosConConflictoCon(_p4.Postulante, _cicloId, Arg.Any<CancellationToken>())
            .Returns(new HashSet<UsuarioId> { _jefatura });

        var resultado = await Resolucion().Handle(
            new ResolverCasoLimite(_programa.Valor, _cicloId.Valor, _caso.Id.Valor,
                [new SeleccionDelCasoLimiteSolicitada(_p4.Id.Valor, "Cabe en el presupuesto")], [], null), default);

        resultado.Error.Should().Be(Error.AccesoDenegado,
            "la Jefatura tampoco puede tener conflicto con la posterior seleccionada (RD-100)");
        _caso.Resuelto.Should().BeFalse();
    }

    [Theory]
    [InlineData("")]
    [InlineData("   ")]
    public async Task FA_3_JustificacionVacia_DevuelveElMensajeExactoSinBloquearNiMutar(string justificacion)
    {
        UsarEmpate();

        var resultado = await Resolucion().Handle(
            new ResolverCasoLimite(_programa.Valor, _cicloId.Valor, _caso.Id.Valor,
                [new SeleccionDelCasoLimiteSolicitada(_e2.Id.Valor, justificacion)], [], null), default);

        resultado.Error.Should().Be(RankingErrors.JustificacionDeDecisionFinalRequerida);
        resultado.Error.Descripcion.Should().Be("Es obligatorio justificar la decisión final");
        _caso.Resuelto.Should().BeFalse();
        await _ciclos.DidNotReceiveWithAnyArgs().ObtenerParaModificar(default!, default);
    }

    [Fact]
    public async Task RD_101_LaConsultaDeConflictosOcurreAntesDeTomarElCicloConForUpdate()
    {
        UsarEmpate();
        var orden = new List<string>();
        _catalogoDeCiclos.Obtener(_cicloId, Arg.Any<CancellationToken>())
            .Returns(_ => { orden.Add("ciclo"); return new CicloDePostulacion(_cicloId, _programa, Ahora.AddDays(-10)); });
        _rankings.ObtenerDelCiclo(_cicloId, Arg.Any<CancellationToken>())
            .Returns(_ => { orden.Add("ranking"); return _ranking; });
        _conflictos.Obtener(Arg.Any<UsuarioId>(), Arg.Any<PostulanteId>(), Arg.Any<CancellationToken>())
            .Returns(_ => { orden.Add("conflictos"); return Result.Exito(new ConflictosDelDecisor()); });
        _ciclos.ObtenerParaModificar(_cicloId, Arg.Any<CancellationToken>())
            .Returns(_ => { orden.Add("bloqueo"); return _ciclo; });

        var resultado = await Resolucion().Handle(
            new ResolverCasoLimite(_programa.Valor, _cicloId.Valor, _caso.Id.Valor,
                [new SeleccionDelCasoLimiteSolicitada(_e2.Id.Valor, "Acta")], [], null), default);

        resultado.EsExito.Should().BeTrue();
        orden.Take(2).Should().Equal("ciclo", "ranking");
        orden.IndexOf("bloqueo").Should().BeGreaterThan(orden.LastIndexOf("conflictos"));
        orden.Skip(orden.IndexOf("bloqueo") + 1).Should().Equal("ranking");
    }

    [Fact]
    public async Task CA_23_6_ElEventoCasoLimiteResuelto_SeSerializaCompletoSinNotificaciones()
    {
        UsarEmpate();

        var resultado = await Resolucion().Handle(
            new ResolverCasoLimite(_programa.Valor, _cicloId.Valor, _caso.Id.Valor,
                [new SeleccionDelCasoLimiteSolicitada(_e2.Id.Valor, "Acta 23")],
                [_e1.Id.Valor, _e3.Id.Valor], "Decisión del comité"), default);

        resultado.EsExito.Should().BeTrue();
        var evento = _ranking.EventosPendientes.Should().ContainSingle()
            .Which.Should().BeOfType<CasoLimiteResuelto>().Subject;

        var opciones = new JsonSerializerOptions(JsonSerializerDefaults.Web)
        {
            Converters = { new JsonStringEnumConverter() }
        };
        var json = JsonSerializer.Serialize(evento, opciones);
        json.Should().Contain("\"casoLimiteId\"")
            .And.Contain("\"tipo\":\"Empate\"")
            .And.Contain("\"decisorId\"")
            .And.Contain("\"rolDecisor\":\"Coordinador\"")
            .And.Contain("\"seleccionadas\"")
            .And.Contain("\"justificaciones\"")
            .And.Contain("\"justificacionGeneral\"")
            .And.Contain("\"ordenListaDeEspera\"");

        var vuelta = JsonSerializer.Deserialize<CasoLimiteResuelto>(json, opciones)!;
        vuelta.CicloId.Should().Be(_cicloId);
        vuelta.ProgramaId.Should().Be(_programa);
        vuelta.CasoLimiteId.Should().Be(_caso.Id);
        vuelta.Tipo.Should().Be(TipoDeCasoLimite.Empate);
        vuelta.DecisorId.Should().Be(_coordinador);
        vuelta.RolDecisor.Should().Be(RolDecisor.Coordinador);
        vuelta.PostulacionesInvolucradas.Should().BeEquivalentTo([_e1.Id, _e2.Id, _e3.Id]);
        vuelta.Seleccionadas.Should().Equal(_e2.Id);
        vuelta.Justificaciones.Should().ContainSingle()
            .Which.Justificacion.Should().Be("Acta 23");
        vuelta.JustificacionGeneral.Should().Be("Decisión del comité");
        vuelta.OrdenListaDeEspera.Should().Equal(_e1.Id, _e3.Id);
    }

    // ── Apoyo ──

    private ObtenerCasoLimiteHandler Consulta() => new(
        _catalogoDeCiclos, _rankings, _evaluaciones, _directorio,
        new ResolutorDeDecisor(_usuario, _comites),
        new ResolutorDeConflictosDelDecisor(_conflictos, _evaluaciones));

    private ResolverCasoLimiteHandler Resolucion() => new(
        _catalogoDeCiclos, _ciclos, _rankings,
        new ResolutorDeDecisor(_usuario, _comites),
        new ResolutorDeConflictosDelDecisor(_conflictos, _evaluaciones),
        new RelojFijo());

    private void ComoJefatura()
    {
        _usuario.Id.Returns(_jefatura);
        _usuario.Rol.Returns("MiembroDelComite");
        _usuario.ProgramasACargo.Returns(new HashSet<ProgramaId>());
    }

    private void ComoMiembroSinJefatura()
    {
        _usuario.Id.Returns(_miembro);
        _usuario.Rol.Returns("MiembroDelComite");
        _usuario.ProgramasACargo.Returns(new HashSet<ProgramaId>());
    }

    private void UsarEmpate()
    {
        var previo = NuevoCaso("Previo", 1000m, 90m, 0);
        _e1 = NuevoCaso("E1", 1000m, 78.5m, 1);
        _e2 = NuevoCaso("E2", 1000m, 78.5m, 2);
        _e3 = NuevoCaso("E3", 1000m, 78.5m, 3);

        _ranking = Ranking.Consolidar(_ciclo,
            [previo.Entrada, _e1.Entrada, _e2.Entrada, _e3.Entrada],
            new CondicionesDeOtorgamiento(2, Dinero.Crear(10000m).Valor),
            new ServicioDeConsolidacion(), new PoliticaDeLineaDeCorte(), Ahora).Valor;
        _ranking.LimpiarEventos();

        _caso = _ranking.CasosLimite.Single(c => c.Tipo == TipoDeCasoLimite.Empate);
        _evaluacionesDelCaso = new[] { _e1, _e2, _e3 }
            .Select((caso, i) => Enviada(caso, $"Comentario {i + 1}"))
            .ToList();
    }

    private void UsarPresupuestoInsuficiente()
    {
        var p1 = NuevoCaso("P1", 1000m, 95m, 0);
        var p2 = NuevoCaso("P2", 1000m, 90m, 1);
        _p3 = NuevoCaso("P3", 1000m, 85m, 2);
        _p4 = NuevoCaso("P4", 700m, 70m, 3);

        _ranking = Ranking.Consolidar(_ciclo,
            [p1.Entrada, p2.Entrada, _p3.Entrada, _p4.Entrada],
            new CondicionesDeOtorgamiento(3, Dinero.Crear(2800m).Valor),
            new ServicioDeConsolidacion(), new PoliticaDeLineaDeCorte(), Ahora).Valor;
        _ranking.LimpiarEventos();

        _caso = _ranking.CasosLimite.Single(c => c.Tipo == TipoDeCasoLimite.PresupuestoInsuficiente);
        _evaluacionesDelCaso =
        [
            Enviada(_p3, "No cabe en el presupuesto"),
            Enviada(_p4, "Sí cabe")
        ];
    }

    private static Caso NuevoCaso(string nombre, decimal monto, decimal puntaje, int horas)
    {
        var id = PostulacionId.Nuevo();
        var postulante = PostulanteId.Nuevo();
        return new Caso(id, postulante, new PostulacionAConsolidar(
            id, postulante, nombre, Ahora.AddHours(horas),
            Dinero.Crear(monto).Valor, [Puntaje.Crear(puntaje).Valor]));
    }

    private static Evaluacion Enviada(Caso caso, string comentario) =>
        Evaluacion.Restaurar(EvaluacionId.Nuevo(), default, default, caso.Id,
            UsuarioId.Nuevo(), EstadoEvaluacion.Enviada, caso.Postulante, puntaje: 78.5m,
            notas: [new NotaDeCriterio(CriterioId.Nuevo(), 8m, Comentario.Crear(comentario).Valor)]);

    private sealed record Caso(PostulacionId Id, PostulanteId Postulante, PostulacionAConsolidar Entrada);
}
