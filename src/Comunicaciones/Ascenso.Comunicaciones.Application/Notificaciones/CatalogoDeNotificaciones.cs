using System.Globalization;
using System.Text.Json;

namespace Ascenso.Comunicaciones.Application.Notificaciones;

/// <summary>Lo que el catálogo pide notificar por un evento: tipo, destinatario y contenido.</summary>
public sealed record SolicitudDeNotificacion(
    string Tipo, DestinatarioSolicitado Destinatario, string QueOcurrio, string? AccionEsperada, DateTimeOffset? FechaLimite,
    string Enlace, Guid? ProgramaId);

/// <summary>
/// Catálogo de notificaciones de hitos (HU-62; docs/ddd/area-6/15-eventos-de-dominio.md §3) y traductor de los eventos
/// de las otras áreas (ACL): es el único lugar que conoce sus nombres y campos. Usa los eventos que esas áreas ya
/// publican hoy, con sus nombres reales (p. ej. "OfertaEmitida" del Área 3). Ningún texto lleva datos socioeconómicos.
/// Un evento fuera del catálogo no genera notificaciones.
/// </summary>
public sealed class CatalogoDeNotificaciones
{
    public const string TipoDestinatarioSinCorreo = "DestinatarioSinCorreo";
    public const string BecaRevocada = "BecaRevocada";
    public const string ResumenDeCancelaciones = "DesembolsosCanceladosPorFinDeBeca";
    public const string PagoPosterior = "PagoPosteriorAlCambioDeEstado";

    public static bool EsAvisoDeFinOConciliacion(string tipo) =>
        tipo is BecaRevocada or ResumenDeCancelaciones or PagoPosterior;

    public const string BecaReactivada = "BecaReactivada";
    public const string ResumenDeReanudaciones = "DesembolsosReanudadosPorReactivacion";
    public const string BecaSuspendida = "BecaSuspendida";
    public const string ResumenDeDetenciones = "DesembolsosDetenidosPorSuspension";
    public const string RevisionDeSuspensionVencida = "RevisionDeSuspensionVencida";

    public static bool EsAvisoDeSuspension(string tipo) =>
        tipo is BecaReactivada or ResumenDeReanudaciones or BecaSuspendida or ResumenDeDetenciones or RevisionDeSuspensionVencida;

    private delegate IEnumerable<SolicitudDeNotificacion> Traduccion(Lector evento);

    private readonly Dictionary<string, (string Titulo, Traduccion Traducir)> _entradas = new(StringComparer.Ordinal);

