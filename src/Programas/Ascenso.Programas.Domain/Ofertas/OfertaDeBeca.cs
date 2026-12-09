using Ascenso.Programas.Domain.Ofertas.Events;
using Ascenso.Programas.Domain.Programas;
using Ascenso.Programas.Domain.Shared;
using Ascenso.Programas.Domain.Universidades;

namespace Ascenso.Programas.Domain.Ofertas;

/// <summary>HU-34 a HU-36: estados de la oferta de beca, como los nombra el documento oficial.</summary>
public enum EstadoOferta
{
    Emitida,
    Aceptada,
    Rechazada,
    Expirada
}

/// <summary>De dónde salió la postulación ofertada (precondición de la HU-34).</summary>
public enum OrigenDeOferta
{
    Ranking,
    ListaDeEspera
}

/// <summary>HU-34: datos de la postulación seleccionada que identifican la oferta.</summary>
public sealed record DatosDeOferta(
    Guid PostulacionId,
    Guid CicloId,
    Guid ProgramaId,
    Guid PostulanteId,
    Guid UniversidadId,
    Guid CarreraId,
    Guid PeriodoAcademicoId,
    OrigenDeOferta Origen);

/// <summary>
/// Agregado OfertaDeBeca (HU-34 a HU-36). Todo lo que describe la beca prometida se copia al emitir: si después
/// cambian la configuración del programa o el costo de matrícula, la oferta conserva lo prometido.
/// </summary>
public sealed class OfertaDeBeca : AggregateRoot
{
    private List<string> _condiciones = new();

    public Guid Id { get; private set; }
    public Guid ProgramaId { get; private set; }
    public Guid CicloId { get; private set; }
    public Guid PostulacionId { get; private set; }
    public Guid PostulanteId { get; private set; }
    public Guid UniversidadId { get; private set; }
    public Guid CarreraId { get; private set; }
    public Guid PeriodoAcademicoId { get; private set; }
    public OrigenDeOferta Origen { get; private set; }
    public TipoCobertura TipoDeCobertura { get; private set; }
    public decimal? CostoDeReferenciaAplicado { get; private set; }
    public Dinero MontoPorPeriodo { get; private set; } = null!;
    public int DuracionEnPeriodos { get; private set; }
    public IReadOnlyList<string> Condiciones => _condiciones.AsReadOnly();
    public bool ExigeCompromiso { get; private set; }
    public DateTimeOffset FechaLimiteDeRespuesta { get; private set; }
    public ReferenciaDeArchivo Carta { get; private set; } = null!;
    public Guid ReservaId { get; private set; }
    public EstadoOferta Estado { get; private set; }
    public DateTimeOffset EmitidaEn { get; private set; }
    public DateTimeOffset? RespondidaEn { get; private set; }
    public string? MotivoDeRechazo { get; private set; }

    /// <summary>HU-35: id de la beca que crea el Área 5 al recibir <see cref="OfertaAceptada"/> (D-A3-03).</summary>
    public Guid? BecaId { get; private set; }

    public int Version { get; private set; }

    private OfertaDeBeca() { }

