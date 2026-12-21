using System.Globalization;
using Ascenso.Comunicaciones.Application.Notificaciones;
using Ascenso.Comunicaciones.Domain.Notificaciones;
using Ascenso.Comunicaciones.Domain.Recordatorios;

namespace Ascenso.Comunicaciones.Application.Recordatorios;

/// <summary>Plantilla del recordatorio por tipo de plazo (CA-63.4): qué vence, fecha y hora límite, tiempo restante y enlace.</summary>
public static class ContenidoDeRecordatorios
{
    public const string PrefijoDeTipo = "Recordatorio";

    private static readonly IReadOnlyDictionary<TipoDePlazo, (string Titulo, string QueVence, string Accion, string Enlace)> Plantillas =
        new Dictionary<TipoDePlazo, (string, string, string, string)>
        {
            [TipoDePlazo.CierreDeCiclo] = ("Su postulación está sin enviar", "El ciclo de postulación cierra",
                "Complete y envíe su postulación", "/postulaciones"),
            [TipoDePlazo.Subsanacion] = ("Documento por corregir", "El plazo para corregir un documento rechazado vence",
                "Cargue el documento corregido", "/postulaciones"),
            [TipoDePlazo.RespuestaAOferta] = ("Oferta de beca por responder", "El plazo para responder su oferta de beca vence",
                "Acepte o rechace la oferta", "/postulaciones"),
            [TipoDePlazo.Compromiso] = ("Compromiso del becario por entregar", "El plazo para entregar su compromiso firmado vence",
                "Cargue el compromiso firmado", "/beca/compromiso"),
            [TipoDePlazo.ReporteAcademico] = ("Reporte académico por entregar", "El plazo para entregar su reporte académico vence",
                "Entregue su reporte académico", "/beca/seguimiento"),
            [TipoDePlazo.VentanaDeRenovacion] = ("Renovación de la beca", "La ventana para solicitar la renovación de su beca cierra",
                "Solicite la renovación", "/beca/renovacion"),
            [TipoDePlazo.RevisionDelComite] = ("Evaluaciones por enviar", "El plazo de revisión del comité vence",
                "Envíe sus evaluaciones", "/comite/evaluaciones")
        };

    public const string TipoAvisoDeAsignaciones = "AsignacionesAlComite";
    public const string TipoRecordatorioUrgenteDelComite = "RecordatorioUrgenteRevisionDelComite";
    public const string TipoCopiaAlCoordinador = "CopiaRecordatorioUrgenteDelComite";

    private static readonly IReadOnlyDictionary<string, string> TitulosDelComite = new Dictionary<string, string>
    {
        [TipoAvisoDeAsignaciones] = "Nuevas evaluaciones asignadas",
        [TipoRecordatorioUrgenteDelComite] = "Urgente: evaluaciones por enviar",
        [TipoCopiaAlCoordinador] = "Evaluaciones del comité sin enviar"
    };

    public static string TipoDeNotificacion(TipoDePlazo tipo) => PrefijoDeTipo + tipo;

    public static string? TituloDe(string tipoDeNotificacion) =>
        TitulosDelComite.TryGetValue(tipoDeNotificacion, out var titulo) ? titulo
        : tipoDeNotificacion.StartsWith(PrefijoDeTipo, StringComparison.Ordinal)
          && Enum.TryParse<TipoDePlazo>(tipoDeNotificacion[PrefijoDeTipo.Length..], out var tipo)
            ? Plantillas[tipo].Titulo : null;

    /// <summary>
    /// CA-64.1: un solo aviso por lote, con cantidad, fecha límite y enlace a la bandeja. Solo lleva datos del plazo:
    /// nunca nombres de postulantes ni datos socioeconómicos (I-N5).
    /// </summary>
    public static SolicitudDeNotificacion AvisoDeAsignaciones(Plazo plazo, int cantidad, DateTimeOffset fechaLimiteLocal) => new(
        TipoAvisoDeAsignaciones, DestinatarioSolicitado.Usuario(plazo.ResponsableId),
        cantidad == 1
            ? $"Se le asignó 1 postulación para evaluar. La revisión cierra el {Fecha(fechaLimiteLocal)}."
            : $"Se le asignaron {cantidad} postulaciones para evaluar. La revisión cierra el {Fecha(fechaLimiteLocal)}.",
        "Revise su bandeja de evaluaciones", plazo.FechaLimite, "/comite/evaluaciones", plazo.ProgramaId);

