using Ascenso.Desembolsos.Application.Abstracciones;
using Ascenso.Desembolsos.Application.Desembolsos;
using Ascenso.Desembolsos.Domain.Calendario;
using Ascenso.Desembolsos.Domain.Comun;
using Microsoft.Extensions.DependencyInjection;
using NSubstitute;

namespace Ascenso.Desembolsos.Application.Tests.Desembolsos;

/// <summary>HU-43 decisión 4: PagoPosteriorAlCambioDeEstado, listo para los manejadores de HU-45 y HU-48.</summary>
public class ConciliadorDePagosTests
{
    private static readonly BecaId Beca = BecaId.Nuevo();
    private static readonly BecarioId Becario = BecarioId.Nuevo();
    private static readonly DateTimeOffset Cambio = new(2026, 2, 20, 14, 0, 0, TimeSpan.Zero);
    private static readonly DateTimeOffset Ahora = new(2026, 2, 20, 15, 0, 0, TimeSpan.Zero);

    private readonly IConciliacionDePagosRepository _repositorio = Substitute.For<IConciliacionDePagosRepository>();
    private readonly IReloj _reloj = Substitute.For<IReloj>();

    public ConciliadorDePagosTests()
    {
        _reloj.Ahora.Returns(Ahora);
        _repositorio.ExisteParaDesembolsoAsync(Arg.Any<DesembolsoId>(), Arg.Any<CancellationToken>()).Returns(false);
    }

    private ConciliadorDePagos Conciliador() => new(_repositorio, _reloj);

    private static PagoConfirmado Pago(DateTimeOffset confirmadoEn, decimal monto = 300m) =>
        new(DesembolsoId.Nuevo(), Becario, Dinero.Crear(monto, "USD").Valor, confirmadoEn);

    private void PagosConfirmados(params PagoConfirmado[] pagos) =>
        _repositorio.ObtenerPagosConfirmadosAsync(Beca, Arg.Any<CancellationToken>())
            .Returns(Task.FromResult<IReadOnlyList<PagoConfirmado>>(pagos));

    [Theory]
    [InlineData(EstadoDeBecaParaCalendario.Revocada)]
    [InlineData(EstadoDeBecaParaCalendario.Suspendida)]
    [InlineData(EstadoDeBecaParaCalendario.Concluida)]
    public async Task Pago_confirmado_despues_del_cambio_registra_la_conciliacion(EstadoDeBecaParaCalendario estado)
    {
        var posterior = Pago(Cambio.AddMinutes(30));
        PagosConfirmados(posterior);

        var resultado = await Conciliador().ConciliarAsync(Beca, estado, Cambio, CancellationToken.None);

        resultado.EsExito.Should().BeTrue();
        resultado.Valor.Should().Be(1);
        await _repositorio.Received(1).AgregarAsync(
            Arg.Is<ConciliacionDePago>(c =>
                c.DesembolsoId == posterior.DesembolsoId
                && c.BecaId == Beca
                && c.BecarioId == Becario
                && c.Monto == posterior.Monto
                && c.EstadoDeLaBeca == estado
                && c.InstanteDelCambio == Cambio
                && c.ConfirmadoEn == posterior.ConfirmadoEn
                && c.DetectadaEn == Ahora
                && c.Pendiente
                && c.EventosPendientes.OfType<PagoPosteriorAlCambioDeEstado>().Count() == 1),
            Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Pago_confirmado_antes_del_cambio_no_se_marca()
    {
        PagosConfirmados(Pago(Cambio.AddMinutes(-5)));

        var resultado = await Conciliador().ConciliarAsync(
            Beca, EstadoDeBecaParaCalendario.Revocada, Cambio, CancellationToken.None);

        resultado.Valor.Should().Be(0);
        await _repositorio.DidNotReceiveWithAnyArgs().AgregarAsync(default!, default);
    }

    [Fact]
    public async Task Con_varios_pagos_solo_se_marcan_los_posteriores()
    {
        PagosConfirmados(Pago(Cambio.AddMinutes(-5)), Pago(Cambio.AddMinutes(1)), Pago(Cambio.AddHours(2)));

        var resultado = await Conciliador().ConciliarAsync(
            Beca, EstadoDeBecaParaCalendario.Suspendida, Cambio, CancellationToken.None);

        resultado.Valor.Should().Be(2);
        await _repositorio.Received(2).AgregarAsync(Arg.Any<ConciliacionDePago>(), Arg.Any<CancellationToken>());
    }

    [Theory]
    [InlineData(EstadoDeBecaParaCalendario.Activa)]
    [InlineData(EstadoDeBecaParaCalendario.Renovada)]
    [InlineData(EstadoDeBecaParaCalendario.Otorgada)]
    public async Task Estados_que_no_detienen_pagos_no_concilian_ni_consultan(EstadoDeBecaParaCalendario estado)
    {
        var resultado = await Conciliador().ConciliarAsync(Beca, estado, Cambio, CancellationToken.None);

        resultado.Valor.Should().Be(0);
        await _repositorio.DidNotReceiveWithAnyArgs().ObtenerPagosConfirmadosAsync(default, default);
        await _repositorio.DidNotReceiveWithAnyArgs().AgregarAsync(default!, default);
    }

    [Fact]
    public async Task Un_evento_repetido_no_duplica_la_conciliacion()
    {
        var posterior = Pago(Cambio.AddMinutes(30));
        PagosConfirmados(posterior);
        _repositorio.ExisteParaDesembolsoAsync(posterior.DesembolsoId, Arg.Any<CancellationToken>()).Returns(true);

        var resultado = await Conciliador().ConciliarAsync(
            Beca, EstadoDeBecaParaCalendario.Revocada, Cambio, CancellationToken.None);

        resultado.Valor.Should().Be(0);
        await _repositorio.DidNotReceiveWithAnyArgs().AgregarAsync(default!, default);
    }

    [Fact]
    public async Task Sin_pagos_confirmados_no_hay_nada_que_conciliar()
    {
        PagosConfirmados();

        var resultado = await Conciliador().ConciliarAsync(
            Beca, EstadoDeBecaParaCalendario.Revocada, Cambio, CancellationToken.None);

        resultado.EsExito.Should().BeTrue();
        resultado.Valor.Should().Be(0);
    }

    [Fact]
    public void AgregarAplicacion_registra_el_servicio_de_conciliacion_para_los_manejadores_de_estado()
    {
        using var proveedor = new ServiceCollection()
            .AgregarAplicacion()
            .AddSingleton(_repositorio)
            .AddSingleton(_reloj)
            .BuildServiceProvider();
        using var alcance = proveedor.CreateScope();

        alcance.ServiceProvider.GetRequiredService<IConciliadorDePagos>().Should().BeOfType<ConciliadorDePagos>();
    }
}