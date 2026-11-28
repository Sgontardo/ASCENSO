using Ascenso.Desembolsos.Infrastructure.Tiempo;

namespace Ascenso.Desembolsos.Integration.Tests.Seguridad;

public class RelojDelSistemaTests
{
    [Fact]
    public void Ahora_es_UTC_y_esta_recortado_a_microsegundos()
    {
        var ahora = new RelojDelSistema().Ahora;

        ahora.Offset.Should().Be(TimeSpan.Zero);
        (ahora.Ticks % 10).Should().Be(0);
    }
}
