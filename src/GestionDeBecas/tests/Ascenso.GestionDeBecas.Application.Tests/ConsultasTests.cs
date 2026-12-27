using Ascenso.GestionDeBecas.Application.Seguimiento;
using Ascenso.GestionDeBecas.Domain.Seguimiento;
using NSubstitute;
using Xunit;

public class ConsultasTests
{
    [Theory]
    [InlineData(1, true)]
    [InlineData(2, true)]
    [InlineData(3, false)]
    public async Task Ca524_agota_en_tercer_intento(int intento, bool reintentar)
    {
        var f = Substitute.For<IFabricaDeProveedores>();
        var api = Substitute.For<IProveedorEstatusAcademico>();
        var id = Guid.NewGuid();
        f.Obtener(id).Returns(api);
        api.ObtenerReporte(id, "doc", "2026-2", default).Returns(Task.FromResult(new RespuestaAcademica(EstadoConsulta.Fallo)));
        var servicio = new ConsultarReportesDeUniversidades(f);
        var r = await servicio.Consultar(id, "doc", "2026-2", new(0, 20, [], id, true, true), intento, default);
        Assert.Equal(reintentar, r.Espera != null);
        Assert.Equal(EstadoConsulta.Fallo, r.Respuesta.Estado);
    }

    [Fact]
    public async Task ConsultasAcademicas_ConReintentosConfigurados_RespetaIntentos()
    {
        var f = Substitute.For<IFabricaDeProveedores>();
        var api = Substitute.For<IProveedorEstatusAcademico>();
        var id = Guid.NewGuid();
        f.Obtener(id).Returns(api);
        api.ObtenerReporte(id, "doc", "2026-2", default).Returns(new RespuestaAcademica(EstadoConsulta.Fallo));
        var servicio = new ConsultarReportesDeUniversidades(f, new(4, 12));
        var r = await servicio.Consultar(id, "doc", "2026-2", new(0, 20, [], id, true, true), 3, default);
        Assert.Equal(TimeSpan.FromMinutes(12), r.Espera);
    }

    [Fact]
    public async Task Sin_convenio_no_consulta()
    {
        var f = Substitute.For<IFabricaDeProveedores>();
        var id = Guid.NewGuid();
        await new ConsultarReportesDeUniversidades(f).Consultar(id, "doc", "2026-2", new(0, 20, [], id), 1, default);
        f.DidNotReceive().Obtener(id);
    }
}