    public CatalogoDeNotificaciones()
    {
        AgregarHitosDePostulaciones();
        AgregarFinDeBecaYConciliacion();
        Agregar(RevisionDeSuspensionVencida, "Revisión de suspensión vencida", e =>
        {
            var texto = $"Venció la revisión de la suspensión de {e.Texto("nombreDelBecario")} en {e.Texto("nombreDelPrograma")}. " +
                $"Motivo: {e.Texto("motivo")}. {e.Entero("diasSuspendida")} días suspendida.";
            var aviso = Para(e, DestinatarioSolicitado.Usuario(e.Id("coordinadorId")), texto,
                e.TextoOpcional("accionEsperada"), null, e.Texto("enlace"));
            return e.Booleano("informarADireccion")
                ? [aviso, aviso with { Destinatario = DestinatarioSolicitado.ConRol("Direccion") }]
                : [aviso];
        });
        Agregar(BecaSuspendida, "Suspensión de su beca", e =>
        {
            var revision = e.Booleano("revisionIndefinida") ? "Revisión indefinida."
                : $"Fecha de revisión: {e.FechaTexto("fechaDeRevision")}.";
            return [Para(e, DestinatarioSolicitado.Becario(e.Id("becarioId")),
                $"Se suspendió su beca. Motivo: {e.Texto("motivo")}. {revision}", e.Texto("accionEsperada"),
                null, $"/becas/{e.Id("becaId")}")];
        });
        Agregar(BecaReactivada, "Reactivación de su beca", e =>
            [Para(e, DestinatarioSolicitado.Becario(e.Id("becarioId")),
                $"Se reactivó su beca para el periodo {e.Texto("periodoVigente")}.", null, null, $"/becas/{e.Id("becaId")}")]);
        Agregar(ResumenDeReanudaciones, "Desembolsos reanudados", e =>
        {
            var detalles = e.Lista("desembolsos").Select(d =>
                $"{d.Id("desembolsoId")} (calendario {d.Id("calendarioId")}, {d.FechaTexto("fechaProgramada")}, {d.Monto("monto")} {d.Texto("moneda")})").ToList();
            if (detalles.Count == 0) return [];
            return [Para(e, DestinatarioSolicitado.ConRol("AdministradorFinanciero"),
                $"Desembolsos reanudados de la beca {e.Id("becaId")}:\n{string.Join("\n", detalles)}",
                "Revise las fechas programadas y ajústelas si corresponde.", null, "/desembolsos")];
        });
        Agregar(ResumenDeDetenciones, "Desembolsos detenidos por suspensión", e =>
        {
            var detalles = e.Lista("desembolsos").Select(d =>
                $"{d.Id("desembolsoId")} (calendario {d.Id("calendarioId")}, {d.FechaTexto("fechaProgramada")}, {d.Monto("monto")} {d.Texto("moneda")})").ToList();
            if (detalles.Count == 0) return [];
            return [Para(e, DestinatarioSolicitado.ConRol("AdministradorFinanciero"),
                $"Desembolsos detenidos de la beca {e.Id("becaId")}:\n{string.Join("\n", detalles)}",
                null, null, "/desembolsos")];
        });
        // ── Área 2 · Evaluación ────────────────────────────────────────────────────────────────────────────────
        Agregar("PostulacionRechazada", "Resultado de su postulación", e => new[]
        {
            Para(e, DestinatarioSolicitado.Postulante(e.Id("postulanteId")),
                e.TextoOpcional("motivo") is { } motivo
                    ? $"Su postulación no fue aprobada: {motivo}."
                    : "Su postulación no fue aprobada: el puntaje consolidado quedó por debajo del puntaje mínimo de aprobación.",
                null, null, "/postulaciones")
        });
        Agregar("EvaluacionAdicionalSolicitada", "Evaluación adicional asignada", e => new[]
        {
            Para(e, DestinatarioSolicitado.Usuario(e.Id("evaluadorId")), "Se le asignó una evaluación adicional de una postulación.",
                "Envíe su evaluación", e.FechaOpcional("fechaLimite"), "/comite/evaluaciones")
        });
        Agregar("EvaluacionAdicionalVencida", "Evaluación adicional vencida", e => new[]
        {
            Para(e, DestinatarioSolicitado.CoordinadorDe(e.Id("programaId")),
                "Una evaluación adicional venció sin que el evaluador la enviara.",
                "Pida otra evaluación adicional o confirme el puntaje con una justificación", null, "/evaluacion/discrepancias")
        });
        Agregar("RankingConsolidado", "Ranking con discrepancias", e => e.Entero("cantidadDeDiscrepancias") > 0
            ? new[]
            {
                Para(e, DestinatarioSolicitado.CoordinadorDe(e.Id("programaId")),
                    $"El ranking del ciclo se consolidó con {e.Entero("cantidadDeDiscrepancias")} discrepancia(s) entre evaluadores.",
                    "Resuelva las discrepancias antes de emitir el ranking", null, "/evaluacion/ranking")
            }
            : Array.Empty<SolicitudDeNotificacion>());
        Agregar("ListaDeEsperaConformada", "Lista de espera", e => e.Lista("entradas").Select(entrada =>
            Para(e, DestinatarioSolicitado.Postulante(entrada.Id("postulanteId")),
                $"Quedó en la posición {entrada.Entero("posicion")} de la lista de espera, vigente hasta el {e.FechaTexto("vigenciaHasta")}. " +
                "Si se libera un cupo, la Fundación le avisará.",
                null, null, "/postulaciones")));
        Agregar("PostulanteDeListaDeEsperaPropuesto", "Cupo liberado en la lista de espera", e => new[]
        {
            Para(e, DestinatarioSolicitado.CoordinadorDe(e.Id("programaId")),
                $"Se liberó un cupo y corresponde a la posición {e.Entero("posicion")} de la lista de espera.",
                "Emita la carta de otorgamiento en Programas para esa postulación", null, "/programas/ofertas")
        });
        Agregar("CupoReintegradoPorListaVacia", "Cupo reintegrado", e => new[]
        {
            Para(e, DestinatarioSolicitado.CoordinadorDe(e.Id("programaId")),
                "Se reintegraron un cupo y su presupuesto al programa porque la lista de espera está vacía.", null, null, "/programas")
        });
        Agregar("PresupuestoLiberadoInsuficienteParaListaDeEspera", "Caso límite en la lista de espera", e => new[]
        {
            Para(e, DestinatarioSolicitado.CoordinadorDe(e.Id("programaId")),
                "El monto liberado no alcanza para la primera postulación de la lista de espera.",
                "Evalúe el caso límite", null, "/evaluacion/lista-de-espera")
        });
        Agregar("ListaDeEsperaCerrada", "Lista de espera cerrada", e => new[]
        {
            Para(e, DestinatarioSolicitado.CoordinadorDe(e.Id("programaId")),
                $"La lista de espera se cerró al vencer su vigencia; {e.Entero("cantidadDeRechazadas")} postulación(es) quedaron rechazadas.",
                null, null, "/evaluacion/lista-de-espera")
        });

        // ── Área 3 · Programas y Fondos ────────────────────────────────────────────────────────────────────────
        Agregar("OfertaEmitida", "Oferta de beca", e => new[]
        {
            Para(e, DestinatarioSolicitado.Postulante(e.Id("postulanteId")), "La Fundación le otorgó una beca.",
                "Acepte o rechace la oferta", e.FechaOpcional("fechaLimiteDeRespuesta"), $"/ofertas/{e.Id("ofertaId")}")
        });
        Agregar("OfertaAceptada", "Oferta aceptada", e => new[]
        {
            Para(e, DestinatarioSolicitado.Postulante(e.Id("postulanteId")), "Aceptó la oferta de beca. ¡Bienvenido al programa!",
                null, null, "/becas"),
            Para(e, DestinatarioSolicitado.CoordinadorDe(e.Id("programaId")), "Un postulante aceptó la oferta de beca.", null, null, "/programas/ofertas")
        });
        Agregar("OfertaRechazada", "Oferta rechazada", e => new[]
        {
            Para(e, DestinatarioSolicitado.Postulante(e.Id("postulanteId")), "Registramos que rechazó la oferta de beca.", null, null, "/postulaciones"),
            Para(e, DestinatarioSolicitado.CoordinadorDe(e.Id("programaId")), "Un postulante rechazó la oferta de beca.", null, null, "/programas/ofertas")
        });
        Agregar("OfertaExpirada", "Oferta vencida", e => new[]
        {
            Para(e, DestinatarioSolicitado.Postulante(e.Id("postulanteId")), "La oferta de beca venció sin respuesta.", null, null, "/postulaciones"),
            Para(e, DestinatarioSolicitado.CoordinadorDe(e.Id("programaId")), "Una oferta de beca venció sin respuesta del postulante.",
                null, null, "/programas/ofertas")
        });
        Agregar("CompromisoRequerido", "Compromiso del becario", e => new[]
        {
            Para(e, DestinatarioSolicitado.Becario(e.Id("becarioId")), "Debe entregar el compromiso del becario firmado.",
                "Cargue el compromiso firmado", e.FechaOpcional("fechaLimiteDeEntrega"), $"/becas/{e.Id("becaId")}/compromiso")
        });
        Agregar("CompromisoRechazado", "Compromiso rechazado", e => new[]
        {
            Para(e, DestinatarioSolicitado.Becario(e.Id("becarioId")), $"Su compromiso fue rechazado: {e.Texto("motivo")}.",
                "Cargue una nueva versión del compromiso", e.FechaOpcional("fechaLimiteDeEntrega"), $"/becas/{e.Id("becaId")}/compromiso")
        });
        Agregar("CompromisoCargado", "Compromiso por revisar", e => new[]
        {
            Para(e, DestinatarioSolicitado.Usuario(e.Id("coordinadorId")), "Un becario cargó su compromiso.",
                "Revise el compromiso", null, "/programas/compromisos")
        });
        Agregar("CompromisoAprobado", "Compromiso aprobado", e => new[]
        {
            Para(e, DestinatarioSolicitado.Becario(e.Id("becarioId")), "Su compromiso fue aprobado.", null, null, $"/becas/{e.Id("becaId")}")
        });
        Agregar("CompromisoNoEntregadoATiempo", "Compromiso no entregado", e => new[]
        {
            Para(e, DestinatarioSolicitado.Usuario(e.Id("coordinadorId")), "Un becario no entregó su compromiso antes de la fecha límite.",
                null, null, "/programas/compromisos")
        });

        // ── Área 4 · Desembolsos ───────────────────────────────────────────────────────────────────────────────
        Agregar("CalendarioDeDesembolsosProgramado", "Calendario de desembolsos", e => new[]
        {
            Para(e, DestinatarioSolicitado.Becario(e.Id("becarioId")),
                $"Se programó su calendario de desembolsos del periodo {e.Texto("periodo")}: {e.Entero("cantidadDeDesembolsos")} desembolso(s).",
                null, null, "/becas/desembolsos")
        });
        Agregar("BecarioDebeRegistrarDatosDePago", "Registre sus datos de pago", e => new[]
        {
            Para(e, DestinatarioSolicitado.Becario(e.Id("becarioId")), "Su beca está lista para recibir desembolsos.",
                "Registre sus datos de pago", null, "/becas/datos-de-pago")
        });
        Agregar("DesembolsoPagado", "Desembolso pagado", e => new[]
        {
            Para(e, DestinatarioSolicitado.Becario(e.Id("becarioId")), $"Se pagó un desembolso de {e.Monto("monto")} {e.Texto("moneda")}.",
                null, null, "/becas/desembolsos")
        });
        Agregar("DesembolsoFallido", "Desembolso no pagado", e => new[]
        {
            Para(e, DestinatarioSolicitado.Becario(e.Id("becarioId")), $"Un desembolso no se pudo pagar: {e.Texto("motivo")}.",
                e.TextoOpcional("accionEsperada") ?? "Verifique sus datos de pago", null, "/becas/datos-de-pago")
        });
        Agregar("DesembolsoDevuelto", "Desembolso devuelto", e => new[]
        {
            Para(e, DestinatarioSolicitado.Becario(e.Id("becarioId")), $"El banco devolvió un desembolso: {e.Texto("motivo")}.",
                e.TextoOpcional("accionEsperada") ?? "Verifique sus datos de pago", null, "/becas/datos-de-pago")
        });
        Agregar("DatosDePagoModificados", "Datos de pago modificados", e => new[]
        {
            Para(e, DestinatarioSolicitado.Becario(e.Id("becarioId")),
                $"Se modificaron sus datos de pago: ahora la cuenta termina en {e.Texto("ultimosCuatroNuevo")}.",
                "Si usted no hizo este cambio, comuníquese con la Fundación", null, "/becas/datos-de-pago")
        });
        // HU-40 (RD-25): solo los últimos 4 dígitos; si la cuenta es de tercero, también avisa a Finanzas.
        Agregar("DatosDePagoRegistrados", "Datos de pago registrados", e =>
        {
            var ultimosCuatro = e.Texto("ultimosCuatro");
            var cuentaDeTercero = e.Booleano("titularTerceroConfirmado");
            var solicitudes = new List<SolicitudDeNotificacion>
            {
                Para(e, DestinatarioSolicitado.Becario(e.Id("becarioId")),
                    cuentaDeTercero
                        ? $"Se registraron sus datos de pago para una cuenta de tercero terminada en {ultimosCuatro}."
                        : $"Se registraron sus datos de pago: la cuenta termina en {ultimosCuatro}.",
                    "Si usted no registró estos datos, comuníquese con la Fundación", null, "/becas/datos-de-pago")
            };
            if (cuentaDeTercero)
                solicitudes.Add(Para(e, DestinatarioSolicitado.ConRol("AdministradorFinanciero"),
                    $"Se registró una cuenta de tercero terminada en {ultimosCuatro} para un becario.",
                    null, null, "/desembolsos"));
            return solicitudes;
        });
        // HU-50: nunca se incluye una URL firmada; solo el formato, la fecha de corte y si hay archivo.
        Agregar("ReporteFinancieroListo", "Reporte financiero listo", e =>
        {
            var archivoDisponible = e.Booleano("archivoDisponible");
            var texto = $"Su reporte financiero en formato {e.Texto("formato").ToUpperInvariant()} con fecha de corte " +
                $"{e.FechaTexto("fechaDeCorte")} está listo. " +
                (archivoDisponible ? "El archivo está disponible para descarga." : "El archivo no está disponible.");
            return [Para(e, DestinatarioSolicitado.Usuario(e.Id("usuarioId")), texto,
                archivoDisponible ? "Descargue el reporte financiero" : null, null,
                $"/desembolsos/reportes/{e.Id("reporteId")}")];
        });
        Agregar("DesembolsoReprogramado", "Desembolso reprogramado", e => new[]
        {
            Para(e, DestinatarioSolicitado.Becario(e.Id("becarioId")),
                $"Su desembolso de {e.Monto("monto")} {e.Texto("moneda")} fue reprogramado para el " +
                $"{e.FechaTexto("fechaProgramada")}.",
                null, null, "/becas/desembolsos")
        });

        // ── Área 5 · Gestión de Becas (seguimiento académico y renovación; nunca exponer promedio) ───────────────
        Agregar("ReporteAcademicoRecibido", "Reporte académico recibido", e => new[]
        {
            Para(e, DestinatarioSolicitado.Becario(e.Id("becarioId")),
                $"Recibimos su reporte académico del periodo {e.Texto("periodo")}.",
                null, null, $"/becas/{e.Id("becaId")}/seguimiento")
        });
        Agregar("ReporteAcademicoTardio", "Reporte académico entregado fuera de plazo", e => new[]
        {
            Para(e, ResponsableDeBeca(e),
                $"El becario entregó su reporte académico del periodo {e.Texto("periodo")} fuera de plazo.",
                "Revise el seguimiento académico de la beca", null, $"/becas/{e.Id("becaId")}/seguimiento")
        });
        Agregar("ReporteAcademicoCertificadoPorUniversidad", "Reporte académico certificado por la universidad", e =>
        {
            var pendientes = e.Textos("pendientes");
            var texto = $"La universidad certificó su reporte académico del periodo {e.Texto("periodo")}.";
            if (pendientes.Length > 0)
                texto += $" Condiciones pendientes: {string.Join(", ", pendientes)}.";
            return new[]
            {
                Para(e, DestinatarioSolicitado.Becario(e.Id("becarioId")), texto,
                    pendientes.Length > 0 ? "Revise las condiciones pendientes de su seguimiento académico" : null,
                    null, $"/becas/{e.Id("becaId")}/seguimiento")
            };
        });
        Agregar("RenovacionSolicitada", "Renovación de beca solicitada", e =>
        {
            var becaId = e.Id("becaId");
            var texto = $"Se solicitó la renovación de su beca para el periodo {e.Texto("periodo")}.";
            var enlace = $"/becas/{becaId}/renovacion";
            var solicitudes = new List<SolicitudDeNotificacion>();
            if (!e.Tiene("avisarBecario") || e.Booleano("avisarBecario"))
                solicitudes.Add(Para(e, DestinatarioSolicitado.Becario(e.Id("becarioId")), texto, null, null, enlace));
            if (!e.Tiene("avisarCoordinador") || e.Booleano("avisarCoordinador"))
                solicitudes.Add(Para(e, ResponsableDeBeca(e), texto, null, null, enlace));
            if (e.Booleano("informarADireccion"))
                solicitudes.Add(Para(e, DestinatarioSolicitado.ConRol("Direccion"), texto, null, null, enlace));
            return solicitudes;
        });
        Agregar("RenovacionAprobada", "Renovación de beca aprobada", e => new[]
        {
            Para(e, DestinatarioSolicitado.Becario(e.Id("becarioId")),
                $"Se aprobó la renovación de su beca para el periodo {e.Texto("periodo")}.",
                null, null, $"/becas/{e.Id("becaId")}")
        });
        Agregar("ReservaDePresupuestoRechazada", "Reserva de presupuesto rechazada", e => new[]
        {
            Para(e, ResponsableDeBeca(e),
                $"Se rechazó la reserva de presupuesto para la renovación del periodo {e.Texto("periodo")}. " +
                $"Motivo: {e.Texto("motivo")}.",
                "Revise la disponibilidad presupuestaria con la Dirección", null,
                $"/becas/{e.Id("becaId")}/renovacion")
        });
        Agregar("ConsecuenciaDescartada", "Consecuencia descartada", e =>
        {
            if (e.Tiene("avisarBecario") && !e.Booleano("avisarBecario")) return [];
            var becaId = e.Id("becaId");
            return
            [
                Para(e, DestinatarioSolicitado.Becario(e.Id("becarioId")),
                    $"Se descartó la consecuencia '{e.Texto("original")}' para su beca del periodo {e.Texto("periodo")}.",
                    null, null, $"/becas/{becaId}/seguimiento")
            ];
        });
        Agregar("RenovacionRechazada", "Renovación de beca rechazada", e => new[]
        {
            Para(e, DestinatarioSolicitado.Becario(e.Id("becarioId")),
                $"Se rechazó su solicitud de renovación de la beca para el periodo {e.Texto("periodo")}. " +
                $"Motivo: {e.Texto("motivo")}.",
                null, null, $"/becas/{e.Id("becaId")}/renovacion")
        });
        Agregar("RenovacionNoSolicitada", "Renovación no solicitada", e =>
        {
            var becaId = e.Id("becaId");
            var periodo = e.Texto("periodo");
            var enlace = $"/becas/{becaId}/renovacion";
            return
            [
                Para(e, DestinatarioSolicitado.Becario(e.Id("becarioId")),
                    $"No se solicitó la renovación de su beca para el periodo {periodo}.",
                    "Comuníquese con la Fundación si desea renovar", null, enlace),
                Para(e, ResponsableDeBeca(e),
                    $"El becario no solicitó la renovación de su beca para el periodo {periodo}.",
                    "Revise el caso de la renovación", null, enlace)
            ];
        });
        Agregar("SolicitudTardiaAutorizada", "Solicitud tardía de renovación autorizada", e =>
        {
            var becaId = e.Id("becaId");
            var destinatario = e.IdOpcional("becarioId") is { } becarioId
                ? DestinatarioSolicitado.Becario(becarioId)
                : DestinatarioSolicitado.TitularDeBeca(becaId);
            return
            [
                Para(e, destinatario, "Se autorizó su solicitud tardía de renovación de beca.",
                    "Presente su solicitud de renovación", e.FechaOpcional("plazo"), $"/becas/{becaId}/renovacion")
            ];
        });
        Agregar("AvisoDeConclusion", "Aviso de conclusión de beca", e =>
        {
            var becaId = e.Id("becaId");
            var aviso = e.Texto("aviso");
            var rol = e.TextoOpcional("rol");
            var vence = e.FechaOpcional("vence");
            var financiero = string.Equals(rol, "AdministradorFinanciero", StringComparison.OrdinalIgnoreCase);
            var destinatario = financiero
                ? DestinatarioSolicitado.ConRol("AdministradorFinanciero")
                : ResponsableDeBeca(e);
            var texto = $"Aviso de conclusión de la beca {becaId}: {aviso}." +
                (vence is { } v ? $" Vence el {v.ToOffset(TimeSpan.FromHours(-4)):dd/MM/yyyy}." : string.Empty);
            return
            [
                Para(e, destinatario, texto,
                    financiero ? "Revise los pagos programados de la beca" : "Revise la conclusión de la beca",
                    vence, financiero ? "/desembolsos" : $"/becas/{becaId}")
            ];
        });
        Agregar("BecaConcluida", "Beca concluida", e =>
        {
            var becaId = e.Id("becaId");
            var periodo = e.Texto("periodo");
            var causa = e.Texto("causa");
            return
            [
                Para(e, DestinatarioSolicitado.Becario(e.Id("becarioId")),
                    $"Su beca del periodo {periodo} concluyó. Causa: {causa}.", null, null, $"/becas/{becaId}"),
                Para(e, DestinatarioSolicitado.ConRol("Direccion"),
                    $"La beca {becaId} concluyó en el periodo {periodo}. Causa: {causa}.", null, null, $"/becas/{becaId}"),
                Para(e, DestinatarioSolicitado.ConRol("AdministradorFinanciero"),
                    $"La beca {becaId} concluyó en el periodo {periodo}. Causa: {causa}. No autorice nuevos pagos.", null, null, "/desembolsos")
            ];
        });
        Agregar("PausaSolicitada", "Solicitud de pausa", e =>
        {
            var becaId = e.Id("becaId");
            var inicio = e.FechaTexto("inicio");
            var fin = e.FechaTexto("fin");
            var urgente = e.Booleano("urgente") ? " urgente" : string.Empty;
            var enlace = $"/becas/{becaId}/pausas";
            return
            [
                Para(e, DestinatarioSolicitado.Becario(e.Id("becarioId")),
                    $"Se solicitó una pausa{urgente} de su beca del {inicio} al {fin}.", null, null, enlace),
                Para(e, ResponsableDeBeca(e),
                    $"Un becario solicitó una pausa{urgente} de su beca del {inicio} al {fin}.",
                    "Revise la solicitud de pausa", null, enlace)
            ];
        });
        Agregar("SolicitudDePausaRetirada", "Solicitud de pausa retirada", e =>
        {
            var becaId = e.Id("becaId");
            var enlace = $"/becas/{becaId}/pausas";
            return
            [
                Para(e, DestinatarioSolicitado.Becario(e.Id("becarioId")),
                    "Se retiró su solicitud de pausa.", null, null, enlace),
                Para(e, ResponsableDeBeca(e),
                    "El becario retiró su solicitud de pausa.", null, null, enlace)
            ];
        });
        Agregar("PausaAprobada", "Pausa aprobada", e =>
        {
            var becaId = e.Id("becaId");
            var inicio = e.FechaTexto("inicio");
            var fin = e.FechaTexto("fin");
            var accion = e.TextoOpcional("accionEsperada");
            return
            [
                Para(e, DestinatarioSolicitado.Becario(e.Id("becarioId")),
                    $"Se aprobó su pausa de la beca del {inicio} al {fin}.", accion, null, $"/becas/{becaId}/pausas"),
                Para(e, DestinatarioSolicitado.ConRol("AdministradorFinanciero"),
                    $"Se aprobó la pausa de la beca {becaId} del {inicio} al {fin}.",
                    "Revise los desembolsos programados", null, "/desembolsos")
            ];
        });
        Agregar("PausaRechazada", "Pausa rechazada", e => new[]
        {
            Para(e, DestinatarioSolicitado.Becario(e.Id("becarioId")),
                $"Se rechazó su solicitud de pausa. Motivo: {e.Texto("motivo")}.",
                null, null, $"/becas/{e.Id("becaId")}/pausas")
        });
        Agregar("PausaNoAplicada", "Pausa no aplicada", e => new[]
        {
            Para(e, ResponsableDeBeca(e),
                $"No se pudo aplicar la pausa de la beca {e.Id("becaId")} del {e.FechaTexto("inicio")} al {e.FechaTexto("fin")}. " +
                $"Causa: {e.Texto("causa")}.",
                "Revise la solicitud de pausa", null, $"/becas/{e.Id("becaId")}/pausas")
        });

        // ── Área 6 · Reportería ─────────────────────────────────────────────────────────────────────────────────
        // HU-67: confirmación al becario de lo que decidió sobre su presentación al donante (CA-67.2).
        Agregar("ConsentimientoOtorgado", "Consentimiento registrado", e => new[]
        {
            Para(e, DestinatarioSolicitado.Becario(e.Id("becarioId")),
                $"Registramos su consentimiento: los donantes de su programa podrán ver {e.ListaEnTexto("datosAutorizados")}. Puede retirarlo cuando quiera.",
                null, null, "/becas/privacidad")
        });
        Agregar("ConsentimientoRetirado", "Consentimiento retirado", e => new[]
        {
            Para(e, DestinatarioSolicitado.Becario(e.Id("becarioId")),
                "Retiró su consentimiento: desde ahora no aparecerá de forma individual en los reportes a los donantes.",
                null, null, "/becas/privacidad")
        });

        // ── Área 6 · Auditoría (Reportería) ────────────────────────────────────────────────────────────────────
        // HU-72: aviso al solicitante cuando su paquete para auditoría externa terminó (CA-72.2, FA-1, FA-2).
        Agregar("ExportacionParaAuditoriaGenerada", "Paquete de auditoría listo", e => new[]
        {
            Para(e, DestinatarioSolicitado.Usuario(e.Id("solicitanteId")),
                e.EnteroOpcional("documentosFaltantes") is > 0 and var faltantes
                    ? $"Su paquete de auditoría está listo, pero {faltantes} documento(s) no se pudieron incluir: están en faltantes.csv."
                    : "Su paquete de auditoría está listo.",
                "Descárguelo antes de que venza el enlace", e.FechaOpcional("venceEn"),
                $"/reporteria/auditoria/exportaciones/{e.Id("exportacionParaAuditoriaId")}")
        });
        Agregar("ExportacionParaAuditoriaSinDatos", "Paquete de auditoría sin datos", e => new[]
        {
            Para(e, DestinatarioSolicitado.Usuario(e.Id("solicitanteId")),
                "No existen registros para los filtros seleccionados: no se generó el paquete de auditoría.", null, null,
                "/reporteria/auditoria/exportaciones")
        });
        Agregar("ExportacionParaAuditoriaFallida", "Paquete de auditoría no generado", e => new[]
        {
            Para(e, DestinatarioSolicitado.Usuario(e.Id("solicitanteId")), $"No se pudo generar su paquete de auditoría: {e.Texto("motivo")}",
                "Regenere la exportación", null, $"/reporteria/auditoria/exportaciones/{e.Id("exportacionParaAuditoriaId")}")
        });
        // HU-70 CA-70.5: la verificación diaria detectó un sello que no coincide; alerta a la Dirección.
        Agregar("IntegridadDeBitacoraComprometida", "Alerta: integridad de bitácora comprometida", e =>
        {
            var secuencia = e.EnteroLargo("secuencia");
            var registroAfectado = e.IdOpcional("registroAfectadoId");
            var texto = $"La verificación de integridad de la bitácora detectó una alteración en la secuencia {secuencia}" +
                (registroAfectado is { } registro ? $" (registro afectado {registro})" : string.Empty) +
                $". Motivo: {e.Texto("motivo")}.";
            return [Para(e, DestinatarioSolicitado.ConRol("Direccion"), texto,
                "Revise de inmediato la bitácora de auditoría y el registro afectado", null, "/auditoria/bitacora")];
        });

        Agregar("ReporteDeImpactoEnviado", "Reporte de impacto de su aporte", e => new[]
        {
            Para(e, DestinatarioSolicitado.Donante(e.Id("donanteId"), e.TextoOpcional("nombreDelDonante"), e.Texto("correo")),
                $"La Fundación ASCENSO le comparte el reporte de impacto de su aporte en el periodo {e.Texto("periodo")}. "
                + $"Descárguelo en {e.Texto("enlace")}"
                + (e.FechaOpcional("venceEn") is { } vence ? $" (disponible hasta el {vence.ToOffset(TimeSpan.FromHours(-4)):dd/MM/yyyy})." : "."),
                null, null, "/")
        });
        Agregar("ReporteDeImpactoGeneradoSinEnvio", "Reporte de impacto sin enviar", e => new[]
        {
            Para(e, e.IdOpcional("solicitanteId") is { } solicitante
                    ? DestinatarioSolicitado.Usuario(solicitante) : DestinatarioSolicitado.ConRol("Direccion"),
                $"El reporte de impacto del periodo {e.Texto("periodo")} se generó, pero no se envió: el donante no tiene un correo válido.",
                "Actualice el contacto del donante y reenvíe o descargue el reporte", null,
                $"/reporteria/reportes-de-impacto/{e.Id("reporteDeImpactoId")}")
        });
        // HU-69: solo se avisa la exportación grande que se generó en segundo plano (FA-1); la inmediata se descarga al momento.
        Agregar("ReporteInstitucionalExportado", "Consolidado institucional listo", e => e.Booleano("enSegundoPlano")
            ? new[]
            {
                Para(e, DestinatarioSolicitado.Usuario(e.Id("solicitanteId")),
                    $"La exportación del consolidado institucional ({e.Texto("formato").ToUpperInvariant()}, periodo {e.Texto("periodo")}) está lista.",
                    "Descargue el archivo", null,
                    $"/reporteria/consolidado-institucional/exportaciones/{e.Id("exportacionDeReporteId")}")
            }
            : Array.Empty<SolicitudDeNotificacion>());
        Agregar("ExportacionDeReporteFallida", "No se pudo exportar el consolidado", e => new[]
        {
            Para(e, DestinatarioSolicitado.Usuario(e.Id("solicitanteId")),
                "No se pudo generar la exportación del consolidado institucional.",
                "Vuelva a solicitarla; si se repite, avise a soporte", null, "/reporteria/consolidado-institucional")
        });

        // ── Área 7 · Identidad y Acceso + Calendario ───────────────────────────────────────────────────────────
        // Solo el del Área 7 (trae declaranteId); el del comité (evaluadorId) lo maneja Evaluación con EvaluacionAnulada.
        Agregar("ConflictoDeInteresDeclarado", "Conflicto de interés declarado", e => e.Tiene("declaranteId")
            ? new[]
            {
                Para(e, DestinatarioSolicitado.ConRol("Direccion"), "Un miembro del personal declaró un conflicto de interés con un postulante.",
                    "Asigne un responsable alterno", null, "/administracion/conflictos")
            }
            : Array.Empty<SolicitudDeNotificacion>());
        Agregar("ResponsableReasignado", "Nuevo caso a su cargo", e => new[]
        {
            Para(e, DestinatarioSolicitado.Usuario(e.Id("alternoId")),
                "La Dirección le asignó las decisiones sobre un postulante por un conflicto de interés de otro responsable.",
                null, null, "/postulaciones")
        });
        Agregar("PeriodoSiguienteFaltante", "Falta el próximo periodo académico", e => new[]
        {
            Para(e, DestinatarioSolicitado.ConRol("Direccion"),
                $"El periodo {e.Texto("actual")} termina el {e.FechaTexto("fechaFinDelActual")} y no hay un periodo siguiente registrado.",
                "Registre el próximo periodo académico", null, "/administracion/calendario")
        });

        // HU-77 FA-4 (CA-77.5): 10 accesos denegados de un usuario en 10 minutos. Sin datos de la persona: el detalle
        // queda en la bitácora de auditoría.
        Agregar("AccesosDenegadosRepetidos", "Intentos de acceso denegados", e => new[]
        {
            Para(e, DestinatarioSolicitado.ConRol("Direccion"),
                $"Un usuario acumuló {e.Entero("cantidad")} accesos denegados en {e.Entero("ventanaEnMinutos")} minutos.",
                "Revise los intentos en la bitácora de auditoría", null, "/auditoria/bitacora")
        });

        // HU-73 FA-4 (CA-73.4): Keycloak bloqueó la cuenta del postulante o becario por intentos fallidos. El aviso va al
        // correo del titular por si no fue él quien lo intentó.
        Agregar("CuentaBloqueada", "Su cuenta se bloqueó por seguridad", e => new[]
        {
            Para(e, DestinatarioSolicitado.Postulante(e.Id("cuentaId")),
                "Hubo varios intentos fallidos de iniciar sesión en su cuenta y quedó bloqueada temporalmente.",
                "Si no fue usted, recupere su contraseña al terminar el bloqueo", null, "/recuperar-contrasena")
        });

        // HU-74 FA-2 (CA-74.3): códigos del segundo factor fallidos hasta bloquear el inicio de sesión del personal.
        Agregar("VerificacionEnDosPasosFallida", "Se bloqueó su inicio de sesión", e => new[]
        {
            Para(e, DestinatarioSolicitado.Usuario(e.Id("usuarioId")),
                $"Se ingresaron {e.Entero("intentos")} códigos de verificación incorrectos y su inicio de sesión quedó bloqueado 15 minutos.",
                "Si no fue usted, avise a la Dirección para que restablezca su segundo factor", null, "/")
        });

        // HU-75: la Dirección desactivó al usuario; además de anular sus plazos, se le avisa por su cuenta.
        Agregar("UsuarioDesactivado", "Su cuenta fue desactivada", e => new[]
        {
            Para(e, DestinatarioSolicitado.Usuario(e.Id("usuarioId")),
                $"Su cuenta fue desactivada. Tipo: {e.Texto("tipo")}. Motivo: {e.Texto("motivo")}.",
                null, null, "/")
        });
        // HU-75 (CA-75.4): cambio de tipo o alcance; rige desde la siguiente operación.
        Agregar("PermisosDeUsuarioCambiados", "Cambios en sus permisos de acceso", e =>
        {
            var alcanceNuevo = e.Texto("alcanceNuevo");
            var programasNuevos = e.Textos("programasNuevos");
            var alcance = string.Equals(alcanceNuevo, "Todos", StringComparison.OrdinalIgnoreCase)
                ? "todos los programas"
                : $"{programasNuevos.Length} {(programasNuevos.Length == 1 ? "programa" : "programas")}";
            return [Para(e, DestinatarioSolicitado.Usuario(e.Id("usuarioId")),
                $"Su tipo de usuario es ahora {e.Texto("tipoNuevo")} con alcance de {alcance}. " +
                "El cambio rige desde su siguiente operación.", null, null, "/")];
        });

        _entradas[TipoDestinatarioSinCorreo] = ("Destinatario sin correo", _ => Array.Empty<SolicitudDeNotificacion>());
    }

