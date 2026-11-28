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
}

public static class OfertaErrors
{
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
