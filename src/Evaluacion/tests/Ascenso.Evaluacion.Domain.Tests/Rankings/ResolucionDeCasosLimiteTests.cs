using Ascenso.Evaluacion.Domain.Ciclos;
using Ascenso.Evaluacion.Domain.Comun;
using Ascenso.Evaluacion.Domain.Rankings;
using Ascenso.Evaluacion.Domain.Tests.Ciclos;
using static Ascenso.Evaluacion.Domain.Tests.Ciclos.CicloDePrueba;

namespace Ascenso.Evaluacion.Domain.Tests.Rankings;

/// <summary>
/// HU-23: ajuste realizable de <c>CuposEnDisputa</c> (RD-96) y resolución de casos límite por el Coordinador o la
/// Jefatura del comité (CA-23.1 a CA-23.6, FA-1 a FA-5, RD-96 a RD-100).
/// </summary>
public class ResolucionDeCasosLimiteTests
{
    private static readonly DateTimeOffset Ahora = CicloDePrueba.Ahora;
    private static readonly UsuarioId Coordinador = UsuarioId.Nuevo();
    private static readonly UsuarioId Jefatura = UsuarioId.Nuevo();
    private static readonly Decisor ElCoordinador = new(Coordinador, RolDecisor.Coordinador);
    private static readonly Decisor LaJefatura = new(Jefatura, RolDecisor.JefaturaDelComite);
    private static readonly ConflictosDelDecisor SinConflictos = new();

    private readonly ServicioDeConsolidacion _consolidacion = new();
    private readonly PoliticaDeLineaDeCorte _corte = new();

    // ── RD-96: CuposEnDisputa realizable ──

    [Fact]
    public void RD_96_EmpateLimitadoPorPresupuesto_ReduceCuposEnDisputaALosQueCabenJuntos()
    {
        var consolidados = _consolidacion.Consolidar([
            Post("Previo", 500m, 90m),
            Post("E1", 700m, 80m),
            Post("E2", 800m, 80m),
            Post("E3", 900m, 80m)
        ], Rubrica()).Valor;

        // Cupo restante 2 y presupuesto restante 1500: dos del grupo caben juntos (700 + 800).
        var resultado = _corte.Aplicar(consolidados, new CondicionesDeOtorgamiento(3, Dinero.Crear(2000m).Valor), null);

        var caso = resultado.CasosLimite.Should().ContainSingle().Subject;
        caso.Tipo.Should().Be(TipoDeCasoLimite.Empate);
        caso.CuposEnDisputa.Should().Be(2, "N nunca supera lo que cabe junto en el presupuesto restante");
        caso.PresupuestoRestante!.Valor.Should().Be(1500m);
    }

    [Fact]
    public void RD_96_EmpateConPresupuestoParaUnoSolo_DejaCuposEnDisputaEnUno()
    {
        var consolidados = _consolidacion.Consolidar([
            Post("Previo", 500m, 90m),
            Post("E1", 700m, 80m),
            Post("E2", 800m, 80m),
            Post("E3", 900m, 80m)
        ], Rubrica()).Valor;

        // Presupuesto restante 1000: solo uno del grupo cabe (700).
        var resultado = _corte.Aplicar(consolidados, new CondicionesDeOtorgamiento(3, Dinero.Crear(1500m).Valor), null);

        resultado.CasosLimite.Should().ContainSingle()
            .Which.CuposEnDisputa.Should().Be(1, "la selección de exactamente N debe ser siempre factible");
    }

    // ── CA-23.1: empate resuelto ──

    [Fact]
    public void CA_23_1_EmpateResuelto_SeleccionadaDentroYLasOtrasEncabezanLaEsperaEnElOrdenIndicado()
    {
        var ranking = RankingConEmpateDeTres(out var e1, out var e2, out var e3);
        var caso = ranking.CasosLimite.Single();

        var resultado = ranking.ResolverCasoLimite(
            caso.Id,
            [Seleccion(e2, "Mejor situación socioeconómica")],
            [e3.Id, e1.Id],
            null,
            ElCoordinador,
            SinConflictos,
            Ahora);

        resultado.EsExito.Should().BeTrue();
        ranking.Posiciones.Single(p => p.PostulacionId == e2.Id).Ubicacion
            .Should().Be(UbicacionRespectoDelCorte.DentroDelCorte);
        ranking.Posiciones.Single(p => p.PostulacionId == e1.Id).Ubicacion
            .Should().Be(UbicacionRespectoDelCorte.ListaDeEspera);
        ranking.Posiciones.Single(p => p.PostulacionId == e3.Id).Ubicacion
            .Should().Be(UbicacionRespectoDelCorte.ListaDeEspera);

        ranking.Posiciones.OrderBy(p => p.Posicion).Select(p => p.Posicion).Should().Equal(1, 2, 3, 4);
        ranking.ParaListaDeEspera.Select(p => p.PostulacionId).Should().Equal([e3.Id, e1.Id],
            "las no seleccionadas encabezan la lista de espera en el orden indicado por el decisor");
    }