    private void AgregarHitosDePostulaciones()
    {
        Agregar("PostulacionRecibida", "Postulación recibida", e => new[]
        {
            Para(e, TitularDePostulacion(e), $"Recibimos su postulación {e.Texto("numero")}.",
                e.Texto("proximoPaso"), null, Expediente(e))
        });
        Agregar("PostulacionEnVerificacion", "Postulación en verificación", e => new[]
        {
            Para(e, TitularDePostulacion(e), "Su postulación está en verificación documental.",
                "Consulte su expediente y corrija los documentos que se le indiquen", e.Fecha("fechaLimiteSubsanacion"), Expediente(e))
        });
        Agregar("CicloDePostulacionCerrado", "Cierre del ciclo de postulación", e => new[]
        {
            Para(e, ResponsableDePostulacion(e), e.Booleano("sinEnvios")
                ? "El ciclo cerró sin postulaciones enviadas."
                : $"El ciclo cerró con {e.Entero("totalEnVerificacion")} postulaciones en verificación.",
                null, null, BandejaDeVerificacion)
        });
        Agregar("DocumentoRechazado", "Documento por corregir", e => new[]
        {
            Para(e, TitularDePostulacion(e), $"Se rechazó {e.Texto("nombreDocumento")}. Motivo: {e.Texto("motivo")}",
                "Cargue una versión corregida", e.Fecha("fechaLimiteSubsanacion"), Expediente(e))
        });
        Agregar("DocumentoReemplazado", "Documento subsanado", AvisarSubsanacion);
        Agregar("DocumentoCargado", "Documento por revisar", AvisarSubsanacion);
        Agregar("PostulacionEnEvaluacion", "Postulación en evaluación", e =>
        {
            var solicitudes = new List<SolicitudDeNotificacion>
            {
                Para(e, TitularDePostulacion(e), e.Booleano("porAnulacion")
                    ? "Su postulación fue admitida a evaluación tras la revisión del resultado."
                    : "Su postulación pasó a evaluación.", null, null, Expediente(e))
            };
            var sinRevisar = e.Textos("documentosSinRevisar");
            if (sinRevisar.Length > 0)
                solicitudes.Add(Para(e, ResponsableDePostulacion(e),
                    $"Documentos que pasaron sin revisión: {string.Join(", ", sinRevisar)}.", null, null, BandejaDeVerificacion));
            return solicitudes;
        });
        Agregar("PostulacionNoElegible", "Postulación no elegible", e => new[]
        {
            Para(e, TitularDePostulacion(e), $"Su postulación quedó no elegible. Motivo: {e.Texto("motivo")}.",
                "Consulte en su expediente los documentos pendientes", null, Expediente(e))
        });
        Agregar("CompletitudDelCicloResuelta", "Resumen de verificación documental", e =>
        {
            var sinRevisar = e.Lista("documentosSinRevisar").Select(expediente =>
                $"{expediente.Id("postulacionId")}: {string.Join(", ", expediente.Textos("documentos"))}").ToArray();
            var resumen = $"Pasaron a evaluación {e.Entero("totalEnEvaluacion")} postulaciones y {e.Entero("totalNoElegible")} quedaron no elegibles.";
            if (sinRevisar.Length > 0) resumen += $" Documentos que pasaron sin revisión: {string.Join(". ", sinRevisar)}.";
            return new[] { Para(e, ResponsableDePostulacion(e), resumen, null, null, BandejaDeVerificacion) };
        });
        Agregar("ResultadoNoElegibleAnulado", "Subsanación reabierta", e => e.Texto("destino") == "Reabrir"
            ? new[] { Para(e, TitularDePostulacion(e), "Se reabrió el plazo para corregir sus documentos.",
                e.Textos("documentos") is { Length: > 0 } pendientes
                    ? $"Cargue los documentos pendientes: {string.Join(", ", pendientes)}."
                    : "Consulte su expediente antes del cierre del plazo.",
                e.Fecha("fechaLimiteSubsanacion"), Expediente(e)) }
            : Array.Empty<SolicitudDeNotificacion>());
        Agregar("PostulacionRetirada", "Postulación retirada", e =>
        {
            var solicitudes = new List<SolicitudDeNotificacion>
            {
                Para(e, TitularDePostulacion(e), "Su postulación fue retirada.", null, null, Expediente(e))
            };
            if (e.Booleano("avisarCoordinador"))
                solicitudes.Add(Para(e, ResponsableDePostulacion(e), "Se retiró una postulación que estaba en verificación.",
                    null, null, BandejaDeVerificacion));
            return solicitudes;
        });
    }

