using Ascenso.Programas.Domain.Shared;

namespace Ascenso.Programas.Domain.Programas.Reservas;

/// <summary>HU-33: qué operación comprometió el presupuesto. Una oferta ocupa cupo; una renovación no.</summary>
public enum OrigenDeReserva
{
    Oferta,
    Beca,
    Renovacion
}

public enum EstadoDeReserva
{
    Vigente,
    Liberada
}

/// <summary>HU-33 FA-1 y FA-2: por qué no se reservó.</summary>
public enum MotivoDeRechazo
{
    PresupuestoInsuficiente,
    SinCupoDisponible
}

/// <summary>HU-33 paso 1: lo que pide la operación que llama (programa implícito, periodo y monto).</summary>
public sealed record SolicitudDeReserva(
    OrigenDeReserva Origen,
    Guid OrigenId,
    Guid PeriodoAcademicoId,
    decimal Monto,
    Guid OperacionId,
    Guid? BecaDeRenovacionId = null);

/// <summary>Movimiento aplicado. Una devolución identifica el pago cuyo saldo revierte.</summary>
public sealed record MovimientoDeDesembolso(Guid OperacionId, Guid ReservaId, decimal Monto, Guid? PagoOriginalId,
    bool EsLiberacionParcial = false);

/// <summary>
/// HU-33 pasos 5–6 y FA-1/FA-2: resultado del negocio. Un rechazo no es un error: deja su evento en la bitácora
/// (design decisión 2).
/// </summary>
public sealed record ResultadoDeReserva(
    bool Aceptada,
    Guid? ReservaId,
    MotivoDeRechazo? Motivo,
    decimal MontoSolicitado,
    decimal Disponible,
    int CupoDisponible)
{
    public static ResultadoDeReserva DeAceptada(Guid reservaId, decimal monto, decimal disponible, int cupo)
        => new(true, reservaId, null, monto, disponible, cupo);

    public static ResultadoDeReserva DeRechazada(MotivoDeRechazo motivo, decimal monto, decimal disponible, int cupo)
        => new(false, null, motivo, monto, disponible, cupo);
}

/// <summary>
/// HU-33: monto comprometido por una oferta, beca o renovación. Solo cambia por el agregado
/// <see cref="ProgramaDeBeca"/>; liberarla devuelve lo no desembolsado (RI-33.3).
/// </summary>
public sealed class ReservaDePresupuesto
{
    public Guid Id { get; private set; }
    public Guid ProgramaId { get; private set; }
    public OrigenDeReserva Origen { get; private set; }
    public Guid OrigenId { get; private set; }
    public Guid? OfertaOriginalId { get; private set; }
    public Guid? BecaDeRenovacionId { get; private set; }
    public Guid PeriodoAcademicoId { get; private set; }
    public Dinero MontoReservado { get; private set; } = null!;
    public Dinero MontoDesembolsado { get; private set; } = null!;
    public bool OcupaCupo { get; private set; }
    public Guid OperacionId { get; private set; }
    public EstadoDeReserva Estado { get; private set; }
    public DateTimeOffset ReservadaEn { get; private set; }
    public DateTimeOffset? LiberadaEn { get; private set; }
    public Guid? OperacionDeLiberacionId { get; private set; }
    public decimal? MontoLiberadoOriginal { get; private set; }

    public bool EstaVigente => Estado == EstadoDeReserva.Vigente;

    /// <summary>Lo comprometido que todavía no se desembolsó.</summary>
    public decimal Pendiente => MontoReservado.Valor - MontoDesembolsado.Valor;

    private ReservaDePresupuesto() { }

