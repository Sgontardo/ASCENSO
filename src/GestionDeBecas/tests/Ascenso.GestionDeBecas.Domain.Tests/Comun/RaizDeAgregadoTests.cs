using Ascenso.GestionDeBecas.Domain.Comun;

namespace Ascenso.GestionDeBecas.Domain.Tests.Comun;

public class RaizDeAgregadoTests
{
    private sealed record EventoDePrueba(DateTimeOffset OcurridoEn) : EventoDeDominio(OcurridoEn);

    private sealed class AgregadoDePrueba : RaizDeAgregado
    {
        public void Hacer(DateTimeOffset instante) => Registrar(new EventoDePrueba(instante));
    }

    private static readonly DateTimeOffset Ahora = new(2026, 12, 7, 10, 0, 0, TimeSpan.Zero);

    [Fact]
    public void Acumula_eventos_pendientes()
    {
        var a = new AgregadoDePrueba();
        a.Hacer(Ahora);
        a.Hacer(Ahora);

        a.EventosPendientes.Should().HaveCount(2);
    }

    [Fact]
    public void Extraer_devuelve_y_limpia()
    {
        var a = new AgregadoDePrueba();
        a.Hacer(Ahora);

        var extraidos = a.ExtraerEventos();

        extraidos.Should().ContainSingle();
        a.EventosPendientes.Should().BeEmpty();
    }

    [Fact]
    public void Limpiar_descarta_los_eventos()
    {
        var a = new AgregadoDePrueba();
        a.Hacer(Ahora);
        a.LimpiarEventos();

        a.EventosPendientes.Should().BeEmpty();
    }

    [Fact]
    public void Cada_evento_tiene_identificador_propio_e_instante()
    {
        var e1 = new EventoDePrueba(Ahora);
        var e2 = new EventoDePrueba(Ahora);

        e1.EventoId.Should().NotBe(Guid.Empty);
        e1.EventoId.Should().NotBe(e2.EventoId);
        e1.OcurridoEn.Should().Be(Ahora);
    }
}
