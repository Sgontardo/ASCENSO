using Ascenso.Administracion.Application.Abstracciones;
using Ascenso.Administracion.Application.Conflictos;
using Ascenso.Administracion.Domain.Comun;
using Ascenso.Administracion.Domain.Conflictos;
using NSubstitute;

namespace Ascenso.Administracion.Application.Tests.Conflictos;

public class ConsultasDeConflictosTests
{
    private readonly ILecturaDeConflictos _lectura = Substitute.For<ILecturaDeConflictos>();
    private readonly IUsuarioActual _usuario = Substitute.For<IUsuarioActual>();
    private readonly ConsultasDeConflictos _consultas;

    public ConsultasDeConflictosTests()
    {
        _usuario.Id.Returns(UsuarioId.Nuevo());
        _usuario.Rol.Returns("PersonalInterno");
        _consultas = new ConsultasDeConflictos(_lectura, _usuario);
    }

    [Fact]
    public async Task ListarMisConflictos_DevuelveLosDelUsuarioActual()
    {
        _lectura.DeclaradosPorAsync(_usuario.Id, Arg.Any<CancellationToken>()).Returns(Array.Empty<ConflictoDto>());

        var resultado = await _consultas.Handle(new ListarMisConflictos(), default);

        resultado.EsExito.Should().BeTrue();
        await _lectura.Received(1).DeclaradosPorAsync(_usuario.Id, Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task ListarReasignaciones_NoDecidePorRolDelToken()
    {
        _lectura.ReasignacionesAsync(EstadoDeReasignacion.PendienteDeAsignacion, Arg.Any<CancellationToken>())
            .Returns(Array.Empty<ResponsableAlternoDto>());

        var resultado = await _consultas.Handle(new ListarReasignaciones(EstadoDeReasignacion.PendienteDeAsignacion), default);

        resultado.EsExito.Should().BeTrue("el permiso GestionarUsuarios lo verifica AutorizacionBehavior");
    }
}
