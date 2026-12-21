using Ascenso.Programas.Application.Abstractions;
using Ascenso.Programas.Application.Autorizacion;
using Ascenso.Programas.Application.Events;
using Ascenso.Programas.Application.Programas.Abstractions;
using Ascenso.Programas.Application.Programas.Presupuesto;
using Ascenso.Programas.Domain.Programas;
using Ascenso.Programas.Domain.Programas.Events;
using Ascenso.Programas.Domain.Programas.Reservas;
using Ascenso.Programas.Domain.Shared;
using FluentValidation;
using MediatR;

namespace Ascenso.Programas.Application.Programas.Reservas;

// ── Reservar (HU-33 pasos 1–6, FA-1, FA-2, FA-3) ───────────────────────────────

/// <summary>
/// HU-33: lo pide la operación que compromete (HU-34 o la renovación del Área 5). No es <see cref="IOperacionDelPrograma"/>:
/// el alcance cargaría el programa antes del bloqueo y EF devolvería esa instancia ya rastreada (design decisión 4).
/// </summary>
[RequiereTipoDeUsuario(TiposDeUsuario.Integracion)]
public sealed record ReservarPresupuestoCommand(
    Guid ProgramaId,
    OrigenDeReserva Origen,
    Guid OrigenId,
    Guid PeriodoAcademicoId,
    decimal Monto,
    Guid OperacionId, Guid? BecaDeRenovacionId = null) : IRequest<Result<ResultadoDeReserva>>, ICommand;

public sealed class ReservarPresupuestoHandler : IRequestHandler<ReservarPresupuestoCommand, Result<ResultadoDeReserva>>
{
    private readonly IProgramaRepository _programas;
    private readonly IUsuarioActual _actual;
    private readonly IReloj _reloj;
    private readonly IPublisher _publisher;

    public ReservarPresupuestoHandler(IProgramaRepository programas, IUsuarioActual actual, IReloj reloj, IPublisher publisher)
    {
        _programas = programas;
        _actual = actual;
        _reloj = reloj;
        _publisher = publisher;
    }

    public async Task<Result<ResultadoDeReserva>> Handle(ReservarPresupuestoCommand cmd, CancellationToken ct)
    {
        // Paso 2: bloquea el programa; la segunda reserva simultánea espera y recalcula (FA-3).
        var programa = await _programas.ObtenerParaReservarAsync(cmd.ProgramaId, ct);
        if (programa is null) return Result.Failure<ResultadoDeReserva>(ProgramaErrors.NoEncontrado);

        var resultado = programa.Reservar(
            new SolicitudDeReserva(cmd.Origen, cmd.OrigenId, cmd.PeriodoAcademicoId, cmd.Monto, cmd.OperacionId,
                cmd.BecaDeRenovacionId), _reloj.Ahora);
        if (resultado.EsFallo) return resultado;

        // Aceptada o rechazada, el evento se confirma (bitácora y outbox; design decisión 2).
        await PublicadorDeEventosDeDominio.PublicarAsync(_publisher, _actual, programa,
            $"Reserva de presupuesto pedida por {cmd.Origen} {cmd.OrigenId} (HU-33).", ct);
        return resultado;
    }
}

public sealed class ReservarPresupuestoValidator : AbstractValidator<ReservarPresupuestoCommand>
{
    public ReservarPresupuestoValidator()
    {
        RuleFor(c => c.ProgramaId).NotEmpty().WithMessage("El programa es obligatorio.");
        RuleFor(c => c.OrigenId).NotEmpty().WithMessage("La oferta o renovación que pide la reserva es obligatoria.");
        RuleFor(c => c.PeriodoAcademicoId).NotEmpty().WithMessage("El periodo académico es obligatorio.");
        RuleFor(c => c.Monto).GreaterThan(0).WithMessage("El monto a reservar debe ser mayor que cero.");
        RuleFor(c => c.OperacionId).NotEmpty().WithMessage("El identificador de la operación es obligatorio (idempotencia).");
    }
}

// ── Liberar (HU-33 FA-4, CA-33.5) ──────────────────────────────────────────────

public sealed record ReservaLiberadaDto(decimal MontoLiberado, decimal Disponible, int CupoDisponible);

[RequiereTipoDeUsuario(TiposDeUsuario.Integracion)]
public sealed record LiberarReservaCommand(Guid ProgramaId, Guid OrigenId, Guid OperacionId, bool RepetirMontoConfirmado = false)
    : IRequest<Result<ReservaLiberadaDto>>, ICommand;

public sealed class LiberarReservaHandler : IRequestHandler<LiberarReservaCommand, Result<ReservaLiberadaDto>>
{
    private readonly IProgramaRepository _programas;
    private readonly IUsuarioActual _actual;
    private readonly IReloj _reloj;
    private readonly IPublisher _publisher;

