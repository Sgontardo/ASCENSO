using Ascenso.Evaluacion.Application.Abstracciones;
using Ascenso.Evaluacion.Application.Comites;
using Ascenso.Evaluacion.Application.Comites.Consultas;
using Ascenso.Evaluacion.Application.Evaluaciones;
using Ascenso.Evaluacion.Application.Evaluaciones.Consultas;
using Ascenso.Evaluacion.Domain.Comites;
using Ascenso.Evaluacion.Domain.Comun;
using NSubstitute;

namespace Ascenso.Evaluacion.Application.Tests.Comites;

public class ConsultasTests
{
    private readonly ProgramaId _programa = ProgramaId.Nuevo();

    [Fact]
    public async Task ObtenerComite_DevuelveLaProyeccionDeLectura()
    {
        var lectura = Substitute.For<ILecturaDelComite>();
        var dto = new ComiteDto(_programa.Valor, null, false,
            new[] { new MiembroDto(Guid.NewGuid(), "Ana Pérez", "Interno", true, false) });
        lectura.ObtenerComite(_programa, Arg.Any<CancellationToken>()).Returns(dto);

        var resultado = await new ObtenerComiteDelProgramaHandler(lectura)
            .Handle(new ObtenerComiteDelPrograma(_programa.Valor), CancellationToken.None);

        resultado.Valor.Should().Be(dto);
    }

    [Fact]
    public async Task ObtenerComite_DeUnProgramaSinComite_DevuelveUnComiteVacio()
    {
        var lectura = Substitute.For<ILecturaDelComite>();

        var resultado = await new ObtenerComiteDelProgramaHandler(lectura)
            .Handle(new ObtenerComiteDelPrograma(_programa.Valor), CancellationToken.None);

        resultado.EsExito.Should().BeTrue();
        resultado.Valor.Miembros.Should().BeEmpty();
        resultado.Valor.CumpleMinimoDeMiembros.Should().BeFalse();
    }

    [Fact]
    public async Task BuscarCandidatos_DevuelveSoloLoQueEntregaElDirectorio_OrdenadoPorNombre()
    {
        var directorio = Substitute.For<IDirectorioDeEvaluadores>();
        directorio.Buscar("pe", Arg.Any<CancellationToken>()).Returns(new[]
        {
            new MiembroCandidato(UsuarioId.Nuevo(), "Pedro Ruiz", TipoDeMiembro.Externo),
            new MiembroCandidato(UsuarioId.Nuevo(), "Ana Pérez", TipoDeMiembro.Interno)
        });

        var resultado = await new BuscarCandidatosAlComiteHandler(directorio)
            .Handle(new BuscarCandidatosAlComite(_programa.Valor, " pe "), CancellationToken.None);

        resultado.Valor.Candidatos.Select(c => c.Nombre).Should().ContainInOrder("Ana Pérez", "Pedro Ruiz");
        resultado.Valor.Mensaje.Should().BeNull();
    }

    [Fact]
    public async Task FA_2_BuscarSinResultados_IndicaQueDebeDarseDeAltaPrimero()
    {
        var directorio = Substitute.For<IDirectorioDeEvaluadores>();
        directorio.Buscar(default!, default).ReturnsForAnyArgs(Array.Empty<MiembroCandidato>());

        var resultado = await new BuscarCandidatosAlComiteHandler(directorio)
            .Handle(new BuscarCandidatosAlComite(_programa.Valor, "sin rol"), CancellationToken.None);

        resultado.Valor.Candidatos.Should().BeEmpty();
        resultado.Valor.Mensaje.Should().Contain("debe darse de alta primero");
    }

    [Fact]
    public async Task EvaluacionesQueRequierenReasignacion_DevuelveLaBandejaDelPrograma()
    {
        var lectura = Substitute.For<ILecturaDeEvaluaciones>();
        var fila = new EvaluacionPorReasignarDto(Guid.NewGuid(), Guid.NewGuid(), Guid.NewGuid(), "MiembroDesactivado",
            DateTimeOffset.UtcNow);
        lectura.QueRequierenReasignacion(_programa, Arg.Any<CancellationToken>()).Returns(new[] { fila });

        var resultado = await new ObtenerEvaluacionesQueRequierenReasignacionHandler(lectura)
            .Handle(new ObtenerEvaluacionesQueRequierenReasignacion(_programa.Valor), CancellationToken.None);

        resultado.Valor.Should().ContainSingle().Which.Should().Be(fila);
    }
}
