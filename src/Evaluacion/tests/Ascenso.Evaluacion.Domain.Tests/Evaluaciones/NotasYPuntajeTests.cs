using Ascenso.Evaluacion.Domain.Ciclos;
using Ascenso.Evaluacion.Domain.Comun;
using Ascenso.Evaluacion.Domain.Evaluaciones;
using Ascenso.Evaluacion.Domain.Tests.Ciclos;

namespace Ascenso.Evaluacion.Domain.Tests.Evaluaciones;

/// <summary>
/// HU-18: Value Objects de las notas y verificación de las notas y cálculo del puntaje en la rúbrica
/// (CA-18.1, CA-18.3, FA-2, FA-3, RD-64).
/// </summary>
public class NotasYPuntajeTests
{
    // ── Comentario ──

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("   ")]
    public void Comentario_VacioOSoloEspacios_EsRequerido(string? texto)
    {
        var resultado = Comentario.Crear(texto);

        resultado.EsFallo.Should().BeTrue();
        resultado.Error.Should().Be(Comentario.Requerido);
    }

    [Fact]
    public void Comentario_SeGuardaRecortado()
    {
        Comentario.Crear("  Buen promedio  ").Valor.Texto.Should().Be("Buen promedio");
    }

    // ── NotaDeCriterio ──

    [Fact]
    public void Nota_ConPuntuacionYComentario_EstaCompleta()
    {
        new NotaDeCriterio(CriterioId.Nuevo(), 8m, Comentario.Crear("Bien").Valor).EstaCompleta.Should().BeTrue();
    }

    [Fact]
    public void Nota_SinComentarioOSinPuntuacion_NoEstaCompleta()
    {
        new NotaDeCriterio(CriterioId.Nuevo(), 8m, null).EstaCompleta.Should().BeFalse();
        new NotaDeCriterio(CriterioId.Nuevo(), null, Comentario.Crear("Bien").Valor).EstaCompleta.Should().BeFalse();
    }

    // ── Puntaje ──

    [Theory]
    [InlineData(76.004, 76.00)]
    [InlineData(76.005, 76.01)]
    [InlineData(33.333333, 33.33)]
    [InlineData(0, 0)]
    [InlineData(100, 100)]
    public void Puntaje_SeRedondeaADosDecimalesAlejandoseDeCero(decimal valor, decimal esperado)
    {
        Puntaje.Crear(valor).Valor.Valor.Should().Be(esperado);
    }

    [Theory]
    [InlineData(-0.01)]
    [InlineData(100.01)]
    public void Puntaje_FueraDe0A100_EsInvalido(decimal valor)
    {
        Puntaje.Crear(valor).EsFallo.Should().BeTrue();
    }

    // ── Rubrica.CalcularPuntaje ──

    [Fact]
    public void CA_18_1_Notas_8_6_10_ConPesos_40_40_20_DanPuntaje76()
    {
        var rubrica = CicloDePrueba.ConRubricaCongelada().Rubrica;

        var puntaje = rubrica.CalcularPuntaje(NotasDe(rubrica, 8m, 6m, 10m));

        puntaje.Valor.Should().Be(76.00m);
    }

    [Fact]
    public void Puntaje_NormalizaRangosQueNoEmpiezanEnCero()
    {
        var ciclo = CicloDePrueba.Nuevo();
        ciclo.GuardarRubrica(CicloDePrueba.Definicion(20m, null,
            CicloDePrueba.Criterio("A", 50m, 1m, 5m),
            CicloDePrueba.Criterio("B", 50m, 0m, 10m)), CicloDePrueba.Ahora).EsExito.Should().BeTrue();

        // A: (4 − 1) / 4 · 50 = 37,5 · B: 5 / 10 · 50 = 25 → 62,50
        ciclo.Rubrica.CalcularPuntaje(NotasDe(ciclo.Rubrica, 4m, 5m)).Valor.Should().Be(62.50m);
    }

    [Fact]
    public void Puntaje_SoloRedondeaElTotal()
    {
        var ciclo = CicloDePrueba.Nuevo();
        ciclo.GuardarRubrica(CicloDePrueba.Definicion(20m, null,
            CicloDePrueba.Criterio("A", 33.33m, 0m, 3m),
            CicloDePrueba.Criterio("B", 33.33m, 0m, 3m),
            CicloDePrueba.Criterio("C", 33.34m, 0m, 3m)), CicloDePrueba.Ahora).EsExito.Should().BeTrue();

        // 1/3 · 33,33 + 1/3 · 33,33 + 1/3 · 33,34 = 33,3333… → 33,33
        ciclo.Rubrica.CalcularPuntaje(NotasDe(ciclo.Rubrica, 1m, 1m, 1m)).Valor.Should().Be(33.33m);
    }

    // ── Rubrica.VerificarNotas ──

    [Fact]
    public void Notas_CompletasYEnRango_SonValidasParaEnviar()
    {
        var rubrica = CicloDePrueba.ConRubricaCongelada().Rubrica;

        rubrica.VerificarNotas(NotasDe(rubrica, 8m, 6m, 10m), exigirCompletas: true).EsExito.Should().BeTrue();
    }

    [Fact]
    public void CA_18_3_PuntuacionFueraDeRango_SeRechazaIndicandoElRango()
    {
        var rubrica = CicloDePrueba.ConRubricaCongelada().Rubrica;

        var resultado = rubrica.VerificarNotas(NotasDe(rubrica, 12m, 6m, 10m), exigirCompletas: true);

        resultado.EsFallo.Should().BeTrue();
        resultado.Error.Codigo.Should().Be(EvaluacionErrors.CodigoPuntuacionFueraDeRango);
        resultado.Error.Descripcion.Should().Contain("Mérito académico").And.Contain("entre 0 y 10");
    }

    [Theory]
    [InlineData(-1)]
    [InlineData(10.01)]
    public void PuntuacionFueraDeRango_TambienEnElBorrador(decimal valor)
    {
        var rubrica = CicloDePrueba.ConRubricaCongelada().Rubrica;
        var notas = new[] { new NotaDeCriterio(rubrica.Criterios[0].Id, valor, null) };

        rubrica.VerificarNotas(notas, exigirCompletas: false).Error.Codigo
            .Should().Be(EvaluacionErrors.CodigoPuntuacionFueraDeRango);
    }

    [Fact]
    public void LosLimitesDelRangoSonValidos()
    {
        var rubrica = CicloDePrueba.ConRubricaCongelada().Rubrica;

        rubrica.VerificarNotas(NotasDe(rubrica, 0m, 10m, 0m), exigirCompletas: true).EsExito.Should().BeTrue();
    }

    [Fact]
    public void CriterioAjenoALaRubrica_SeRechaza()
    {
        var rubrica = CicloDePrueba.ConRubricaCongelada().Rubrica;
        var notas = new[] { new NotaDeCriterio(CriterioId.Nuevo(), 5m, Comentario.Crear("x").Valor) };

        rubrica.VerificarNotas(notas, exigirCompletas: false).Error.Codigo
            .Should().Be(EvaluacionErrors.CodigoCriterioDesconocido);
    }

    [Fact]
    public void FA_2_CriteriosIncompletos_SeSenalanAlEnviar()
    {
        var rubrica = CicloDePrueba.ConRubricaCongelada().Rubrica;
        var criterios = rubrica.Criterios.OrderBy(c => c.Orden).ToList();
        var notas = new[]
        {
            new NotaDeCriterio(criterios[0].Id, 8m, Comentario.Crear("Bien").Valor),
            new NotaDeCriterio(criterios[1].Id, 6m, null) // sin comentario; el tercero ni aparece
        };

        var resultado = rubrica.VerificarNotas(notas, exigirCompletas: true);

        resultado.Error.Codigo.Should().Be(EvaluacionErrors.CodigoNotasIncompletas);
        resultado.Error.Descripcion.Should().StartWith("Debe puntuar y comentar todos los criterios antes de enviar")
            .And.Contain("Necesidad socioeconómica").And.Contain("Ensayo")
            .And.NotContain("Mérito académico");
    }

    [Fact]
    public void RD_64_ElBorradorAdmiteNotasParciales()
    {
        var rubrica = CicloDePrueba.ConRubricaCongelada().Rubrica;
        var notas = new[]
        {
            new NotaDeCriterio(rubrica.Criterios[0].Id, 8m, null),
            new NotaDeCriterio(rubrica.Criterios[1].Id, null, Comentario.Crear("Pendiente de revisar").Valor)
        };

        rubrica.VerificarNotas(notas, exigirCompletas: false).EsExito.Should().BeTrue();
    }

    /// <summary>Una nota completa por criterio, en el orden de la rúbrica.</summary>
    internal static IReadOnlyList<NotaDeCriterio> NotasDe(Rubrica rubrica, params decimal[] puntuaciones) =>
        rubrica.Criterios.OrderBy(c => c.Orden)
            .Zip(puntuaciones, (c, p) => new NotaDeCriterio(c.Id, p, Comentario.Crear($"Fundamento de {c.Nombre}").Valor))
            .ToList();
}