    public LiberarReservaHandler(IProgramaRepository programas, IUsuarioActual actual, IReloj reloj, IPublisher publisher)
    {
        _programas = programas;
        _actual = actual;
        _reloj = reloj;
        _publisher = publisher;
    }

    public async Task<Result<ReservaLiberadaDto>> Handle(LiberarReservaCommand cmd, CancellationToken ct)
    {
        var programa = await _programas.ObtenerParaReservarAsync(cmd.ProgramaId, ct);
        if (programa is null) return Result.Failure<ReservaLiberadaDto>(ProgramaErrors.NoEncontrado);

        var liberado = programa.Liberar(cmd.OrigenId, cmd.OperacionId, _reloj.Ahora, cmd.RepetirMontoConfirmado);
        if (liberado.EsFallo) return Result.Failure<ReservaLiberadaDto>(liberado.Error);

        await PublicadorDeEventosDeDominio.PublicarAsync(_publisher, _actual, programa,
            $"Liberación de la reserva de {cmd.OrigenId} (HU-33 FA-4).", ct);
        return Result.Success(new ReservaLiberadaDto(liberado.Valor, programa.Disponible.Valor, programa.CupoDisponible));
    }
}

public sealed class LiberarReservaValidator : AbstractValidator<LiberarReservaCommand>
{
    public LiberarReservaValidator()
    {
        RuleFor(c => c.ProgramaId).NotEmpty().WithMessage("El programa es obligatorio.");
        RuleFor(c => c.OrigenId).NotEmpty().WithMessage("La oferta, beca o renovación es obligatoria.");
        RuleFor(c => c.OperacionId).NotEmpty().WithMessage("El identificador de la operación es obligatorio (idempotencia).");
    }
}

[RequiereTipoDeUsuario(TiposDeUsuario.Integracion)]
public sealed record VincularReservaABecaCommand(Guid ProgramaId, Guid ReservaId, Guid OfertaId, Guid BecaId)
    : IRequest<Result>, ICommand;

public sealed class VincularReservaABecaHandler(IProgramaRepository programas, IVistaDePresupuesto vista, IReloj reloj,
    IBitacora bitacora, IUsuarioActual usuario)
    : IRequestHandler<VincularReservaABecaCommand, Result>
{
    public async Task<Result> Handle(VincularReservaABecaCommand cmd, CancellationToken ct)
    {
        var programa = await programas.ObtenerParaReservarAsync(cmd.ProgramaId, ct);
        if (programa is null) return Result.Failure(ProgramaErrors.NoEncontrado);
        var version = programa.VersionDeRevision;
        var resultado = programa.VincularReservaABeca(cmd.ReservaId, cmd.OfertaId, cmd.BecaId);
        if (resultado.EsExito && programa.VersionDeRevision != version)
        {
            var ahora = reloj.Ahora;
            await vista.ProyectarAsync(cmd.ProgramaId, ahora, ct);
            await bitacora.RegistrarAsync(new BitacoraEntry("ReservaVinculadaABeca", usuario.UsuarioId, usuario.Rol, ahora,
                cmd.ProgramaId, "Vinculación de la reserva de la oferta aceptada.", new { cmd.ReservaId, cmd.OfertaId, cmd.BecaId }), ct);
        }
        return resultado;
    }
}

// ── Consulta (cifras y reservas del programa) ──────────────────────────────────

public sealed record ReservaDto(
    Guid Id,
    string Origen,
    Guid OrigenId,
    Guid PeriodoAcademicoId,
    decimal MontoReservado,
    decimal MontoDesembolsado,
    bool OcupaCupo,
    string Estado,
    DateTimeOffset ReservadaEn,
    DateTimeOffset? LiberadaEn);

public sealed record ResultadoDeOperacionDeReservaDto(Guid ReservaId, Guid OrigenId, string Origen,
    string Estado, Guid PeriodoAcademicoId, decimal Monto, Guid? OfertaOriginalId);

[RequiereTipoDeUsuario(TiposDeUsuario.Integracion)]
public sealed record ConsultarOperacionDeReserva(Guid ProgramaId, Guid OperacionId)
    : IRequest<Result<ResultadoDeOperacionDeReservaDto>>;

public sealed class ConsultarOperacionDeReservaHandler(IProgramaRepository programas)
    : IRequestHandler<ConsultarOperacionDeReserva, Result<ResultadoDeOperacionDeReservaDto>>
{
    public async Task<Result<ResultadoDeOperacionDeReservaDto>> Handle(ConsultarOperacionDeReserva consulta, CancellationToken ct)
    {
        var programa = await programas.ObtenerPorIdAsync(consulta.ProgramaId, ct);
        var reserva = programa?.Reservas.SingleOrDefault(r => r.OperacionId == consulta.OperacionId);
        if (reserva is null) return Result.Failure<ResultadoDeOperacionDeReservaDto>(ReservaErrors.NoEncontrada);
        return Result.Success(new ResultadoDeOperacionDeReservaDto(reserva.Id, reserva.OrigenId, reserva.Origen.ToString(),
            reserva.Estado.ToString(), reserva.PeriodoAcademicoId, reserva.MontoReservado.Valor, reserva.OfertaOriginalId));
    }
}

