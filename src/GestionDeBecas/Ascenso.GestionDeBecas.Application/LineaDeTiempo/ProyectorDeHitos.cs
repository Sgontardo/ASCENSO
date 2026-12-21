using System.Text.Json.Serialization;
using System.Text.RegularExpressions;
using Ascenso.GestionDeBecas.Domain.Comun;

namespace Ascenso.GestionDeBecas.Application.LineaDeTiempo;

public enum NivelDeDetalle { Becario, Coordinador, Fundacion }
public record FichaBeca(Guid Id, Guid PersonaId, Guid ProgramaId, Guid OfertaId, string Estado,
    string PeriodoActual, bool CompromisoExigido, bool CompromisoAprobado);
public record Hecho(Guid EventoId, Guid BecaId, string Tipo, DateTimeOffset Instante, string? Periodo = null,
    Guid? ActorId = null, string? ActorRol = null, string? Justificacion = null,
    string? Motivo = null, string? AccionEsperada = null, Referencia[]? Adjuntos = null);
public record Referencia(Guid Id, string Clase, string Ruta, string? Mime = null);
public record Documento(Guid DocumentoId, string Clase, string Enlace);
public record Responsable(Guid? Id, string Rol);
public record Hito(Guid EventoId, string Tipo, DateTimeOffset FechaHora, string Titulo, string? Periodo,
    string? Motivo, string? AccionEsperada, Documento[] Documentos,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] Responsable? Actor,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] string? Justificacion);
public record FuenteExterna(Hecho[] Hitos, bool Parcial);
public record Cronologia(Guid BecaId, string EstadoBeca, string PeriodoActual, bool VistaParcial,
    string? Aviso, string? ProximoPaso, Hito[] Hitos);

public static class ProyectorDeHitos
{
    private static readonly HashSet<string> Iniciales = [
        "OfertaEmitida","OfertaAceptada","BecaOtorgada","BecaActivada","CartaEmitida","CartaDeOtorgamientoEmitida",
        "CompromisoCargado","CompromisoAprobado","CompromisoRechazado"];
    private static readonly HashSet<string> Visibles = [
        .. Iniciales, "BecaSuspendida","BecaReactivada","BecaRevocada","BecaConcluida","FechaDeRevisionModificada",
        "ReporteAcademicoRecibido","ReporteAcademicoTardio","ReporteAcademicoNoEntregado",
        "ReporteAcademicoCertificadoPorUniversidad","DiscrepanciaDeReporteDetectada","RetiroUniversitarioInformado",
        "PermanenciaCumplida","PermanenciaIncumplida","LlamadoDeAtencionRegistrado","ConsecuenciaConfirmada",
        "ConsecuenciaAjustada","ConsecuenciaDescartada","RenovacionSolicitada","RenovacionAprobada",
        "RenovacionRechazada","BecaRenovada","RenovacionNoSolicitada","SolicitudTardiaAutorizada",
        "PausaSolicitada","SolicitudDePausaRetirada","PausaAprobada","PausaRechazada","PausaNoAplicada",
        "DesembolsoProgramado","DesembolsoPagado","DesembolsoDetenido","DesembolsoReanudado","DesembolsoCancelado",
        "DesembolsoDevuelto","DesembolsoFallido","DesembolsoReprogramado","DatosDePagoRegistrados",
        "CalendarioDeDesembolsosProgramado","BecarioDebeRegistrarDatosDePago","DatosDePagoActualizados"];
    private static readonly HashSet<string> Internos = [
        "ConsultaAUniversidadFallida","BecarioNoReconocidoPorUniversidad","DatosAcademicosInvalidosRecibidos",
        "PresupuestoReservado","ReservaDePresupuestoRechazada","PagoPosteriorAlCambioDeEstado"];

    // Solo textos locales operativos. Nunca reproducir texto libre de una fuente externa ni secuencias bancarias.
    private static string? Seguro(string? valor) =>
        string.IsNullOrWhiteSpace(valor) || valor.Length > 1000 ||
        Regex.IsMatch(valor, @"(?:\d[\s-]?){8,}|://|[\\@]|cuenta|banc|iban|swift|tarjeta|firebase|diagn[oó]st|m[eé]dic|salud", RegexOptions.IgnoreCase)
            ? null : valor;

