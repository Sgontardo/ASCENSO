using Ascenso.Programas.Application.Abstractions;
using Ascenso.Programas.Application.Autorizacion;
using Ascenso.Programas.Application.Events;
using Ascenso.Programas.Application.Periodos;
using Ascenso.Programas.Domain.Ofertas.Events;
using Ascenso.Programas.Domain.Programas;
using Ascenso.Programas.Domain.Programas.Events;
using Ascenso.Programas.Domain.Programas.Reservas;
using Ascenso.Programas.Domain.Shared;
using MediatR;

namespace Ascenso.Programas.Application.Programas.Presupuesto;

/// <summary>HU-32: fila del modelo de lectura del presupuesto de un programa (CQRS; nunca se decide con ella).</summary>
public sealed record PresupuestoDeProgramaDto(
    Guid ProgramaId,
    string Nombre,
    Guid CoordinadorId,
    string Estado,
    decimal PresupuestoTotal,
    decimal OfertasEmitidas,
    decimal BecasSinDesembolsar,
    decimal RenovacionesPendientes,
    decimal Comprometido,
    decimal Desembolsado,
    decimal Disponible,
    int Cupo,
    int CupoDisponible,
    DateTimeOffset CalculadoEn,
    string? Periodo = null,
    string Moneda = "USD",
    decimal? LiberadoPorRevocacion = null)
{
    /// <summary>FA-2: se resalta el programa "sin presupuesto disponible".</summary>
    public bool SinPresupuestoDisponible => Disponible <= 0;

    /// <summary>Cifras con las fórmulas del agregado (CA-32.1, CA-32.2).</summary>
    public static PresupuestoDeProgramaDto Desde(ProgramaDeBeca p, DateTimeOffset ahora) => new(
        p.Id, p.Nombre.Valor, p.CoordinadorId, p.Estado.ToString(), p.PresupuestoTotal.Valor,
        p.ComprometidoPor(OrigenDeReserva.Oferta).Valor, p.ComprometidoPor(OrigenDeReserva.Beca).Valor,
        p.ComprometidoPor(OrigenDeReserva.Renovacion).Valor, p.Comprometido.Valor, p.Desembolsado.Valor, p.Disponible.Valor,
        p.Cupo.Valor, p.CupoDisponible, ahora);
}

/// <summary>Paso 4: neto aportado por cada donante (aportes más ajustes).</summary>
public sealed record AporteDeDonanteDto(Guid DonanteId, string Nombre, decimal Neto);

public sealed record DetalleDelPresupuestoDto(PresupuestoDeProgramaDto Cifras, IReadOnlyList<AporteDeDonanteDto> AportesPorDonante);

/// <summary>HU-32: puerto del modelo de lectura del presupuesto.</summary>
public interface IVistaDePresupuesto
{
    /// <summary>Recalcula la fila del programa desde el agregado (rastreado o de la base) y la guarda; null si no existe.</summary>
    Task<PresupuestoDeProgramaDto?> ProyectarAsync(Guid programaId, DateTimeOffset ahora, CancellationToken ct = default);

    /// <summary>Todas las filas, o solo las del coordinador indicado (CA-32.5).</summary>
    Task<IReadOnlyList<PresupuestoDeProgramaDto>> ListarAsync(Guid? coordinadorId, CancellationToken ct = default);

    Task<PresupuestoDeProgramaDto?> ObtenerAsync(Guid programaId, CancellationToken ct = default);

    Task<IReadOnlyList<AporteDeDonanteDto>> AportesPorDonanteAsync(Guid programaId, CancellationToken ct = default);

    /// <summary>Detalle filtrado por periodo académico (Área 4 §2); null si el programa no existe.</summary>
    Task<DetalleDelPresupuestoDto?> DetallePorPeriodoAsync(Guid programaId, Guid periodoAcademicoId, string periodo,
        DateTimeOffset ahora, CancellationToken ct = default);
}

// ── Lista (pasos 1–2, CA-32.5, FA-1, FA-2) ─────────────────────────────────────

[RequiereTipoDeUsuario(TiposDeUsuario.Direccion, TiposDeUsuario.AdministradorFinanciero, TiposDeUsuario.Coordinador,
    TiposDeUsuario.Integracion)]
[RequierePermiso(PermisosDeProgramas.RegistrarProgramas, PermisosDeProgramas.AprobarProgramas,
    PermisosDeProgramas.RegistrarDonantesYAportes, PermisosDeProgramas.ConfigurarProgramas,
    PermisosDeProgramas.EmitirOfertas, PermisosDeProgramas.VerConsolidadoInstitucional,
    PermisosDeProgramas.ConsultarBitacora)]
