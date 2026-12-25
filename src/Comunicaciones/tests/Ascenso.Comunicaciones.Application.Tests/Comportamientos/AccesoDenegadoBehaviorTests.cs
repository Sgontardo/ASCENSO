using Ascenso.Comunicaciones.Application.Abstracciones;
using Ascenso.Comunicaciones.Application.Comportamientos;
using Ascenso.Comunicaciones.Domain.Comun;
using MediatR;
using Microsoft.Extensions.Logging.Abstractions;
using NSubstitute;

namespace Ascenso.Comunicaciones.Application.Tests.Comportamientos;

/// <summary>HU-77 (CA-77.4): las denegaciones que decide este servicio se informan al Área 7 para la bitácora.</summary>
public sealed class AccesoDenegadoBehaviorTests
{
    private sealed record OperacionDePrueba : IRequest<Result>;

    private static readonly UsuarioId Usuario = new(Guid.Parse("cf9729c0-915c-493f-9bc1-148eda7c3887"));
    private readonly IRegistroDeAccesosDenegados _registro = Substitute.For<IRegistroDeAccesosDenegados>();
    private readonly IUsuarioActual _usuario = Substitute.For<IUsuarioActual>();

    public AccesoDenegadoBehaviorTests() => _usuario.Id.Returns(Usuario);

    private Task<Result> Ejecutar(Result resultado) =>
        new AccesoDenegadoBehavior<OperacionDePrueba, Result>(_registro, _usuario,
                NullLogger<AccesoDenegadoBehavior<OperacionDePrueba, Result>>.Instance)
            .Handle(new OperacionDePrueba(), () => Task.FromResult(resultado), CancellationToken.None);

    [Fact]
    public async Task Handle_SinPermiso_InformaLaDenegacionConElNombreDeLaOperacion()
    {
        var respuesta = await Ejecutar(Error.AccesoDenegado);

        respuesta.Error.Should().Be(Error.AccesoDenegado);
        await _registro.Received(1).InformarAsync(
            new AccesoDenegadoInformado(Usuario, nameof(OperacionDePrueba), MotivosDeDenegacion.SinPermiso), Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Handle_DatoAjeno_InformaComoDatoAjeno()
    {
        await Ejecutar(new Error("Consulta.AccesoDenegado", "Solo la persona dueña puede verlo."));

        await _registro.Received(1).InformarAsync(
            Arg.Is<AccesoDenegadoInformado>(a => a.Motivo == MotivosDeDenegacion.DatoAjeno), Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Handle_ExitoUOtroError_NoInforma()
    {
        await Ejecutar(Result.Exito());
        await Ejecutar(Error.Validacion("Dato inválido."));

        await _registro.DidNotReceiveWithAnyArgs().InformarAsync(default!, default);
    }

    [Fact]
    public async Task Handle_SinUsuario_NoInforma()
    {
        _usuario.Id.Returns(new UsuarioId(Guid.Empty));

        await Ejecutar(Error.AccesoDenegado);

        await _registro.DidNotReceiveWithAnyArgs().InformarAsync(default!, default);
    }

    [Fact]
    public async Task Handle_FallaElRegistro_DevuelveIgualElAccesoDenegado()
    {
        _registro.InformarAsync(default!, default).ReturnsForAnyArgs(Task.FromException(new HttpRequestException("caído")));

        var respuesta = await Ejecutar(Error.AccesoDenegado);

        respuesta.Error.Should().Be(Error.AccesoDenegado);
    }
}
