using Ascenso.Desembolsos.Application.Abstracciones;
using Ascenso.Desembolsos.Application.DatosDePago;
using Ascenso.Desembolsos.Domain.Comun;
using NSubstitute;

namespace Ascenso.Desembolsos.Application.Tests.DatosDePago;

public class ObtenerMisDatosDePagoHandlerTests
{
    private static readonly DateTimeOffset Ahora = new(2026, 11, 27, 15, 0, 0, TimeSpan.Zero);

    private readonly IUsuarioActual _usuario = Substitute.For<IUsuarioActual>();
    private readonly IDatosDePagoQueries _queries = Substitute.For<IDatosDePagoQueries>();
    private readonly BecarioId _becarioId = BecarioId.Nuevo();

    public ObtenerMisDatosDePagoHandlerTests() =>
        _usuario.BecarioId.Returns((BecarioId?)_becarioId);

    private ObtenerMisDatosDePagoHandler Handler() => new(_usuario, _queries);

    [Fact]
    public async Task Devuelve_el_dto_enmascarado_del_becario_del_token()
    {
        var dto = new DatosDePagoDto("Banco Uno", "Ahorro", "•••• 7891", "Ana Pérez", "V-12345678", false, Ahora);
        _queries.ObtenerMisDatosAsync(_becarioId, Arg.Any<CancellationToken>()).Returns(dto);

        var r = await Handler().Handle(new ObtenerMisDatosDePago(), CancellationToken.None);

        r.EsExito.Should().BeTrue();
        r.Valor.Should().Be(dto);
        r.Valor.NumeroEnmascarado.Should().Be("•••• 7891");
    }

    [Fact]
    public async Task Sin_registro_devuelve_NoEncontrado()
    {
        _queries.ObtenerMisDatosAsync(_becarioId, Arg.Any<CancellationToken>()).Returns((DatosDePagoDto?)null);

        var r = await Handler().Handle(new ObtenerMisDatosDePago(), CancellationToken.None);

        r.Error.Codigo.Should().Be("General.NoEncontrado");
    }

    [Fact]
    public async Task Usuario_sin_BecarioId_se_rechaza_sin_consultar()
    {
        _usuario.BecarioId.Returns((BecarioId?)null);

        var r = await Handler().Handle(new ObtenerMisDatosDePago(), CancellationToken.None);

        r.Error.Should().Be(Error.AccesoDenegado);
        await _queries.DidNotReceiveWithAnyArgs().ObtenerMisDatosAsync(default, default);
    }

    [Fact]
    public async Task Solo_consulta_los_datos_del_becario_del_token()
    {
        _queries.ObtenerMisDatosAsync(Arg.Any<BecarioId>(), Arg.Any<CancellationToken>())
            .Returns((DatosDePagoDto?)null);

        await Handler().Handle(new ObtenerMisDatosDePago(), CancellationToken.None);

        await _queries.Received(1).ObtenerMisDatosAsync(_becarioId, Arg.Any<CancellationToken>());
    }
}
