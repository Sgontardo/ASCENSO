using Ascenso.Evaluacion.Domain.Evaluaciones;

namespace Ascenso.Evaluacion.Domain.Tests.Evaluaciones;

/// <summary>RD-54: "Requiere reasignación" es una marca de la postulación (HU-16 FA-3, CA-16.6).</summary>
public class SituacionDeLaPostulacionTests
{
    [Theory]
    [InlineData(1, 1, 2, true)]   // CA-16.6: una Anulada y una válida
    [InlineData(0, 1, 2, true)]
    [InlineData(2, 1, 2, false)]  // sustituto asignado: mínimo cubierto
    [InlineData(1, 0, 2, false)]  // sin Anuladas: no es una reasignación
    [InlineData(0, 0, 2, false)]  // todavía sin asignar
    [InlineData(1, 1, 1, false)]  // con excepción de evaluador único
    [InlineData(0, 1, 1, true)]
    public void RequiereReasignacion_ConAlgunaAnulada_YValidasBajoElMinimo(
        int validas, int anuladas, int minimo, bool esperado) =>
        new SituacionDeLaPostulacion(validas, anuladas, minimo).RequiereReasignacion.Should().Be(esperado);
}
