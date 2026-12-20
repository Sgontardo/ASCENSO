using Ascenso.GestionDeBecas.Application.Renovaciones;
using NSubstitute;

namespace Ascenso.GestionDeBecas.Application.Tests;

public class OperacionesDeRenovacionTests
{
    [Theory]
    [InlineData(1, 1)]
    [InlineData(2, 5)]
    [InlineData(3, 15)]
    [InlineData(4, 30)]
    [InlineData(5, 60)]
    [InlineData(15, 60)]
    public void Recuperacion_progresiva(int intento, int minutos) =>
        GestionarReservaDeRenovacion.Espera(intento).Should().Be(TimeSpan.FromMinutes(minutos));

    [Fact]
    public async Task Ventana_invertida_no_se_persiste()
    {
        var repo = Substitute.For<IVentanasDeRenovacion>();
        var ahora = DateTimeOffset.UtcNow;
        var evento = new RegistrarVentanaDeRenovacion(Guid.NewGuid(), Guid.NewGuid(), Guid.NewGuid(), "2026-2", ahora, ahora.AddDays(-1));
        (await new RegistrarVentanaHandler(repo).Handle(evento, default)).EsFallo.Should().BeTrue();
        repo.ReceivedCalls().Should().BeEmpty();
    }
}
