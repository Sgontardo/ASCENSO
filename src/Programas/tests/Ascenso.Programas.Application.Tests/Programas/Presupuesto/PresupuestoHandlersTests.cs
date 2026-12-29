using Ascenso.Programas.Application.Autorizacion;
using Ascenso.Programas.Application.Programas.Presupuesto;
using Ascenso.Programas.Domain.Programas.Events;
using Ascenso.Programas.Domain.Programas.Reservas;

namespace Ascenso.Programas.Application.Tests.Programas.Presupuesto;

/// <summary>HU-32 tareas 3.1: lista por rol, detalle, proyector y autorización (CA-32.4, CA-32.5, FA-1, FA-2, FA-3).</summary>
public class PresupuestoHandlersTests
{
    private static readonly DateTimeOffset Ahora = new(2026, 11, 28, 15, 0, 0, TimeSpan.Zero);
    private readonly IVistaDePresupuesto _vista = Substitute.For<IVistaDePresupuesto>();
    private readonly IUsuarioActual _actual = Substitute.For<IUsuarioActual>();
    private readonly IBandejaDeSalida _bandeja = Substitute.For<IBandejaDeSalida>();
    private readonly Guid _coordinador = Guid.NewGuid();

    private static PresupuestoDeProgramaDto Fila(Guid? id = null, decimal disponible = 1_000m) => new(
        id ?? Guid.NewGuid(), "Beca Excelencia", Guid.NewGuid(), "Vigente", 5_000m, 1_000m, 2_000m, 1_000m - (5_000m - 4_000m - disponible),
        4_000m - 0m, 0m, disponible, 10, 3, Ahora);

    private static ProgramaDeBeca Programa(decimal presupuesto = 5_000m)
    {
        var p = ProgramaDeBeca.Registrar(NombrePrograma.Crear("Beca Excelencia").Valor, null, Guid.NewGuid(), Cobertura.Total(),
            Cupo.Crear(3).Valor, DuracionEnPeriodos.Crear(4).Valor, false, true, Guid.NewGuid(),
            [new NuevoAporte(Guid.NewGuid(), Dinero.Crear(presupuesto).Valor)], Ahora).Valor;
        typeof(ProgramaDeBeca).GetProperty(nameof(ProgramaDeBeca.Estado))!.SetValue(p, EstadoPrograma.Vigente);
        return p;
    }

    [Theory]
    [InlineData(TiposDeUsuario.Direccion)]
    [InlineData(TiposDeUsuario.AdministradorFinanciero)]
    public async Task DireccionYFinanzas_VenTodos(string rol)
    {
        _actual.Rol.Returns(rol);
        _vista.ListarAsync(null, Arg.Any<CancellationToken>()).Returns([Fila(), Fila()]);

        var r = await new PresupuestoDeProgramasHandler(_vista, _actual).Handle(new PresupuestoDeProgramasQuery(), CancellationToken.None);

        r.Valor.Should().HaveCount(2);
    }

    [Fact]
    public async Task CA325_Coordinador_SoloLosSuyos_FA1_ListaVacia()
    {
        _actual.Rol.Returns(TiposDeUsuario.Coordinador);
        _actual.UsuarioId.Returns(_coordinador);
        _vista.ListarAsync(_coordinador, Arg.Any<CancellationToken>()).Returns([]);

        var r = await new PresupuestoDeProgramasHandler(_vista, _actual).Handle(new PresupuestoDeProgramasQuery(), CancellationToken.None);

        r.Valor.Should().BeEmpty();
        await _vista.Received(1).ListarAsync(_coordinador, Arg.Any<CancellationToken>());
        await _vista.DidNotReceive().ListarAsync(null, Arg.Any<CancellationToken>());
    }

    [Fact]
    public void FA2_DisponibleEnCero_SinPresupuestoDisponible()
    {
        Fila(disponible: 0m).SinPresupuestoDisponible.Should().BeTrue();
        Fila(disponible: 1m).SinPresupuestoDisponible.Should().BeFalse();
    }

    [Fact]
    public async Task Detalle_ConAportesPorDonante_OInexistente()
    {
        var id = Guid.NewGuid();
        _vista.ObtenerAsync(id, Arg.Any<CancellationToken>()).Returns(Fila(id));
        _vista.AportesPorDonanteAsync(id, Arg.Any<CancellationToken>()).Returns([new AporteDeDonanteDto(Guid.NewGuid(), "Fundación Polar", 3_000m)]);

        var r = await new DetalleDelPresupuestoHandler(_vista).Handle(new DetalleDelPresupuestoQuery(id), CancellationToken.None);

        r.Valor.Cifras.ProgramaId.Should().Be(id);
        r.Valor.AportesPorDonante.Single().Neto.Should().Be(3_000m);
        (await new DetalleDelPresupuestoHandler(_vista).Handle(new DetalleDelPresupuestoQuery(Guid.NewGuid()), CancellationToken.None))
            .Error.Should().Be(ProgramaErrors.NoEncontrado);
    }

