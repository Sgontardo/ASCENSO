using Ascenso.Evaluacion.Application.Abstracciones;
using Ascenso.Evaluacion.Application.Evaluaciones.AnularPorDesactivacion;
using Ascenso.Evaluacion.Application.Tests.Apoyo;
using Ascenso.Evaluacion.Domain.Comites;
using Ascenso.Evaluacion.Domain.Comun;
using Ascenso.Evaluacion.Domain.Evaluaciones;
using NSubstitute;

namespace Ascenso.Evaluacion.Application.Tests.Evaluaciones;

using Evaluacion = Ascenso.Evaluacion.Domain.Evaluaciones.Evaluacion;

public class AnularEvaluacionesDelMiembroDesactivadoTests
{
    private readonly IEvaluacionRepository _evaluaciones = Substitute.For<IEvaluacionRepository>();
    private readonly IRegistroDeEventosProcesados _procesados = Substitute.For<IRegistroDeEventosProcesados>();
    private readonly ProgramaId _programa = ProgramaId.Nuevo();
    private readonly UsuarioId _miembro = UsuarioId.Nuevo();

    private AnularEvaluacionesDelMiembroDesactivado Manejador() => new(_evaluaciones, _procesados, new RelojFijo());

    private MiembroDesactivadoDelComite Evento() => new(_programa, _miembro, EraJefatura: false, RelojFijo.Momento);

    private Evaluacion EnEstado(EstadoEvaluacion estado) => Evaluacion.Restaurar(
        EvaluacionId.Nuevo(), CicloId.Nuevo(), _programa, PostulacionId.Nuevo(), _miembro, estado);

    [Fact]
    public async Task CA_14_4_AnulaLasEvaluacionesPendientesDelMiembro()
    {
        var asignada = EnEstado(EstadoEvaluacion.Asignada);
        var enBorrador = EnEstado(EstadoEvaluacion.EnBorrador);
        _evaluaciones.ObtenerPendientesDelMiembro(_miembro, _programa, Arg.Any<CancellationToken>())
            .Returns(new[] { asignada, enBorrador });

        var resultado = await Manejador().Manejar(Evento());

        resultado.EsExito.Should().BeTrue();
        asignada.Estado.Should().Be(EstadoEvaluacion.Anulada);
        enBorrador.Estado.Should().Be(EstadoEvaluacion.Anulada);
        asignada.MotivoDeAnulacion.Should().Be(MotivoDeAnulacion.MiembroDesactivado);
    }

    [Fact]
    public async Task RD_39_SoloConsultaLasEvaluacionesDelProgramaDelComite()
    {
        _evaluaciones.ObtenerPendientesDelMiembro(default, default, default).ReturnsForAnyArgs(Array.Empty<Evaluacion>());

        await Manejador().Manejar(Evento());

        await _evaluaciones.Received(1).ObtenerPendientesDelMiembro(_miembro, _programa, Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task CA_14_4_UnaEvaluacionEnviada_SeConserva_SinHacerFallarAlManejador()
    {
        var enviada = EnEstado(EstadoEvaluacion.Enviada);
        var asignada = EnEstado(EstadoEvaluacion.Asignada);
        _evaluaciones.ObtenerPendientesDelMiembro(_miembro, _programa, Arg.Any<CancellationToken>())
            .Returns(new[] { enviada, asignada });

        var resultado = await Manejador().Manejar(Evento());

        resultado.EsExito.Should().BeTrue();
        enviada.Estado.Should().Be(EstadoEvaluacion.Enviada);
        asignada.Estado.Should().Be(EstadoEvaluacion.Anulada);
    }

    [Fact]
    public async Task EventoYaProcesado_NoHaceNada()
    {
        var evento = Evento();
        _procesados.YaFueProcesado(evento.EventoId, AnularEvaluacionesDelMiembroDesactivado.Nombre, Arg.Any<CancellationToken>())
            .Returns(true);

        var resultado = await Manejador().Manejar(evento);

        resultado.EsExito.Should().BeTrue();
        await _evaluaciones.DidNotReceiveWithAnyArgs().ObtenerPendientesDelMiembro(default, default, default);
        await _procesados.DidNotReceiveWithAnyArgs().MarcarProcesado(default, default!, default);
    }

    [Fact]
    public async Task AlTerminar_MarcaElEventoComoProcesado()
    {
        var evento = Evento();
        _evaluaciones.ObtenerPendientesDelMiembro(default, default, default).ReturnsForAnyArgs(Array.Empty<Evaluacion>());

        await Manejador().Manejar(evento);

        await _procesados.Received(1).MarcarProcesado(
            evento.EventoId, AnularEvaluacionesDelMiembroDesactivado.Nombre, Arg.Any<CancellationToken>());
    }
}
