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

    public static string TipoDeNotificacion(TipoDePlazo tipo) => PrefijoDeTipo + tipo;

    public static string? TituloDe(string tipoDeNotificacion) =>
        tipoDeNotificacion.StartsWith(PrefijoDeTipo, StringComparison.Ordinal)
        && Enum.TryParse<TipoDePlazo>(tipoDeNotificacion[PrefijoDeTipo.Length..], out var tipo)
            ? Plantillas[tipo].Titulo : null;

    public static SolicitudDeNotificacion Para(Plazo plazo, int antelacion, DateTimeOffset fechaLimiteLocal)
    {
        var (_, queVence, accion, enlace) = Plantillas[plazo.Tipo];
        var cuando = fechaLimiteLocal.ToString("dd/MM/yyyy 'a las' hh:mm tt", CultureInfo.GetCultureInfo("es-VE"));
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