public sealed record ReservasDelProgramaDto(
    Guid ProgramaId,
    decimal PresupuestoTotal,
    decimal Comprometido,
    decimal Desembolsado,
    decimal Disponible,
    int Cupo,
    int CupoDisponible,
    IReadOnlyList<ReservaDto> Reservas);

[RequiereTipoDeUsuario(TiposDeUsuario.Direccion, TiposDeUsuario.AdministradorFinanciero, TiposDeUsuario.Coordinador)]
[RequierePermiso(PermisosDeProgramas.VerConsolidadoInstitucional, PermisosDeProgramas.EmitirOfertas,
    PermisosDeProgramas.RegistrarDonantesYAportes)]
public sealed record ReservasDelProgramaQuery(Guid ProgramaId) : IRequest<Result<ReservasDelProgramaDto>>, IOperacionDelPrograma;

public sealed class ReservasDelProgramaHandler : IRequestHandler<ReservasDelProgramaQuery, Result<ReservasDelProgramaDto>>
{
    private readonly IProgramaRepository _programas;

    public ReservasDelProgramaHandler(IProgramaRepository programas) => _programas = programas;

    public async Task<Result<ReservasDelProgramaDto>> Handle(ReservasDelProgramaQuery query, CancellationToken ct)
    {
        var p = await _programas.ObtenerPorIdAsync(query.ProgramaId, ct);
        if (p is null) return Result.Failure<ReservasDelProgramaDto>(ProgramaErrors.NoEncontrado);

        return Result.Success(new ReservasDelProgramaDto(p.Id, p.PresupuestoTotal.Valor, p.Comprometido.Valor, p.Desembolsado.Valor,
            p.Disponible.Valor, p.Cupo.Valor, p.CupoDisponible,
            p.Reservas.OrderBy(r => r.ReservadaEn)
                .Select(r => new ReservaDto(r.Id, r.Origen.ToString(), r.OrigenId, r.PeriodoAcademicoId, r.MontoReservado.Valor,
                    r.MontoDesembolsado.Valor, r.OcupaCupo, r.Estado.ToString(), r.ReservadaEn, r.LiberadaEn))
                .ToList()));
    }
}

// ── Bitácora (RN-03): programa, monto y operación de origen ────────────────────

public sealed class PresupuestoReservadoBitacoraHandler(IBitacora bitacora) : INotificationHandler<DomainEventNotification<PresupuestoReservado>>
{
    public Task Handle(DomainEventNotification<PresupuestoReservado> n, CancellationToken ct)
    {
        var e = n.DomainEvent;
        return bitacora.RegistrarAsync(new BitacoraEntry(nameof(PresupuestoReservado), n.ActorId, n.ActorRol, e.OcurridoEn, e.ProgramaId,
            n.Justificacion, new { e.ReservaId, e.Origen, e.OrigenId, e.PeriodoAcademicoId, e.Monto, e.Disponible, e.CupoDisponible }), ct);
    }
}

public sealed class ReservaDePresupuestoRechazadaBitacoraHandler(IBitacora bitacora)
    : INotificationHandler<DomainEventNotification<ReservaDePresupuestoRechazada>>
{
    public Task Handle(DomainEventNotification<ReservaDePresupuestoRechazada> n, CancellationToken ct)
    {
        var e = n.DomainEvent;
        return bitacora.RegistrarAsync(new BitacoraEntry(nameof(ReservaDePresupuestoRechazada), n.ActorId, n.ActorRol, e.OcurridoEn, e.ProgramaId,
            n.Justificacion, new { e.Origen, e.OrigenId, e.MontoSolicitado, e.Disponible, e.CupoDisponible, e.Motivo }), ct);
    }
}

public sealed class PresupuestoLiberadoBitacoraHandler(IBitacora bitacora) : INotificationHandler<DomainEventNotification<PresupuestoLiberado>>
{
    public Task Handle(DomainEventNotification<PresupuestoLiberado> n, CancellationToken ct)
    {
        var e = n.DomainEvent;
        return bitacora.RegistrarAsync(new BitacoraEntry(nameof(PresupuestoLiberado), n.ActorId, n.ActorRol, e.OcurridoEn, e.ProgramaId,
            n.Justificacion, new { e.ReservaId, e.Origen, e.OrigenId, e.Monto, e.Disponible }), ct);
    }
}
