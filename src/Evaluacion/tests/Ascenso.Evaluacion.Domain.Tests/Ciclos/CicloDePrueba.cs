using Ascenso.Evaluacion.Domain.Ciclos;
using Ascenso.Evaluacion.Domain.Comun;

namespace Ascenso.Evaluacion.Domain.Tests.Ciclos;

/// <summary>Datos de prueba de la rúbrica del ciclo (HU-15).</summary>
internal static class CicloDePrueba
{
    public static readonly DateTimeOffset Ahora = new(2026, 11, 19, 10, 0, 0, TimeSpan.Zero);
    public static readonly DateTimeOffset Apertura = new(2026, 11, 10, 8, 0, 0, TimeSpan.Zero);

    /// <summary>Fecha límite de revisión de la primera asignación (HU-16, RD-47): 15 días después de <see cref="Ahora"/>.</summary>
    public static readonly FechaLimite Limite = FechaLimite.Crear(Ahora.AddDays(15), Ahora).Valor;

    public static CicloDeEvaluacion Nuevo() => CicloDeEvaluacion.Abrir(CicloId.Nuevo(), ProgramaId.Nuevo(), Apertura);

    public static DefinicionDeCriterio Criterio(
        string nombre, decimal peso, decimal minimo = 0m, decimal maximo = 10m, string? descripcion = null) =>
        new(nombre, descripcion ?? $"Cómo puntuar {nombre}", peso, minimo, maximo);

    public static DefinicionDeRubrica Definicion(
        decimal umbral = 20m, decimal? puntajeMinimo = null, params DefinicionDeCriterio[] criterios) =>
        new(criterios, umbral, puntajeMinimo);

    /// <summary>CA-15.1: mérito académico 40, necesidad socioeconómica 40 y ensayo 20, rango 0–10.</summary>
    public static DefinicionDeRubrica Valida(decimal umbral = 20m, decimal? puntajeMinimo = null) =>
        Definicion(umbral, puntajeMinimo,
            Criterio("Mérito académico", 40m),
            Criterio("Necesidad socioeconómica", 40m),
            Criterio("Ensayo", 20m));

    public static DefinicionDeRubrica ConPesos(params decimal[] pesos) =>
        Definicion(20m, null, pesos.Select((p, i) => Criterio($"Criterio {i + 1}", p)).ToArray());

    /// <summary>Ciclo con la rúbrica válida ya Vigente y sin eventos pendientes.</summary>
    public static CicloDeEvaluacion ConRubricaVigente()
    {
        var ciclo = Nuevo();
        ciclo.GuardarRubrica(Valida(), Ahora).EsExito.Should().BeTrue();
        ciclo.LimpiarEventos();
        return ciclo;
    }

    /// <summary>Ciclo con la rúbrica Congelada por la primera asignación y sin eventos pendientes.</summary>
    public static CicloDeEvaluacion ConRubricaCongelada()
    {
        var ciclo = ConRubricaVigente();
        ciclo.RegistrarAsignacion(Limite, Ahora).EsExito.Should().BeTrue();
        ciclo.LimpiarEventos();
        return ciclo;
    }

    public static IEnumerable<decimal> Pesos(this CicloDeEvaluacion ciclo) =>
        ciclo.Rubrica.Criterios.Select(c => c.Peso.Valor);
}
