using Ascenso.Desembolsos.Application.Abstracciones;
using Ascenso.Desembolsos.Application.Calendario;
using Ascenso.Desembolsos.Domain.Calendario;
using Ascenso.Desembolsos.Domain.Comun;
using Ascenso.Desembolsos.Infrastructure.Seguimiento;
using NSubstitute;

namespace Ascenso.Desembolsos.Integration.Tests.Seguimiento;

public class ConsultaEstadoBecaSimuladaTests
{
    [Fact]
    public async Task Devuelve_una_beca_Activa_del_becario_del_token()
    {
        var becarioId = BecarioId.Nuevo();
        var usuario = Substitute.For<IUsuarioActual>();
        usuario.BecarioId.Returns((BecarioId?)becarioId);

        var r = await new ConsultaEstadoBecaSimulada(usuario).ObtenerAsync(BecaId.Nuevo(), CancellationToken.None);

        r.Should().Be(new InformacionDeBeca(becarioId, EstadoDeLaBeca.Activa));
    }

    [Fact]
    public async Task Sin_becario_en_el_token_devuelve_null()
    {
        var usuario = Substitute.For<IUsuarioActual>();
        usuario.BecarioId.Returns((BecarioId?)null);

        (await new ConsultaEstadoBecaSimulada(usuario).ObtenerAsync(BecaId.Nuevo(), CancellationToken.None))
            .Should().BeNull();
    }

    [Fact]
    public async Task EstadoParaPagos_sin_replica_devuelve_Activa()
    {
        var becaId = BecaId.Nuevo();
        var usuario = Substitute.For<IUsuarioActual>();

        var r = await new ConsultaEstadoBecaSimulada(usuario).EstadoParaPagosAsync(becaId, CancellationToken.None);

        r.EsExito.Should().BeTrue();
        r.Valor.Should().Be(new EstadoBecaParaPagos(becaId, EstadoDeBecaParaCalendario.Activa));
    }

    [Fact]
    public async Task EstadoParaPagos_con_replica_refleja_el_estado_actual_de_la_beca()
    {
        var becaId = BecaId.Nuevo();
        var replica = Substitute.For<IBecasParaPagosRepository>();
        replica.ObtenerAsync(becaId, Arg.Any<CancellationToken>()).Returns(new BecaParaPagos(
            becaId, BecarioId.Nuevo(), Guid.NewGuid(), null, EstadoDeLaBeca.Revocada,
            Dinero.Crear(1200m, "USD").Valor, PeriodoAcademico.Crear("2026-1").Valor,
            false, false, 2, DateTimeOffset.UtcNow));

        var r = await new ConsultaEstadoBecaSimulada(Substitute.For<IUsuarioActual>(), replica)
            .EstadoParaPagosAsync(becaId, CancellationToken.None);

        r.EsExito.Should().BeTrue();
        r.Valor.Estado.Should().Be(EstadoDeBecaParaCalendario.Revocada);
    }
}
