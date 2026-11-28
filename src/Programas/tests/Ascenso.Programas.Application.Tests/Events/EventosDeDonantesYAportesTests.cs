using System.Text.Json;
using Ascenso.Programas.Application.Autorizacion;
using Ascenso.Programas.Application.Donantes;
using Ascenso.Programas.Application.Programas.Aportes;
using Ascenso.Programas.Domain.Donantes;
using Ascenso.Programas.Domain.Donantes.Events;
using Ascenso.Programas.Domain.Programas.Events;
using MediatR;

namespace Ascenso.Programas.Application.Tests.Events;

/// <summary>
/// HU-29 tareas 3.4, 3.5 y 3.7: bitácora de los cinco eventos sin datos personales, autorización
/// (CA-29.6, RN-12) e identificación duplicada bajo concurrencia.
/// </summary>
public class EventosDeDonantesYAportesTests
{
    private readonly IBitacora _bitacora = Substitute.For<IBitacora>();
    private static readonly DateTimeOffset Ahora = new(2026, 11, 22, 12, 0, 0, TimeSpan.Zero);
    private static readonly Guid Actor = Guid.NewGuid();
    private static readonly Guid DonanteId = Guid.NewGuid();
    private static readonly Guid ProgramaId = Guid.NewGuid();

    private static DomainEventNotification<T> N<T>(T evento, string justificacion = "Justificación") where T : DomainEvent
        => new(evento, Actor, "AdministradorFinanciero", justificacion);

    private static ContactoDelDonante Contacto(string correo) => ContactoDelDonante.Crear("Ana Pérez", correo, "0212-5551234").Valor;

    private static string Datos(BitacoraEntry b) => JsonSerializer.Serialize(b.Datos);

    private BitacoraEntry? Entrada()
        => _bitacora.ReceivedCalls().Select(c => c.GetArguments()[0]).OfType<BitacoraEntry>().SingleOrDefault();

    // ── Bitácora (RN-03) sin datos personales ─────────────────────────────────

    [Fact]
    public async Task DonanteRegistrado_IdYTipo_SinIdentificacionNiContacto()
    {
        await new DonanteRegistradoBitacoraHandler(_bitacora).Handle(N(new DonanteRegistrado(DonanteId, TipoDeDonante.Empresa, Ahora)), CancellationToken.None);

        var e = Entrada()!;
        e.Evento.Should().Be(nameof(DonanteRegistrado));
        e.AgregadoId.Should().Be(DonanteId);
        e.ActorId.Should().Be(Actor);
        e.FechaHora.Should().Be(Ahora);
        Datos(e).Should().Contain("Empresa").And.NotContain("@").And.NotContain("J-");
    }

    [Fact]
    public async Task DonanteActualizado_SoloLosCamposQueCambiaron()
    {
        var evento = new DonanteActualizado(DonanteId, Contacto("ana@empresa.com"), Contacto("compras@empresa.com"), Ahora);

        await new DonanteActualizadoBitacoraHandler(_bitacora).Handle(N(evento), CancellationToken.None);

        var e = Entrada()!;
        e.Evento.Should().Be(nameof(DonanteActualizado));
        Datos(e).Should().Contain("Correo").And.NotContain("@").And.NotContain("0212");
    }

    [Fact]
    public async Task DonanteDesactivado_Registra()
    {
        await new DonanteDesactivadoBitacoraHandler(_bitacora).Handle(N(new DonanteDesactivado(DonanteId, Ahora)), CancellationToken.None);

        Entrada()!.Evento.Should().Be(nameof(DonanteDesactivado));
    }

    [Fact]
    public async Task AporteRegistrado_ConDonantePeriodoMontoYTotal()
    {
        var periodo = Guid.NewGuid();
        await new AporteRegistradoBitacoraHandler(_bitacora).Handle(
            N(new AporteRegistrado(ProgramaId, Guid.NewGuid(), DonanteId, periodo, 10_000m, 60_000m, Ahora)), CancellationToken.None);

        var e = Entrada()!;
        e.Evento.Should().Be(nameof(AporteRegistrado));
        e.AgregadoId.Should().Be(ProgramaId);
        Datos(e).Should().Contain(DonanteId.ToString()).And.Contain(periodo.ToString()).And.Contain("10000").And.Contain("60000");
    }

    [Fact]
    public async Task AporteAjustado_LaJustificacionEsLaDelAjuste()
    {
        await new AporteAjustadoBitacoraHandler(_bitacora).Handle(
            N(new AporteAjustado(ProgramaId, Guid.NewGuid(), Guid.NewGuid(), -2_000m, "Error de transcripción", 48_000m, Ahora), "otra"),
            CancellationToken.None);

        var e = Entrada()!;
        e.Evento.Should().Be(nameof(AporteAjustado));
        e.Justificacion.Should().Be("Error de transcripción");
        Datos(e).Should().Contain("-2000");
    }

    // ── Autorización (CA-29.6, RN-12) ─────────────────────────────────────────

    public static TheoryData<object> Requests => new()
    {
        new RegistrarDonanteCommand("Empresa", TipoDeDonante.Empresa, "J-12345678-9", new ContactoDto("Ana", "a@b.com", "02125551234")),
        new ActualizarContactoDelDonanteCommand(Guid.NewGuid(), new ContactoDto("Ana", "a@b.com", "02125551234")),
        new DesactivarDonanteCommand(Guid.NewGuid()),
        new BuscarDonantesQuery(null),
        new ObtenerDonanteQuery(Guid.NewGuid()),
        new RegistrarAporteCommand(Guid.NewGuid(), Guid.NewGuid(), Guid.NewGuid(), 1m, Ahora, "R"),
        new RegistrarAjusteDeAporteCommand(Guid.NewGuid(), Guid.NewGuid(), -1m, "Corrección"),
        new ObtenerAportesQuery(Guid.NewGuid(), null, null)
    };

