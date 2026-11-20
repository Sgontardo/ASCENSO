using Ascenso.Evaluacion.Domain.Ciclos;
using Ascenso.Evaluacion.Domain.Comun;
using static Ascenso.Evaluacion.Domain.Tests.Ciclos.CicloDePrueba;

namespace Ascenso.Evaluacion.Domain.Tests.Ciclos;

/// <summary>Value Objects de la asignación de evaluadores (HU-16 paso 2, FA-2, RD-47; 11-value-objects).</summary>
public class ValueObjectsDeLaAsignacionTests
{
    [Fact]
    public void FechaLimite_Futura_SeAcepta()
    {
        var resultado = FechaLimite.Crear(Ahora.AddDays(10), Ahora);

        resultado.EsExito.Should().BeTrue();
        resultado.Valor.Valor.Should().Be(Ahora.AddDays(10));
    }

    [Theory]
    [InlineData(0)]
    [InlineData(-1)]
    public void FechaLimite_IgualOAnteriorAAhora_SeRechaza(int minutos)
    {
        var resultado = FechaLimite.Crear(Ahora.AddMinutes(minutos), Ahora);

        resultado.EsFallo.Should().BeTrue();
        resultado.Error.Should().Be(CicloErrors.FechaLimiteNoFutura);
    }

    [Fact]
    public void FechaLimite_DosConElMismoMomento_SonIguales() =>
        FechaLimite.Crear(Ahora.AddDays(1), Ahora).Valor
            .Should().Be(FechaLimite.Crear(Ahora.AddDays(1), Ahora.AddHours(-1)).Valor);

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("   ")]
    public void Justificacion_VaciaOSoloEspacios_SeRechaza(string? texto)
    {
        var resultado = Justificacion.Crear(texto);

        resultado.EsFallo.Should().BeTrue();
        resultado.Error.Should().Be(Justificacion.Requerida);
    }

    [Fact]
    public void Justificacion_ConTexto_SeGuardaRecortada()
    {
        var resultado = Justificacion.Crear("  Comité reducido por licencia de un miembro  ");

        resultado.EsExito.Should().BeTrue();
        resultado.Valor.Texto.Should().Be("Comité reducido por licencia de un miembro");
    }

    [Fact]
    public void PeriodoDeRevision_NoIniciado_NoEstaAbiertoNiCerrado()
    {
        var periodo = PeriodoDeRevision.NoIniciado();

        periodo.Estado.Should().Be(EstadoPeriodo.NoIniciado);
        periodo.EstaAbierto.Should().BeFalse();
        periodo.EstaCerrado.Should().BeFalse();
        periodo.FechaLimite.Should().BeNull();
    }

    [Fact]
    public void PeriodoDeRevision_Abrir_QuedaAbiertoConLaFechaLimite()
    {
        var fecha = FechaLimite.Crear(Ahora.AddDays(15), Ahora).Valor;

        var periodo = PeriodoDeRevision.NoIniciado().Abrir(fecha);

        periodo.Estado.Should().Be(EstadoPeriodo.Abierto);
        periodo.EstaAbierto.Should().BeTrue();
        periodo.FechaLimite.Should().Be(fecha);
        periodo.FechaDeCierre.Should().BeNull();
    }

    [Fact]
    public void PeriodoDeRevision_Cerrar_QuedaCerradoConSuFecha()
    {
        var fecha = FechaLimite.Crear(Ahora.AddDays(15), Ahora).Valor;

        var periodo = PeriodoDeRevision.NoIniciado().Abrir(fecha).Cerrar(Ahora.AddDays(16));

        periodo.EstaCerrado.Should().BeTrue();
        periodo.EstaAbierto.Should().BeFalse();
        periodo.FechaLimite.Should().Be(fecha);
        periodo.FechaDeCierre.Should().Be(Ahora.AddDays(16));
    }

    [Fact]
    public void PostulanteId_ConElMismoGuid_SonIguales_YNoSeConfundeConPostulacionId()
    {
        var guid = Guid.NewGuid();

        new PostulanteId(guid).Should().Be(new PostulanteId(guid));
        ((object)new PostulanteId(guid)).Equals(new PostulacionId(guid)).Should().BeFalse();
    }
}