    private const string BandejaDeVerificacion = "/postulacion/verificacion";
    private static string Expediente(Lector e) => $"/postulacion/{e.Id("postulacionId")}";
    private static DestinatarioSolicitado TitularDePostulacion(Lector e) =>
        DestinatarioSolicitado.Postulante(e.Id("personaId"));
    private static DestinatarioSolicitado ResponsableDePostulacion(Lector e) => e.IdOpcional("coordinadorId") is Guid id
        ? DestinatarioSolicitado.Usuario(id) : DestinatarioSolicitado.CoordinadorDe(e.Id("programaId"));
    private static DestinatarioSolicitado ResponsableDeBeca(Lector e) => e.IdOpcional("coordinadorId") is Guid id
        ? DestinatarioSolicitado.Usuario(id) : DestinatarioSolicitado.CoordinadorDe(e.Id("programaId"));

    private static IEnumerable<SolicitudDeNotificacion> AvisarSubsanacion(Lector e)
    {
        if (e.IdOpcional("coordinadorId") is Guid coordinador)
            yield return Para(e, DestinatarioSolicitado.Usuario(coordinador),
                $"Se cargó {e.Texto("tipo")} para subsanar un expediente.", "Revise el documento",
                e.FechaOpcional("fechaLimiteSubsanacion"), BandejaDeVerificacion);
    }

