using Ascenso.Programas.Application.Behaviors;
using Ascenso.Programas.Application.Programas.Revisar;
using Ascenso.Programas.Domain.Programas;
using Ascenso.Programas.Domain.Shared;
using Ascenso.Programas.Infrastructure.Services;

namespace Ascenso.Programas.Integration.Tests.Api;

public class UsuarioActualContextTests
{
    [Fact]
    public async Task SinUsuarioAutenticado_NoAutorizaUnaOperacionDeDireccion()
    {
        var usuario = new UsuarioActualContext();
        var autorizacion = new AutorizacionBehavior<AprobarProgramaCommand, Result>(usuario);

        var resultado = await autorizacion.Handle(new AprobarProgramaCommand(Guid.NewGuid(), 1, null),
            () => throw new InvalidOperationException("El manejador de aprobación no debe ejecutarse."),
            CancellationToken.None);

        resultado.EsFallo.Should().BeTrue();
        resultado.Error.Should().Be(ProgramaErrors.AccesoDenegado);
        usuario.UsuarioId.Should().Be(Guid.Empty);
        usuario.Rol.Should().BeEmpty();
        usuario.Tiene2FA.Should().BeFalse();
    }
}
