using Ascenso.GestionDeBecas.Domain.CicloDeVida.Becas;
using Ascenso.GestionDeBecas.Domain.Comun;
using static Ascenso.GestionDeBecas.Domain.Tests.CicloDeVida.Becas.BecaDePrueba;

namespace Ascenso.GestionDeBecas.Domain.Tests.CicloDeVida.Becas;

public class ResultadoDeReservaTests
{
    [Theory]
    [InlineData(EstadoBeca.Otorgada, 0, "Otorgada")]
    [InlineData(EstadoBeca.Suspendida, 1, "suspensión")]
    [InlineData(EstadoBeca.Concluida, 2, "Concluida")]
    [InlineData(EstadoBeca.Revocada, 2, "Revocada")]
    [InlineData(EstadoBeca.Activa, 4, "termina con este periodo")]
    public void No_ofrece_renovar(EstadoBeca estado, int cubiertos, string motivo)
    {
        var b = Beca.Reconstituir(Datos(duracion: 4), estado, 3, cubiertos, true);
        var v = new VentanaDeRenovacion(b.ProgramaId, Guid.NewGuid(), PeriodoAcademico.Crear("2026-2").Valor, Ahora, Ahora.AddDays(1));
        b.SolicitarRenovacion(Guid.NewGuid(), v, b.MontoAprobadoDelPeriodo, Decision()).Error.Mensaje.Should().Contain(motivo);
    }

    [Theory]
    [InlineData(EstadoBeca.Activa, 1)]
    [InlineData(EstadoBeca.Renovada, 2)]
    public void Solicitar_no_extiende_la_cobertura(EstadoBeca estado, int cubiertos)
    {
        var b = Beca.Reconstituir(Datos(duracion: 4), estado, 3, cubiertos, true);
        var v = new VentanaDeRenovacion(b.ProgramaId, Guid.NewGuid(), PeriodoAcademico.Crear("2026-2").Valor, Ahora, Ahora.AddDays(1));
        b.SolicitarRenovacion(Guid.NewGuid(), v, b.MontoAprobadoDelPeriodo, Decision()).Valor.Estado
            .Should().Be(EstadoDeRenovacion.PendienteDeEvaluacion);
        b.Estado.Should().Be(estado);
        b.PeriodosCubiertos.Should().Be(cubiertos);
    }
}