    public bool Conoce(string tipo) => _entradas.ContainsKey(tipo) && tipo != TipoDestinatarioSinCorreo;

    public string TituloDe(string tipo) =>
        _entradas.TryGetValue(tipo, out var entrada) ? entrada.Titulo
        : Recordatorios.ContenidoDeRecordatorios.TituloDe(tipo) ?? "Aviso de ASCENSO";

    public IReadOnlyCollection<string> Tipos => _entradas.Keys.Where(t => t != TipoDestinatarioSinCorreo).ToList();

    /// <summary>Traduce el evento; lanza <see cref="FormatException"/> si le falta un campo obligatorio.</summary>
    public IReadOnlyList<SolicitudDeNotificacion> Traducir(string tipo, JsonElement contenido) =>
        Conoce(tipo) ? _entradas[tipo].Traducir(new Lector(tipo, contenido)).ToList() : Array.Empty<SolicitudDeNotificacion>();

    /// <summary>Aviso al Coordinador cuando un destinatario no tiene correo válido (HU-62 FA-4).</summary>
    public static SolicitudDeNotificacion AvisoDeDestinatarioSinCorreo(Guid programaId, string nombre) => new(
        TipoDestinatarioSinCorreo, DestinatarioSolicitado.CoordinadorDe(programaId),
        $"Una notificación para {nombre} quedó solo en la plataforma porque no tiene un correo válido.",
        "Pida a la persona que actualice su correo", null, "/programas", programaId);

