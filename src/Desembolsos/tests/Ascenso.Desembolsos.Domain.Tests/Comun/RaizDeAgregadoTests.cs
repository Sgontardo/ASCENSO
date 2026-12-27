using Ascenso.Desembolsos.Domain.Comun;

namespace Ascenso.Desembolsos.Domain.Tests.Comun;

public class RaizDeAgregadoTests
{
    private sealed record AlgoOcurrido(DateTimeOffset OcurridoEn) : EventoDeDominio(OcurridoEn);

    private sealed class AgregadoDePrueba : RaizDeAgregado
    {
        public void HacerAlgo(DateTimeOffset ahora) => Registrar(new AlgoOcurrido(ahora));
    }

    [Fact]
    public void RegistrarEvento_EnRaizDeAgregado_AgregaAPendientes()
    {
        var agregado = new AgregadoDePrueba();
        var ahora = DateTimeOffset.UtcNow;

        agregado.HacerAlgo(ahora);

        agregado.EventosPendientes.Should().ContainSingle()
            .Which.Should().BeOfType<AlgoOcurrido>()
            .Which.OcurridoEn.Should().Be(ahora);
    }

    [Fact]
    public void EventosDeDominio_AlRegistrarse_TienenIdentificadorUnico()
    {
        var agregado = new AgregadoDePrueba();

        agregado.HacerAlgo(DateTimeOffset.UtcNow);
        agregado.HacerAlgo(DateTimeOffset.UtcNow);

        agregado.EventosPendientes.Select(e => e.EventoId).Should().OnlyHaveUniqueItems();
    }

    [Fact]
    public void ExtraerEventos_ConEventosPendientes_DevuelveYDejaPendientesVacio()
    {
        var agregado = new AgregadoDePrueba();
        agregado.HacerAlgo(DateTimeOffset.UtcNow);
        agregado.HacerAlgo(DateTimeOffset.UtcNow);

        var extraidos = agregado.ExtraerEventos();

        extraidos.Should().HaveCount(2);
        agregado.EventosPendientes.Should().BeEmpty();
    }

    [Fact]
    public void LimpiarEventos_ConEventosPendientes_VaciaLaLista()
    {
        var agregado = new AgregadoDePrueba();
        agregado.HacerAlgo(DateTimeOffset.UtcNow);

        agregado.LimpiarEventos();

        agregado.EventosPendientes.Should().BeEmpty();
    }
}
