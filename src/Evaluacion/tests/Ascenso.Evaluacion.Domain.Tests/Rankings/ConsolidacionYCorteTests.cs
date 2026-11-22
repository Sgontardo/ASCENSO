using Ascenso.Evaluacion.Domain.Ciclos;
using Ascenso.Evaluacion.Domain.Comun;
using Ascenso.Evaluacion.Domain.Rankings;
using static Ascenso.Evaluacion.Domain.Tests.Ciclos.CicloDePrueba;

namespace Ascenso.Evaluacion.Domain.Tests.Rankings;

/// <summary>HU-20: ServicioDeConsolidacion y PoliticaDeLineaDeCorte (CA-20.1 a CA-20.4, CA-20.6, FA-3 a FA-5, RD-82 a RD-84).</summary>
public class ConsolidacionYCorteTests
{
    private readonly ServicioDeConsolidacion _consolidacion = new();
    private readonly PoliticaDeLineaDeCorte _corte = new();

    private static PostulacionAConsolidar Post(
        string nombre, decimal monto, DateTimeOffset recibida, params decimal[] puntajesEnviados) =>
        new(
            PostulacionId.Nuevo(),
            PostulanteId.Nuevo(),
            nombre,
            recibida,
            Dinero.Crear(monto).Valor,
            puntajesEnviados.Select(p => Puntaje.Crear(p).Valor).ToList());

    private static Rubrica RubricaCon(decimal umbral = 20m, decimal? minimo = null)
    {
        var ciclo = Nuevo();
        ciclo.GuardarRubrica(Valida(umbral, minimo), Ahora).EsExito.Should().BeTrue();
        return ciclo.Rubrica;
    }

    [Fact]
    public void CA_20_1_Y_CA_20_2_ConsolidaOrdenaDescendenteYDesempataPorRecibidaEn()
    {
        var rubrica = RubricaCon();
        var p79 = Post("Ana", 1000m, Ahora.AddHours(1), 76m, 82m);
        var p85 = Post("Luis", 1000m, Ahora.AddHours(3), 85.50m);
        var p70b = Post("Carla", 1000m, Ahora.AddHours(2), 70.25m);
        var p70a = Post("Pedro", 1000m, Ahora.AddHours(1), 70.25m);

        var res = _consolidacion.Consolidar([p79, p85, p70b, p70a], rubrica);

        res.EsExito.Should().BeTrue();
        res.Valor.Select(r => r.NombreDelPostulante).Should().Equal("Luis", "Ana", "Pedro", "Carla");
        res.Valor[1].PuntajeConsolidado.Valor.Should().Be(79.00m);
    }

    [Fact]
    public void CA_20_3_CortePorCupo_DejaDosDentroYDosEnListaDeEspera()
    {
        var rubrica = RubricaCon();
        var consolidados = _consolidacion.Consolidar([
            Post("P1", 1000m, Ahora.AddHours(1), 90m),
            Post("P2", 1000m, Ahora.AddHours(2), 85m),
            Post("P3", 1000m, Ahora.AddHours(3), 80m),
            Post("P4", 1000m, Ahora.AddHours(4), 75m)
        ], rubrica).Valor;

        var resultado = _corte.Aplicar(consolidados, new CondicionesDeOtorgamiento(2, Dinero.Crear(10000m).Valor), null);

        resultado.LineaDeCorte.UltimaPosicionDentro.Should().Be(2);
        resultado.LineaDeCorte.CupoUsado.Should().Be(2);
        resultado.Posiciones.Should().HaveCount(4);
        resultado.Posiciones.Where(p => p.Ubicacion == UbicacionRespectoDelCorte.DentroDelCorte)
            .Select(p => p.NombreDelPostulante).Should().Equal("P1", "P2");
        resultado.Posiciones.Where(p => p.Ubicacion == UbicacionRespectoDelCorte.ListaDeEspera)
            .Select(p => p.NombreDelPostulante).Should().Equal("P3", "P4");
        resultado.CasosLimite.Should().BeEmpty();
    }

    [Fact]
    public void CA_20_4_CortePorPresupuesto_CortaEnTerceraPosicion()
    {
        var rubrica = RubricaCon();
        var consolidados = _consolidacion.Consolidar([
            Post("P1", 1000m, Ahora.AddHours(1), 95m),
            Post("P2", 1000m, Ahora.AddHours(2), 90m),
            Post("P3", 1000m, Ahora.AddHours(3), 85m),
            Post("P4", 1000m, Ahora.AddHours(4), 80m),
            Post("P5", 1000m, Ahora.AddHours(5), 75m)
        ], rubrica).Valor;

        var resultado = _corte.Aplicar(consolidados, new CondicionesDeOtorgamiento(5, Dinero.Crear(3000m).Valor), null);

        resultado.LineaDeCorte.UltimaPosicionDentro.Should().Be(3);
        resultado.LineaDeCorte.CupoUsado.Should().Be(3);
        resultado.LineaDeCorte.PresupuestoUsado.Valor.Should().Be(3000m);
        resultado.Posiciones.Count(p => p.Ubicacion == UbicacionRespectoDelCorte.ListaDeEspera).Should().Be(2);
    }

