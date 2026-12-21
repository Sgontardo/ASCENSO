using Ascenso.Evaluacion.Application.Abstracciones;
using Ascenso.Evaluacion.Application.Evaluaciones.UsuarioDesactivado;
using Ascenso.Evaluacion.Application.Tests.Apoyo;
using Ascenso.Evaluacion.Domain.Comites;
using Ascenso.Evaluacion.Domain.Comun;
using Ascenso.Evaluacion.Domain.Evaluaciones;
using NSubstitute;

namespace Ascenso.Evaluacion.Application.Tests.Evaluaciones;

using Evaluacion = Ascenso.Evaluacion.Domain.Evaluaciones.Evaluacion;

/// <summary>
/// Consumo de <c>UsuarioDesactivado</c> (CA-75.5): desactiva al usuario en todos sus comités activos, libera la
/// jefatura si corresponde, anula sus evaluaciones Asignadas/En borrador sin tocar las Enviadas y es idempotente.
/// </summary>
public class ProcesarUsuarioDesactivadoTests
{
    private readonly IComiteEvaluadorRepository _comites = Substitute.For<IComiteEvaluadorRepository>();
    private readonly IEvaluacionRepository _evaluaciones = Substitute.For<IEvaluacionRepository>();
    private readonly IRegistroDeEventosProcesados _procesados = Substitute.For<IRegistroDeEventosProcesados>();
    private readonly UsuarioId _usuario = UsuarioId.Nuevo();
    private readonly Guid _eventoId = Guid.NewGuid();

    private ProcesarUsuarioDesactivadoHandler Handler() =>
        new(_comites, _evaluaciones, _procesados, new RelojFijo());

    private ProcesarUsuarioDesactivado Comando(DateTimeOffset? ocurridoEn = null) =>
        new(_eventoId, _usuario.Valor, "Desactivado por la Dirección", ocurridoEn);

    private ComiteEvaluador Comite(ProgramaId programa, bool jefatura)
    {
        var comite = ComiteEvaluador.Conformar(programa);
        comite.AgregarMiembro(new MiembroCandidato(_usuario, "Evaluador", TipoDeMiembro.Interno), RelojFijo.Momento);
        comite.AgregarMiembro(new MiembroCandidato(UsuarioId.Nuevo(), "Colega", TipoDeMiembro.Interno), RelojFijo.Momento);
        if (jefatura)
            comite.DesignarJefatura(_usuario, RelojFijo.Momento);
        comite.LimpiarEventos();
        return comite;
    }

    private Evaluacion EvaluacionEn(ProgramaId programa, EstadoEvaluacion estado) => Evaluacion.Restaurar(
        EvaluacionId.Nuevo(), CicloId.Nuevo(), programa, PostulacionId.Nuevo(), _usuario, estado,
        PostulanteId.Nuevo());

