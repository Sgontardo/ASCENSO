using System.Text.Json;
using Ascenso.Comunicaciones.Application.Notificaciones;
using Ascenso.Comunicaciones.Domain.Notificaciones;
using Ascenso.Comunicaciones.Domain.Recordatorios;
using Lector = Ascenso.Comunicaciones.Application.Notificaciones.CatalogoDeNotificaciones.Lector;

namespace Ascenso.Comunicaciones.Application.Recordatorios;

public enum OperacionSobrePlazo
{
    Abrir,
    Cumplir,
    Anular,
    AgregarEvaluacion,
    QuitarEvaluacion,
    AnularPorResponsable,
    AbrirParaBecasVigentes,
    AnularPorBecario
}

public sealed record AccionSobrePlazo(OperacionSobrePlazo Operacion, TipoDePlazo Tipo, Guid ReferenciaId,
    TipoDeDestinatario TipoDeResponsable = TipoDeDestinatario.Postulante, Guid ResponsableId = default,
    Guid ProgramaId = default, DateTimeOffset FechaLimite = default, Guid EvaluacionId = default, bool Avisar = false,
    Guid? LoteId = null, Guid? ProgramaIdOpcional = null, string? Periodo = null, DateOnly? FechaSoloDia = null,
    Guid? PeriodoAcademicoId = null, Guid? BecaId = null, Guid? BecarioId = null);

/// <summary>
/// Capa anticorrupción de la HU-63: qué evento real de otra área abre, cumple o anula cada plazo
/// (docs/ddd/area-6/07 §3), con los nombres y campos que publican hoy Postulaciones (Área 1), Programas (Área 3),
/// Evaluación (Área 2), Gestión de Becas (Área 5) y Administración (Área 7).
/// </summary>
public sealed class CatalogoDePlazos
{
    private delegate IEnumerable<AccionSobrePlazo> Traduccion(Lector e);

    private readonly Dictionary<string, Traduccion> _entradas = new(StringComparer.Ordinal);