    [Fact]
    public void CA_23_1_EmpateResuelto_SinOrdenIndicado_ConservaElOrdenPrevioDeLaEspera()
    {
        var ranking = RankingConEmpateDeTres(out var e1, out var e2, out var e3);
        var caso = ranking.CasosLimite.Single();

        ranking.ResolverCasoLimite(caso.Id, [Seleccion(e2, "Decisión del comité")], [], null,
            ElCoordinador, SinConflictos, Ahora).EsExito.Should().BeTrue();

        ranking.ParaListaDeEspera.Select(p => p.PostulacionId).Should().Equal([e1.Id, e3.Id],
            "sin orden indicado se conserva el orden determinístico previo por posición");
    }

    [Fact]
    public void CA_23_1_EmpateResuelto_ActualizaLineaDeCorteYGuardaLaResolucion()
    {
        var ranking = RankingConEmpateDeTres(out var e1, out var e2, out var e3);
        var caso = ranking.CasosLimite.Single();

        ranking.ResolverCasoLimite(caso.Id, [Seleccion(e2, "Acta 23")], [e1.Id, e3.Id], null,
            ElCoordinador, SinConflictos, Ahora).EsExito.Should().BeTrue();

        ranking.LineaDeCorte.UltimaPosicionDentro.Should().Be(2);
        ranking.LineaDeCorte.CupoUsado.Should().Be(2);
        ranking.LineaDeCorte.PresupuestoUsado.Valor.Should().Be(2000m);
        caso.Resuelto.Should().BeTrue();
        caso.BloqueaEmision.Should().BeFalse();
        caso.Resolucion.Should().NotBeNull();
        caso.Resolucion!.DecisorId.Should().Be(Coordinador);
        caso.Resolucion.Rol.Should().Be(RolDecisor.Coordinador);
        caso.Resolucion.Seleccionadas.Should().Equal(e2.Id);
        caso.Resolucion.JustificacionesPorPostulacion[e2.Id].Should().Be("Acta 23");
        caso.Resolucion.ResueltoEn.Should().Be(Ahora);
    }

    // ── CA-23.2 / FA-2: cantidad distinta de N o selección inválida ──

    [Theory]
    [InlineData(0)]
    [InlineData(2)]
    public void CA_23_2_Y_FA_2_CantidadDistintaDeN_SeRechazaSinMutar(int cantidad)
    {
        var ranking = RankingConEmpateDeTres(out var e1, out var e2, out var e3);
        var caso = ranking.CasosLimite.Single();
        var seleccion = new[] { e1, e2 }
            .Take(cantidad)
            .Select(c => Seleccion(c, "Justificación"))
            .ToList();

        var resultado = ranking.ResolverCasoLimite(caso.Id, seleccion, [], null,
            ElCoordinador, SinConflictos, Ahora);

        resultado.Error.Codigo.Should().Be(RankingErrors.CantidadDeSeleccionadasInvalida.Codigo);
        caso.Resuelto.Should().BeFalse();
        ranking.EventosPendientes.Should().BeEmpty();
        ranking.Posiciones.Count(p => p.Ubicacion == UbicacionRespectoDelCorte.DentroDelCorte)
            .Should().Be(1, "solo la postulación previa al empate estaba dentro del corte");
    }

    [Fact]
    public void CA_23_2_SeleccionRepetidaOAjenaAlEmpate_SeRechaza()
    {
        var ranking = RankingConEmpateDeTres(out var e1, out var e2, out _);
        var caso = ranking.CasosLimite.Single();

        var repetida = ranking.ResolverCasoLimite(caso.Id,
            [Seleccion(e1, "Uno"), Seleccion(e1, "Dos")], [], null, ElCoordinador, SinConflictos, Ahora);
        repetida.Error.Codigo.Should().Be(RankingErrors.SeleccionDeCasoLimiteInvalida.Codigo);

        var ajena = ranking.ResolverCasoLimite(caso.Id,
            [Seleccion(NuevoCaso("Externa", 1000m, 50m), "Dos")], [], null,
            ElCoordinador, SinConflictos, Ahora);
        ajena.Error.Codigo.Should().Be(RankingErrors.SeleccionDeCasoLimiteInvalida.Codigo);

        caso.Resuelto.Should().BeFalse();
        ranking.EventosPendientes.Should().BeEmpty();
    }