    /// <summary>CA-64.2 y CA-64.4: recordatorio con la cantidad pendiente; el último es urgente.</summary>
    public static SolicitudDeNotificacion RecordatorioAlComite(Plazo plazo, RecordatorioDelComite recordatorio, DateTimeOffset fechaLimiteLocal) => new(
        recordatorio.Urgente ? TipoRecordatorioUrgenteDelComite : TipoDeNotificacion(TipoDePlazo.RevisionDelComite),
        DestinatarioSolicitado.Usuario(plazo.ResponsableId),
        $"{(recordatorio.Urgente ? "Urgente: t" : "T")}iene {Evaluaciones(recordatorio.Pendientes)} sin enviar y la revisión cierra el " +
        $"{Fecha(fechaLimiteLocal)} (faltan {recordatorio.Horas} horas).",
        "Envíe sus evaluaciones", plazo.FechaLimite, "/comite/evaluaciones", plazo.ProgramaId);

    /// <summary>CA-64.4: copia informativa al Coordinador del programa con el recordatorio de urgencia.</summary>
    public static SolicitudDeNotificacion CopiaAlCoordinador(Plazo plazo, RecordatorioDelComite recordatorio, DateTimeOffset fechaLimiteLocal) => new(
        TipoCopiaAlCoordinador, DestinatarioSolicitado.CoordinadorDe(plazo.ProgramaId),
        $"Un miembro del comité tiene {Evaluaciones(recordatorio.Pendientes)} sin enviar y la revisión cierra el {Fecha(fechaLimiteLocal)}.",
        null, null, "/programas/comite", plazo.ProgramaId);

    private static string Evaluaciones(int cantidad) => cantidad == 1 ? "1 evaluación" : $"{cantidad} evaluaciones";

    private static string Fecha(DateTimeOffset local) =>
        local.ToString("dd/MM/yyyy 'a las' hh:mm tt", CultureInfo.GetCultureInfo("es-VE"));

    public static SolicitudDeNotificacion Para(Plazo plazo, int antelacion, DateTimeOffset fechaLimiteLocal)
    {
        var (_, queVence, accion, enlace) = Plantillas[plazo.Tipo];
        if (!string.IsNullOrWhiteSpace(plazo.Periodo))
        {
            queVence = plazo.Tipo switch
            {
                TipoDePlazo.ReporteAcademico =>
                    $"El plazo para entregar su reporte académico {plazo.Periodo} vence (Reporte académico {plazo.Periodo})",
                TipoDePlazo.VentanaDeRenovacion =>
                    $"La ventana para solicitar la renovación de su beca ({plazo.Periodo}) cierra",
                _ => queVence
            };
        }
        var cuando = Fecha(fechaLimiteLocal);
        var restante = antelacion == 1 ? "Falta 1 día." : $"Faltan {antelacion} días.";
        return new SolicitudDeNotificacion(TipoDeNotificacion(plazo.Tipo), Responsable(plazo),
            $"{queVence} el {cuando}. {restante}", accion, plazo.FechaLimite, enlace, plazo.ProgramaId);
    }

    private static DestinatarioSolicitado Responsable(Plazo plazo) => plazo.TipoDeResponsable switch
    {
        TipoDeDestinatario.Postulante => DestinatarioSolicitado.Postulante(plazo.ResponsableId),
        TipoDeDestinatario.Becario => DestinatarioSolicitado.Becario(plazo.ResponsableId),
        _ => DestinatarioSolicitado.Usuario(plazo.ResponsableId)
    };
}