    /// <summary>
    /// HU-34 pasos 5–8 (INV-OFE-01): nace Emitida, con la carta ya guardada y la reserva aceptada. La fecha límite es
    /// el final del día (Caracas) de hoy más los días del programa (INV-OFE-09).
    /// </summary>
    public static Result<OfertaDeBeca> Emitir(
        Guid ofertaId,
        DatosDeOferta datos,
        TipoCobertura tipoDeCobertura,
        decimal? costoDeReferencia,
        Dinero montoPorPeriodo,
        int duracionEnPeriodos,
        IReadOnlyList<string> condiciones,
        bool exigeCompromiso,
        int diasParaResponder,
        ReferenciaDeArchivo carta,
        Guid reservaId,
        DateTimeOffset ahora)
    {
        ArgumentNullException.ThrowIfNull(datos);
        if (carta is null) return Result.Failure<OfertaDeBeca>(OfertaErrors.CartaRequerida);
        if (reservaId == Guid.Empty) return Result.Failure<OfertaDeBeca>(OfertaErrors.ReservaRequerida);
        if (montoPorPeriodo is null || montoPorPeriodo.Valor <= 0) return Result.Failure<OfertaDeBeca>(OfertaErrors.MontoInvalido);
        if (duracionEnPeriodos <= 0) return Result.Failure<OfertaDeBeca>(OfertaErrors.DuracionInvalida);
        if (diasParaResponder <= 0) return Result.Failure<OfertaDeBeca>(OfertaErrors.PlazoDeRespuestaInvalido);

        var limite = FechaDeCaracas.De(ahora).AddDays(diasParaResponder);
        var oferta = new OfertaDeBeca
        {
            Id = ofertaId == Guid.Empty ? Guid.NewGuid() : ofertaId,
            ProgramaId = datos.ProgramaId,
            CicloId = datos.CicloId,
            PostulacionId = datos.PostulacionId,
            PostulanteId = datos.PostulanteId,
            UniversidadId = datos.UniversidadId,
            CarreraId = datos.CarreraId,
            PeriodoAcademicoId = datos.PeriodoAcademicoId,
            Origen = datos.Origen,
            TipoDeCobertura = tipoDeCobertura,
            CostoDeReferenciaAplicado = costoDeReferencia,
            MontoPorPeriodo = montoPorPeriodo,
            DuracionEnPeriodos = duracionEnPeriodos,
            _condiciones = (condiciones ?? []).ToList(),
            ExigeCompromiso = exigeCompromiso,
            FechaLimiteDeRespuesta = new DateTimeOffset(limite.Year, limite.Month, limite.Day, 23, 59, 59, FechaDeCaracas.Desfase),
            Carta = carta,
            ReservaId = reservaId,
            Estado = EstadoOferta.Emitida,
            EmitidaEn = ahora,
            Version = 1
        };

        oferta.Raise(new OfertaEmitida(oferta.Id, oferta.ProgramaId, oferta.CicloId, oferta.PostulacionId, oferta.PostulanteId,
            oferta.UniversidadId, oferta.CarreraId, oferta.PeriodoAcademicoId, montoPorPeriodo.Valor, duracionEnPeriodos, exigeCompromiso,
            oferta.FechaLimiteDeRespuesta, carta.Ruta, datos.Origen.ToString(), ahora));
        return Result.Success(oferta);
    }

    /// <summary>
    /// HU-35 pasos 4–6 (CA-35.1, FA-3 a FA-5): solo el dueño, solo Emitida, solo antes de la fecha límite y si la regla B
    /// no lo impide. La beca la crea el Área 5 con <paramref name="becaId"/> al recibir <see cref="OfertaAceptada"/>.
    /// </summary>
    public Result Aceptar(Guid postulanteId, VerificacionDeDobleBeneficio verificacion, Guid becaId, Guid becarioId, DateTimeOffset ahora)
    {
        ArgumentNullException.ThrowIfNull(verificacion);
        var puede = PuedeResponder(postulanteId, ahora);
        if (puede.EsFallo) return puede;
        if (verificacion.Impide) return Result.Failure(OfertaErrors.DobleBeneficio);                       // FA-4, CA-35.6

        Estado = EstadoOferta.Aceptada;
        RespondidaEn = ahora;
        BecaId = becaId;
        Version++;
        Raise(new OfertaAceptada(Id, ProgramaId, CicloId, PostulacionId, PostulanteId, becaId, becarioId, UniversidadId, PeriodoAcademicoId,
            MontoPorPeriodo.Valor, DuracionEnPeriodos, _condiciones.ToList(), ExigeCompromiso, ahora));
        return Result.Success();
    }

    /// <summary>HU-35 FA-2 (CA-35.3): rechazo con motivo opcional; la reserva la libera la aplicación en la misma transacción.</summary>
    public Result Rechazar(Guid postulanteId, string? motivo, DateTimeOffset ahora)
    {
        var puede = PuedeResponder(postulanteId, ahora);
        if (puede.EsFallo) return puede;
        var texto = string.IsNullOrWhiteSpace(motivo) ? null : motivo.Trim();
        if (texto is { Length: > 500 }) return Result.Failure(OfertaErrors.MotivoDemasiadoLargo);

        Estado = EstadoOferta.Rechazada;
        RespondidaEn = ahora;
        MotivoDeRechazo = texto;
        Version++;
        Raise(new OfertaRechazada(Id, ProgramaId, CicloId, PostulacionId, PostulanteId, texto, ahora));
        return Result.Success();
    }

    /// <summary>HU-36 paso 1: sigue Emitida y su fecha límite ya pasó.</summary>
    public bool EstaVencida(DateTimeOffset ahora) => Estado == EstadoOferta.Emitida && ahora > FechaLimiteDeRespuesta;

