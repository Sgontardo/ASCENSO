using Ascenso.Programas.Application.Tests.Events;
using Ascenso.Programas.Application.Programas.Configurar;
using Ascenso.Programas.Domain.Programas.Events;
using MediatR;
using static Ascenso.Programas.Application.Tests.Programas.Configurar.ConfigurarDePrueba;

namespace Ascenso.Programas.Application.Tests.Programas.Configurar;

/// <summary>
/// HU-27 tarea 3.6: enviar la configuración a aprobación (CA-27.1, convenio vencido, RN-03, notificación).
/// </summary>
public class EnviarConfiguracionHandlerTests
{
    private readonly IProgramaRepository _programas = Substitute.For<IProgramaRepository>();
    private readonly IUniversidadesElegiblesReader _universidades = Substitute.For<IUniversidadesElegiblesReader>();
    private readonly IPublisher _publisher = Substitute.For<IPublisher>();
    private readonly EnviarConfiguracionAAprobacionHandler _handler;
    private readonly ProgramaDeBeca _programa = Programa();

    public EnviarConfiguracionHandlerTests()
    {
        _programas.ObtenerPorIdAsync(_programa.Id, Arg.Any<CancellationToken>()).Returns(_programa);
        _universidades.ObtenerAsync(Arg.Any<CancellationToken>()).Returns(Catalogo());
        _handler = new EnviarConfiguracionAAprobacionHandler(_programas, _universidades, Coordinador(), Reloj(), _publisher);
    }

    private async Task GuardarAsync(GuardarConfiguracionDelProgramaCommand cmd)
    {
        var guardar = new GuardarConfiguracionDelProgramaHandler(_programas, _universidades, Coordinador(), Reloj(), Substitute.For<IPublisher>());
        (await guardar.Handle(cmd, CancellationToken.None)).EsExito.Should().BeTrue();
    }

    private static EnviarConfiguracionAAprobacionCommand Enviar(Guid programaId) => new(programaId);

    [Fact]
    public async Task Handle_CA271_Completa_QuedaPendienteDeAprobacion()
    {
        await GuardarAsync(GuardarCompleto(_programa.Id));

        var r = await _handler.Handle(Enviar(_programa.Id), CancellationToken.None);

        r.EsExito.Should().BeTrue();
        _programa.Estado.Should().Be(EstadoPrograma.PendienteDeAprobacion);
    }

    [Fact]
    public async Task Handle_CA271_PublicaConfiguracionDeProgramaEnviadaParaBitacoraYAviso()
    {
        await GuardarAsync(GuardarCompleto(_programa.Id));

        await _handler.Handle(Enviar(_programa.Id), CancellationToken.None);

        await _publisher.Received(1).Publish(
            Arg.Is<object>(o => NotificacionDe.Es<ConfiguracionDeProgramaEnviada>(o, n =>
                n.DomainEvent.ProgramaId == _programa.Id &&
                n.DomainEvent.ActorId == CoordinadorId &&
                n.DomainEvent.OcurridoEn == Ahora &&
                n.ActorRol == "Coordinador")),
            Arg.Any<CancellationToken>());
        _programa.EventosDominio.Should().BeEmpty();
    }

    [Fact]
    public async Task Handle_TodosLosFaltantesJuntos_EsFalloYNoCambiaElEstado()
    {
        await GuardarAsync(GuardarCompleto(_programa.Id,
            universidades: [new UniversidadElegibleDto(UniversidadVigente, [])],
            condiciones: [PromedioMinimo(), new CondicionDePermanenciaDto("Reporte firmado", TipoDeDato.Archivo, null, null, true, null, false)],
            plazos: Plazos(respuesta: 0)));

        var r = await _handler.Handle(Enviar(_programa.Id), CancellationToken.None);

        r.Error.Codigo.Should().Be(ConfiguracionErrors.CodigoIncompleta);
        r.Error.Descripcion.Should().Contain(ConfiguracionErrors.CodigoUniversidadSinCarreras)
            .And.Contain(ConfiguracionErrors.CodigoCondicionSinConsecuencia)
            .And.Contain(ConfiguracionErrors.CodigoPlazoInvalido);
        _programa.Estado.Should().Be(EstadoPrograma.EnConfiguracion);
        await _publisher.DidNotReceiveWithAnyArgs().Publish(default!, default);
    }

