using Ascenso.Desembolsos.Application.Abstracciones;
using Ascenso.Desembolsos.Domain.Calendario;
using Ascenso.Desembolsos.Domain.Comun;
using NSubstitute;

namespace Ascenso.Desembolsos.Application.Tests.Desembolsos;

/// <summary>Colaboradores simulados y datos base para las pruebas de HU-43 (Aplicación).</summary>
internal sealed class EscenarioDeConfirmacion
{
    public static readonly DateTimeOffset Ahora = new(2026, 2, 20, 15, 0, 0, TimeSpan.Zero);
    public static readonly DateOnly FechaDePago = new(2026, 2, 19);
    public static readonly BecaId Beca = BecaId.Nuevo();
    public static readonly BecarioId Becario = BecarioId.Nuevo();
    public static readonly UniversidadId Universidad = UniversidadId.Nuevo();

    public IUsuarioActual Usuario { get; } = Substitute.For<IUsuarioActual>();
    public ICalendarioPorDesembolsoRepository PorDesembolso { get; } = Substitute.For<ICalendarioPorDesembolsoRepository>();
    public ICalendarioDesembolsosRepository Calendarios { get; } = Substitute.For<ICalendarioDesembolsosRepository>();
    public IServicioOtp Otp { get; } = Substitute.For<IServicioOtp>();
    public IRegistroDeSeguridad Registro { get; } = Substitute.For<IRegistroDeSeguridad>();
    public IConsultaEstadoBeca Becas { get; } = Substitute.For<IConsultaEstadoBeca>();
    public IDatosDePagoRepository DatosDePago { get; } = Substitute.For<IDatosDePagoRepository>();
    public IDatosDePagoDelConvenioPort Convenios { get; } = Substitute.For<IDatosDePagoDelConvenioPort>();
    public IReloj Reloj { get; } = Substitute.For<IReloj>();

    public UsuarioId Administrador { get; } = UsuarioId.Nuevo();
    public CalendarioDeDesembolsos Calendario { get; private set; } = null!;
    public DesembolsoId DesembolsoId { get; private set; }

    public EscenarioDeConfirmacion()
    {
        Usuario.UsuarioId.Returns(Administrador);
        Usuario.Rol.Returns(RolesDeAscenso.AdministradorFinanciero);
        Usuario.TieneRol(RolesDeAscenso.AdministradorFinanciero).Returns(true);
        Usuario.Tiene2FA.Returns(true);
        Reloj.Ahora.Returns(Ahora);

        Otp.EmitirAsync(Arg.Any<Guid>(), Arg.Any<string>(), Arg.Any<string>(), Arg.Any<CancellationToken>())
            .Returns(Task.FromResult(Result.Exito(new EmisionDeOtp(Ahora.AddMinutes(5)))));

        UsarProgramado(300m);
    }

    public static Dinero Usd(decimal monto) => Dinero.Crear(monto, "USD").Valor;

    /// <summary>Calendario de la beca con un único desembolso al Becario en el estado indicado.</summary>
    public void UsarProgramado(decimal monto, EstadoDesembolso estado = EstadoDesembolso.Programado, Destinatario? destino = null)
    {
        var desembolso = Desembolso.Reconstituir(
            DesembolsoId.Nuevo(), Usd(monto), new DateOnly(2026, 3, 1),
            destino ?? Destinatario.ParaBecario(Becario), estado, null);

        Calendario = CalendarioDeDesembolsos.Reconstituir(
            CalendarioId.Nuevo(), Beca, Becario, PeriodoAcademico.Crear("2026-1").Valor,
            ModalidadDePago.Mensual, Usd(1200m), new[] { desembolso });
        DesembolsoId = desembolso.Id;

        PorDesembolso.ObtenerPorDesembolsoAsync(Arg.Any<DesembolsoId>(), Arg.Any<CancellationToken>())
            .Returns(Task.FromResult<CalendarioDeDesembolsos?>(Calendario));
        PorDesembolso.ObtenerPorDesembolsoConBloqueoAsync(Arg.Any<DesembolsoId>(), Arg.Any<CancellationToken>())
            .Returns(Task.FromResult<CalendarioDeDesembolsos?>(Calendario));
    }

    public void SinCalendario()
    {
        PorDesembolso.ObtenerPorDesembolsoAsync(Arg.Any<DesembolsoId>(), Arg.Any<CancellationToken>())
            .Returns(Task.FromResult<CalendarioDeDesembolsos?>(null));
        PorDesembolso.ObtenerPorDesembolsoConBloqueoAsync(Arg.Any<DesembolsoId>(), Arg.Any<CancellationToken>())
            .Returns(Task.FromResult<CalendarioDeDesembolsos?>(null));
    }

    public void ComoUsuarioSinPermiso(bool tiene2Fa = true, bool esFinanzas = false)
    {
        Usuario.TieneRol(RolesDeAscenso.AdministradorFinanciero).Returns(esFinanzas);
        Usuario.Tiene2FA.Returns(tiene2Fa);
    }

    public DatosDelPago Pago(
        decimal monto = 300m, string referencia = "REF-0001", DateOnly? fecha = null, Destinatario? destinatario = null) =>
        DatosDelPago.Crear(
            fecha ?? FechaDePago, Usd(monto), "Transferencia", referencia,
            destinatario ?? Destinatario.ParaBecario(Becario)).Valor;
}