    public CatalogoDePlazos()
    {
        // Área 1 · Postulaciones
        Agregar("PostulacionIniciada", e => new[]
        {
            Abrir(TipoDePlazo.CierreDeCiclo, e.Id("postulacionId"), TipoDeDestinatario.Postulante, e.Id("personaId"), e, "cierre")
        });
        Agregar("PostulacionRecibida", e => new[] { Cumplir(TipoDePlazo.CierreDeCiclo, e.Id("postulacionId")) });
        Agregar("PostulacionRetirada", e => new[] { Anular(TipoDePlazo.CierreDeCiclo, e.Id("postulacionId")) });
        Agregar("DocumentoRechazado", e => new[]
        {
            Abrir(TipoDePlazo.Subsanacion, e.Id("documentoId"), TipoDeDestinatario.Postulante, e.Id("personaId"), e,
                "fechaLimiteSubsanacion")
        });
        Agregar("DocumentoReemplazado", e => new[] { Cumplir(TipoDePlazo.Subsanacion, e.Id("documentoId")) });

        // Área 3 · Programas
        Agregar("OfertaEmitida", e => new[]
        {
            Abrir(TipoDePlazo.RespuestaAOferta, e.Id("ofertaId"), TipoDeDestinatario.Postulante, e.Id("postulanteId"), e,
                "fechaLimiteDeRespuesta")
        });
        Agregar("OfertaAceptada", e => new[] { Cumplir(TipoDePlazo.RespuestaAOferta, e.Id("ofertaId")) });
        Agregar("OfertaRechazada", e => new[] { Cumplir(TipoDePlazo.RespuestaAOferta, e.Id("ofertaId")) });
        Agregar("OfertaExpirada", e => new[] { Anular(TipoDePlazo.RespuestaAOferta, e.Id("ofertaId")) });
        Agregar("CompromisoRequerido", e => new[]
        {
            Abrir(TipoDePlazo.Compromiso, e.Id("compromisoId"), TipoDeDestinatario.Becario, e.Id("becarioId"), e,
                "fechaLimiteDeEntrega")
        });
        Agregar("CompromisoRechazado", e => new[]
        {
            Abrir(TipoDePlazo.Compromiso, e.Id("compromisoId"), TipoDeDestinatario.Becario, e.Id("becarioId"), e,
                "fechaLimiteDeEntrega")
        });
        Agregar("CompromisoCargado", e => new[] { Cumplir(TipoDePlazo.Compromiso, e.Id("compromisoId")) });
        Agregar("CompromisoNoEntregadoATiempo", e => new[] { Anular(TipoDePlazo.Compromiso, e.Id("compromisoId")) });

        // Área 2 · Evaluación (HU-64). Un EvaluadorAsignado por evaluación: el plazo es uno por evaluador y ciclo y el
        // aviso se agrupa. La evaluación adicional (FA-3) tiene su propio plazo y ya la avisa la HU-62.
        Agregar("EvaluadorAsignado", e => new[]
        {
            new AccionSobrePlazo(OperacionSobrePlazo.AgregarEvaluacion, TipoDePlazo.RevisionDelComite,
                ReferenciaDelComite(e.Id("cicloId"), e.Id("evaluadorId")), TipoDeDestinatario.Interno, e.Id("evaluadorId"),
                e.Id("programaId"), e.Fecha("fechaLimite"), e.Id("evaluacionId"), Avisar: true,
                LoteId: e.IdOpcional("loteId"))
        });
        Agregar("EvaluacionAdicionalSolicitada", e => new[]
        {
            new AccionSobrePlazo(OperacionSobrePlazo.AgregarEvaluacion, TipoDePlazo.RevisionDelComite, e.Id("evaluacionId"),
                TipoDeDestinatario.Interno, e.Id("evaluadorId"), e.Id("programaId"), e.Fecha("fechaLimite"), e.Id("evaluacionId"))
        });
        Agregar("EvaluacionEnviada", e => new[] { QuitarEvaluacion(e.Id("evaluacionId")) });
        Agregar("EvaluacionAnulada", e => new[] { QuitarEvaluacion(e.Id("evaluacionId")) });

        // Área 7 · Administración (HU-64, HU-75): al desactivar un usuario se anulan sus plazos del comité.
        Agregar("UsuarioDesactivado", e => new[]
        {
            new AccionSobrePlazo(OperacionSobrePlazo.AnularPorResponsable, TipoDePlazo.RevisionDelComite,
                Guid.Empty, TipoDeDestinatario.Interno, e.Id("usuarioId"))
        });

        // Área 5 · Gestión de Becas (Tareas 3.2 y 3.3): aperturas de reporte/renovación, cumplimiento y revocación.
        Agregar("PeriodoDeReporteAbierto", e =>
        {
            var periodoAcademicoId = e.Id("periodoAcademicoId");
            var periodo = e.Texto("periodo");
            var (fechaLimite, fechaSoloDia) = e.FechaOSoloDia("fechaLimiteDeEntrega");
            var programaId = e.IdOpcionalEstricto("programaId");
            var becaId = e.IdOpcional("becaId");
            var becarioId = e.IdOpcional("becarioId");
            var directo = becaId is not null && becarioId is not null;
            return new[]
            {
                new AccionSobrePlazo(OperacionSobrePlazo.AbrirParaBecasVigentes, TipoDePlazo.ReporteAcademico,
                    Guid.Empty, TipoDeDestinatario.Becario, Guid.Empty, programaId ?? Guid.Empty, fechaLimite,
                    ProgramaIdOpcional: programaId, Periodo: periodo, FechaSoloDia: fechaSoloDia,
                    PeriodoAcademicoId: periodoAcademicoId,
                    BecaId: directo ? becaId : null, BecarioId: directo ? becarioId : null)
            };
        });
        Agregar("VentanaDeRenovacionAbierta", e =>
        {
            var programaId = e.Id("programaId");
            var periodoAcademicoId = e.Id("periodoAcademicoId");
            var periodo = e.Texto("periodo");
            var (hasta, hastaSoloDia) = e.FechaOSoloDia("hasta");
            var becaId = e.IdOpcional("becaId");
            var becarioId = e.IdOpcional("becarioId");
            var directo = becaId is not null && becarioId is not null;
            return new[]
            {
                new AccionSobrePlazo(OperacionSobrePlazo.AbrirParaBecasVigentes, TipoDePlazo.VentanaDeRenovacion,
                    Guid.Empty, TipoDeDestinatario.Becario, Guid.Empty, programaId, hasta,
                    ProgramaIdOpcional: programaId, Periodo: periodo, FechaSoloDia: hastaSoloDia,
                    PeriodoAcademicoId: periodoAcademicoId,
                    BecaId: directo ? becaId : null, BecarioId: directo ? becarioId : null)
            };
        });
        Agregar("ReporteAcademicoRecibido", e => new[]
        {
            Cumplir(TipoDePlazo.ReporteAcademico,
                ReferenciaDeReporteAcademico(e.Id("becaId"), e.Id("periodoAcademicoId")))
        });
        Agregar("ReporteAcademicoTardio", e => new[]
        {
            Cumplir(TipoDePlazo.ReporteAcademico,
                ReferenciaDeReporteAcademico(e.Id("becaId"), e.Id("periodoAcademicoId")))
        });
        Agregar("ReporteAcademicoCertificadoPorUniversidad", e => new[]
        {
            Cumplir(TipoDePlazo.ReporteAcademico,
                ReferenciaDeReporteAcademico(e.Id("becaId"), e.Id("periodoAcademicoId")))
        });
        Agregar("RenovacionSolicitada", e => new[]
        {
            Cumplir(TipoDePlazo.VentanaDeRenovacion,
                ReferenciaDeVentanaDeRenovacion(e.Id("becaId"), e.Id("periodoAcademicoId")))
        });
        Agregar("BecaRevocada", AnularPorBecario);
        Agregar("BecaConcluida", AnularPorBecario);
    }

