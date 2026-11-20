using Ascenso.Evaluacion.Domain.Ciclos;
using static Ascenso.Evaluacion.Domain.Tests.Ciclos.CicloDePrueba;

namespace Ascenso.Evaluacion.Domain.Tests.Ciclos;

/// <summary>HU-15 FA-3, RD-40, RD-44.</summary>
public class ModificarRubricaTests
{
    [Fact]
    public void ModificacionValida_SigueVigente_YRegistraRubricaModificada()
    {
        var ciclo = ConRubricaVigente();
        var definicion = Definicion(25m, 55m,
            Criterio("Mérito académico", 50m),
            Criterio("Necesidad socioeconómica", 30m),
            Criterio("Ensayo", 20m));

        var resultado = ciclo.GuardarRubrica(definicion, Ahora);

        resultado.EsExito.Should().BeTrue();
        ciclo.Rubrica.Estado.Should().Be(EstadoRubrica.Vigente);
        ciclo.Pesos().Should().Equal(50m, 30m, 20m);
        ciclo.Rubrica.Umbral!.Puntos.Should().Be(25m);
        ciclo.Rubrica.PuntajeMinimo!.Valor.Should().Be(55m);

        var evento = ciclo.EventosPendientes.Should().ContainSingle()
            .Which.Should().BeOfType<RubricaModificada>().Subject;
        evento.Criterios.Select(c => c.Peso).Should().Equal(50m, 30m, 20m);
        evento.UmbralDeDiscrepancia.Should().Be(25m);
        evento.PuntajeMinimoDeAprobacion.Should().Be(55m);
    }

    [Fact]
    public void QuitarUnCriterioDeLaVigente_EsUnaModificacion()
    {
        var ciclo = ConRubricaVigente();

        ciclo.GuardarRubrica(Definicion(20m, null, Criterio("Mérito académico", 60m), Criterio("Ensayo", 40m)), Ahora)
            .EsExito.Should().BeTrue();

        ciclo.Rubrica.Criterios.Should().HaveCount(2);
        ciclo.EventosPendientes.Should().ContainSingle().Which.Should().BeOfType<RubricaModificada>();
    }

    [Fact]
    public void RD_40_ModificacionInvalida_ConservaLaVersionVigenteAnterior()
    {
        var ciclo = ConRubricaVigente();

        var resultado = ciclo.GuardarRubrica(ConPesos(40m, 40m, 15m), Ahora);

        resultado.Error.Descripcion.Should().EndWith("Suma actual: 95%");
        ciclo.Rubrica.Estado.Should().Be(EstadoRubrica.Vigente);
        ciclo.Pesos().Should().Equal(40m, 40m, 20m);
        ciclo.Rubrica.Criterios.Select(c => c.Nombre).Should().Contain("Ensayo");
        ciclo.EventosPendientes.Should().BeEmpty();
    }

    [Fact]
    public void RD_44_GuardarSinCambios_NoRegistraRubricaModificada()
    {
        var ciclo = ConRubricaVigente();
        var criteriosAntes = ciclo.Rubrica.Criterios.Select(c => c.Id).ToList();

        var resultado = ciclo.GuardarRubrica(Valida(), Ahora);

        resultado.EsExito.Should().BeTrue();
        ciclo.Rubrica.Estado.Should().Be(EstadoRubrica.Vigente);
        ciclo.Rubrica.Criterios.Select(c => c.Id).Should().Equal(criteriosAntes);
        ciclo.EventosPendientes.Should().BeEmpty();
    }

    [Fact]
    public void RD_44_DiferenciasSoloDeEspaciosEnLosExtremos_NoSonUnCambio()
    {
        var ciclo = ConRubricaVigente();
        var definicion = Definicion(20.00m, null,
            Criterio(" Mérito académico ", 40.00m, descripcion: " Cómo puntuar Mérito académico "),
            Criterio("Necesidad socioeconómica", 40m),
            Criterio("Ensayo ", 20m, descripcion: "Cómo puntuar Ensayo"));

        ciclo.GuardarRubrica(definicion, Ahora).EsExito.Should().BeTrue();

        ciclo.EventosPendientes.Should().BeEmpty();
    }

    [Fact]
    public void CambiarSoloLaDescripcion_EsUnaModificacion()
    {
        var ciclo = ConRubricaVigente();
        var definicion = Definicion(20m, null,
            Criterio("Mérito académico", 40m, descripcion: "Promedio de notas"),
            Criterio("Necesidad socioeconómica", 40m),
            Criterio("Ensayo", 20m));

        ciclo.GuardarRubrica(definicion, Ahora).EsExito.Should().BeTrue();

        ciclo.EventosPendientes.Should().ContainSingle().Which.Should().BeOfType<RubricaModificada>();
    }
}