    // ── CA-23.3 / FA-3: justificación vacía ──

    [Theory]
    [InlineData("")]
    [InlineData("   ")]
    public void CA_23_3_Y_FA_3_JustificacionVacia_DevuelveElMensajeExacto(string justificacion)
    {
        var postulacion = PostulacionId.Nuevo();

        var resultado = SeleccionJustificada.Crear(postulacion, justificacion);

        resultado.EsFallo.Should().BeTrue();
        resultado.Error.Codigo.Should().Be(RankingErrors.JustificacionDeDecisionFinalRequerida.Codigo);
        resultado.Error.Descripcion.Should().Be("Es obligatorio justificar la decisión final");
    }

    // ── FA-5: la selección excede el presupuesto restante ──

    [Fact]
    public void FA_5_Empate_SeleccionExcedeElPresupuesto_IndicaElMontoDisponible()
    {
        var ranking = RankingConEmpateAcotadoPorPresupuesto(out var e1, out var e2, out _);
        var caso = ranking.CasosLimite.Single();
        caso.CuposEnDisputa.Should().Be(2);

        var resultado = ranking.ResolverCasoLimite(caso.Id,
            [Seleccion(e1, "Uno"), Seleccion(e2, "Dos")], [], null, ElCoordinador, SinConflictos, Ahora);

        resultado.Error.Codigo.Should().Be(RankingErrors.PresupuestoInsuficienteParaSeleccion(1500m).Codigo);
        resultado.Error.Descripcion.Should().Contain("1500.00");
        caso.Resuelto.Should().BeFalse();
        ranking.EventosPendientes.Should().BeEmpty();
    }

    // ── CA-23.6: bitácora completa sin notificaciones ──

    [Fact]
    public void CA_23_6_EmpateResuelto_RegistraUnSoloCasoLimiteResueltoCompletoSinNotificaciones()
    {
        var ranking = RankingConEmpateDeTres(out var e1, out var e2, out var e3);
        var caso = ranking.CasosLimite.Single();
        ranking.LimpiarEventos();

        ranking.ResolverCasoLimite(caso.Id, [Seleccion(e2, "Acta 23")], [e1.Id, e3.Id], "Empate resuelto",
            LaJefatura, SinConflictos, Ahora).EsExito.Should().BeTrue();

        var evento = ranking.EventosPendientes.Should().ContainSingle().Which.Should().BeOfType<CasoLimiteResuelto>().Subject;
        evento.CicloId.Should().Be(ranking.CicloId);
        evento.ProgramaId.Should().Be(ranking.ProgramaId);
        evento.CasoLimiteId.Should().Be(caso.Id);
        evento.Tipo.Should().Be(TipoDeCasoLimite.Empate);
        evento.DecisorId.Should().Be(Jefatura);
        evento.RolDecisor.Should().Be(RolDecisor.JefaturaDelComite);
        evento.PostulacionesInvolucradas.Should().BeEquivalentTo([e1.Id, e2.Id, e3.Id]);
        evento.Seleccionadas.Should().Equal(e2.Id);
        evento.Justificaciones.Should().ContainSingle()
            .Which.PostulacionId.Should().Be(e2.Id);
        evento.Justificaciones.Single().Justificacion.Should().Be("Acta 23");
        evento.OrdenListaDeEspera.Should().Equal(e1.Id, e3.Id);
        evento.OcurridoEn.Should().Be(Ahora);
        ranking.EventosPendientes.OfType<IEventoDeDominio>().Should().HaveCount(1,
            "HU-23 no emite notificaciones ni otros eventos");
    }

    // ── FA-4 / RD-99 / RD-100: conflicto y autorización ──

