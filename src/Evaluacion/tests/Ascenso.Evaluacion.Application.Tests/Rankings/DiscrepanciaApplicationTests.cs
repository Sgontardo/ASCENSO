using Ascenso.Evaluacion.Application.Abstracciones;
using Ascenso.Evaluacion.Application.Rankings;
using Ascenso.Evaluacion.Application.Rankings.Discrepancias;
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
/// HU-22: consulta de la discrepancia y comandos del Coordinador (paso 1, CA-22.2, CA-22.3, FA-1, FA-3, RD-93).
/// </summary>
public class DiscrepanciaApplicationTests
{
    private static readonly DateTimeOffset Ahora = RelojFijo.Momento;

    private readonly EscenarioDeDiscrepancia _e = new();

    // ── ObtenerDiscrepancia (paso 1, FA-3) ──

    [Fact]
    public async Task ObtenerDiscrepancia_DevuelveSoloEnviadasConEvaluadorNotasYPuntajesYElConsolidado()
    {
        var resultado = await _e.Obtener();

        resultado.EsExito.Should().BeTrue();
        var dto = resultado.Valor;
        dto.PostulacionId.Should().Be(_e.Postulacion.Valor);
        dto.NombreDelPostulante.Should().Be("María Rodríguez");
        dto.EstadoRanking.Should().Be("Preliminar");
        dto.PuntajeConsolidado.Should().Be(72.50m);
        dto.Diferencia.Should().Be(25.00m);
        dto.Umbral.Should().Be(20.00m);
        dto.EnDiscrepancia.Should().BeTrue();

        dto.Evaluaciones.Should().HaveCount(2);
        dto.Evaluaciones.Select(v => v.NombreDelEvaluador).Should().BeEquivalentTo(["Ana Pérez", "Luis Gómez"]);
        dto.Evaluaciones.Should().OnlyContain(v => v.Puntaje == 85m || v.Puntaje == 60m);
        dto.Evaluaciones.Should().OnlyContain(v => v.Notas.Count == 1 && v.Notas[0].Comentario != null);

        dto.MiembrosElegibles.Select(m => m.Nombre)
            .Should().BeEquivalentTo(["Marta Ruiz", "Pedro Díaz"]);
        dto.MiembrosElegibles.Should().NotContain(m => m.UsuarioId == _e.Ana.UsuarioId.Valor);
        dto.Acciones.PedirEvaluacionAdicional.Should().BeTrue();
        dto.Acciones.ConfirmarPuntaje.Should().BeTrue();
        dto.Acciones.IncorporarMiembro.Should().BeFalse();
        dto.EvaluacionAdicionalVigenteId.Should().BeNull();
    }

    [Fact]
    public async Task FA_3_SinMiembrosElegibles_OfreceSoloLaDecisionOIncorporarUnMiembro()
    {
        _e.TuvoEvaluacionPrevia(_e.Marta, EstadoEvaluacion.Anulada, MotivoDeAnulacion.Conflicto);
        _e.TuvoEvaluacionPrevia(_e.Pedro, EstadoEvaluacion.Anulada, MotivoDeAnulacion.Conflicto);

        var dto = (await _e.Obtener()).Valor;

        dto.MiembrosElegibles.Should().BeEmpty();
        dto.Acciones.PedirEvaluacionAdicional.Should().BeFalse();
        dto.Acciones.ConfirmarPuntaje.Should().BeTrue();
        dto.Acciones.IncorporarMiembro.Should().BeTrue();
    }

    [Fact]
    public async Task OtroPrograma_RespondeRecursoNoEncontrado()
    {
        _e.CatalogoDeCiclos.Obtener(_e.CicloId, Arg.Any<CancellationToken>())
            .Returns(new CicloDePostulacion(_e.CicloId, ProgramaId.Nuevo(), Ahora.AddDays(-10)));

        var resultado = await _e.Obtener();

        resultado.Error.Should().Be(CicloErrors.NoEncontrado);
        resultado.Error.Codigo.Should().EndWith("NoEncontrado");
    }