    [Fact]
    public void RD_82_CA_20_6_BajoPuntajeMinimo_SeSeparaAntesDelCorteYNoConsumeCupo()
    {
        var rubrica = RubricaCon(minimo: 60m);
        var consolidados = _consolidacion.Consolidar([
            Post("Aprobado", 1000m, Ahora.AddHours(1), 70m),
            Post("Reprobado", 1000m, Ahora.AddHours(2), 55m)
        ], rubrica).Valor;

        var resultado = _corte.Aplicar(consolidados, new CondicionesDeOtorgamiento(1, Dinero.Crear(5000m).Valor),
            rubrica.PuntajeMinimo);

        resultado.Posiciones.Single(p => p.NombreDelPostulante == "Aprobado").Ubicacion
            .Should().Be(UbicacionRespectoDelCorte.DentroDelCorte);
        resultado.Posiciones.Single(p => p.NombreDelPostulante == "Reprobado").Ubicacion
            .Should().Be(UbicacionRespectoDelCorte.BajoPuntajeMinimo);
    }

    [Fact]
    public void FA_3_EmpateDeTresPorDosCupos_GeneraCasoLimiteEmpateYPreservaTodasLasPosiciones()
    {
        var rubrica = RubricaCon();
        var p1 = Post("P1", 1000m, Ahora.AddHours(1), 95m);
        var e1 = Post("E1", 1000m, Ahora.AddHours(2), 80m);
        var e2 = Post("E2", 1000m, Ahora.AddHours(3), 80m);
        var e3 = Post("E3", 1000m, Ahora.AddHours(4), 80m);
        var p5 = Post("P5", 1000m, Ahora.AddHours(5), 70m);
        var consolidados = _consolidacion.Consolidar([p1, e1, e2, e3, p5], rubrica).Valor;

        var resultado = _corte.Aplicar(consolidados, new CondicionesDeOtorgamiento(3, Dinero.Crear(10000m).Valor), null);

        resultado.Posiciones.Should().HaveCount(5);
        resultado.LineaDeCorte.UltimaPosicionDentro.Should().Be(1);
        var caso = resultado.CasosLimite.Should().ContainSingle().Subject;
        caso.Tipo.Should().Be(TipoDeCasoLimite.Empate);
        caso.BloqueaEmision.Should().BeTrue();
        caso.CuposEnDisputa.Should().Be(2);
        caso.PostulacionesInvolucradas.Should().BeEquivalentTo([e1.PostulacionId, e2.PostulacionId, e3.PostulacionId]);
    }

    [Fact]
    public void FA_4_PresupuestoInsuficienteConCupoRestante_GeneraCasoLimiteInformativo()
    {
        var rubrica = RubricaCon();
        var consolidados = _consolidacion.Consolidar([
            Post("P1", 1000m, Ahora.AddHours(1), 95m),
            Post("P2", 1000m, Ahora.AddHours(2), 90m),
            Post("P3", 800m, Ahora.AddHours(3), 85m)
        ], rubrica).Valor;

        var resultado = _corte.Aplicar(consolidados, new CondicionesDeOtorgamiento(3, Dinero.Crear(2500m).Valor), null);

        resultado.LineaDeCorte.UltimaPosicionDentro.Should().Be(2);
        var caso = resultado.CasosLimite.Should().ContainSingle().Subject;
        caso.Tipo.Should().Be(TipoDeCasoLimite.PresupuestoInsuficiente);
        caso.BloqueaEmision.Should().BeFalse();
        caso.PresupuestoRestante!.Valor.Should().Be(500m);
    }

    [Fact]
    public void FA_5_SinCupoOPresupuesto_CorteEnCeroConAlertaYSinBloqueo()
    {
        var rubrica = RubricaCon();
        var consolidados = _consolidacion.Consolidar([Post("P1", 1000m, Ahora, 90m)], rubrica).Valor;

        var resultado = _corte.Aplicar(consolidados, new CondicionesDeOtorgamiento(0, Dinero.Crear(5000m).Valor), null);

        resultado.LineaDeCorte.UltimaPosicionDentro.Should().Be(0);
        resultado.Alerta.Should().Contain("Sin cupo o presupuesto disponible para otorgar becas en este ciclo");
        resultado.CasosLimite.Should().BeEmpty();
        resultado.Posiciones.Single().Ubicacion.Should().Be(UbicacionRespectoDelCorte.ListaDeEspera);
    }
}