    [Fact]
    public void FA_4_ConflictoDelDecisorConUnInvolucrado_SeNiegaSinMutarNiRegistrar()
    {
        var ranking = RankingConEmpateDeTres(out var e1, out _, out _);
        var caso = ranking.CasosLimite.Single();
        var conflictos = new ConflictosDelDecisor(e1.Postulante);

        var resultado = ranking.ResolverCasoLimite(caso.Id, [], [], null,
            ElCoordinador, conflictos, Ahora);

        resultado.Error.Should().Be(Error.AccesoDenegado);
        caso.Resuelto.Should().BeFalse();
        ranking.EventosPendientes.Should().BeEmpty();
    }

    [Fact]
    public void CA_23_5_JefaturaDelComiteActiva_QuedaAutorizadaYRegistraSuRol()
    {
        var ranking = RankingConEmpateDeTres(out _, out var e2, out _);
        var caso = ranking.CasosLimite.Single();

        var resultado = ranking.ResolverCasoLimite(caso.Id, [Seleccion(e2, "Acta de la Jefatura")], [], null,
            LaJefatura, SinConflictos, Ahora);

        resultado.EsExito.Should().BeTrue();
        caso.Resolucion!.DecisorId.Should().Be(Jefatura);
        caso.Resolucion.Rol.Should().Be(RolDecisor.JefaturaDelComite);
    }

    // ── Ranking Emitido, caso ya resuelto, caso inexistente y permutación inválida ──

    [Fact]
    public void CasoInexistente_SeRechaza()
    {
        var ranking = RankingConEmpateDeTres(out _, out _, out _);

        var resultado = ranking.ResolverCasoLimite(CasoLimiteId.Nuevo(), [], [], null,
            ElCoordinador, SinConflictos, Ahora);

        resultado.Error.Should().Be(RankingErrors.CasoLimiteNoEncontrado);
    }

    [Fact]
    public void CasoYaResuelto_SeRechazaSinRegistrarOtroEvento()
    {
        var ranking = RankingConEmpateDeTres(out _, out var e2, out _);
        var caso = ranking.CasosLimite.Single();
        ranking.ResolverCasoLimite(caso.Id, [Seleccion(e2, "Acta")], [], null,
            ElCoordinador, SinConflictos, Ahora).EsExito.Should().BeTrue();
        ranking.LimpiarEventos();

        var resultado = ranking.ResolverCasoLimite(caso.Id, [Seleccion(e2, "Otra acta")], [], null,
            ElCoordinador, SinConflictos, Ahora);

        resultado.Error.Should().Be(RankingErrors.CasoLimiteYaResuelto);
        ranking.EventosPendientes.Should().BeEmpty();
    }

    [Fact]
    public void RankingEmitido_SeRechazaSinMutar()
    {
        var ranking = RankingConEmpateDeTres(out _, out var e2, out _);
        var caso = ranking.CasosLimite.Single();
        ranking.ResolverCasoLimite(caso.Id, [Seleccion(e2, "Acta")], [], null,
            ElCoordinador, SinConflictos, Ahora).EsExito.Should().BeTrue();
        var hoy = DateOnly.FromDateTime(Ahora.UtcDateTime);
        ranking.Emitir(VigenciaDeListaDeEspera.Crear(hoy.AddDays(30), hoy).Valor, Coordinador, Ahora)
            .EsExito.Should().BeTrue();
        ranking.LimpiarEventos();

        var resultado = ranking.ResolverCasoLimite(caso.Id, [Seleccion(e2, "Otra acta")], [], null,
            ElCoordinador, SinConflictos, Ahora);

        resultado.Error.Should().Be(RankingErrors.YaEmitido);
        ranking.EventosPendientes.Should().BeEmpty();
    }

    [Fact]
    public void OrdenListaDeEsperaQueNoEsPermutacionExacta_SeRechaza()
    {
        var ranking = RankingConEmpateDeTres(out var e1, out var e2, out _);
        var caso = ranking.CasosLimite.Single();

        var resultado = ranking.ResolverCasoLimite(caso.Id,
            [Seleccion(e2, "Acta")], [e1.Id, e2.Id], null, ElCoordinador, SinConflictos, Ahora);

        resultado.Error.Should().Be(RankingErrors.OrdenDeListaDeEsperaInvalido);
        caso.Resuelto.Should().BeFalse();
        ranking.EventosPendientes.Should().BeEmpty();
    }

    // ── CA-23.4 / FA-1 / RD-97: presupuesto insuficiente ──

