using Ascenso.Programas.Application.Tests.Events;
using Ascenso.Programas.Application.Programas.Configurar;
using Ascenso.Programas.Domain.Programas.Events;
using MediatR;
using static Ascenso.Programas.Application.Tests.Programas.Configurar.ConfigurarDePrueba;

namespace Ascenso.Programas.Application.Tests.Programas.Configurar;

/// <summary>
/// HU-27 tarea 3.5: guardar la configuración (FA-1) verificando elegibilidad en el servidor (CA-27.2, CA-27.3).
/// </summary>
public class GuardarConfiguracionHandlerTests
{
    private readonly IProgramaRepository _programas = Substitute.For<IProgramaRepository>();
    private readonly IUniversidadesElegiblesReader _universidades = Substitute.For<IUniversidadesElegiblesReader>();
    private readonly IPublisher _publisher = Substitute.For<IPublisher>();
    private readonly GuardarConfiguracionDelProgramaHandler _handler;
    private readonly ProgramaDeBeca _programa = Programa();

    public GuardarConfiguracionHandlerTests()
    {
        _programas.ObtenerPorIdAsync(_programa.Id, Arg.Any<CancellationToken>()).Returns(_programa);
        _universidades.ObtenerAsync(Arg.Any<CancellationToken>()).Returns(Catalogo());
        _handler = new GuardarConfiguracionDelProgramaHandler(_programas, _universidades, Coordinador(), Reloj(), _publisher);
    }

    [Fact]
    public async Task Handle_FA1_GuardaLaConfiguracionYSigueEnConfiguracion()
    {
        var r = await _handler.Handle(GuardarCompleto(_programa.Id), CancellationToken.None);

        r.EsExito.Should().BeTrue();
        _programa.Estado.Should().Be(EstadoPrograma.EnConfiguracion);
        _programa.Configuracion!.Universidades.Should().ContainSingle().Which.CarreraIds.Should().HaveCount(2);
        _programa.Configuracion.Condiciones.Should().ContainSingle(c => c.EsPromedioMinimo && c.Minimo == 15m);
    }

    [Fact]
    public async Task Handle_FA1_ConfiguracionIncompleta_SeGuarda()
    {
        var cmd = new GuardarConfiguracionDelProgramaCommand(
            _programa.Id, [new UniversidadElegibleDto(UniversidadVigente, [])], [], null, null, null);

        var r = await _handler.Handle(cmd, CancellationToken.None);

        r.EsExito.Should().BeTrue();
        _programa.Configuracion!.Condiciones.Should().BeEmpty();
    }

    [Fact]
    public async Task Handle_FA1_PublicaConfiguracionDeProgramaGuardadaParaLaBitacora()
    {
        await _handler.Handle(GuardarCompleto(_programa.Id), CancellationToken.None);

        await _publisher.Received(1).Publish(
            Arg.Is<object>(o => NotificacionDe.Es<ConfiguracionDeProgramaGuardada>(o, n =>
                n.DomainEvent.ProgramaId == _programa.Id &&
                n.DomainEvent.ApartadosModificados.Count > 0 &&
                n.DomainEvent.OcurridoEn == Ahora &&
                n.ActorId == CoordinadorId &&
                n.ActorRol == "Coordinador" &&
                !string.IsNullOrWhiteSpace(n.Justificacion))),
            Arg.Any<CancellationToken>());
        _programa.EventosDominio.Should().BeEmpty();
    }

    [Fact]
    public async Task Handle_CA272_UniversidadSinConvenioVigente_EsFalloYNoCambiaNada()
    {
        var cmd = GuardarCompleto(_programa.Id, universidades: [new UniversidadElegibleDto(UniversidadVencida, [Ingenieria])]);

        var r = await _handler.Handle(cmd, CancellationToken.None);

        r.Error.Codigo.Should().Be(ConfiguracionErrors.CodigoConvenioNoVigente);
        r.Error.Descripcion.Should().Contain(UniversidadVencida.ToString());
        _programa.Configuracion.Should().BeNull();
        await _publisher.DidNotReceiveWithAnyArgs().Publish(default!, default);
    }

    [Fact]
    public async Task Handle_CA273_CarreraAjenaEnPeticionManipulada_EsFalloYSenalaLaCarrera()
    {
        var cmd = GuardarCompleto(_programa.Id, universidades: [new UniversidadElegibleDto(UniversidadVigente, [Ingenieria, CarreraAjena])]);

        var r = await _handler.Handle(cmd, CancellationToken.None);

        r.Error.Codigo.Should().Be(ConfiguracionErrors.CodigoCarreraFueraDelConvenio);
        r.Error.Descripcion.Should().Contain(CarreraAjena.ToString());
        _programa.Configuracion.Should().BeNull();
    }

    [Fact]
    public async Task Handle_LimitesInconsistentes_EsFallo()
    {
        var condicion = new CondicionDePermanenciaDto("Créditos", TipoDeDato.Numero, 18m, 15m, true, Consecuencia.Suspension, false);

        var r = await _handler.Handle(GuardarCompleto(_programa.Id, condiciones: [PromedioMinimo(), condicion]), CancellationToken.None);

        r.Error.Should().Be(ConfiguracionErrors.LimitesInconsistentes);
    }

    [Fact]
    public async Task Handle_CA275_ProgramaSinCompromiso_IgnoraDiasYTexto()
    {
        var programa = Programa(exigeCompromiso: false);
        _programas.ObtenerPorIdAsync(programa.Id, Arg.Any<CancellationToken>()).Returns(programa);

        var r = await _handler.Handle(GuardarCompleto(programa.Id), CancellationToken.None);

        r.EsExito.Should().BeTrue();
        programa.Configuracion!.TextoDelCompromiso.Should().BeNull();
        programa.Configuracion.Plazos!.DiasParaEntregarCompromiso.Should().BeNull();
    }

    [Fact]
    public async Task Handle_FA6_ProgramaPendienteDeAprobacion_EsFallo()
    {
        await _handler.Handle(GuardarCompleto(_programa.Id), CancellationToken.None);
        _programa.EnviarAAprobacion(CoordinadorId, Ahora);

        var r = await _handler.Handle(GuardarCompleto(_programa.Id, plazos: Plazos(respuesta: 40)), CancellationToken.None);

        r.Error.Should().Be(ConfiguracionErrors.ProgramaNoEditable);
    }

    [Fact]
    public async Task Handle_ProgramaInexistente_NoEncontrado()
    {
        var r = await _handler.Handle(GuardarCompleto(Guid.NewGuid()), CancellationToken.None);

        r.Error.Should().Be(ProgramaErrors.NoEncontrado);
    }
}