    private static RequiereTipoDeUsuarioAttribute Requisito(object request)
        => (RequiereTipoDeUsuarioAttribute)Attribute.GetCustomAttribute(request.GetType(), typeof(RequiereTipoDeUsuarioAttribute), true)!;

    [Theory]
    [MemberData(nameof(Requests))]
    public void CA296_SoloFinanzasODireccionCon2FA(object request)
    {
        var requisito = Requisito(request);

        requisito.Permite(TiposDeUsuario.AdministradorFinanciero).Should().BeTrue();
        requisito.Permite(TiposDeUsuario.Direccion).Should().BeTrue();
        requisito.Permite(TiposDeUsuario.Coordinador).Should().BeFalse();
        requisito.Requiere2FA.Should().BeTrue();
    }

    [Fact]
    public async Task CA296_CoordinadorRegistraAporte_AccesoDenegado()
    {
        var coordinador = Substitute.For<IUsuarioActual>();
        coordinador.Rol.Returns(TiposDeUsuario.Coordinador);
        coordinador.Tiene2FA.Returns(true);
        var next = Substitute.For<RequestHandlerDelegate<Result<AporteNuevoDto>>>();

        var r = await new AutorizacionBehavior<RegistrarAporteCommand, Result<AporteNuevoDto>>(coordinador)
            .Handle(new RegistrarAporteCommand(Guid.NewGuid(), Guid.NewGuid(), Guid.NewGuid(), 1m, Ahora, "R"), next, CancellationToken.None);

        r.Error.Should().Be(ProgramaErrors.AccesoDenegado);
        await next.DidNotReceive().Invoke();
    }

    [Fact]
    public async Task RN12_FinanzasSin2FA_AccesoDenegado()
    {
        var finanzas = Substitute.For<IUsuarioActual>();
        finanzas.Rol.Returns(TiposDeUsuario.AdministradorFinanciero);
        finanzas.Tiene2FA.Returns(false);
        var next = Substitute.For<RequestHandlerDelegate<Result<DonanteDetalleDto>>>();

        var r = await new AutorizacionBehavior<RegistrarDonanteCommand, Result<DonanteDetalleDto>>(finanzas)
            .Handle(new RegistrarDonanteCommand("Empresa", TipoDeDonante.Empresa, "J-12345678-9", new ContactoDto("Ana", "a@b.com", "02125551234")),
                next, CancellationToken.None);

        r.Error.Should().Be(ProgramaErrors.AccesoDenegado);
    }

    // ── Sin notificaciones (spec: "Bitácora sin notificaciones") ──────────────

    [Fact]
    public void SinNotificaciones_NingunManejadorDeDonantesNiAportesDependeDelNotificador()
    {
        var eventosDeLaHu = new[]
        {
            typeof(DonanteRegistrado), typeof(DonanteActualizado), typeof(DonanteDesactivado),
            typeof(AporteRegistrado), typeof(AporteAjustado)
        };
        var manejadores = typeof(RegistrarDonanteHandler).Assembly.GetTypes()
            .Where(t => t is { IsClass: true, IsAbstract: false })
            .Where(t => t.Namespace is "Ascenso.Programas.Application.Donantes" or "Ascenso.Programas.Application.Programas.Aportes"
                        || t.GetInterfaces().Any(i => i.IsGenericType
                            && i.GetGenericTypeDefinition() == typeof(INotificationHandler<>)
                            && i.GetGenericArguments()[0].IsGenericType
                            && eventosDeLaHu.Contains(i.GetGenericArguments()[0].GetGenericArguments()[0])))
            .ToList();

        manejadores.Should().Contain(typeof(RegistrarAporteHandler)).And.Contain(typeof(AporteAjustadoBitacoraHandler));
        manejadores.SelectMany(t => t.GetConstructors()).SelectMany(c => c.GetParameters())
            .Should().NotContain(p => p.ParameterType == typeof(INotificador));
    }

    // ── Identificación duplicada bajo concurrencia ────────────────────────────

    [Fact]
    public async Task TransaccionBehavior_IdentificacionDuplicadaAlGuardar_RevierteYDevuelveDuplicado()
    {
        var uow = Substitute.For<IUnitOfWork>();
        var tx = Substitute.For<ITransaction>();
        uow.BeginAsync(Arg.Any<CancellationToken>()).Returns(tx);
        uow.SaveChangesAsync(Arg.Any<CancellationToken>())
            .Returns(Task.FromException(new IdentificacionDuplicadaException("Índice único de donantes")));
        var next = Substitute.For<RequestHandlerDelegate<Result<DonanteDetalleDto>>>();
        next.Invoke().Returns(Result.Success<DonanteDetalleDto>(null!));

        var r = await new TransaccionBehavior<RegistrarDonanteCommand, Result<DonanteDetalleDto>>(uow).Handle(
            new RegistrarDonanteCommand("Empresa", TipoDeDonante.Empresa, "J-12345678-9", new ContactoDto("Ana", "a@b.com", "02125551234")),
            next, CancellationToken.None);

        r.Error.Codigo.Should().Be(DonanteErrors.CodigoIdentificacionDuplicada);
        await tx.Received(1).RollbackAsync(Arg.Any<CancellationToken>());
    }
}
