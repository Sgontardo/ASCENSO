namespace Ascenso.Programas.Domain.Tests.Programas.Revisiones;

/// <summary>
/// HU-28 tarea 2.1: <see cref="Observaciones"/> y <see cref="DecisionDeRevision"/>.
/// </summary>
public class ValueObjectsDeRevisionTests
{
    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("    ")]
    public void Observaciones_CA283_VaciasOSoloEspacios_EsFallo(string? texto)
    {
        var r = Observaciones.Crear(texto);

        r.EsFallo.Should().BeTrue();
        r.Error.Should().Be(RevisionErrors.ObservacionesRequeridas);
    }

    [Fact]
    public void Observaciones_DeMasDe2000Caracteres_EsFallo()
    {
        Observaciones.Crear(new string('a', 2_001)).Error.Should().Be(RevisionErrors.ObservacionesDemasiadoLargas);
    }

    [Fact]
    public void Observaciones_De2000Caracteres_EsValida()
    {
        Observaciones.Crear(new string('a', 2_000)).EsExito.Should().BeTrue();
    }

    [Fact]
    public void Observaciones_CA282_SeRecortan()
    {
        Observaciones.Crear("  Falta la carrera de Derecho  ").Valor.Valor.Should().Be("Falta la carrera de Derecho");
    }

    [Fact]
    public void Observaciones_IgualdadPorValor()
    {
        Observaciones.Crear("Falta Derecho").Valor.Should().Be(Observaciones.Crear(" Falta Derecho ").Valor);
    }

    [Fact]
    public void DecisionDeRevision_ConservaSusDatos()
    {
        var decisor = Guid.NewGuid();
        var fecha = new DateTimeOffset(2026, 11, 22, 12, 0, 0, TimeSpan.Zero);

        var decision = new DecisionDeRevision(TipoDeDecision.Devuelto, decisor, fecha, 3, "Falta Derecho");

        decision.Tipo.Should().Be(TipoDeDecision.Devuelto);
        decision.DecisorId.Should().Be(decisor);
        decision.Fecha.Should().Be(fecha);
        decision.VersionRevisada.Should().Be(3);
        decision.Texto.Should().Be("Falta Derecho");
    }
}