    public bool Conoce(string tipo) => _entradas.ContainsKey(tipo);

    /// <summary>Traduce el evento; lanza <see cref="FormatException"/> si le falta un campo obligatorio.</summary>
    public IReadOnlyList<AccionSobrePlazo> Traducir(string tipo, JsonElement contenido) =>
        _entradas.TryGetValue(tipo, out var traducir) ? traducir(new Lector(tipo, contenido)).ToList() : Array.Empty<AccionSobrePlazo>();

    private void Agregar(string tipo, Traduccion traducir) => _entradas[tipo] = traducir;

    private static AccionSobrePlazo Abrir(TipoDePlazo tipo, Guid referencia, TipoDeDestinatario tipoDeResponsable,
        Guid responsable, Lector e, string campoDeFecha) =>
        new(OperacionSobrePlazo.Abrir, tipo, referencia, tipoDeResponsable, responsable, e.Id("programaId"), e.Fecha(campoDeFecha));

    /// <summary>Identidad fija del plazo del comité de un evaluador en un ciclo.</summary>
    public static Guid ReferenciaDelComite(Guid cicloId, Guid evaluadorId) =>
        Hash($"comite|{cicloId:N}|{evaluadorId:N}");

    /// <summary>Identidad fija del plazo de reporte académico de una beca y un periodo académico (CA-63.4/CA-63.5).</summary>
    public static Guid ReferenciaDeReporteAcademico(Guid becaId, Guid periodoAcademicoId) =>
        Hash($"reporte-academico|{becaId:N}|{periodoAcademicoId:N}");

    /// <summary>Identidad fija del plazo de la ventana de renovación de una beca y un periodo académico.</summary>
    public static Guid ReferenciaDeVentanaDeRenovacion(Guid becaId, Guid periodoAcademicoId) =>
        Hash($"ventana-renovacion|{becaId:N}|{periodoAcademicoId:N}");

    private static Guid Hash(string clave)
    {
        var bytes = System.Text.Encoding.UTF8.GetBytes(clave);
        return new Guid(System.Security.Cryptography.SHA256.HashData(bytes).AsSpan(0, 16));
    }

    private static IEnumerable<AccionSobrePlazo> AnularPorBecario(Lector e)
    {
        var becarioId = e.Id("becarioId");
        var programaId = e.IdOpcional("programaId") ?? Guid.Empty;
        yield return new AccionSobrePlazo(OperacionSobrePlazo.AnularPorBecario, TipoDePlazo.Compromiso,
            Guid.Empty, TipoDeDestinatario.Becario, becarioId, programaId);
    }

    private static AccionSobrePlazo QuitarEvaluacion(Guid evaluacion) =>
        new(OperacionSobrePlazo.QuitarEvaluacion, TipoDePlazo.RevisionDelComite, Guid.Empty, EvaluacionId: evaluacion);

    private static AccionSobrePlazo Cumplir(TipoDePlazo tipo, Guid referencia) => new(OperacionSobrePlazo.Cumplir, tipo, referencia);

    private static AccionSobrePlazo Anular(TipoDePlazo tipo, Guid referencia) => new(OperacionSobrePlazo.Anular, tipo, referencia);
}