    /// <summary>
    /// HU-36 paso 2 (INV-OFE-04, INV-OFE-08, CA-36.5): solo una oferta Emitida con la fecha límite vencida pasa a
    /// Expirada (que no es Rechazada). La reserva la libera la aplicación en la misma transacción.
    /// </summary>
    public Result Expirar(DateTimeOffset ahora)
    {
        if (Estado != EstadoOferta.Emitida) return Result.Failure(OfertaErrors.YaRespondida(Estado));      // FA-1, CA-36.3, CA-36.4
        if (ahora <= FechaLimiteDeRespuesta) return Result.Failure(OfertaErrors.NoVencida);

        Estado = EstadoOferta.Expirada;
        Version++;
        Raise(new OfertaExpirada(Id, ProgramaId, CicloId, PostulacionId, PostulanteId, FechaLimiteDeRespuesta, ahora));
        return Result.Success();
    }

    private Result PuedeResponder(Guid postulanteId, DateTimeOffset ahora)
    {
        if (postulanteId != PostulanteId) return Result.Failure(OfertaErrors.NoEsDelPostulante);           // INV-OFE-06
        if (Estado != EstadoOferta.Emitida) return Result.Failure(OfertaErrors.YaRespondida(Estado));      // FA-5, INV-OFE-05
        if (ahora > FechaLimiteDeRespuesta) return Result.Failure(OfertaErrors.Vencida);                   // FA-3, CA-35.4
        return Result.Success();
    }
}

public static class OfertaErrors
{
    public const string CodigoYaRespondida = "Oferta.YaRespondida";

    /// <summary>HU-35 FA-5: lleva el estado actual para informarlo.</summary>
    public static Error YaRespondida(EstadoOferta estado) => new(CodigoYaRespondida,
        $"La oferta ya está {estado}: la respuesta no tiene efecto.", [new DetalleDeError("estado", estado.ToString())]);

    public static readonly Error NoEncontrada = new("Oferta.NoEncontrada", "La oferta indicada no existe.");

    public static readonly Error NoEsDelPostulante = new("Oferta.NoEsDelPostulante", "La oferta no es suya.");

    public static readonly Error Vencida = new("Oferta.Vencida",
        "La fecha límite para responder ya pasó: la oferta expiró y no admite respuesta.");

    public static readonly Error DobleBeneficio = new("Oferta.DobleBeneficio",
        "No puede aceptar: ya tiene una beca de cobertura completa vigente (no doble beneficio). Puede rechazar esta oferta o renunciar a la otra beca.");

    public static readonly Error NoVencida = new("Oferta.NoVencida",
        "La fecha límite de la oferta todavía no ha pasado: no puede expirar.");

    public static readonly Error MotivoDemasiadoLargo = new("Oferta.MotivoDemasiadoLargo",
        "El motivo del rechazo admite hasta 500 caracteres.");

    public static readonly Error CartaRequerida = new("Oferta.CartaRequerida",
        "La oferta necesita su carta de otorgamiento guardada.");

    public static readonly Error ReservaRequerida = new("Oferta.ReservaRequerida",
        "La oferta necesita la reserva de presupuesto y cupo aceptada.");

    public static readonly Error MontoInvalido = new("Oferta.MontoInvalido",
        "El monto por periodo de la oferta debe ser mayor que cero.");

    public static readonly Error DuracionInvalida = new("Oferta.DuracionInvalida",
        "La duración de la beca debe ser de al menos un periodo.");

    public static readonly Error PlazoDeRespuestaInvalido = new("Oferta.PlazoDeRespuestaInvalido",
        "El programa debe indicar los días para responder la oferta.");

    public static readonly Error PostulacionNoSeleccionada = new("Oferta.PostulacionNoSeleccionada",
        "La postulación no está seleccionada en un ranking emitido ni fue propuesta desde la lista de espera.");

    public static readonly Error PostulacionConDiscrepancia = new("Oferta.PostulacionConDiscrepancia",
        "La postulación tiene una marca de discrepancia: resuélvala antes de emitir la oferta.");

    public static readonly Error YaExisteParaLaPostulacion = new("Oferta.YaExisteParaLaPostulacion",
        "La postulación ya tiene una oferta emitida o aceptada.");

    public static readonly Error ProgramaSinConfiguracion = new("Oferta.ProgramaSinConfiguracion",
        "El programa no tiene configurados los días para responder la oferta.");

    public static readonly Error CartaNoGuardada = new("Oferta.CartaNoGuardada",
        "No se pudo generar o guardar la carta de otorgamiento; no se emitió la oferta. Intente de nuevo.");
}
