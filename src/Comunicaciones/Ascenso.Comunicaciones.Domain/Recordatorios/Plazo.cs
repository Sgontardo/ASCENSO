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
    private readonly List<Guid> _evaluaciones = new();
    private readonly List<LoteDeAvisoPendiente> _lotesPendientes = new();

    public PlazoId Id { get; private set; }
    public TipoDePlazo Tipo { get; private set; }
    public TipoDeDestinatario TipoDeResponsable { get; private set; }
    public Guid ResponsableId { get; private set; }
    public Guid ReferenciaId { get; private set; }
    public Guid ProgramaId { get; private set; }
    public DateTimeOffset FechaLimite { get; private set; }
    public string? Periodo { get; private set; }
    public EstadoDePlazo Estado { get; private set; }
    public DateTimeOffset CreadoEn { get; private set; }
    public DateTimeOffset? CerradoEn { get; private set; }
    public IReadOnlyList<int> RecordatoriosEnviados => _recordatoriosEnviados;

    /// <summary>Solo comité: evaluaciones Asignadas o En borrador del evaluador (el contador de pendientes).</summary>
    public IReadOnlyList<Guid> Evaluaciones => _evaluaciones;
    public int Pendientes => _evaluaciones.Count;
    public int AsignacionesSinAvisar { get; private set; }
    public DateTimeOffset? UltimaAsignacionEn { get; private set; }
    public int AvisosEnviados { get; private set; }

    private Plazo() { }

    public static Result<Plazo> Abrir(TipoDePlazo tipo, TipoDeDestinatario tipoDeResponsable, Guid responsableId,
        Guid referenciaId, Guid programaId, DateTimeOffset fechaLimite, DateTimeOffset ahora, string? periodo = null)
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
            Periodo = periodo,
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

    // ---- Comité (HU-64): un plazo RevisionDelComite por evaluador y ciclo, o por evaluación adicional (FA-3). ----

    /// <summary>
    /// Suma una evaluación asignada al evaluador. Idempotente por evaluación (el outbox entrega al menos una vez).
    /// Con <paramref name="avisar"/> la asignación entra en el lote de aviso indicado por <paramref name="loteId"/>
    /// (o en el respaldo por ventana cuando es null), sin reiniciar el temporizador de otros lotes (CA-64.1).
    /// </summary>
    public void AgregarEvaluacion(Guid evaluacionId, DateTimeOffset fechaLimite, bool avisar, DateTimeOffset ahora,
        Guid? loteId = null)
    {
        if (Estado != EstadoDePlazo.Pendiente || _evaluaciones.Contains(evaluacionId))
            return;
        _evaluaciones.Add(evaluacionId);
        if (avisar)
        {
            var indice = _lotesPendientes.FindIndex(l => l.LoteId == loteId);
            if (indice >= 0)
            {
                var lote = _lotesPendientes[indice];
                if (!lote.Evaluaciones.Contains(evaluacionId))
                    lote.Evaluaciones.Add(evaluacionId);
                _lotesPendientes[indice] = lote with { UltimaAsignacionEn = ahora };
            }
            else
            {
                _lotesPendientes.Add(new LoteDeAvisoPendiente(loteId, new List<Guid> { evaluacionId }, ahora));
            }
            if (loteId is null)
                UltimaAsignacionEn = ahora;
            AsignacionesSinAvisar = _lotesPendientes.Sum(l => l.Evaluaciones.Count);
        }
        Reprogramar(fechaLimite, ahora);
    }

    /// <summary>La evaluación se envió o se anuló: resta un pendiente; sin pendientes, el plazo queda Cumplido (FA-1).</summary>
    public void QuitarEvaluacion(Guid evaluacionId, DateTimeOffset ahora)
    {
        if (Estado != EstadoDePlazo.Pendiente || !_evaluaciones.Remove(evaluacionId))
            return;
        var estabaEnLote = false;
        foreach (var lote in _lotesPendientes)
        {
            if (lote.Evaluaciones.Remove(evaluacionId))
                estabaEnLote = true;
        }
        _lotesPendientes.RemoveAll(l => l.Evaluaciones.Count == 0);
        if (_lotesPendientes.Count > 0 || estabaEnLote)
            AsignacionesSinAvisar = _lotesPendientes.Sum(l => l.Evaluaciones.Count);
        else if (AsignacionesSinAvisar > _evaluaciones.Count)
            AsignacionesSinAvisar = _evaluaciones.Count; // fila legada sin lotes persistidos
        if (_evaluaciones.Count == 0)
            Cumplir(ahora);
    }

    /// <summary>
    /// Lotes cuyas asignaciones ya se pueden avisar: los lotes con <c>LoteId</c> cuando pasó la ventana desde su
    /// última asignación, el lote de respaldo (<c>LoteId == null</c>) usando también <see cref="UltimaAsignacionEn"/>
    /// y, por compatibilidad, las filas legadas con asignaciones sin avisar y sin lotes persistidos.
    /// </summary>
    public IReadOnlyList<AvisoDeLoteListo> LotesListosParaAvisar(DateTimeOffset ahora, TimeSpan ventana)
    {
        if (Estado != EstadoDePlazo.Pendiente || AsignacionesSinAvisar <= 0)
            return Array.Empty<AvisoDeLoteListo>();

        var limite = ahora - ventana;
        if (_lotesPendientes.Count == 0)
            return UltimaAsignacionEn is { } ultima && ultima <= limite
                ? [new AvisoDeLoteListo(null, AsignacionesSinAvisar)]
                : Array.Empty<AvisoDeLoteListo>();

        var listos = new List<AvisoDeLoteListo>();
        foreach (var lote in _lotesPendientes)
        {
            var ultima = lote.LoteId is null
                ? UltimaAsignacionEn ?? lote.UltimaAsignacionEn
                : lote.UltimaAsignacionEn;
            if (ultima <= limite && lote.Evaluaciones.Count > 0)
                listos.Add(new AvisoDeLoteListo(lote.LoteId, lote.Evaluaciones.Count));
        }
        return listos;
    }

    /// <summary>Cuántas asignaciones avisar, si el lote ya se cerró (pasó la ventana sin asignaciones nuevas).</summary>
    public int? AvisoPendiente(DateTimeOffset ahora, TimeSpan ventana) =>
        LotesListosParaAvisar(ahora, ventana).FirstOrDefault()?.Cantidad;

    public void RegistrarAvisoDeLote(Guid? loteId, DateTimeOffset ahora)
    {
        var indice = _lotesPendientes.FindIndex(l => l.LoteId == loteId);
        var lote = indice >= 0 ? _lotesPendientes[indice] : null;
        var cantidad = lote?.Evaluaciones.Count
            ?? (_lotesPendientes.Count == 0 ? AsignacionesSinAvisar : 0);
        if (cantidad <= 0)
            return;

        if (indice >= 0)
            _lotesPendientes.RemoveAt(indice);
        Registrar(new AsignacionesAvisadasAlComite(Id, ResponsableId, cantidad, FechaLimite, ahora, loteId));
        AvisosEnviados++;
        AsignacionesSinAvisar = _lotesPendientes.Sum(l => l.Evaluaciones.Count);
    }

    public void RegistrarAviso(DateTimeOffset ahora) =>
        RegistrarAvisoDeLote(_lotesPendientes.FirstOrDefault()?.LoteId, ahora);

    /// <summary>
    /// Specification del comité: la antelación en horas que toca ahora. Si el proceso estuvo detenido y se juntaron
    /// varias, se recuerda solo la más cercana al cierre; una antelación anterior a la apertura del plazo no aplica.
    /// </summary>
    public RecordatorioDelComite? DebeRecordarseAlComite(DateTimeOffset ahora, AntelacionesDelComite antelaciones)
    {
        if (Estado != EstadoDePlazo.Pendiente || Pendientes == 0 || ahora >= FechaLimite)
            return null;
        var vencidas = antelaciones.Horas
            .Where(h => ahora >= FechaLimite.AddHours(-h) && CreadoEn <= FechaLimite.AddHours(-h) && !_recordatoriosEnviados.Contains(h))
            .ToList();
        if (vencidas.Count == 0)
            return null;
        var horas = vencidas.Min();
        return new RecordatorioDelComite(horas, horas == antelaciones.DeUrgencia, Pendientes);
    }

    /// <summary>Anota la antelación recordada y las anteriores que ya no tiene sentido enviar.</summary>
    public void RegistrarRecordatorioAlComite(RecordatorioDelComite recordatorio, AntelacionesDelComite antelaciones, DateTimeOffset ahora)
    {
        foreach (var h in antelaciones.Horas.Where(h => h >= recordatorio.Horas && !_recordatoriosEnviados.Contains(h)))
            _recordatoriosEnviados.Add(h);
        Registrar(new RecordatorioAlComiteEnviado(Id, ResponsableId, recordatorio.Horas, recordatorio.Pendientes, recordatorio.Urgente, ahora));
    }
}
