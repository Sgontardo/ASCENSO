using Ascenso.Evaluacion.Domain.Ciclos;
using Ascenso.Evaluacion.Domain.Comun;
using static Ascenso.Evaluacion.Domain.Tests.Ciclos.CicloDePrueba;

namespace Ascenso.Evaluacion.Domain.Tests.Ciclos;

/// <summary>HU-15 pasos 3 a 7, FA-1, FA-2, RD-42, RD-43.</summary>
public class GuardarRubricaTests
{
    [Fact]
    public void Abrir_DejaLaRubricaEnBorradorSinCriterios()
    {
        var cicloId = CicloId.Nuevo();
        var programaId = ProgramaId.Nuevo();

        var ciclo = CicloDeEvaluacion.Abrir(cicloId, programaId, Apertura);

        ciclo.Id.Should().Be(cicloId);
        ciclo.ProgramaId.Should().Be(programaId);
        ciclo.AperturaDelCiclo.Should().Be(Apertura);
        ciclo.Rubrica.Estado.Should().Be(EstadoRubrica.Borrador);
        ciclo.Rubrica.Criterios.Should().BeEmpty();
        ciclo.Rubrica.Umbral.Should().BeNull();
        ciclo.EventosPendientes.Should().BeEmpty();
    }

    [Fact]
    public void CA_15_1_RubricaValida_QuedaVigente_YRegistraRubricaGuardada()
    {
        var ciclo = Nuevo();

        var resultado = ciclo.GuardarRubrica(Valida(), Ahora);

        resultado.EsExito.Should().BeTrue();
        ciclo.Rubrica.Estado.Should().Be(EstadoRubrica.Vigente);
        ciclo.Rubrica.Criterios.Select(c => c.Nombre)
            .Should().Equal("Mérito académico", "Necesidad socioeconómica", "Ensayo");
        ciclo.Pesos().Should().Equal(40m, 40m, 20m);
        ciclo.Rubrica.Criterios.Should().OnlyContain(c => c.Rango.Minimo == 0m && c.Rango.Maximo == 10m);
        ciclo.Rubrica.Umbral!.Puntos.Should().Be(20m);
        ciclo.Rubrica.PuntajeMinimo.Should().BeNull();

        var evento = ciclo.EventosPendientes.Should().ContainSingle()
            .Which.Should().BeOfType<RubricaGuardada>().Subject;
        evento.CicloId.Should().Be(ciclo.Id);
        evento.ProgramaId.Should().Be(ciclo.ProgramaId);
        evento.Criterios.Select(c => c.Peso).Should().Equal(40m, 40m, 20m);
        evento.UmbralDeDiscrepancia.Should().Be(20m);
        evento.PuntajeMinimoDeAprobacion.Should().BeNull();
        evento.OcurridoEn.Should().Be(Ahora);
    }

    [Fact]
    public void RubricaConPuntajeMinimo_QuedaVigenteConUmbralYMinimo()
    {
        var ciclo = Nuevo();

        ciclo.GuardarRubrica(Valida(umbral: 15m, puntajeMinimo: 60m), Ahora).EsExito.Should().BeTrue();

        ciclo.Rubrica.Umbral!.Puntos.Should().Be(15m);
        ciclo.Rubrica.PuntajeMinimo!.Valor.Should().Be(60m);
        ciclo.EventosPendientes.OfType<RubricaGuardada>().Single().PuntajeMinimoDeAprobacion.Should().Be(60m);
    }

    [Fact]
    public void CA_15_2_PesosQueNoSumanCien_NoQuedaVigente_EInformaLaSuma()
    {
        var ciclo = Nuevo();

        var resultado = ciclo.GuardarRubrica(ConPesos(40m, 40m, 15m), Ahora);

        resultado.EsFallo.Should().BeTrue();
        resultado.Error.Codigo.Should().Be(RubricaErrors.CodigoPesosNoSumanCien);
        resultado.Error.Descripcion.Should()
            .Be("La suma de los pesos debe ser exactamente 100%. Suma actual: 95%");
        SigueEnBorradorSinCambios(ciclo);
    }

    [Fact]
    public void RubricaSinCriterios_InformaSumaActualCero()
    {
        var ciclo = Nuevo();

        var resultado = ciclo.GuardarRubrica(Definicion(), Ahora);

        resultado.Error.Codigo.Should().Be(RubricaErrors.CodigoPesosNoSumanCien);
        resultado.Error.Descripcion.Should().EndWith("Suma actual: 0%");
        SigueEnBorradorSinCambios(ciclo);
    }

