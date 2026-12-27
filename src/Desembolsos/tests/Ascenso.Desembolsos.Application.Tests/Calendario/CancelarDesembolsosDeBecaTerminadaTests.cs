using Ascenso.Desembolsos.Application.Revisiones;
using NSubstitute;
using Ascenso.Desembolsos.Application.Abstracciones;
using Ascenso.Desembolsos.Application.Calendario;
using Ascenso.Desembolsos.Domain.Comun;
using Ascenso.Desembolsos.Domain.Calendario;

namespace Ascenso.Desembolsos.Application.Tests.Calendario;

public class CancelarDesembolsosDeBecaTerminadaTests
{
    [Theory]
    [InlineData(EstadoDeLaBeca.Otorgada, 1, true)]
    [InlineData(EstadoDeLaBeca.Activa, 3, false)]
    [InlineData(EstadoDeLaBeca.Revocada, 1, false)]
    [InlineData(EstadoDeLaBeca.Concluida, 1, false)]
    public async Task CancelarDesembolsos_AlTerminarBeca_RespetaVersionYEstadoFinal(EstadoDeLaBeca estado, long version, bool aplica)
    {
        var repo = Substitute.For<IRepositorioDeSuspensiones>();
        var becas = Substitute.For<IBecasParaPagosRepository>();
        var eventos = Substitute.For<IEventosProcesados>();
        var conciliador = Substitute.For<IConciliadorDePagos>();
        var servicio = new CancelarDesembolsosDeBecaTerminada(repo, becas, eventos, conciliador,
            Substitute.For<IRevisionDeSuspensionRepository>());
        var e = new FinDeBeca(Guid.NewGuid(), Guid.NewGuid(), Guid.NewGuid(), Guid.NewGuid(), 2, 1, DateTimeOffset.UtcNow);
        var id = new BecaId(e.BecaId);
        becas.ObtenerAsync(id, default).Returns(new BecaParaPagos(id, new BecarioId(e.BecarioId), e.ProgramaId, null,
            estado, Dinero.Crear(600, "USD").Valor, PeriodoAcademico.Crear("2026-1").Valor, true, false, version, e.Instante, version));
        conciliador.ConciliarAsync(id, EstadoDeBecaParaCalendario.Revocada, e.Instante, default).Returns(Result.Exito(0));
        var r = await new BecaRevocadaHandler(servicio).Handle(new(e), default);
        Assert.True(r.EsExito);
        await conciliador.Received(aplica ? 1 : 0).ConciliarAsync(id, EstadoDeBecaParaCalendario.Revocada, e.Instante, default);
        await becas.Received(aplica ? 1 : 0).ActualizarAsync(Arg.Is<BecaParaPagos>(b => b.Estado == EstadoDeLaBeca.Revocada), default);
        repo.DidNotReceiveWithAnyArgs().EncolarCancelaciones(null!, default);
    }
}