    private void AgregarFinDeBecaYConciliacion()
    {
        Agregar(BecaRevocada, "Revocación definitiva de beca", e =>
        {
            var beca = e.Id("becaId");
            return [
                Para(e, DestinatarioSolicitado.Becario(e.Id("becarioId")),
                    $"Se revocó definitivamente su beca. Motivo: {e.Texto("motivo")}", null, null, $"/becas/{beca}"),
                Para(e, DestinatarioSolicitado.ConRol("Direccion"),
                    $"El Coordinador revocó la beca {beca}. Causa: {e.Texto("causa")}.", null, null, $"/becas/{beca}"),
                Para(e, DestinatarioSolicitado.ConRol("AdministradorFinanciero"),
                    $"Se confirmó la revocación definitiva de la beca {beca}. No autorice nuevos pagos.",
                    null, null, "/desembolsos")
            ];
        });
        Agregar(ResumenDeCancelaciones, "Desembolsos cancelados", e =>
        {
            var detalles = e.Lista("desembolsos").Select(d =>
                $"{d.Id("desembolsoId")} ({d.Texto("periodo")}, {d.Monto("monto")} {d.Texto("moneda")})").ToList();
            if (detalles.Count == 0) return [];
            return [Para(e, DestinatarioSolicitado.ConRol("AdministradorFinanciero"),
                $"Se cancelaron los siguientes desembolsos de la beca {e.Id("becaId")}:\n{string.Join("\n", detalles)}",
                null, null, "/desembolsos")];
        });
        Agregar(PagoPosterior, "Pago pendiente de conciliación", e =>
            [Para(e, DestinatarioSolicitado.ConRol("AdministradorFinanciero"),
                $"El pago {e.Id("desembolsoId")} de {e.Monto("monto")} {e.Texto("moneda")} se confirmó " +
                $"el {e.Fecha("confirmadoEn"):u}, después del cambio de la beca {e.Id("becaId")} a " +
                $"{e.Texto("estadoDeLaBeca")} el {e.Fecha("instanteDelCambio"):u}. El pago se conserva.",
                "Revise el pago para su conciliación.", null, "/desembolsos")]);
    }