public sealed record PresupuestoDeProgramasQuery : IRequest<Result<IReadOnlyList<PresupuestoDeProgramaDto>>>;

public sealed class PresupuestoDeProgramasHandler : IRequestHandler<PresupuestoDeProgramasQuery, Result<IReadOnlyList<PresupuestoDeProgramaDto>>>
{
    private readonly IVistaDePresupuesto _vista;
    private readonly IUsuarioActual _actual;

    public PresupuestoDeProgramasHandler(IVistaDePresupuesto vista, IUsuarioActual actual)
    {
        _vista = vista;
        _actual = actual;
    }

    public async Task<Result<IReadOnlyList<PresupuestoDeProgramaDto>>> Handle(PresupuestoDeProgramasQuery query, CancellationToken ct)
    {
        var esCoordinador = string.Equals(_actual.Rol, TiposDeUsuario.Coordinador, StringComparison.OrdinalIgnoreCase);
        return Result.Success(await _vista.ListarAsync(esCoordinador ? _actual.UsuarioId : null, ct));
    }
}

// ── Detalle (pasos 3–4, FA-3) ──────────────────────────────────────────────────

[RequiereTipoDeUsuario(TiposDeUsuario.Direccion, TiposDeUsuario.AdministradorFinanciero, TiposDeUsuario.Coordinador,
    TiposDeUsuario.Integracion)]
[RequierePermiso(PermisosDeProgramas.RegistrarProgramas, PermisosDeProgramas.AprobarProgramas,
    PermisosDeProgramas.RegistrarDonantesYAportes, PermisosDeProgramas.ConfigurarProgramas,
    PermisosDeProgramas.EmitirOfertas, PermisosDeProgramas.VerConsolidadoInstitucional,
    PermisosDeProgramas.ConsultarBitacora)]
public sealed record DetalleDelPresupuestoQuery(Guid ProgramaId, string? Periodo = null)
    : IRequest<Result<DetalleDelPresupuestoDto>>, IOperacionDelPrograma;

public sealed class DetalleDelPresupuestoHandler : IRequestHandler<DetalleDelPresupuestoQuery, Result<DetalleDelPresupuestoDto>>
{
    private readonly IVistaDePresupuesto _vista;
    private readonly IResolutorDePeriodoPorCodigo? _resolutor;
    private readonly IReloj? _reloj;

    public DetalleDelPresupuestoHandler(IVistaDePresupuesto vista, IResolutorDePeriodoPorCodigo? resolutor = null,
        IReloj? reloj = null)
    {
        _vista = vista;
        _resolutor = resolutor;
        _reloj = reloj;
    }

    public async Task<Result<DetalleDelPresupuestoDto>> Handle(DetalleDelPresupuestoQuery query, CancellationToken ct)
    {
        if (query.Periodo is null)
        {
            var cifras = await _vista.ObtenerAsync(query.ProgramaId, ct);
            if (cifras is null) return Result.Failure<DetalleDelPresupuestoDto>(ProgramaErrors.NoEncontrado);

            return Result.Success(new DetalleDelPresupuestoDto(cifras,
                await _vista.AportesPorDonanteAsync(query.ProgramaId, ct)));
        }

        if (string.IsNullOrWhiteSpace(query.Periodo) || !PeriodoErrors.FormatoRegex().IsMatch(query.Periodo))
            return Result.Failure<DetalleDelPresupuestoDto>(PeriodoErrors.FormatoInvalido);

        if (_resolutor is null)
            return Result.Failure<DetalleDelPresupuestoDto>(PeriodoErrors.NoDisponible);

        Guid? periodoId;
        try
        {
            periodoId = await _resolutor.ResolverAsync(query.Periodo, ct);
        }
        catch (Exception) when (!ct.IsCancellationRequested)
        {
            return Result.Failure<DetalleDelPresupuestoDto>(PeriodoErrors.NoDisponible);
        }

        if (periodoId is null)
            return Result.Failure<DetalleDelPresupuestoDto>(PeriodoErrors.NoEncontrado);

        var detalle = await _vista.DetallePorPeriodoAsync(query.ProgramaId, periodoId.Value, query.Periodo,
            _reloj?.Ahora ?? DateTimeOffset.UtcNow, ct);
        return detalle is null
            ? Result.Failure<DetalleDelPresupuestoDto>(ProgramaErrors.NoEncontrado)
            : Result.Success(detalle);
    }
}

// ── Proyector (paso 5, CA-32.4) ────────────────────────────────────────────────