    [Fact]
    public void CA_23_4_PresupuestoInsuficiente_EligePosteriorQueCabeYDejaPrimeraALaQueNoCupo()
    {
        var ranking = RankingConPresupuestoInsuficiente(out var p3, out var p4);
        var caso = ranking.CasosLimite.Single();

        var resultado = ranking.ResolverCasoLimite(caso.Id, [Seleccion(p4, "Cabe en el presupuesto")], [], null,
            LaJefatura, SinConflictos, Ahora);

        resultado.EsExito.Should().BeTrue();
        ranking.Posiciones.Single(p => p.PostulacionId == p4.Id).Ubicacion
            .Should().Be(UbicacionRespectoDelCorte.DentroDelCorte);
        ranking.ParaListaDeEspera.First().PostulacionId.Should().Be(p3.Id,
            "la postulación que no cupo queda primera en la lista de espera");
        ranking.LineaDeCorte.UltimaPosicionDentro.Should().Be(3);
        ranking.LineaDeCorte.CupoUsado.Should().Be(3);
        ranking.LineaDeCorte.PresupuestoUsado.Valor.Should().Be(2700m);
        caso.Resuelto.Should().BeTrue();
        caso.Resolucion!.Seleccionadas.Should().Equal(p4.Id);
    }

    [Fact]
    public void FA_1_PresupuestoInsuficiente_DejaElCupoSinAsignarConJustificacionGeneral()
    {
        var ranking = RankingConPresupuestoInsuficiente(out var p3, out _);
        var caso = ranking.CasosLimite.Single();

        var resultado = ranking.ResolverCasoLimite(caso.Id, [], [], "Ninguna candidata posterior cabe",
            ElCoordinador, SinConflictos, Ahora);

        resultado.EsExito.Should().BeTrue();
        caso.Resuelto.Should().BeTrue();
        caso.Resolucion!.Seleccionadas.Should().BeEmpty();
        caso.Resolucion.JustificacionGeneral.Should().Be("Ninguna candidata posterior cabe");
        ranking.ParaListaDeEspera.First().PostulacionId.Should().Be(p3.Id);
        ranking.LineaDeCorte.CupoUsado.Should().Be(2);
        var evento = ranking.EventosPendientes.Should().ContainSingle()
            .Which.Should().BeOfType<CasoLimiteResuelto>().Subject;
        evento.Seleccionadas.Should().BeEmpty();
        evento.JustificacionGeneral.Should().Be("Ninguna candidata posterior cabe",
            "la bitácora inmutable debe conservar el único fundamento de FA-1 (CA-23.6)");
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("   ")]
    public void FA_1_PresupuestoInsuficiente_SinJustificacionGeneral_SeRechaza(string? justificacion)
    {
        var ranking = RankingConPresupuestoInsuficiente(out _, out _);
        var caso = ranking.CasosLimite.Single();

        var resultado = ranking.ResolverCasoLimite(caso.Id, [], [], justificacion,
            ElCoordinador, SinConflictos, Ahora);

        resultado.Error.Should().Be(RankingErrors.JustificacionDeDecisionFinalRequerida);
        caso.Resuelto.Should().BeFalse();
        ranking.EventosPendientes.Should().BeEmpty();
    }

    [Fact]
    public void FA_5_PresupuestoInsuficiente_PosteriorQueExcede_IndicaElPresupuestoDisponible()
    {
        var ranking = RankingConPresupuestoInsuficiente(montoPosterior: 900m, out _, out var posterior);
        var caso = ranking.CasosLimite.Single();

        var resultado = ranking.ResolverCasoLimite(caso.Id, [Seleccion(posterior, "Intento")], [], null,
            ElCoordinador, SinConflictos, Ahora);

        resultado.Error.Codigo.Should().Be(RankingErrors.PresupuestoInsuficienteParaSeleccion(800m).Codigo);
        resultado.Error.Descripcion.Should().Contain("800.00");
        caso.Resuelto.Should().BeFalse();
        ranking.EventosPendientes.Should().BeEmpty();
    }

    [Fact]
    public void RD_97_PresupuestoInsuficiente_NoPermiteSeleccionarLaPostulacionQueNoCupo()
    {
        var ranking = RankingConPresupuestoInsuficiente(out var p3, out _);
        var caso = ranking.CasosLimite.Single();

        var resultado = ranking.ResolverCasoLimite(caso.Id, [Seleccion(p3, "Insistir")], [], null,
            ElCoordinador, SinConflictos, Ahora);

        resultado.Error.Codigo.Should().Be(RankingErrors.SeleccionDeCasoLimiteInvalida.Codigo);
        caso.Resuelto.Should().BeFalse();
    }