    [Theory]
    [InlineData(10, 5)]  // CA-15.3: máximo menor que el mínimo
    [InlineData(5, 5)]   // máximo igual al mínimo
    [InlineData(-1, 10)] // valores negativos
    public void CA_15_3_RangoInvalido_SeRechazaSenalandoElCriterio(int minimo, int maximo)
    {
        var ciclo = Nuevo();
        var definicion = Definicion(20m, null,
            Criterio("Mérito académico", 50m), Criterio("Ensayo", 50m, minimo: minimo, maximo: maximo));

        var resultado = ciclo.GuardarRubrica(definicion, Ahora);

        resultado.Error.Codigo.Should().Be(RubricaErrors.CodigoRangoInvalido);
        resultado.Error.Descripcion.Should().Contain("Ensayo");
        SigueEnBorradorSinCambios(ciclo);
    }

    [Fact]
    public void PesoCero_SeRechazaAunqueElRestoSumeCien()
    {
        var ciclo = Nuevo();
        var definicion = Definicion(20m, null,
            Criterio("Mérito académico", 60m), Criterio("Ensayo", 40m), Criterio("Entrevista", 0m));

        var resultado = ciclo.GuardarRubrica(definicion, Ahora);

        resultado.Error.Codigo.Should().Be(RubricaErrors.CodigoPesoInvalido);
        resultado.Error.Descripcion.Should().Contain("Entrevista");
        SigueEnBorradorSinCambios(ciclo);
    }

    [Theory]
    [InlineData("", "Descripción")]
    [InlineData("Ensayo", "  ")]
    public void CriterioSinNombreODescripcion_SeRechaza(string nombre, string descripcion)
    {
        var ciclo = Nuevo();
        var definicion = Definicion(20m, null, Criterio(nombre, 100m, descripcion: descripcion));

        var resultado = ciclo.GuardarRubrica(definicion, Ahora);

        resultado.Error.Codigo.Should().Be(RubricaErrors.CodigoCriterioIncompleto);
        SigueEnBorradorSinCambios(ciclo);
    }

    [Fact]
    public void RD_42_NombreRepetidoSinDistinguirMayusculasNiEspacios_SeRechaza()
    {
        var ciclo = Nuevo();
        var definicion = Definicion(20m, null, Criterio("Ensayo", 50m), Criterio(" ensayo ", 50m));

        var resultado = ciclo.GuardarRubrica(definicion, Ahora);

        resultado.Error.Codigo.Should().Be(RubricaErrors.CodigoCriterioRepetido);
        resultado.Error.Descripcion.Should().Contain("ensayo");
        SigueEnBorradorSinCambios(ciclo);
    }

    [Fact]
    public void RD_43_PesosConDosDecimalesQueSumanCien_QuedaVigente()
    {
        var ciclo = Nuevo();

        var resultado = ciclo.GuardarRubrica(ConPesos(33.33m, 33.33m, 33.34m), Ahora);

        resultado.EsExito.Should().BeTrue();
        ciclo.Rubrica.Estado.Should().Be(EstadoRubrica.Vigente);
    }

    [Fact]
    public void RD_43_PesoConTresDecimales_SeRechazaSenalandoElCriterio()
    {
        var ciclo = Nuevo();

        var resultado = ciclo.GuardarRubrica(ConPesos(33.333m, 33.333m, 33.334m), Ahora);

        resultado.Error.Codigo.Should().Be(RubricaErrors.CodigoPesoInvalido);
        resultado.Error.Descripcion.Should().Contain("Criterio 1");
    }

    [Fact]
    public void UmbralFueraDeRango_SeRechaza()
    {
        var ciclo = Nuevo();

        var resultado = ciclo.GuardarRubrica(Valida(umbral: 101m), Ahora);

        resultado.Error.Codigo.Should().Be(RubricaErrors.CodigoUmbralInvalido);
        SigueEnBorradorSinCambios(ciclo);
    }

    [Fact]
    public void PuntajeMinimoFueraDeRango_SeRechaza()
    {
        var ciclo = Nuevo();

        var resultado = ciclo.GuardarRubrica(Valida(puntajeMinimo: -5m), Ahora);

        resultado.Error.Codigo.Should().Be(RubricaErrors.CodigoPuntajeMinimoInvalido);
        SigueEnBorradorSinCambios(ciclo);
    }

    [Fact]
    public void NombresYDescripciones_SeGuardanSinEspaciosEnLosExtremos()
    {
        var ciclo = Nuevo();
        var definicion = Definicion(20m, null, Criterio("  Ensayo ", 100m, descripcion: " Claridad y argumentos "));

        ciclo.GuardarRubrica(definicion, Ahora).EsExito.Should().BeTrue();

        var criterio = ciclo.Rubrica.Criterios.Single();
        criterio.Nombre.Should().Be("Ensayo");
        criterio.Descripcion.Should().Be("Claridad y argumentos");
    }

    private static void SigueEnBorradorSinCambios(CicloDeEvaluacion ciclo)
    {
        ciclo.Rubrica.Estado.Should().Be(EstadoRubrica.Borrador);
        ciclo.Rubrica.Criterios.Should().BeEmpty();
        ciclo.EventosPendientes.Should().BeEmpty();
    }
}
