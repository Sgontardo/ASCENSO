using System.Text.Json;
using Ascenso.Programas.Application.Universidades;
using Ascenso.Programas.Domain.Universidades.Events;

namespace Ascenso.Programas.Application.Tests.Events;

/// <summary>
/// HU-30 tarea 3.7: bitácora de los seis eventos de la universidad aliada (RN-03), sin correo ni teléfono del
/// contacto designado ni número de cuenta completo.
/// </summary>
public class EventosDeUniversidadesTests
{
    private readonly IBitacora _bitacora = Substitute.For<IBitacora>();
    private static readonly DateTimeOffset Ahora = new(2026, 6, 15, 16, 0, 0, TimeSpan.Zero);
    private static readonly Guid Actor = Guid.NewGuid();
    private static readonly Guid UniversidadId = Guid.NewGuid();

    private static DomainEventNotification<T> N<T>(T evento) where T : DomainEvent
        => new(evento, Actor, "Direccion", "Justificación");

    private BitacoraEntry Entrada()
        => _bitacora.ReceivedCalls().Select(c => c.GetArguments()[0]).OfType<BitacoraEntry>().Single();

    private static string Datos(BitacoraEntry b) => JsonSerializer.Serialize(b.Datos);

    [Fact]
    public async Task UniversidadAliadaRegistrada_ConVigenciaYCarreras()
    {
        await new UniversidadAliadaRegistradaBitacoraHandler(_bitacora).Handle(N(new UniversidadAliadaRegistrada(
            UniversidadId, "UCAB", Guid.NewGuid(), new DateOnly(2026, 1, 1), new DateOnly(2028, 12, 31),
            [new CarreraRegistrada(Guid.NewGuid(), "Derecho")], Ahora)), CancellationToken.None);

        var e = Entrada();
        e.Evento.Should().Be(nameof(UniversidadAliadaRegistrada));
        e.AgregadoId.Should().Be(UniversidadId);
        e.ActorId.Should().Be(Actor);
        Datos(e).Should().Contain("Derecho").And.Contain("2028-12-31").And.NotContain("@");
    }

    [Fact]
    public async Task ConvenioRenovado_ConElAnterior()
    {
        var anterior = Guid.NewGuid();
        await new ConvenioRenovadoBitacoraHandler(_bitacora).Handle(N(new ConvenioRenovado(
            UniversidadId, Guid.NewGuid(), anterior, new DateOnly(2027, 1, 1), new DateOnly(2029, 12, 31), Ahora)), CancellationToken.None);

        Datos(Entrada()).Should().Contain(anterior.ToString());
    }

    [Fact]
    public async Task ConvenioVencido_ActorSistemaYProgramas()
    {
        var programa = Guid.NewGuid();
        await new ConvenioVencidoBitacoraHandler(_bitacora).Handle(
            new DomainEventNotification<ConvenioVencido>(new ConvenioVencido(UniversidadId, Guid.NewGuid(), new DateOnly(2026, 12, 31), [programa], Ahora),
                Guid.Empty, "Sistema", "Vencimiento automático del convenio."), CancellationToken.None);

        var e = Entrada();
        e.ActorRol.Should().Be("Sistema");
        Datos(e).Should().Contain(programa.ToString());
    }

    [Fact]
    public async Task Carrera_AltaYRetiro_RegistraAmbosEventos()
    {
        var carrera = Guid.NewGuid();
        await new CarreraDelConvenioAgregadaBitacoraHandler(_bitacora).Handle(N(new CarreraDelConvenioAgregada(UniversidadId, carrera, "Civil", Ahora)), CancellationToken.None);
        await new CarreraDelConvenioRetiradaBitacoraHandler(_bitacora).Handle(N(new CarreraDelConvenioRetirada(UniversidadId, carrera, "Civil", Ahora)), CancellationToken.None);

        _bitacora.ReceivedCalls().Select(c => c.GetArguments()[0]).OfType<BitacoraEntry>().Select(b => b.Evento)
            .Should().Equal(nameof(CarreraDelConvenioAgregada), nameof(CarreraDelConvenioRetirada));
    }

    [Fact]
    public async Task DatosBancariosCambiados_SoloCuentaEnmascarada()
    {
        await new DatosBancariosDeLaUniversidadCambiadosBitacoraHandler(_bitacora).Handle(
            N(new DatosBancariosDeLaUniversidadCambiados(UniversidadId, "Banesco", "****9876", Ahora)), CancellationToken.None);

        Datos(Entrada()).Should().Contain("****9876").And.Contain("Banesco");
    }
}