    [Fact]
    public async Task CoordinadorConConflicto_RecibeAccesoDenegadoSinConsultarDatos()
    {
        _e.CoordinadorConConflicto();

        var resultado = await _e.Obtener();

        resultado.Error.Should().Be(Error.AccesoDenegado);
        await _e.Evaluaciones.DidNotReceive()
            .ObtenerDeLasPostulaciones(Arg.Any<IReadOnlyCollection<PostulacionId>>(), Arg.Any<CancellationToken>());
    }

    // ── PedirEvaluacionAdicional (pasos 2 y 3, RD-93) ──

    [Fact]
    public async Task Pedir_Valido_CreaLaAdicionalAsignadaConFechaPropiaYElActorDelJwt()
    {
        var fechaLimite = Ahora.AddDays(5);
        Evaluacion? agregada = null;
        _e.Evaluaciones.When(r => r.Agregar(Arg.Any<Evaluacion>())).Do(ci => agregada = ci.Arg<Evaluacion>());

        var resultado = await _e.Pedir(_e.Marta, fechaLimite);

        resultado.EsExito.Should().BeTrue();
        resultado.Valor.Estado.Should().Be("Asignada");
        resultado.Valor.FechaLimite.Should().Be(fechaLimite);
        resultado.Valor.EvaluadorId.Should().Be(_e.Marta.UsuarioId.Valor);

        agregada.Should().NotBeNull();
        agregada!.EsAdicional.Should().BeTrue();
        agregada.Estado.Should().Be(EstadoEvaluacion.Asignada);
        var evento = agregada.EventosPendientes.OfType<EvaluacionAdicionalSolicitada>().Should().ContainSingle().Subject;
        evento.ProgramaId.Should().Be(_e.Programa);
        evento.CicloId.Should().Be(_e.CicloId);
        evento.FechaLimite.Should().Be(fechaLimite);
    }

    [Fact]
    public async Task Pedir_ConsultaElConflictoYLasEvaluacionesAntesDeBloquearYEscribir()
    {
        await _e.Pedir(_e.Marta, Ahora.AddDays(5));

        Received.InOrder(() =>
        {
            _e.Postulaciones.ObtenerEnEvaluacion(_e.CicloId, Arg.Any<CancellationToken>());
            _e.Conflictos.Obtener(_e.Coordinador, _e.Postulante, Arg.Any<CancellationToken>());
            _e.Ciclos.ObtenerParaModificar(_e.CicloId, Arg.Any<CancellationToken>());
            _e.Evaluaciones.ObtenerDeLasPostulaciones(
                Arg.Any<IReadOnlyCollection<PostulacionId>>(), Arg.Any<CancellationToken>());
        });
        Received.InOrder(() =>
        {
            _e.Evaluaciones.ObtenerDeLasPostulaciones(
                Arg.Any<IReadOnlyCollection<PostulacionId>>(), Arg.Any<CancellationToken>());
            _e.Evaluaciones.Agregar(Arg.Any<Evaluacion>());
        });
    }

    [Fact]
    public async Task Pedir_MiembroConEvaluacionPrevia_SeRechazaSinRastro()
    {
        var resultado = await _e.Pedir(_e.Ana, Ahora.AddDays(5));

        resultado.Error.Should().Be(AsignacionErrors.EvaluadorNoDisponible(_e.Ana.UsuarioId));
        _e.Evaluaciones.DidNotReceive().Agregar(Arg.Any<Evaluacion>());
        _e.Ranking.EventosPendientes.Should().BeEmpty("un rechazo no registra eventos ni publica avisos");
    }

    [Fact]
    public async Task Pedir_FechaNoFutura_SeRechazaSinRastro()
    {
        var resultado = await _e.Pedir(_e.Marta, Ahora);

        resultado.Error.Should().Be(CicloErrors.FechaLimiteNoFutura);
        _e.Evaluaciones.DidNotReceive().Agregar(Arg.Any<Evaluacion>());
    }