    [Fact]
    public async Task Handle_ConvenioVencidoDespuesDeGuardar_EsFalloYSenalaLaUniversidadJuntoConLosFaltantes()
    {
        await GuardarAsync(GuardarCompleto(_programa.Id, plazos: Plazos(respuesta: 0)));
        _universidades.ObtenerAsync(Arg.Any<CancellationToken>()).Returns(Array.Empty<UniversidadConConvenioVigente>());

        var r = await _handler.Handle(Enviar(_programa.Id), CancellationToken.None);

        r.Error.Codigo.Should().Be(ConfiguracionErrors.CodigoIncompleta);
        r.Error.Descripcion.Should().Contain(ConfiguracionErrors.CodigoConvenioNoVigente)
            .And.Contain(UniversidadVigente.ToString())
            .And.Contain(ConfiguracionErrors.CodigoPlazoInvalido);
        _programa.Estado.Should().Be(EstadoPrograma.EnConfiguracion);
    }

    [Fact]
    public async Task Handle_CarreraRetiradaDelConvenioDespuesDeGuardar_EsFallo()
    {
        await GuardarAsync(GuardarCompleto(_programa.Id));
        _universidades.ObtenerAsync(Arg.Any<CancellationToken>()).Returns(
            [new UniversidadConConvenioVigente(UniversidadVigente, "Universidad Aliada", [new(Ingenieria, "Ingeniería")])]);

        var r = await _handler.Handle(Enviar(_programa.Id), CancellationToken.None);

        r.Error.Descripcion.Should().Contain(ConfiguracionErrors.CodigoCarreraFueraDelConvenio).And.Contain(Derecho.ToString());
    }

    [Fact]
    public async Task Handle_RN03_FallaDeLaBitacora_LaTransaccionNoSeConfirma()
    {
        // Con TransaccionBehavior: si el manejador de bitácora del evento falla, se revierte y no se hace commit
        await GuardarAsync(GuardarCompleto(_programa.Id));
        _publisher.Publish(default!, default).ReturnsForAnyArgs(Task.FromException(new InvalidOperationException("BD caída")));
        var uow = Substitute.For<IUnitOfWork>();
        var tx = Substitute.For<ITransaction>();
        uow.BeginAsync(Arg.Any<CancellationToken>()).Returns(tx);
        var transaccion = new TransaccionBehavior<EnviarConfiguracionAAprobacionCommand, Result>(uow);

        var accion = () => transaccion.Handle(Enviar(_programa.Id),
            () => _handler.Handle(Enviar(_programa.Id), CancellationToken.None), CancellationToken.None);

        await accion.Should().ThrowAsync<InvalidOperationException>();
        await tx.Received(1).RollbackAsync(Arg.Any<CancellationToken>());
        await tx.DidNotReceive().CommitAsync(Arg.Any<CancellationToken>());
        await uow.DidNotReceive().SaveChangesAsync(Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Handle_FA6_ProgramaVigente_EsFallo()
    {
        await GuardarAsync(GuardarCompleto(_programa.Id));
        typeof(ProgramaDeBeca).GetProperty(nameof(ProgramaDeBeca.Estado))!.SetValue(_programa, EstadoPrograma.Vigente);

        var r = await _handler.Handle(Enviar(_programa.Id), CancellationToken.None);

        r.Error.Should().Be(ConfiguracionErrors.ProgramaVigente);
    }

    [Fact]
    public async Task Handle_ProgramaInexistente_NoEncontrado()
    {
        var r = await _handler.Handle(Enviar(Guid.NewGuid()), CancellationToken.None);

        r.Error.Should().Be(ProgramaErrors.NoEncontrado);
    }
}
