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
    AnularPorResponsable
}

public sealed record AccionSobrePlazo(OperacionSobrePlazo Operacion, TipoDePlazo Tipo, Guid ReferenciaId,
    TipoDeDestinatario TipoDeResponsable = TipoDeDestinatario.Postulante, Guid ResponsableId = default,
    Guid ProgramaId = default, DateTimeOffset FechaLimite = default, Guid EvaluacionId = default, bool Avisar = false,
    Guid? LoteId = null);

/// <summary>
/// Capa anticorrupción de la HU-63: qué evento real de otra área abre, cumple o anula cada plazo
/// (docs/ddd/area-6/07 §3), con los nombres y campos que publican hoy Postulaciones (Área 1), Programas (Área 3),
/// Evaluación (Área 2) y Administración (Área 7). Faltan los del Área 5 (reporte académico y renovación) y la
/// revocación de becas: sus tipos de plazo existen, pero nada los abre o anula todavía.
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
    public static Guid ReferenciaDelComite(Guid cicloId, Guid evaluadorId)
    {
        var clave = System.Text.Encoding.UTF8.GetBytes($"comite|{cicloId:N}|{evaluadorId:N}");
        return new Guid(System.Security.Cryptography.SHA256.HashData(clave).AsSpan(0, 16));
    }

    private static AccionSobrePlazo QuitarEvaluacion(Guid evaluacion) =>
        new(OperacionSobrePlazo.QuitarEvaluacion, TipoDePlazo.RevisionDelComite, Guid.Empty, EvaluacionId: evaluacion);

    private static AccionSobrePlazo Cumplir(TipoDePlazo tipo, Guid referencia) => new(OperacionSobrePlazo.Cumplir, tipo, referencia);

    private static AccionSobrePlazo Anular(TipoDePlazo tipo, Guid referencia) => new(OperacionSobrePlazo.Anular, tipo, referencia);
}