    [Fact]
    public async Task Pedir_ConUnaAdicionalVigente_SeRechaza()
    {
        _e.TuvoAdicional(_e.Marta, EstadoEvaluacion.Asignada, Ahora.AddDays(3));

        var resultado = await _e.Pedir(_e.Pedro, Ahora.AddDays(5));

        resultado.Error.Should().Be(RankingErrors.EvaluacionAdicionalVigente);
        _e.Evaluaciones.DidNotReceive().Agregar(Arg.Any<Evaluacion>());
    }

    [Fact]
    public async Task Pedir_PosicionResuelta_SeRechaza()
    {
        _e.ResolverPorDecision();

        var resultado = await _e.Pedir(_e.Marta, Ahora.AddDays(5));

        resultado.Error.Should().Be(RankingErrors.SinDiscrepanciaPendiente);
    }

    [Fact]
    public async Task Pedir_CoordinadorConConflicto_SeNiega()
    {
        _e.CoordinadorConConflicto();

        var resultado = await _e.Pedir(_e.Marta, Ahora.AddDays(5));

        resultado.Error.Should().Be(Error.AccesoDenegado);
        _e.Evaluaciones.DidNotReceive().Agregar(Arg.Any<Evaluacion>());
    }

    [Fact]
    public async Task RD_93_DosSolicitudesConEvaluadoresDistintos_SoloLaPrimeraTieneEfecto()
    {
        var primera = await _e.Pedir(_e.Marta, Ahora.AddDays(5));
        var segunda = await _e.Pedir(_e.Pedro, Ahora.AddDays(5));

        primera.EsExito.Should().BeTrue();
        segunda.Error.Should().Be(RankingErrors.EvaluacionAdicionalVigente);
        _e.Evaluaciones.Received(1).Agregar(Arg.Any<Evaluacion>());
    }

    // ── ConfirmarPuntajeEnDiscrepancia (FA-1, CA-22.2, CA-22.3) ──

    [Fact]
    public async Task Confirmar_Valido_QuitaLaMarcaSinCambiarElConsolidadoYDevuelveLaForma()
    {
        var resultado = await _e.Confirmar("  Los comentarios explican la diferencia  ");

        resultado.EsExito.Should().BeTrue();
        resultado.Valor.Forma.Should().Be(Discrepancia.FormaDecisionJustificada);
        resultado.Valor.Justificacion.Should().Be("Los comentarios explican la diferencia");
        resultado.Valor.PuntajeConsolidado.Should().Be(72.50m);
        resultado.Valor.Diferencia.Should().Be(25.00m);
        _e.Posicion.TieneDiscrepanciaSinResolver.Should().BeFalse();
        _e.Ranking.EventosPendientes.OfType<DiscrepanciaResuelta>().Should().ContainSingle();
    }

    [Theory]
    [InlineData("")]
    [InlineData("   ")]
    public async Task Confirmar_SinJustificacion_SeRechazaSinMutarNiRegistrar(string justificacion)
    {
        var resultado = await _e.Confirmar(justificacion);

        resultado.Error.Should().Be(RankingErrors.JustificacionDeDiscrepanciaRequerida);
        _e.Posicion.TieneDiscrepanciaSinResolver.Should().BeTrue();
        _e.Ranking.EventosPendientes.OfType<DiscrepanciaResuelta>().Should().BeEmpty();
    }

    [Fact]
    public async Task Confirmar_ConAdicionalVigente_SeRechaza()
    {
        _e.TuvoAdicional(_e.Marta, EstadoEvaluacion.Asignada, Ahora.AddDays(3));

        var resultado = await _e.Confirmar("Acta");

        resultado.Error.Should().Be(RankingErrors.EvaluacionAdicionalVigente);
        _e.Posicion.TieneDiscrepanciaSinResolver.Should().BeTrue();
    }

    [Fact]
    public async Task Confirmar_ActorDelJwt_EsElCoordinadorDelToken()
    {
        await _e.Confirmar("Acta");

        var evento = _e.Ranking.EventosPendientes.OfType<DiscrepanciaResuelta>().Single();
        evento.ActorId.Should().Be(_e.Coordinador);
    }

