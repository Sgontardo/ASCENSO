using Ascenso.Administracion.Application.Abstracciones;
using Ascenso.Administracion.Application.Cuentas;
using Ascenso.Administracion.Application.Usuarios;
using Ascenso.Administracion.Domain.Comun;
using Ascenso.Administracion.Domain.Cuentas;
using Ascenso.Administracion.Domain.Usuarios;
using Microsoft.Extensions.Logging.Abstractions;
using NSubstitute;

namespace Ascenso.Administracion.Application.Tests.Cuentas;

public sealed class CasosDeCuentasTests
{
    private readonly ICuentasRepository _cuentas = Substitute.For<ICuentasRepository>();
    private readonly IProveedorDeIdentidad _identidad = Substitute.For<IProveedorDeIdentidad>();
    private readonly IReloj _reloj = Substitute.For<IReloj>();
    private readonly CasosDeCuentas _casos;

    public CasosDeCuentasTests()
    {
        _reloj.Ahora.Returns(DateTimeOffset.UtcNow);
        _identidad.AgregarRolAsync(default, default!, default).ReturnsForAnyArgs(Result.Exito());
        _identidad.EstablecerAtributoAsync(default, default!, default!, default).ReturnsForAnyArgs(Result.Exito());
        _casos = new CasosDeCuentas(_cuentas, _identidad, _reloj, NullLogger<CasosDeCuentas>.Instance);
    }

    [Fact]
    public async Task AsignarRolDeBecario_ConBecarioId_AsignaRolYGuardaAtributo()
    {
        var cuentaId = UsuarioId.Nuevo();
        var becarioId = Guid.NewGuid();
        var cuenta = Cuenta.Crear(cuentaId, Correo.Crear("becario@prueba.test").Valor, "Ana Pérez", _reloj.Ahora);
        _cuentas.ObtenerAsync(cuentaId, Arg.Any<CancellationToken>()).Returns(cuenta);

        var resultado = await _casos.Handle(new AsignarRolDeBecario(cuentaId.Valor, becarioId), CancellationToken.None);

        resultado.EsExito.Should().BeTrue();
        await _identidad.Received(1).AgregarRolAsync(cuentaId, Cuenta.RolBecario, Arg.Any<CancellationToken>());
        await _identidad.Received(1).EstablecerAtributoAsync(cuentaId, "becarioId", becarioId.ToString(), Arg.Any<CancellationToken>());
        cuenta.Roles.Should().Contain(Cuenta.RolBecario);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task AsignarRolDeBecario_SinBecarioIdValido_AsignaSoloRolYNoFalla(bool guidVacio)
    {
        var cuentaId = UsuarioId.Nuevo();
        Guid? becarioId = guidVacio ? Guid.Empty : null;
        var cuenta = Cuenta.Crear(cuentaId, Correo.Crear("becario@prueba.test").Valor, "Ana Pérez", _reloj.Ahora);
        _cuentas.ObtenerAsync(cuentaId, Arg.Any<CancellationToken>()).Returns(cuenta);

        var resultado = await _casos.Handle(new AsignarRolDeBecario(cuentaId.Valor, becarioId), CancellationToken.None);

        resultado.EsExito.Should().BeTrue();
        await _identidad.Received(1).AgregarRolAsync(cuentaId, Cuenta.RolBecario, Arg.Any<CancellationToken>());
        await _identidad.DidNotReceiveWithAnyArgs().EstablecerAtributoAsync(default, default!, default!, default);
        cuenta.Roles.Should().Contain(Cuenta.RolBecario);
    }

    [Fact]
    public async Task AsignarRolDeBecario_SiFallaEstablecerAtributo_DevuelveElError()
    {
        var cuentaId = UsuarioId.Nuevo();
        var becarioId = Guid.NewGuid();
        _identidad.EstablecerAtributoAsync(cuentaId, "becarioId", becarioId.ToString(), Arg.Any<CancellationToken>())
            .Returns(Result.Fallo(ErroresDeIdentidad.ProveedorNoDisponible));

        var resultado = await _casos.Handle(new AsignarRolDeBecario(cuentaId.Valor, becarioId), CancellationToken.None);

        resultado.EsFallo.Should().BeTrue();
        resultado.Error.Should().Be(ErroresDeIdentidad.ProveedorNoDisponible);
        await _cuentas.DidNotReceiveWithAnyArgs().ObtenerAsync(default, default);
    }

    [Fact]
    public async Task PropagarIdentificacionDeCuenta_ConDatosValidos_EstableceElAtributoEnKeycloak()
    {
        var cuentaId = Guid.NewGuid();
        var resultado = await _casos.Handle(new PropagarIdentificacionDeCuenta(cuentaId, "V-12345678"), CancellationToken.None);

        resultado.EsExito.Should().BeTrue();
        await _identidad.Received(1).EstablecerAtributoAsync(
            new UsuarioId(cuentaId), "identificacion", "V-12345678", Arg.Any<CancellationToken>());
        _cuentas.DidNotReceiveWithAnyArgs().Agregar(default!);
    }

    [Fact]
    public async Task PropagarIdentificacionDeCuenta_NormalizaEspacios()
    {
        var cuentaId = Guid.NewGuid();
        var resultado = await _casos.Handle(new PropagarIdentificacionDeCuenta(cuentaId, "  V-12345678  "), CancellationToken.None);

        resultado.EsExito.Should().BeTrue();
        await _identidad.Received(1).EstablecerAtributoAsync(
            new UsuarioId(cuentaId), "identificacion", "V-12345678", Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task PropagarIdentificacionDeCuenta_SiKeycloakFalla_DevuelveElError()
    {
        var cuentaId = Guid.NewGuid();
        _identidad.EstablecerAtributoAsync(default, default!, default!, default)
            .ReturnsForAnyArgs(Result.Fallo(ErroresDeIdentidad.ProveedorNoDisponible));

        var resultado = await _casos.Handle(new PropagarIdentificacionDeCuenta(cuentaId, "V-12345678"), CancellationToken.None);

        resultado.EsFallo.Should().BeTrue();
        resultado.Error.Should().Be(ErroresDeIdentidad.ProveedorNoDisponible);
        _cuentas.DidNotReceiveWithAnyArgs().Agregar(default!);
    }

    [Theory]
    [InlineData(true, "V-12345678")]
    [InlineData(false, "")]
    [InlineData(false, "   ")]
    public async Task PropagarIdentificacionDeCuenta_ConDatosVacios_NoLlamaAlProveedor(bool guidVacio, string identificacion)
    {
        var cuentaId = guidVacio ? Guid.Empty : Guid.NewGuid();

        var resultado = await _casos.Handle(new PropagarIdentificacionDeCuenta(cuentaId, identificacion), CancellationToken.None);

        resultado.EsExito.Should().BeTrue();
        await _identidad.DidNotReceiveWithAnyArgs().EstablecerAtributoAsync(default, default!, default!, default);
    }
}
