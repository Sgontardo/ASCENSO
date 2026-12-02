using Ascenso.Desembolsos.Application.Abstracciones;
using Ascenso.Desembolsos.Application.DatosDePago;
using Ascenso.Desembolsos.Domain.Comun;
using NSubstitute;

namespace Ascenso.Desembolsos.Application.Tests.DatosDePago;

public class ObtenerHistorialDeDatosDePagoHandlerTests
{
    private static readonly DateTimeOffset T0 = new(2026, 11, 1, 9, 0, 0, TimeSpan.Zero);
    private static readonly DateTimeOffset T1 = new(2026, 11, 30, 10, 0, 0, TimeSpan.Zero);

    private readonly IUsuarioActual _usuario = Substitute.For<IUsuarioActual>();
    private readonly IDatosDePagoQueries _queries = Substitute.For<IDatosDePagoQueries>();
    private readonly BecarioId _becarioId = BecarioId.Nuevo();

    public ObtenerHistorialDeDatosDePagoHandlerTests()
    {
        _usuario.BecarioId.Returns((BecarioId?)_becarioId);
        _usuario.TieneRol(RolesDeAscenso.Becario).Returns(true);
    }

    private ObtenerHistorialDeDatosDePagoHandler Handler() => new(_usuario, _queries);

    private static HistorialDatosDePagoDto Ejemplo() => new(
        new DatosDePagoDto("Banco Uno", "Corriente", "•••• 9876", "Ana Pérez", "V-12345678", false, T0),
        T1,
        new[]
        {
            new RegistroHistoricoDePagoDto("Banco Uno", "Ahorro", "•••• 1234", "Ana Pérez", "V-12345678", false, T0, T1)
        });

    [Fact]
    public async Task Becario_obtiene_su_propio_historial_enmascarado()
    {
        var dto = Ejemplo();
        _queries.ObtenerHistorialAsync(_becarioId, Arg.Any<CancellationToken>()).Returns(dto);

        var r = await Handler().Handle(new ObtenerHistorialDeDatosDePago(), CancellationToken.None);

        r.EsExito.Should().BeTrue();
        r.Valor.Should().Be(dto);
    }

    [Fact]
    public async Task Finanzas_con_2FA_obtiene_historial_del_becario_objetivo()
    {
        _usuario.BecarioId.Returns((BecarioId?)null);
        _usuario.TieneRol(RolesDeAscenso.Becario).Returns(false);
        _usuario.TieneRol(RolesDeAscenso.AdministradorFinanciero).Returns(true);
        _usuario.Tiene2FA.Returns(true);

        var dto = Ejemplo();
        _queries.ObtenerHistorialAsync(_becarioId, Arg.Any<CancellationToken>()).Returns(dto);

        var r = await Handler().Handle(
            new ObtenerHistorialDeDatosDePago(ComoFinanzas: true, BecarioIdObjetivo: _becarioId.Valor),
            CancellationToken.None);

        r.EsExito.Should().BeTrue();
        r.Valor.Should().Be(dto);
    }

    [Fact]
    public async Task Sin_permiso_o_sin_2FA_devuelve_AccesoDenegado_sin_consultar()
    {
        _usuario.BecarioId.Returns((BecarioId?)null);
        _usuario.TieneRol(RolesDeAscenso.Becario).Returns(false);
        _usuario.TieneRol(RolesDeAscenso.AdministradorFinanciero).Returns(true);
        _usuario.Tiene2FA.Returns(false);

        var r = await Handler().Handle(
            new ObtenerHistorialDeDatosDePago(ComoFinanzas: true, BecarioIdObjetivo: _becarioId.Valor),
            CancellationToken.None);

        r.Error.Should().Be(Error.AccesoDenegado);
        await _queries.DidNotReceiveWithAnyArgs().ObtenerHistorialAsync(default, default);
    }

    [Fact]
    public async Task Sin_registro_devuelve_NoEncontrado()
    {
        _queries.ObtenerHistorialAsync(_becarioId, Arg.Any<CancellationToken>())
            .Returns((HistorialDatosDePagoDto?)null);

        var r = await Handler().Handle(new ObtenerHistorialDeDatosDePago(), CancellationToken.None);

        r.Error.Codigo.Should().Be("DatosDePago.NoEncontrado");
    }
}