/// <summary>
/// HU-32: mantiene el modelo de lectura en la misma transacción que cada evento que cambia cifras o visibilidad, y
/// publica <see cref="PresupuestoDelProgramaActualizado"/> para la actualización en vivo (servicio de notificaciones).
/// </summary>
public sealed class ProyectorDelPresupuesto :
    INotificationHandler<DomainEventNotification<ProgramaDeBecaRegistrado>>,
    INotificationHandler<DomainEventNotification<ProgramaDeBecaModificado>>,
    INotificationHandler<DomainEventNotification<CoordinadorDeProgramaAsignado>>,
    INotificationHandler<DomainEventNotification<ConfiguracionDeProgramaEnviada>>,
    INotificationHandler<DomainEventNotification<ProgramaDeBecaAprobado>>,
    INotificationHandler<DomainEventNotification<ProgramaDeBecaDevuelto>>,
    INotificationHandler<DomainEventNotification<AporteRegistrado>>,
    INotificationHandler<DomainEventNotification<AporteAjustado>>,
    INotificationHandler<DomainEventNotification<OfertaAceptada>>,
    INotificationHandler<DomainEventNotification<PresupuestoReservado>>,
    INotificationHandler<DomainEventNotification<PresupuestoLiberado>>,
    INotificationHandler<DomainEventNotification<SaldoDePeriodoLiberado>>,
    INotificationHandler<DomainEventNotification<DesembolsoImputado>>,
    INotificationHandler<DomainEventNotification<DesembolsoRevertido>>
{
    private readonly IVistaDePresupuesto _vista;
    private readonly IBandejaDeSalida _bandeja;

    public ProyectorDelPresupuesto(IVistaDePresupuesto vista, IBandejaDeSalida bandeja)
    {
        _vista = vista;
        _bandeja = bandeja;
    }

    public Task Handle(DomainEventNotification<ProgramaDeBecaRegistrado> n, CancellationToken ct) => Proyectar(n.DomainEvent.ProgramaId, n, ct);
    public Task Handle(DomainEventNotification<ProgramaDeBecaModificado> n, CancellationToken ct) => Proyectar(n.DomainEvent.ProgramaId, n, ct);
    public Task Handle(DomainEventNotification<CoordinadorDeProgramaAsignado> n, CancellationToken ct) => Proyectar(n.DomainEvent.ProgramaId, n, ct);
    public Task Handle(DomainEventNotification<ConfiguracionDeProgramaEnviada> n, CancellationToken ct) => Proyectar(n.DomainEvent.ProgramaId, n, ct);
    public Task Handle(DomainEventNotification<ProgramaDeBecaAprobado> n, CancellationToken ct) => Proyectar(n.DomainEvent.ProgramaId, n, ct);
    public Task Handle(DomainEventNotification<ProgramaDeBecaDevuelto> n, CancellationToken ct) => Proyectar(n.DomainEvent.ProgramaId, n, ct);
    public Task Handle(DomainEventNotification<AporteRegistrado> n, CancellationToken ct) => Proyectar(n.DomainEvent.ProgramaId, n, ct);
    public Task Handle(DomainEventNotification<AporteAjustado> n, CancellationToken ct) => Proyectar(n.DomainEvent.ProgramaId, n, ct);
    public Task Handle(DomainEventNotification<OfertaAceptada> n, CancellationToken ct) => Proyectar(n.DomainEvent.ProgramaId, n, ct);
    public Task Handle(DomainEventNotification<PresupuestoReservado> n, CancellationToken ct) => Proyectar(n.DomainEvent.ProgramaId, n, ct);
    public Task Handle(DomainEventNotification<PresupuestoLiberado> n, CancellationToken ct) => Proyectar(n.DomainEvent.ProgramaId, n, ct);
    public Task Handle(DomainEventNotification<SaldoDePeriodoLiberado> n, CancellationToken ct) => Proyectar(n.DomainEvent.ProgramaId, n, ct);
    public Task Handle(DomainEventNotification<DesembolsoImputado> n, CancellationToken ct) => Proyectar(n.DomainEvent.ProgramaId, n, ct);
    public Task Handle(DomainEventNotification<DesembolsoRevertido> n, CancellationToken ct) => Proyectar(n.DomainEvent.ProgramaId, n, ct);

    private async Task Proyectar<TEvento>(Guid programaId, DomainEventNotification<TEvento> n, CancellationToken ct) where TEvento : DomainEvent
    {
        var f = await _vista.ProyectarAsync(programaId, n.DomainEvent.OcurridoEn, ct);
        if (f is null) return;

        await _bandeja.AgregarAsync(new PresupuestoDelProgramaActualizado(f.ProgramaId, f.CoordinadorId, f.PresupuestoTotal, f.Comprometido,
            f.Desembolsado, f.Disponible, f.Cupo, f.CupoDisponible, f.CalculadoEn), n.ActorId, n.ActorRol, ct);
    }
}