    [Fact]
    public void Fila_DesdeElAgregado_ConDesglose()
    {
        var p = Programa(5_000m);
        p.Reservar(new SolicitudDeReserva(OrigenDeReserva.Oferta, Guid.NewGuid(), Guid.NewGuid(), 1_200m, Guid.NewGuid()), Ahora);
        p.Reservar(new SolicitudDeReserva(OrigenDeReserva.Renovacion, Guid.NewGuid(), Guid.NewGuid(), 800m, Guid.NewGuid()), Ahora);

        var f = PresupuestoDeProgramaDto.Desde(p, Ahora);

        (f.PresupuestoTotal, f.OfertasEmitidas, f.BecasSinDesembolsar, f.RenovacionesPendientes).Should().Be((5_000m, 1_200m, 0m, 800m));
        (f.Comprometido, f.Desembolsado, f.Disponible, f.Cupo, f.CupoDisponible).Should().Be((2_000m, 0m, 3_000m, 3, 2));
        (f.Nombre, f.Estado, f.CoordinadorId, f.CalculadoEn).Should().Be(("Beca Excelencia", "Vigente", p.CoordinadorId, Ahora));
    }

    // ── Proyector (CA-32.4) ───────────────────────────────────────────────────

    [Fact]
    public async Task CA324_Proyector_ActualizaLaVistaYPublicaLasCifras()
    {
        var fila = Fila();
        _vista.ProyectarAsync(fila.ProgramaId, Ahora, Arg.Any<CancellationToken>()).Returns(fila);
        var actor = Guid.NewGuid();

        await new ProyectorDelPresupuesto(_vista, _bandeja).Handle(new DomainEventNotification<PresupuestoReservado>(
            new PresupuestoReservado(fila.ProgramaId, Guid.NewGuid(), "Oferta", Guid.NewGuid(), Guid.NewGuid(), 1_000m, fila.Disponible, 3, Ahora),
            actor, "Integracion", "Reserva"), CancellationToken.None);

        await _bandeja.Received(1).AgregarAsync(Arg.Is<DomainEvent>(e => e is PresupuestoDelProgramaActualizado
            && ((PresupuestoDelProgramaActualizado)e).Disponible == fila.Disponible
            && ((PresupuestoDelProgramaActualizado)e).ProgramaId == fila.ProgramaId), actor, "Integracion", Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Proyector_ProgramaInexistente_NoPublica()
    {
        await new ProyectorDelPresupuesto(_vista, _bandeja).Handle(new DomainEventNotification<AporteRegistrado>(
            new AporteRegistrado(Guid.NewGuid(), Guid.NewGuid(), Guid.NewGuid(), Guid.NewGuid(), 1m, 1m, Ahora), Guid.NewGuid(), "Direccion", "x"), CancellationToken.None);

        await _bandeja.DidNotReceiveWithAnyArgs().AgregarAsync(default!, default, default!, default);
    }

    [Fact]
    public async Task Proyector_AtiendeTodosLosEventosQueCambianCifras()
    {
        var id = Guid.NewGuid();
        var proyector = new ProyectorDelPresupuesto(_vista, _bandeja);

        await proyector.Handle(new DomainEventNotification<ProgramaDeBecaRegistrado>(new ProgramaDeBecaRegistrado(id, Guid.NewGuid(), Ahora), Guid.NewGuid(), "Direccion", "x"), default);
        await proyector.Handle(new DomainEventNotification<ProgramaDeBecaModificado>(new ProgramaDeBecaModificado(id, "a", "b", Ahora), Guid.NewGuid(), "Direccion", "x"), default);
        await proyector.Handle(new DomainEventNotification<CoordinadorDeProgramaAsignado>(new CoordinadorDeProgramaAsignado(id, Guid.NewGuid(), Guid.NewGuid(), Ahora), Guid.NewGuid(), "Direccion", "x"), default);
        await proyector.Handle(new DomainEventNotification<ProgramaDeBecaAprobado>(new ProgramaDeBecaAprobado(id, Guid.NewGuid(), Guid.NewGuid(), 1, "ok", Ahora), Guid.NewGuid(), "Direccion", "x"), default);
        await proyector.Handle(new DomainEventNotification<AporteAjustado>(new AporteAjustado(id, Guid.NewGuid(), Guid.NewGuid(), -1m, "j", 1m, Ahora), Guid.NewGuid(), "Direccion", "x"), default);
        await proyector.Handle(new DomainEventNotification<PresupuestoLiberado>(new PresupuestoLiberado(id, Guid.NewGuid(), "Oferta", Guid.NewGuid(), 1m, 1m, Ahora), Guid.NewGuid(), "Integracion", "x"), default);

        await _vista.Received(6).ProyectarAsync(id, Ahora, Arg.Any<CancellationToken>());
    }

    [Fact]
    public void ConsultarPresupuesto_SegunRol_AplicaPermisosDeLectura()
    {
        var lista = (RequiereTipoDeUsuarioAttribute)Attribute.GetCustomAttribute(typeof(PresupuestoDeProgramasQuery), typeof(RequiereTipoDeUsuarioAttribute))!;
        lista.Permite(TiposDeUsuario.AdministradorFinanciero).Should().BeTrue();
        lista.Permite(TiposDeUsuario.Coordinador).Should().BeTrue();
        lista.Permite(TiposDeUsuario.Integracion).Should().BeTrue();
        lista.Requiere2FA.Should().BeTrue();
        typeof(IOperacionDelPrograma).IsAssignableFrom(typeof(DetalleDelPresupuestoQuery)).Should().BeTrue();
    }
}