    internal static ReservaDePresupuesto Crear(Guid programaId, SolicitudDeReserva solicitud, Dinero monto, DateTimeOffset ahora) => new()
    {
        Id = Guid.NewGuid(),
        ProgramaId = programaId,
        Origen = solicitud.Origen,
        OrigenId = solicitud.OrigenId,
        OfertaOriginalId = solicitud.Origen == OrigenDeReserva.Oferta ? solicitud.OrigenId : null,
        BecaDeRenovacionId = solicitud.BecaDeRenovacionId,
        PeriodoAcademicoId = solicitud.PeriodoAcademicoId,
        MontoReservado = monto,
        MontoDesembolsado = Dinero.Crear(0m).Valor,
        OcupaCupo = solicitud.Origen == OrigenDeReserva.Oferta,
        OperacionId = solicitud.OperacionId,
        Estado = EstadoDeReserva.Vigente,
        ReservadaEn = ahora
    };

    internal void VincularABeca(Guid ofertaId, Guid becaId)
    {
        OfertaOriginalId = ofertaId;
        Origen = OrigenDeReserva.Beca;
        OrigenId = becaId;
    }

    public bool CorrespondeABeca(Guid becaId) =>
        (Origen == OrigenDeReserva.Beca && OrigenId == becaId)
        || (Origen == OrigenDeReserva.Renovacion && BecaDeRenovacionId == becaId);

    internal void LiberarParcialmente(decimal monto)
        => MontoReservado = Dinero.CrearNoNegativo(MontoReservado.Valor - monto).Valor;

    internal void AplicarMovimientoDeDesembolso(decimal diferencia)
        => MontoDesembolsado = Dinero.CrearNoNegativo(MontoDesembolsado.Valor + diferencia).Valor;

    /// <summary>FA-4: devuelve el monto que deja de estar comprometido.</summary>
    internal decimal Liberar(Guid operacionId, DateTimeOffset ahora)
    {
        var liberado = Pendiente;
        Estado = EstadoDeReserva.Liberada;
        LiberadaEn = ahora;
        OperacionDeLiberacionId = operacionId;
        MontoLiberadoOriginal = liberado;
        return liberado;
    }
}

public static class ReservaErrors
{
    public static readonly Error ResultadoDeLiberacionNoDisponible = new("Reserva.ResultadoDeLiberacionNoDisponible",
        "La liberación ya se aplicó y su importe original requiere reconciliación.");
    public static readonly Error MontoInvalido = new("Reserva.MontoInvalido",
        "El monto a reservar debe ser mayor que cero y tener como máximo dos decimales.");

    public static readonly Error OrigenInvalido = new("Reserva.OrigenInvalido",
        "Solo una oferta o una renovación pueden pedir una reserva; la beca la recibe al aceptarse la oferta.");

    public static readonly Error OrigenRequerido = new("Reserva.OrigenRequerido",
        "La reserva debe indicar la oferta o la renovación que la pide.");

    public static readonly Error PeriodoRequerido = new("Reserva.PeriodoRequerido",
        "La reserva debe indicar el periodo académico.");

    public static readonly Error OrigenYaReservado = new("Reserva.OrigenYaReservado",
        "Esa oferta o renovación ya tiene una reserva vigente en el programa.");

    public static readonly Error NoEncontrada = new("Reserva.NoEncontrada",
        "La oferta, beca o renovación indicada no tiene reserva en el programa.");

    public static readonly Error NoVigenteParaOferta = new("Reserva.NoVigenteParaOferta",
        "La oferta ya no cuenta con una reserva vigente para aceptar la beca.");

    public static readonly Error OperacionRequerida = new("Reserva.OperacionRequerida",
        "Indique el identificador de la operación de pago o devolución.");

    public static readonly Error OperacionEnConflicto = new("Reserva.OperacionEnConflicto",
        "El identificador ya corresponde a un movimiento distinto.");

    public static readonly Error DesembolsoSinReserva = new("Programa.DesembolsoSinReserva",
        "El pago requiere una reserva vigente de la beca con saldo pendiente suficiente.");

    public static readonly Error DesembolsoNoEncontrado = new("Programa.DesembolsoNoEncontrado",
        "No se encontró el pago original en el programa.");

    public static readonly Error DevolucionExcedePago = new("Programa.DevolucionExcedePago",
        "El monto supera lo que queda por devolver del pago original.");
}