    // ── Validadores ──

    [Fact]
    public void PedirValidator_ExigeIdsYFecha()
    {
        var validador = new PedirEvaluacionAdicionalValidator();

        validador.Validate(new PedirEvaluacionAdicional(Guid.Empty, Guid.Empty, Guid.Empty, Guid.Empty, default))
            .IsValid.Should().BeFalse();

        validador.Validate(new PedirEvaluacionAdicional(
            _e.Programa.Valor, _e.CicloId.Valor, _e.Postulacion.Valor, _e.Marta.UsuarioId.Valor, Ahora.AddDays(5)))
            .IsValid.Should().BeTrue();
    }

    [Fact]
    public void ConfirmarValidator_ExigeJustificacionDeHasta1000Caracteres()
    {
        var validador = new ConfirmarPuntajeEnDiscrepanciaValidator();

        validador.Validate(new ConfirmarPuntajeEnDiscrepancia(
            _e.Programa.Valor, _e.CicloId.Valor, _e.Postulacion.Valor, "")).IsValid.Should().BeFalse();
        validador.Validate(new ConfirmarPuntajeEnDiscrepancia(
            _e.Programa.Valor, _e.CicloId.Valor, _e.Postulacion.Valor, new string('a', 1001)))
            .IsValid.Should().BeFalse();
        validador.Validate(new ConfirmarPuntajeEnDiscrepancia(
            _e.Programa.Valor, _e.CicloId.Valor, _e.Postulacion.Valor, new string('a', 1000)))
            .IsValid.Should().BeTrue();
    }

    // ── Escenario ──

    private sealed class EscenarioDeDiscrepancia
    {
        public static readonly DateTimeOffset Ahora = RelojFijo.Momento;

        private readonly List<Evaluacion> _evaluacionesDeLaPostulacion = new();
        private ConflictosDelDecisor _conflictosDelCoordinador = new();
        private readonly Dictionary<UsuarioId, MiembroCandidato> _miembros = new();

        public EscenarioDeDiscrepancia()
        {
            Usuario = new UsuarioDePrueba
            {
                Id = Coordinador, Rol = "Coordinador", ProgramasACargo = new HashSet<ProgramaId> { Programa }
            };

            Ciclo = CicloDeEvaluacion.Abrir(CicloId, Programa, Ahora.AddDays(-20));
            Ciclo.GuardarRubrica(new DefinicionDeRubrica(
                [new DefinicionDeCriterio("Mérito", "Promedio", 100m, 0m, 10m)], 20m, null), Ahora);
            Ciclo.RegistrarAsignacion(FechaLimite.Crear(Ahora.AddDays(15), Ahora).Valor, Ahora);
            Ciclo.CerrarPeriodoDeRevision(AvanceDeRevision.Vacio, UsuarioId.Nuevo(), Ahora.AddDays(1)).EsExito
                .Should().BeTrue();
            Ciclo.LimpiarEventos();

            comite = ComiteEvaluador.Conformar(Programa);
            foreach (var miembro in new[] { Ana, Luis, Marta, Pedro })
            {
                comite.AgregarMiembro(miembro, Ahora);
                _miembros[miembro.UsuarioId] = miembro;
            }
            comite.LimpiarEventos();

            _evaluacionesDeLaPostulacion.Add(Enviada(Ana, 85m));
            _evaluacionesDeLaPostulacion.Add(Enviada(Luis, 60m));

            Ranking = Ranking.Consolidar(
                Ciclo, [Entrada(85m, 60m)], new CondicionesDeOtorgamiento(2, Dinero.Crear(5000m).Valor),
                new ServicioDeConsolidacion(), new PoliticaDeLineaDeCorte(), Ahora).Valor;
            Ranking.LimpiarEventos();

            CatalogoDeCiclos.Obtener(CicloId, Arg.Any<CancellationToken>())
                .Returns(new CicloDePostulacion(CicloId, Programa, Ahora.AddDays(-20)));
            Postulaciones.ObtenerEnEvaluacion(CicloId, Arg.Any<CancellationToken>()).Returns([
                new PostulacionEnEvaluacion(Postulacion, Postulante, CicloId, Programa, "María Rodríguez",
                    Ahora.AddDays(-10), "UCAB", "Ingeniería Informática")
            ]);
            Ciclos.Obtener(CicloId, Arg.Any<CancellationToken>()).Returns(_ => Ciclo);
            Ciclos.ObtenerParaModificar(CicloId, Arg.Any<CancellationToken>()).Returns(_ => Ciclo);
            Rankings.ObtenerDelCiclo(CicloId, Arg.Any<CancellationToken>()).Returns(_ => Ranking);
            Comites.ObtenerDelPrograma(Programa, Arg.Any<CancellationToken>()).Returns(_ => comite);
            Evaluaciones.ObtenerDeLasPostulaciones(
                    Arg.Any<IReadOnlyCollection<PostulacionId>>(), Arg.Any<CancellationToken>())
                .Returns(_ => _evaluacionesDeLaPostulacion);
            Evaluaciones.MiembrosConConflictoCon(Arg.Any<PostulanteId>(), Arg.Any<CicloId>(), Arg.Any<CancellationToken>())
                .Returns(new HashSet<UsuarioId>());
            Evaluaciones.When(r => r.Agregar(Arg.Any<Evaluacion>()))
                .Do(ci => _evaluacionesDeLaPostulacion.Add(ci.Arg<Evaluacion>()));
            Directorio.Obtener(Arg.Any<UsuarioId>(), Arg.Any<CancellationToken>())
                .Returns(ci => _miembros.GetValueOrDefault(ci.Arg<UsuarioId>()));
            Conflictos.Obtener(Arg.Any<UsuarioId>(), Arg.Any<PostulanteId>(), Arg.Any<CancellationToken>())
                .Returns(_ => Result.Exito(_conflictosDelCoordinador));
        }