    private void Agregar(string tipo, string titulo, Traduccion traducir) => _entradas[tipo] = (titulo, traducir);

    private static SolicitudDeNotificacion Para(
        Lector e, DestinatarioSolicitado destinatario, string queOcurrio, string? accion, DateTimeOffset? fechaLimite, string enlace) =>
        new(e.Tipo, destinatario, queOcurrio, accion, fechaLimite, enlace, e.IdOpcional("programaId"));

    /// <summary>Lee los campos del evento en camelCase; los ids tipados pueden venir como uuid o como { valor }.</summary>
    internal sealed class Lector
    {
        private static readonly CultureInfo Venezuela = CultureInfo.GetCultureInfo("es-VE");
        private readonly JsonElement _json;

        public Lector(string tipo, JsonElement json)
        {
            Tipo = tipo;
            _json = json;
        }

        public string Tipo { get; }

        public bool Tiene(string campo) => Campo(campo) is { ValueKind: not JsonValueKind.Null };

        public Guid Id(string campo) => IdOpcional(campo) ?? throw Falta(campo);

        public Guid? IdOpcional(string campo)
        {
            var valor = Campo(campo);
            if (valor is { ValueKind: JsonValueKind.Object } objeto)
                valor = objeto.TryGetProperty("valor", out var v) ? v : objeto.TryGetProperty("value", out var w) ? w : null;
            return valor is { ValueKind: JsonValueKind.String } texto && texto.TryGetGuid(out var id) && id != Guid.Empty ? id : null;
        }

