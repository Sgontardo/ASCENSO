using Ascenso.Comunicaciones.Domain.Comun;
using Ascenso.Comunicaciones.Domain.Notificaciones;

namespace Ascenso.Comunicaciones.Domain.Recordatorios;

/// <summary>
/// Tarea con fecha límite de un postulante, un becario o un miembro del comité (docs/ddd/area-6/07). Se abre, se
/// cumple y se anula solo por eventos de otras áreas. Invariantes:
/// <list type="bullet">
/// <item>I-P1: solo un plazo Pendiente recibe recordatorios.</item>
/// <item>I-P2: cada antelación se recuerda una sola vez para la misma fecha límite (FA-4).</item>
/// <item>I-P3: solo se recuerda el día en que faltan exactamente esos días; si el plazo nació con menos tiempo que
/// la antelación, esa antelación nunca llega (FA-3).</item>
/// </list>
/// </summary>
public sealed class Plazo : RaizDeAgregado
{
    private readonly List<int> _recordatoriosEnviados = new();

    public PlazoId Id { get; private set; }
    public TipoDePlazo Tipo { get; private set; }
    public TipoDeDestinatario TipoDeResponsable { get; private set; }
    public Guid ResponsableId { get; private set; }
    public Guid ReferenciaId { get; private set; }
    public Guid ProgramaId { get; private set; }
    public DateTimeOffset FechaLimite { get; private set; }
    public EstadoDePlazo Estado { get; private set; }
    public DateTimeOffset CreadoEn { get; private set; }
    public DateTimeOffset? CerradoEn { get; private set; }
    public IReadOnlyList<int> RecordatoriosEnviados => _recordatoriosEnviados;

    private Plazo() { }

    public static Result<Plazo> Abrir(TipoDePlazo tipo, TipoDeDestinatario tipoDeResponsable, Guid responsableId,
        Guid referenciaId, Guid programaId, DateTimeOffset fechaLimite, DateTimeOffset ahora)
    {
        if (responsableId == Guid.Empty || referenciaId == Guid.Empty)
            return RecordatoriosErrors.ReferenciaRequerida;

        var plazo = new Plazo
        {
            Id = PlazoId.Nuevo(),
            Tipo = tipo,
            TipoDeResponsable = tipoDeResponsable,
            ResponsableId = responsableId,
            ReferenciaId = referenciaId,
            ProgramaId = programaId,
            FechaLimite = fechaLimite,
            Estado = EstadoDePlazo.Pendiente,
            CreadoEn = ahora
        };
        plazo.Registrar(new PlazoAbierto(plazo.Id, tipo, referenciaId, programaId, fechaLimite, ahora));
        return plazo;
    }

    /// <summary>
    /// El mismo evento de apertura llegó con otra fecha (por ejemplo, un nuevo rechazo del compromiso). Con fecha
    /// nueva se vuelven a enviar las antelaciones, porque se cuentan desde la nueva fecha.
    /// </summary>
    public void Reprogramar(DateTimeOffset fechaLimite, DateTimeOffset ahora)
    {
        if (Estado != EstadoDePlazo.Pendiente || fechaLimite == FechaLimite)
            return;
        FechaLimite = fechaLimite;
        _recordatoriosEnviados.Clear();
        Registrar(new PlazoReprogramado(Id, Tipo, ReferenciaId, fechaLimite, ahora));
    }

    public void Cumplir(DateTimeOffset ahora)
    {
        if (Estado != EstadoDePlazo.Pendiente)
            return;
        Estado = EstadoDePlazo.Cumplido;
        CerradoEn = ahora;
        Registrar(new PlazoCumplido(Id, Tipo, ReferenciaId, ahora));
    }

    public void Anular(DateTimeOffset ahora)
    {
        if (Estado != EstadoDePlazo.Pendiente)
            return;
        Estado = EstadoDePlazo.Anulado;
        CerradoEn = ahora;
        Registrar(new PlazoAnulado(Id, Tipo, ReferenciaId, ahora));
    }

    /// <summary>Specification: la antelación que toca hoy, o null. <paramref name="fechaLimiteLocal"/> es la fecha en la zona de la Fundación.</summary>
    public int? DebeRecordarse(DateOnly hoy, DateOnly fechaLimiteLocal, Antelaciones antelaciones)
    {
        if (Estado != EstadoDePlazo.Pendiente)
            return null;
        var faltan = fechaLimiteLocal.DayNumber - hoy.DayNumber;
        return antelaciones.Dias.Contains(faltan) && !_recordatoriosEnviados.Contains(faltan) ? faltan : null;
    }

    public void RegistrarRecordatorio(int antelacion, DateTimeOffset ahora)
    {
        if (_recordatoriosEnviados.Contains(antelacion))
            return;
        _recordatoriosEnviados.Add(antelacion);
        Registrar(new RecordatorioEnviado(Id, Tipo, ResponsableId, antelacion, FechaLimite, ahora));
    }
}