        private readonly ComiteEvaluador comite;

        public ProgramaId Programa { get; } = ProgramaId.Nuevo();
        public CicloId CicloId { get; } = CicloId.Nuevo();
        public PostulacionId Postulacion { get; } = PostulacionId.Nuevo();
        public PostulanteId Postulante { get; } = PostulanteId.Nuevo();
        public UsuarioId Coordinador { get; } = UsuarioId.Nuevo();

        public MiembroCandidato Ana { get; } = new(UsuarioId.Nuevo(), "Ana Pérez", TipoDeMiembro.Interno);
        public MiembroCandidato Luis { get; } = new(UsuarioId.Nuevo(), "Luis Gómez", TipoDeMiembro.Externo);
        public MiembroCandidato Marta { get; } = new(UsuarioId.Nuevo(), "Marta Ruiz", TipoDeMiembro.Interno);
        public MiembroCandidato Pedro { get; } = new(UsuarioId.Nuevo(), "Pedro Díaz", TipoDeMiembro.Externo);

        public CicloDeEvaluacion Ciclo { get; }
        public Ranking Ranking { get; private set; }
        public UsuarioDePrueba Usuario { get; private set; } = null!;
        public ICatalogoDeCiclos CatalogoDeCiclos { get; } = Substitute.For<ICatalogoDeCiclos>();
        public ICatalogoDePostulaciones Postulaciones { get; } = Substitute.For<ICatalogoDePostulaciones>();
        public IConflictosDelCoordinador Conflictos { get; } = Substitute.For<IConflictosDelCoordinador>();
        public ICicloDeEvaluacionRepository Ciclos { get; } = Substitute.For<ICicloDeEvaluacionRepository>();
        public IRankingRepository Rankings { get; } = Substitute.For<IRankingRepository>();
        public IEvaluacionRepository Evaluaciones { get; } = Substitute.For<IEvaluacionRepository>();
        public IComiteEvaluadorRepository Comites { get; } = Substitute.For<IComiteEvaluadorRepository>();
        public IDirectorioDeEvaluadores Directorio { get; } = Substitute.For<IDirectorioDeEvaluadores>();

