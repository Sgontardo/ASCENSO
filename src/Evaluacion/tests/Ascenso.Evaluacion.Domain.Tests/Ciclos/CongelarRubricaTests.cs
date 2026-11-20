using Ascenso.Evaluacion.Domain.Ciclos;
using static Ascenso.Evaluacion.Domain.Tests.Ciclos.CicloDePrueba;

namespace Ascenso.Evaluacion.Domain.Tests.Ciclos;

/// <summary>HU-15 paso 8, FA-4, CA-15.4, CA-15.5, RD-06, RD-41, RN-06b.</summary>
public class CongelarRubricaTests
{
    [Fact]
    public void CA_15_4_PrimeraAsignacion_CongelaLaRubricaVigente()
    {
        var ciclo = ConRubricaVigente();

        var resultado = ciclo.RegistrarAsignacion(Limite, Ahora);

        resultado.EsExito.Should().BeTrue();
        ciclo.Rubrica.Estado.Should().Be(EstadoRubrica.Congelada);
        var evento = ciclo.EventosPendientes.Should().ContainSingle()
            .Which.Should().BeOfType<RubricaCongelada>().Subject;
        evento.CicloId.Should().Be(ciclo.Id);
        evento.ProgramaId.Should().Be(ciclo.ProgramaId);
        evento.OcurridoEn.Should().Be(Ahora);
    }

    [Fact]
    public void AsignacionesPosteriores_NoRegistranOtroRubricaCongelada()
    {
        var ciclo = ConRubricaCongelada();

        var resultado = ciclo.RegistrarAsignacion(null, Ahora.AddHours(1));

        resultado.EsExito.Should().BeTrue();
        ciclo.Rubrica.Estado.Should().Be(EstadoRubrica.Congelada);
        ciclo.EventosPendientes.Should().BeEmpty();
    }

    [Fact]
    public void RD_41_AsignarConLaRubricaEnBorrador_SeRechaza()
    {
        var ciclo = Nuevo();

        var resultado = ciclo.RegistrarAsignacion(Limite, Ahora);

        resultado.EsFallo.Should().BeTrue();
        resultado.Error.Should().Be(CicloErrors.RubricaNoVigente);
        ciclo.Rubrica.Estado.Should().Be(EstadoRubrica.Borrador);
        ciclo.EventosPendientes.Should().BeEmpty();
    }

    [Fact]
    public void CA_15_5_CambiarUnPesoDeLaCongelada_SeRechaza_YLaRubricaNoCambia()
    {
        var ciclo = ConRubricaCongelada();
        var criteriosAntes = ciclo.Rubrica.Criterios.Select(c => c.Id).ToList();
        var definicion = Definicion(20m, null,
            Criterio("Mérito académico", 50m),
            Criterio("Necesidad socioeconómica", 30m),
            Criterio("Ensayo", 20m));

        var resultado = ciclo.GuardarRubrica(definicion, Ahora);

        resultado.EsFallo.Should().BeTrue();
        resultado.Error.Codigo.Should().Be(RubricaErrors.CodigoCongelada);
        resultado.Error.Descripcion.Should()
            .Be("La rúbrica está congelada porque la evaluación del ciclo ya comenzó.");
        ciclo.Rubrica.Estado.Should().Be(EstadoRubrica.Congelada);
        ciclo.Pesos().Should().Equal(40m, 40m, 20m);
        ciclo.Rubrica.Criterios.Select(c => c.Id).Should().Equal(criteriosAntes);
        ciclo.EventosPendientes.Should().BeEmpty();
    }

    [Fact]
    public void AgregarUnCriterioALaCongelada_SeRechaza()
    {
        var ciclo = ConRubricaCongelada();
        var definicion = Definicion(20m, null,
            Criterio("Mérito académico", 40m),
            Criterio("Necesidad socioeconómica", 30m),
            Criterio("Ensayo", 20m),
            Criterio("Entrevista", 10m));

        ciclo.GuardarRubrica(definicion, Ahora).Error.Codigo.Should().Be(RubricaErrors.CodigoCongelada);

        ciclo.Rubrica.Criterios.Should().HaveCount(3);
    }

    [Fact]
    public void CambiarElUmbralOElMinimoDeLaCongelada_SeRechaza()
    {
        var ciclo = ConRubricaCongelada();

        ciclo.GuardarRubrica(Valida(umbral: 30m), Ahora).Error.Codigo.Should().Be(RubricaErrors.CodigoCongelada);
        ciclo.GuardarRubrica(Valida(puntajeMinimo: 50m), Ahora).Error.Codigo.Should().Be(RubricaErrors.CodigoCongelada);

        ciclo.Rubrica.Umbral!.Puntos.Should().Be(20m);
        ciclo.Rubrica.PuntajeMinimo.Should().BeNull();
    }

    [Fact]
    public void GuardarLaCongeladaSinCambios_TambienSeRechaza() =>
        ConRubricaCongelada().GuardarRubrica(Valida(), Ahora).Error.Codigo.Should().Be(RubricaErrors.CodigoCongelada);
}