        /// <summary>Como <see cref="IdOpcional"/>, pero un valor presente vacío o inválido es ilegible (FormatException).</summary>
        public Guid? IdOpcionalEstricto(string campo)
        {
            var crudo = Campo(campo);
            if (crudo is null || crudo.Value.ValueKind is JsonValueKind.Null or JsonValueKind.Undefined)
                return null;
            var valor = crudo.Value;
            if (valor.ValueKind == JsonValueKind.Object)
            {
                if (!valor.TryGetProperty("valor", out valor) && !valor.TryGetProperty("value", out valor))
                    throw new FormatException($"El evento {Tipo} trae un '{campo}' inválido.");
            }
            return valor.ValueKind == JsonValueKind.String && valor.TryGetGuid(out var id) && id != Guid.Empty
                ? id
                : throw new FormatException($"El evento {Tipo} trae un '{campo}' inválido.");
        }

        public string Texto(string campo) => TextoOpcional(campo) ?? throw Falta(campo);

        public string? TextoOpcional(string campo) =>
            Campo(campo) is { ValueKind: JsonValueKind.String } valor && !string.IsNullOrWhiteSpace(valor.GetString())
                ? valor.GetString()!.Trim() : null;

        /// <summary>Una lista de textos unida en español ("a, b y c").</summary>
        public string ListaEnTexto(string campo)
        {
            if (Campo(campo) is not { ValueKind: JsonValueKind.Array } arreglo) throw Falta(campo);
            var partes = arreglo.EnumerateArray().Where(x => x.ValueKind == JsonValueKind.String).Select(x => x.GetString()!.ToLowerInvariant()).ToList();
            return partes.Count <= 1 ? string.Concat(partes) : string.Join(", ", partes.Take(partes.Count - 1)) + " y " + partes[^1];
        }

        public string[] Textos(string campo) => Campo(campo) is { ValueKind: JsonValueKind.Array } lista
            ? lista.EnumerateArray().Where(x => x.ValueKind == JsonValueKind.String).Select(x => x.GetString()!).ToArray() : [];

        public int? EnteroOpcional(string campo) =>
            Campo(campo) is { ValueKind: JsonValueKind.Number } valor && valor.TryGetInt32(out var n) ? n : null;

        public int Entero(string campo) =>
            Campo(campo) is { ValueKind: JsonValueKind.Number } valor ? valor.GetInt32() : throw Falta(campo);

        public long EnteroLargo(string campo) =>
            Campo(campo) is { ValueKind: JsonValueKind.Number } valor && valor.TryGetInt64(out var n)
                ? n : throw Falta(campo);

        public string Monto(string campo) =>
            Campo(campo) is { ValueKind: JsonValueKind.Number } valor ? valor.GetDecimal().ToString("N2", Venezuela) : throw Falta(campo);

        public DateTimeOffset Fecha(string campo) => FechaOpcional(campo) ?? throw Falta(campo);

        /// <summary>Lee una fecha ISO-8601; una fecha inclusiva YYYY-MM-DD se marca como <see cref="DateOnly"/> para las 23:59 locales.</summary>
        public (DateTimeOffset Fecha, DateOnly? FechaSoloDia) FechaOSoloDia(string campo)
        {
            if (Campo(campo) is not { ValueKind: JsonValueKind.String } valor)
                throw Falta(campo);
            var texto = valor.GetString()!.Trim();
            if (texto.Length == 10 && DateOnly.TryParseExact(texto, "yyyy-MM-dd", CultureInfo.InvariantCulture,
                    DateTimeStyles.None, out var soloDia))
                return (new DateTimeOffset(soloDia.ToDateTime(TimeOnly.MinValue), TimeSpan.Zero), soloDia);
            if (DateTimeOffset.TryParse(texto, CultureInfo.InvariantCulture, DateTimeStyles.RoundtripKind, out var fecha))
                return (fecha.ToUniversalTime(), null);
            throw new FormatException($"El evento {Tipo} no trae una fecha válida en '{campo}'.");
        }

        public bool Booleano(string campo) => Campo(campo) is { ValueKind: JsonValueKind.True };

        public DateTimeOffset? FechaOpcional(string campo)
        {
            if (Campo(campo) is not { ValueKind: JsonValueKind.String } valor) return null;
            var texto = valor.GetString()!.Trim();
            if (texto.Length == 10 && DateOnly.TryParseExact(texto, "yyyy-MM-dd", CultureInfo.InvariantCulture,
                    DateTimeStyles.None, out var soloDia))
                return new DateTimeOffset(soloDia.ToDateTime(TimeOnly.MinValue), TimeSpan.Zero);
            return valor.TryGetDateTimeOffset(out var fecha) ? fecha.ToUniversalTime() : null;
        }

        public string FechaTexto(string campo)
        {
            var texto = Texto(campo);
            return DateTime.TryParse(texto, CultureInfo.InvariantCulture, DateTimeStyles.None, out var fecha)
                ? fecha.ToString("dd/MM/yyyy", CultureInfo.InvariantCulture) : texto;
        }

        public IEnumerable<Lector> Lista(string campo) =>
            Campo(campo) is { ValueKind: JsonValueKind.Array } lista
                ? lista.EnumerateArray().Select(elemento => new Lector(Tipo, elemento)).ToList()
                : throw Falta(campo);

        private JsonElement? Campo(string campo) =>
            _json.ValueKind == JsonValueKind.Object && _json.TryGetProperty(campo, out var valor) ? valor : null;

        private FormatException Falta(string campo) => new($"El evento {Tipo} no trae el campo '{campo}'.");
    }
}