    [Fact]
    public async Task CA_75_5_DesactivaEnMultiplesComites_LiberaJefatura_YAnulaPendientesSinTocarEnviadas()
    {
        var programaA = ProgramaId.Nuevo();
        var programaB = ProgramaId.Nuevo();
        var comiteA = Comite(programaA, jefatura: true);
        var comiteB = Comite(programaB, jefatura: false);
        var asignada = EvaluacionEn(programaA, EstadoEvaluacion.Asignada);
        var enBorrador = EvaluacionEn(programaB, EstadoEvaluacion.EnBorrador);
        var enviada = EvaluacionEn(programaA, EstadoEvaluacion.Enviada);

        _comites.ObtenerActivosDelMiembro(_usuario, Arg.Any<CancellationToken>())
            .Returns(new[] { comiteA, comiteB });
        _evaluaciones.ObtenerPendientesDelEvaluador(_usuario, Arg.Any<CancellationToken>())
            .Returns(new[] { asignada, enBorrador, enviada });

        var resultado = await Handler().Handle(Comando(), CancellationToken.None);

        resultado.EsExito.Should().BeTrue();
        resultado.Valor.YaProcesado.Should().BeFalse();
        resultado.Valor.ComitesDesactivados.Should().Be(2);
        resultado.Valor.EvaluacionesAnuladas.Should().Be(2);

        comiteA.EsMiembroActivo(_usuario).Should().BeFalse();
        comiteA.JefaturaId.Should().BeNull();
        comiteB.EsMiembroActivo(_usuario).Should().BeFalse();
        comiteA.EventosPendientes.Should().ContainSingle(e => e is MiembroDesactivadoDelComite);
        comiteB.EventosPendientes.Should().ContainSingle(e => e is MiembroDesactivadoDelComite);

        asignada.Estado.Should().Be(EstadoEvaluacion.Anulada);
        asignada.MotivoDeAnulacion.Should().Be(MotivoDeAnulacion.MiembroDesactivado);
        asignada.EventosPendientes.Should().ContainSingle(e => e is EvaluacionAnulada);
        enBorrador.Estado.Should().Be(EstadoEvaluacion.Anulada);
        enBorrador.MotivoDeAnulacion.Should().Be(MotivoDeAnulacion.MiembroDesactivado);
        enviada.Estado.Should().Be(EstadoEvaluacion.Enviada);
        enviada.EventosPendientes.Should().BeEmpty();

        await _procesados.Received(1).MarcarProcesado(
            _eventoId, ProcesarUsuarioDesactivadoHandler.Nombre, Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task EventoDuplicado_EsIdempotente_YNoRepiteEfectos()
    {
        _procesados.YaFueProcesado(_eventoId, ProcesarUsuarioDesactivadoHandler.Nombre, Arg.Any<CancellationToken>())
            .Returns(true);

        var resultado = await Handler().Handle(Comando(), CancellationToken.None);

        resultado.EsExito.Should().BeTrue();
        resultado.Valor.YaProcesado.Should().BeTrue();
        resultado.Valor.ComitesDesactivados.Should().Be(0);
        resultado.Valor.EvaluacionesAnuladas.Should().Be(0);
        await _comites.DidNotReceiveWithAnyArgs().ObtenerActivosDelMiembro(default!, default);
        await _evaluaciones.DidNotReceiveWithAnyArgs().ObtenerPendientesDelEvaluador(default, default);
        await _procesados.DidNotReceiveWithAnyArgs().MarcarProcesado(default, default!, default);
    }

    [Fact]
    public async Task SinPertenencias_MarcaProcesadoYDevuelveCero()
    {
        _comites.ObtenerActivosDelMiembro(_usuario, Arg.Any<CancellationToken>())
            .Returns(Array.Empty<ComiteEvaluador>());
        _evaluaciones.ObtenerPendientesDelEvaluador(_usuario, Arg.Any<CancellationToken>())
            .Returns(Array.Empty<Evaluacion>());

        var resultado = await Handler().Handle(Comando(), CancellationToken.None);

        resultado.EsExito.Should().BeTrue();
        resultado.Valor.YaProcesado.Should().BeFalse();
        resultado.Valor.ComitesDesactivados.Should().Be(0);
        resultado.Valor.EvaluacionesAnuladas.Should().Be(0);
        await _procesados.Received(1).MarcarProcesado(
            _eventoId, ProcesarUsuarioDesactivadoHandler.Nombre, Arg.Any<CancellationToken>());
    }

    [Fact]
    public void Validador_RechazaEventoOUsuarioVacios()
    {
        var validador = new ProcesarUsuarioDesactivadoValidator();

        validador.Validate(new ProcesarUsuarioDesactivado(Guid.Empty, _usuario.Valor, null, null))
            .IsValid.Should().BeFalse();
        validador.Validate(new ProcesarUsuarioDesactivado(_eventoId, Guid.Empty, null, null))
            .IsValid.Should().BeFalse();
    }
}