    public static bool Permite(Referencia d, NivelDeDetalle nivel) =>
        nivel is NivelDeDetalle.Becario or NivelDeDetalle.Coordinador &&
        d.Clase is "constancia" or "justificante" or "compromiso" or "carta";

    private static Hito Proyectar(Hecho h, NivelDeDetalle nivel, bool local)
    {
        var titular = nivel == NivelDeDetalle.Becario;
        var conocido = Visibles.Contains(h.Tipo) || Internos.Contains(h.Tipo);
        var tipo = conocido ? h.Tipo : "EventoRegistrado";
        var titulo = tipo switch
        {
            "BecaReactivada" => "Beca reactivada tras verificar la matrícula",
            "ReporteAcademicoRecibido" => "Reporte académico recibido",
            "FechaDeRevisionModificada" => "Fecha de revisión modificada",
            "LlamadoDeAtencionRegistrado" => "Llamado de atención registrado",
            _ => Regex.Replace(tipo, "(?<!^)[A-Z]", m => " " + m.Value.ToLowerInvariant())
                .Replace("renovacion", "renovación").Replace("Renovacion", "Renovación")
                .Replace("academico", "académico")
        };
        var raiz = titular ? "mi-beca" : $"becas/{h.BecaId}";
        var documentos = (local && conocido ? h.Adjuntos ?? [] : []).Where(d => Permite(d, nivel))
            .Select(d => new Documento(d.Id, d.Clase,
                $"/api/seguimiento/{raiz}/linea-de-tiempo/{h.EventoId}/documentos/{d.Id}" +
                (titular ? $"?becaId={h.BecaId}" : ""))).ToArray();
        var rol = h.ActorRol is "Coordinador" or "Direccion" or "AdministradorFinanciero" or "Sistema" or
            "Becario" or "Integracion" or "Universidad" ? h.ActorRol : "Responsable";
        var personal = conocido && !titular;
        return new(h.EventoId, tipo, h.Instante, titulo,
            PeriodoAcademico.Crear(h.Periodo).EsExito ? h.Periodo : null,
            local && tipo is "BecaSuspendida" or "BecaRevocada" ? Seguro(h.Motivo) : null,
            local && tipo == "BecaSuspendida" ? Seguro(h.AccionEsperada) : null, documentos,
            personal && h.ActorId.HasValue ? new(h.ActorId, rol) : null,
            personal && local ? Seguro(h.Justificacion) : null);
    }

    public static Cronologia Proyectar(FichaBeca b, Hecho[] propios, FuenteExterna externa,
        NivelDeDetalle nivel, string? tipo, string? periodo)
    {
        var eventos = propios.Select(h => (h, local: true)).Concat(externa.Hitos.Select(h => (h, local: false)))
            .Where(x => x.h.BecaId == b.Id && x.h.EventoId != Guid.Empty).DistinctBy(x => x.h.EventoId)
            .OrderBy(x => x.h.Instante).ThenBy(x => x.h.Tipo switch
            {
                "OfertaEmitida" => 0, "OfertaAceptada" => 1, "BecaOtorgada" => 2,
                "PausaAprobada" or "CompromisoAprobado" or "RenovacionAprobada" => 3, _ => 4
            }).ThenBy(x => x.h.EventoId).ToArray();
        string? paso = null;
        if (eventos.Length > 0 && eventos.All(x => Iniciales.Contains(x.h.Tipo)))
        {
            if (b.Estado == "Otorgada" && b.CompromisoExigido && !b.CompromisoAprobado)
                paso = eventos.LastOrDefault(x => x.h.Tipo.StartsWith("Compromiso", StringComparison.Ordinal)).h?.Tipo
                    == "CompromisoCargado" ? "Esperar la revisión del compromiso" : "Entregar el compromiso";
            if (b.Estado == "Activa")
                paso = externa.Parcial ? "Verificar los datos de pago" : "Registrar datos de pago";
        }
        var hitos = eventos.Where(x => nivel != NivelDeDetalle.Becario || Visibles.Contains(x.h.Tipo))
            .Select(x => Proyectar(x.h, nivel, x.local))
            .Where(h => (tipo == null || tipo == h.Tipo) && (periodo == null || periodo == h.Periodo)).ToArray();
        return new(b.Id, b.Estado, b.PeriodoActual, externa.Parcial,
            externa.Parcial ? "Algunos acontecimientos de la beca no están disponibles temporalmente." : null, paso, hitos);
    }
}