    // ── Apoyo ──

    private static Rubrica Rubrica()
    {
        var ciclo = ConRubricaVigente();
        return ciclo.Rubrica;
    }

    private static CicloDeEvaluacion CicloCerrado()
    {
        var ciclo = Nuevo();
        ciclo.GuardarRubrica(Valida(), Ahora).EsExito.Should().BeTrue();
        ciclo.RegistrarAsignacion(Limite, Ahora).EsExito.Should().BeTrue();
        ciclo.CerrarPeriodoDeRevision(AvanceDeRevision.Vacio, Coordinador, Ahora.AddDays(1)).EsExito.Should().BeTrue();
        ciclo.LimpiarEventos();
        return ciclo;
    }

    private static Caso NuevoCaso(string nombre, decimal monto, decimal puntaje, int horas = 0)
    {
        var id = PostulacionId.Nuevo();
        var postulante = PostulanteId.Nuevo();
        return new Caso(id, postulante, new PostulacionAConsolidar(
            id, postulante, nombre, Ahora.AddHours(horas),
            Dinero.Crear(monto).Valor, [Puntaje.Crear(puntaje).Valor]));
    }

    private Ranking RankingConEmpateDeTres(out Caso e1, out Caso e2, out Caso e3)
    {
        var previo = NuevoCaso("Previo", 1000m, 90m);
        e1 = NuevoCaso("E1", 1000m, 78.5m, 1);
        e2 = NuevoCaso("E2", 1000m, 78.5m, 2);
        e3 = NuevoCaso("E3", 1000m, 78.5m, 3);

        var ranking = Ranking.Consolidar(CicloCerrado(),
            [previo.Entrada, e1.Entrada, e2.Entrada, e3.Entrada],
            new CondicionesDeOtorgamiento(2, Dinero.Crear(10000m).Valor),
            _consolidacion, _corte, Ahora).Valor;
        ranking.LimpiarEventos();
        return ranking;
    }

    private Ranking RankingConEmpateAcotadoPorPresupuesto(out Caso caro, out Caso medio, out Caso barato)
    {
        var previo = NuevoCaso("Previo", 500m, 90m);
        caro = NuevoCaso("Caro", 1000m, 80m, 1);
        medio = NuevoCaso("Medio", 900m, 80m, 2);
        barato = NuevoCaso("Barato", 600m, 80m, 3);

        var ranking = Ranking.Consolidar(CicloCerrado(),
            [previo.Entrada, caro.Entrada, medio.Entrada, barato.Entrada],
            new CondicionesDeOtorgamiento(3, Dinero.Crear(2000m).Valor),
            _consolidacion, _corte, Ahora).Valor;
        ranking.LimpiarEventos();
        return ranking;
    }

    private Ranking RankingConPresupuestoInsuficiente(out Caso queNoCabe, out Caso posterior) =>
        RankingConPresupuestoInsuficiente(700m, out queNoCabe, out posterior);

    private Ranking RankingConPresupuestoInsuficiente(
        decimal montoPosterior, out Caso queNoCabe, out Caso posterior)
    {
        var p1 = NuevoCaso("P1", 1000m, 95m);
        var p2 = NuevoCaso("P2", 1000m, 90m, 1);
        queNoCabe = NuevoCaso("P3", 1000m, 85m, 2);
        posterior = NuevoCaso("P4", montoPosterior, 70m, 3);

        var ranking = Ranking.Consolidar(CicloCerrado(),
            [p1.Entrada, p2.Entrada, queNoCabe.Entrada, posterior.Entrada],
            new CondicionesDeOtorgamiento(3, Dinero.Crear(2800m).Valor),
            _consolidacion, _corte, Ahora).Valor;
        ranking.LimpiarEventos();
        return ranking;
    }

    private static SeleccionJustificada Seleccion(Caso caso, string justificacion) =>
        SeleccionJustificada.Crear(caso.Id, justificacion).Valor;

    private sealed record Caso(PostulacionId Id, PostulanteId Postulante, PostulacionAConsolidar Entrada);

    private static PostulacionAConsolidar Post(string nombre, decimal monto, decimal puntaje) =>
        new(PostulacionId.Nuevo(), PostulanteId.Nuevo(), nombre, Ahora,
            Dinero.Crear(monto).Valor, [Puntaje.Crear(puntaje).Valor]);
}