        public PosicionEnRanking Posicion => Ranking.Posiciones.Single(p => p.PostulacionId == Postulacion);

        public Task<Result<DiscrepanciaDto>> Obtener() =>
            new ObtenerDiscrepanciaHandler(
                CatalogoDeCiclos, Ciclos, Rankings, Evaluaciones, Comites, Directorio, Conflictos,
                new ServicioDeAsignacion(), Usuario, new RelojFijo()).Handle(
                new ObtenerDiscrepancia(Programa.Valor, CicloId.Valor, Postulacion.Valor), default);

        public Task<Result<EvaluacionAdicionalSolicitadaDto>> Pedir(MiembroCandidato evaluador, DateTimeOffset fechaLimite) =>
            new PedirEvaluacionAdicionalHandler(
                CatalogoDeCiclos, Postulaciones, Conflictos, Ciclos, Rankings, Comites, Evaluaciones,
                new ServicioDeAsignacion(), Usuario, new RelojFijo()).Handle(
                new PedirEvaluacionAdicional(
                    Programa.Valor, CicloId.Valor, Postulacion.Valor, evaluador.UsuarioId.Valor, fechaLimite),
                default);

        public Task<Result<DiscrepanciaResueltaDto>> Confirmar(string? justificacion) =>
            new ConfirmarPuntajeEnDiscrepanciaHandler(
                CatalogoDeCiclos, Postulaciones, Conflictos, Ciclos, Rankings, Evaluaciones, Usuario, new RelojFijo())
            .Handle(new ConfirmarPuntajeEnDiscrepancia(
                Programa.Valor, CicloId.Valor, Postulacion.Valor, justificacion), default);

        public void CoordinadorConConflicto() =>
            _conflictosDelCoordinador = new ConflictosDelDecisor(Postulante);

        public void TuvoEvaluacionPrevia(
            MiembroCandidato evaluador, EstadoEvaluacion estado, MotivoDeAnulacion? motivo = null) =>
            _evaluacionesDeLaPostulacion.Add(Evaluacion.Restaurar(
                EvaluacionId.Nuevo(), CicloId, Programa, Postulacion, evaluador.UsuarioId, estado, Postulante, motivo,
                puntaje: 90m));

        public void TuvoAdicional(
            MiembroCandidato evaluador, EstadoEvaluacion estado, DateTimeOffset fechaLimite) =>
            _evaluacionesDeLaPostulacion.Add(Evaluacion.Restaurar(
                EvaluacionId.Nuevo(), CicloId, Programa, Postulacion, evaluador.UsuarioId, estado, Postulante,
                esAdicional: true, fechaLimiteAdicional: FechaLimite.Crear(fechaLimite, Ahora.AddDays(-30)).Valor));

        public void ResolverPorDecision()
        {
            Ranking.ResolverDiscrepanciaPorDecision(
                Postulacion, "Acta", _evaluacionesDeLaPostulacion, new Decisor(Coordinador, RolDecisor.Coordinador),
                new ConflictosDelDecisor(), Ahora).EsExito.Should().BeTrue();
            Ranking.LimpiarEventos();
        }

        private Evaluacion Enviada(MiembroCandidato evaluador, decimal puntaje) =>
            Evaluacion.Restaurar(
                EvaluacionId.Nuevo(), CicloId, Programa, Postulacion, evaluador.UsuarioId, EstadoEvaluacion.Enviada,
                Postulante,
                notas: [new NotaDeCriterio(Ciclo.Rubrica.Criterios[0].Id, puntaje / 10m,
                    Comentario.Crear($"Comentario de {evaluador.Nombre}").Valor)],
                puntaje: puntaje);

        private PostulacionAConsolidar Entrada(decimal p1, decimal p2) =>
            new(Postulacion, Postulante, "María Rodríguez", Ahora.AddDays(-10), Dinero.Crear(1000m).Valor,
                [Puntaje.Crear(p1).Valor, Puntaje.Crear(p2).Valor]);
    }
}
