using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using System.Text.Json.Serialization;
using Ascenso.GestionDeBecas.Application.Abstracciones;
using Ascenso.GestionDeBecas.Domain.CicloDeVida.Becas.Eventos;
using Ascenso.GestionDeBecas.Domain.Comun;
using Ascenso.GestionDeBecas.Infrastructure.Persistencia;
using Ascenso.GestionDeBecas.Infrastructure.Otorgamiento;
using Hangfire;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;

namespace Ascenso.GestionDeBecas.Infrastructure.Mensajeria;

/// <summary>Sobre común HTTP para eventos de integración entre áreas (docs/ddd/area-5/10, design.md §3 y §5).</summary>
public sealed record SobreDeEvento(
    Guid EventoId,
    string Tipo,
    string Origen,
    DateTimeOffset OcurridoEn,
    string? Correlacion,
    JsonElement Contenido,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] SobreDeEvento[]? BaseFinanciera = null);

public sealed record MensajeDeOutboxTraducido(string Tipo, string? Correlacion, string ContenidoJson);

public sealed class TraductorDeEventosDeOutbox
{
    public const string OrigenDelServicio = "Ascenso.GestionDeBecas";

    private static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web)
    {
        Converters = { new JsonStringEnumConverter() }
    };

    public MensajeDeOutboxTraducido Traducir(IEventoDeDominio evento)
    {
        ArgumentNullException.ThrowIfNull(evento);

        var (tipo, correlacion, carga) = evento switch
        {
            Domain.Seguimiento.EventoDeConsecuencia e => (
                e is Domain.Seguimiento.LlamadoPorAjuste ? "LlamadoDeAtencionRegistrado" : e.GetType().Name,
                e.Contenido.BecaId.ToString(), (object)e.Contenido),
            Domain.Seguimiento.EventoDePermanencia e => (e.GetType().Name, e.Contenido.BecaId.ToString(), (object)e.Contenido),
            Domain.Seguimiento.ReporteAcademicoNoEntregado e => (nameof(Domain.Seguimiento.ReporteAcademicoNoEntregado), e.Contenido.BecaId.ToString(), (object)e.Contenido),
            Domain.Seguimiento.EventoUniversitario e => (e.GetType().Name, e.Contenido.BecaId.ToString(), (object)e.Contenido),
            Domain.Seguimiento.ReporteAcademicoRecibido e => (nameof(Domain.Seguimiento.ReporteAcademicoRecibido), e.Contenido.BecaId.ToString(), (object)e.Contenido),
            Domain.Seguimiento.ReporteAcademicoTardio e => (nameof(Domain.Seguimiento.ReporteAcademicoTardio), e.Contenido.BecaId.ToString(), (object)e.Contenido),
            BecaOtorgada e => (
                nameof(BecaOtorgada),
                e.BecaId.ToString(),
                (object)new
                {
                    e.BecaId,
                    e.OfertaId,
                    e.BecarioId,
                    e.PersonaId,
                    e.ProgramaId,
                    e.UniversidadId,
                    e.Periodo,
                    e.PeriodoAcademicoId,
                    MontoAprobadoDelPeriodo = e.MontoAprobadoDelPeriodo.Monto,
                    Moneda = e.MontoAprobadoDelPeriodo.Moneda,
                    e.DuracionEnPeriodos,
                    e.CompromisoExigido,
                    e.VersionDeEstado,
                    e.Instante,
                }),
            FechaDeRevisionModificada e => (nameof(FechaDeRevisionModificada), e.BecaId.ToString(), (object)new
            {
                e.BecaId,
                e.SuspensionId,
                e.ProgramaId,
                e.NuevaFecha,
                e.VersionDeEstado,
                e.Instante
            }),
            PausaAprobada e => (nameof(PausaAprobada), e.SolicitudId.ToString(), (object)new
            {
                e.SolicitudId, e.BecaId, e.BecarioId, e.PersonaId, e.ProgramaId, e.CoordinadorId,
                e.Inicio, e.Fin, e.Instante, motivo = Domain.CicloDeVida.Becas.Beca.MotivoOperativo,
                accionEsperada = Domain.CicloDeVida.Becas.Beca.Regreso
            }),
            PausaRechazada e => (nameof(PausaRechazada), e.SolicitudId.ToString(), (object)new
            {
                e.SolicitudId, e.BecaId, e.BecarioId, e.PersonaId, e.ProgramaId, e.CoordinadorId,
                e.Inicio, e.Fin, e.Instante, e.Motivo
            }),
            PausaNoAplicada e => (nameof(PausaNoAplicada), e.SolicitudId.ToString(), (object)new
            {
                e.SolicitudId, e.BecaId, e.ProgramaId, e.CoordinadorId, e.Inicio, e.Fin, e.Instante,
                e.Causa, avisarCoordinador = true
            }),
            PausaSolicitada e => (nameof(PausaSolicitada), e.SolicitudId.ToString(), (object)new
            {
                e.SolicitudId, e.BecaId, e.BecarioId, e.PersonaId, e.ProgramaId, e.CoordinadorId,
                e.Inicio, e.Fin, e.Urgente, e.Instante
            }),
            SolicitudDePausaRetirada e => (nameof(SolicitudDePausaRetirada), e.SolicitudId.ToString(), (object)new
            {
                e.SolicitudId, e.BecaId, e.BecarioId, e.PersonaId, e.ProgramaId, e.CoordinadorId, e.Instante
            }),
            BecaConcluida e => (nameof(BecaConcluida), e.BecaId.ToString(), (object)new
            {
                e.BecaId, e.BecarioId, e.PersonaId, e.ProgramaId, e.Periodo, e.PeriodoAcademicoId,
                causa = e.Causa.ToString(), motivo = e.Decision.Justificacion, e.VersionDeEstado,
                e.VersionFinancieraAnterior, e.Instante
            }),
            RenovacionNoSolicitada e => (nameof(RenovacionNoSolicitada), e.BecaId.ToString(), (object)new
            { e.BecaId, e.BecarioId, e.PersonaId, e.ProgramaId, e.Periodo, e.PeriodoAcademicoId, e.Instante }),
            SolicitudTardiaAutorizada e => (nameof(SolicitudTardiaAutorizada), e.BecaId.ToString(),
                (object)new { e.BecaId, e.Plazo, e.Decision.Justificacion, e.Instante }),
            BecaRevocada e => (nameof(BecaRevocada), e.BecaId.ToString(), (object)new
            {
                e.BecaId, e.SuspensionId, e.BecarioId, e.PersonaId, e.ProgramaId, e.PeriodoAcademicoId,
                EstadoAnterior = e.EstadoAnterior.ToString(), Causa = e.Causa.ToString(), e.Motivo,
                e.VersionDeEstado, e.VersionFinancieraAnterior, e.Instante
            }),
            BecaReactivada e => (nameof(BecaReactivada), e.BecaId.ToString(), (object)new
            {
                e.BecaId, e.SuspensionId, e.BecarioId, e.PersonaId, e.ProgramaId, e.PeriodoVigente,
                e.PeriodoAcademicoId, e.VersionDeEstado, e.VersionFinancieraAnterior, e.Instante
            }),
            BecaSuspendida e => (nameof(BecaSuspendida), e.BecaId.ToString(), (object)new
            {
                e.BecaId,
                e.SuspensionId,
                e.BecarioId,
                e.PersonaId,
                e.ProgramaId,
                e.Tipo,
                e.Motivo,
                e.AccionEsperada,
                e.FechaDeRevision,
                e.RevisionIndefinida,
                e.VersionDeEstado,
                e.VersionFinancieraAnterior,
                e.Instante
            }),
            BecaActivada e => (
                nameof(BecaActivada),
                e.BecaId.ToString(),
                new
                {
                    e.BecaId,
                    e.BecarioId,
                    e.PersonaId,
                    e.ProgramaId,
                    e.UniversidadId,
                    e.Periodo,
                    e.PeriodoAcademicoId,
                    MontoAprobadoDelPeriodo = e.MontoAprobadoDelPeriodo.Monto,
                    Moneda = e.MontoAprobadoDelPeriodo.Moneda,
                    e.CompromisoExigido,
                    e.VersionDeEstado,
                    e.Instante,
                }),
            BecaRenovada e => (nameof(BecaRenovada), e.BecaId.ToString(), new
            {
                e.BecaId,
                e.BecarioId,
                e.PersonaId,
                e.ProgramaId,
                e.UniversidadId,
                e.Periodo,
                e.PeriodoAcademicoId,
                MontoAprobadoDelPeriodo = e.MontoAprobadoDelPeriodo.Monto,
                Moneda = e.MontoAprobadoDelPeriodo.Moneda,
                e.CompromisoExigido,
                e.VersionDeEstado,
                e.Instante
            }),
            ResultadoPresupuestario e => (e.GetType().Name, e.Solicitud.Id.ToString(), new
            {
                e.BecaId, e.ProgramaId, renovacionId = e.Solicitud.Id, operacionId = e.Solicitud.Id,
                e.Solicitud.PeriodoAcademicoId, periodo = e.Solicitud.Periodo.Codigo, e.Solicitud.CoordinadorId,
                e.Solicitud.ReservaId, monto = e.Solicitud.Monto?.Monto, moneda = e.Solicitud.Monto?.Moneda,
                avisarCoordinador = e is ReservaDePresupuestoRechazada,
                motivo = e is ReservaDePresupuestoRechazada ? "PresupuestoInsuficiente" : null,
                instante = e.Decision.Instante
            }),
            RenovacionSolicitada e => (nameof(RenovacionSolicitada), e.RenovacionId.ToString(), new
            {
                e.RenovacionId,
                e.BecaId,
                e.BecarioId,
                e.PersonaId,
                e.ProgramaId,
                e.Periodo,
                e.PeriodoAcademicoId,
                e.CoordinadorId,
                avisarBecario = true,
                avisarCoordinador = true,
                informarADireccion = !e.MontoSolicitado.HasValue,
                resultadoDeReserva = e.MontoSolicitado.HasValue ? "ReservaSolicitada" : "MontoPendienteDeCalcular",
                MontoSolicitado = e.MontoSolicitado?.Monto,
                Moneda = e.MontoSolicitado?.Moneda,
                e.Instante
            }),
            RenovacionRechazada e => (nameof(RenovacionRechazada), e.RenovacionId.ToString(), new
            {
                e.RenovacionId, e.BecaId, e.BecarioId, e.PersonaId, e.ProgramaId, e.Periodo,
                e.PeriodoAcademicoId, e.Motivo, avisarBecario = true, e.Instante
            }),
            RenovacionAprobada e => (nameof(RenovacionAprobada), e.RenovacionId.ToString(), new
            {
                e.RenovacionId,
                e.BecaId,
                e.BecarioId,
                e.PersonaId,
                e.ProgramaId,
                e.Periodo,
                e.PeriodoAcademicoId,
                avisarBecario = true,
                avisarAdministradorFinanciero = true,
                e.Instante
            }),
            _ => (evento.GetType().Name, null, (object)evento),
        };

        return new MensajeDeOutboxTraducido(tipo, correlacion, JsonSerializer.Serialize(carga, Json));
    }
}

/// <summary>
/// Despacha los mensajes pendientes de <c>outbox_mensajes</c> tomando bloqueo con <c>FOR UPDATE SKIP LOCKED</c>
/// para garantizar entrega única incluso ante trabajadores concurrentes.
/// </summary>
public sealed class DespachadorDeOutbox(
    GestionDeBecasDbContext db,
    IHttpClientFactory httpClientFactory,
    IConfiguration configuracion,
    IReloj reloj,
    ILogger<DespachadorDeOutbox> logger,
    IHostEnvironment? ambiente = null)
{
    public const string NombreHttpClient = "OutboxEventos";
    public const string NombreHttpClientProgramas = "OutboxProgramas";
    private const string PrefijoProgramas = "GESTION_BECAS_PROGRAMAS";
    private const string PrefijoAdministracion = "GESTION_BECAS_ADMINISTRACION";
    private const string PrefijoEvaluacion = "GESTION_BECAS_EVALUACION";
    private static readonly string[] EventosUniversitarios = ["ReporteAcademicoCertificadoPorUniversidad",
        "DiscrepanciaDeReporteDetectada","ConsultaAUniversidadFallida","RetiroUniversitarioInformado",
        "BecarioNoReconocidoPorUniversidad","DatosAcademicosInvalidosRecibidos"];
    private static readonly string[] EventosDeHistorial =
    [
        "BecaOtorgada", "BecaActivada", "BecaRenovada", "BecaSuspendida", "BecaReactivada", "BecaRevocada", "BecaConcluida"
    ];
    private const int TamanoDeLote = 25;

    private static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web);

    [DisableConcurrentExecution(timeoutInSeconds: 60)]
    public async Task<int> DespacharPendientesAsync(CancellationToken ct = default)
    {
        var destinoProgramas = ResolverDestino(PrefijoProgramas);
        var destinoEvaluacion = EmisionDeEnsayo.EscritorHabilitado(configuracion)
            || ambiente is not null && EmisionDeEnsayo.Habilitado(configuracion, ambiente)
            ? ResolverDestino(PrefijoEvaluacion) : null;
        var destinoAdministracion = ResolverDestino(PrefijoAdministracion);
        var destinos = ResolverDestinos(configuracion).Where(uri => uri != destinoProgramas && uri != destinoEvaluacion && uri != destinoAdministracion).ToArray();
        var comunicaciones = ResolverDestino("GESTION_BECAS_COMUNICACIONES") ?? destinos.FirstOrDefault(x => x.Host == "comunicaciones");
        var reporteria = ResolverDestino("GESTION_BECAS_REPORTERIA") ?? destinos.FirstOrDefault(x => x.Host == "reporteria");
        var hayDestinosGenerales = destinos.Length > 0;
        var hayDestinoAcademico = comunicaciones != null || reporteria != null;
        var hayDestinoProgramas = destinoProgramas is not null;
        var hayDestinoEvaluacion = destinoEvaluacion is not null;
        if (!hayDestinoAcademico && !hayDestinosGenerales && !hayDestinoProgramas && !hayDestinoEvaluacion && destinoAdministracion is null)
            return 0;

        await using var tx = await db.Database.BeginTransactionAsync(ct);

        var pendientes = await db.OutboxMensajes
            .FromSqlInterpolated(
                $"""
                SELECT * FROM outbox_mensajes
                WHERE procesado_en IS NULL AND (
                    (origen = {EmisionDeEnsayo.OrigenRespuestasDeEnsayo}
                        AND {hayDestinoEvaluacion} AND tipo IN ('OfertaExpirada', 'OfertaEmitida', 'OfertaRechazada', 'OfertaRevertida'))
                    OR ({destinoAdministracion is not null} AND origen = {EmisionDeEnsayo.OrigenRespuestasDeEnsayo}
                        AND tipo = 'OfertaAceptada' AND contenido::jsonb ->> 'usuarioId' IS NOT NULL)
                    OR (origen <> {EmisionDeEnsayo.OrigenRespuestasDeEnsayo}
                        AND tipo <> {EmisionDeEnsayo.EventoDeEmision}
                        AND CASE tipo
                            WHEN 'ConsecuenciaDescartada' THEN {comunicaciones is not null} AND intentos < 10
                            WHEN 'PermanenciaCumplida' THEN {comunicaciones is not null} AND intentos < 10
                            WHEN 'PermanenciaIncumplida' THEN {comunicaciones is not null} AND intentos < 10
                            WHEN 'LlamadoDeAtencionRegistrado' THEN {comunicaciones is not null} AND intentos < 10
                            WHEN 'ReporteAcademicoNoEntregado' THEN {comunicaciones is not null} AND intentos < 10
                            WHEN 'ResumenDeReportesAcademicosNoEntregados' THEN {comunicaciones is not null} AND intentos < 10
                            WHEN 'ConsecuenciaPorReporteNoEntregadoPropuesta' THEN {comunicaciones is not null} AND intentos < 10
                            WHEN 'ConfiguracionDeReporteAcademicoFaltante' THEN {comunicaciones is not null} AND intentos < 10
                            WHEN 'ReporteAcademicoCertificadoPorUniversidad' THEN {comunicaciones is not null} AND intentos < 10
                            WHEN 'DiscrepanciaDeReporteDetectada' THEN {comunicaciones is not null} AND intentos < 10
                            WHEN 'ConsultaAUniversidadFallida' THEN {comunicaciones is not null} AND intentos < 10
                            WHEN 'RetiroUniversitarioInformado' THEN {comunicaciones is not null} AND intentos < 10
                            WHEN 'BecarioNoReconocidoPorUniversidad' THEN {comunicaciones is not null} AND intentos < 10
                            WHEN 'DatosAcademicosInvalidosRecibidos' THEN {comunicaciones is not null} AND intentos < 10
                            WHEN 'ProyeccionAcademicaCertificada' THEN {reporteria is not null} AND intentos < 10
                            WHEN 'RenovacionAprobada' THEN {comunicaciones is not null}
                            WHEN 'RenovacionRechazada' THEN {comunicaciones is not null}
                            WHEN 'BecaConcluida' THEN {hayDestinosGenerales || hayDestinoProgramas || comunicaciones != null}
                            WHEN 'PausaAprobada' THEN {comunicaciones is not null}
                            WHEN 'PausaRechazada' THEN {comunicaciones is not null}
                            WHEN 'PausaNoAplicada' THEN {comunicaciones is not null}
                            WHEN 'PausaSolicitada' THEN {comunicaciones is not null}
                            WHEN 'SolicitudDePausaRetirada' THEN {comunicaciones is not null}
                            WHEN 'RenovacionNoSolicitada' THEN {comunicaciones is not null}
                            WHEN 'SolicitudTardiaAutorizada' THEN {comunicaciones is not null}
                            WHEN 'AvisoDeConclusion' THEN {comunicaciones is not null}
                            WHEN 'RenovacionSolicitada' THEN {comunicaciones is not null}
                            WHEN 'ReservaDePresupuestoRechazada' THEN {comunicaciones is not null}
                            WHEN 'RegistroDeBitacora' THEN {reporteria is not null}
                            WHEN 'ReporteAcademicoRecibido' THEN {comunicaciones is not null && reporteria is not null}
                            WHEN 'ReporteAcademicoTardio' THEN {comunicaciones is not null}
                            ELSE {hayDestinosGenerales} OR ({hayDestinoProgramas} AND tipo = ANY({EventosDeHistorial}))
                        END)
                )
                ORDER BY CASE WHEN tipo IN ('ReporteAcademicoRecibido','ReporteAcademicoTardio','RegistroDeBitacora','BecaReactivada','BecaRevocada','BecaConcluida','AvisoDeConclusion','PausaAprobada','PausaRechazada','PausaNoAplicada','PausaSolicitada','SolicitudDePausaRetirada','RenovacionNoSolicitada','SolicitudTardiaAutorizada','RenovacionSolicitada','RenovacionAprobada','RenovacionRechazada','ReservaDePresupuestoRechazada') THEN intentos ELSE 0 END, creado_en LIMIT {TamanoDeLote} FOR UPDATE SKIP LOCKED
                """)
            .ToListAsync(ct);

        if (pendientes.Count == 0)
        {
            await tx.CommitAsync(ct);
            return 0;
        }

        using var cliente = httpClientFactory.CreateClient(NombreHttpClient);
        var entregados = 0;

        foreach (var mensaje in pendientes)
        {
            mensaje.Intentos++;

            try
            {
                using var doc = JsonDocument.Parse(mensaje.Contenido);
                var sobre = new SobreDeEvento(
                    mensaje.Id,
                    mensaje.Tipo,
                    mensaje.Origen,
                    mensaje.OcurridoEn,
                    mensaje.Correlacion,
                    doc.RootElement.Clone());

                if (mensaje.Tipo is "PausaAprobada" or "PausaRechazada" or "PausaNoAplicada" or "PausaSolicitada" or "SolicitudDePausaRetirada" or "RenovacionNoSolicitada" or "SolicitudTardiaAutorizada" or "AvisoDeConclusion" or "RenovacionSolicitada" or "ReservaDePresupuestoRechazada" or "RenovacionAprobada" or "RenovacionRechazada")
                {
                    using var envio = await cliente.PostAsJsonAsync(comunicaciones!, sobre, ct);
                    envio.EnsureSuccessStatusCode();
                }
                else if (mensaje.Tipo is "ReporteAcademicoNoEntregado" or "ResumenDeReportesAcademicosNoEntregados"
                    or "ConsecuenciaPorReporteNoEntregadoPropuesta" or "ConfiguracionDeReporteAcademicoFaltante")
                {
                    var vigente = await FiltrarAlertasAsync(sobre, ct);
                    if (vigente == null)
                    {
                        mensaje.ProcesadoEn = reloj.Ahora;
                        mensaje.UltimoError = null;
                        mensaje.Intentos--;
                        continue;
                    }
                    using var envio = await cliente.PostAsJsonAsync(comunicaciones!, vigente, ct);
                    envio.EnsureSuccessStatusCode();
                }
                else if (mensaje.Tipo is "ConsecuenciaDescartada" or "PermanenciaCumplida" or "PermanenciaIncumplida" or "LlamadoDeAtencionRegistrado")
                {
                    var aviso = System.Text.Json.Nodes.JsonNode.Parse(mensaje.Contenido)!.AsObject();
                    if (aviso["condicionesIncumplidas"] is System.Text.Json.Nodes.JsonArray condiciones)
                        foreach (var condicion in condiciones) condicion!.AsObject().Remove("obtenido");
                    var incumple = mensaje.Tipo == "PermanenciaIncumplida";
                    aviso["avisarBecario"] = !incumple || aviso["consecuencia"]?.ToString() != "LlamadoDeAtencion";
                    aviso["avisarCoordinador"] = incumple && (aviso["propuestaId"] != null || aviso["incidencia"]?.GetValue<bool>() == true);
                    using var envio = await cliente.PostAsJsonAsync(comunicaciones!, sobre with { Contenido = JsonSerializer.SerializeToElement(aviso) }, ct);
                    envio.EnsureSuccessStatusCode();
                }
                else if (EventosUniversitarios.Contains(mensaje.Tipo))
                {
                    var aviso = System.Text.Json.Nodes.JsonNode.Parse(mensaje.Contenido)!.AsObject();
                    aviso.Remove("promedio");
                    using var envio = await cliente.PostAsJsonAsync(comunicaciones!, sobre with { Contenido = JsonSerializer.SerializeToElement(aviso) }, ct);
                    envio.EnsureSuccessStatusCode();
                }
                else if (mensaje.Tipo == "ProyeccionAcademicaCertificada")
                {
                    using var envio = await cliente.PostAsJsonAsync(reporteria!, sobre with { Tipo = "ReporteAcademicoRecibido" }, ct);
                    envio.EnsureSuccessStatusCode();
                }
                else if (mensaje.Tipo is "ReporteAcademicoRecibido" or "ReporteAcademicoTardio" or "RegistroDeBitacora")
                {
                    var auditoria = mensaje.Tipo == "RegistroDeBitacora";
                    var tardio = mensaje.Tipo == "ReporteAcademicoTardio";
                    if (!auditoria && destinoProgramas != null && (tardio || !doc.RootElement.GetProperty("entregaTardia").GetBoolean()))
                        await EntregarConJwtAsync(destinoProgramas, PrefijoProgramas, sobre, ct);
                    if (!auditoria)
                    {
                        if (comunicaciones == null) throw new HttpRequestException("Falta destino de Comunicaciones.");
                        var datos = System.Text.Json.Nodes.JsonNode.Parse(mensaje.Contenido)!.AsObject();
                        datos.Remove("promedio");
                        using var envio = await cliente.PostAsJsonAsync(comunicaciones, sobre with { Contenido = JsonSerializer.SerializeToElement(datos) }, ct);
                        envio.EnsureSuccessStatusCode();
                    }
                    if (!tardio)
                    {
                        if (reporteria == null) throw new HttpRequestException("Falta destino de Reportería.");
                        using var envio = await cliente.PostAsJsonAsync(reporteria, sobre, ct);
                        envio.EnsureSuccessStatusCode();
                    }
                }
                else if (mensaje.Origen == EmisionDeEnsayo.OrigenRespuestasDeEnsayo && mensaje.Tipo == "OfertaAceptada")
                    await EntregarConJwtAsync(destinoAdministracion!, PrefijoAdministracion, sobre, ct);
                else if (mensaje.Origen == EmisionDeEnsayo.OrigenRespuestasDeEnsayo)
                    await EntregarConJwtAsync(destinoEvaluacion!, PrefijoEvaluacion, sobre, ct);
                else
                {
                    if (destinoProgramas is not null && EventosDeHistorial.Contains(mensaje.Tipo))
                        await EntregarConJwtAsync(destinoProgramas, PrefijoProgramas, sobre, ct);

                    var receptores = mensaje.Tipo == "BecaConcluida" && comunicaciones != null
                        ? destinos.Append(comunicaciones).Distinct() : destinos;
                    foreach (var destino in receptores)
                    {
                        using var solicitud = new HttpRequestMessage(HttpMethod.Post, destino);
                        var entrega = sobre;
                        if (Uri.TryCreate(configuracion["GESTION_BECAS_DESEMBOLSOS_EVENTOS_URL"], UriKind.Absolute,
                            out var receptor) && receptor == destino)
                        {
                            solicitud.Headers.Authorization = await CredencialesDeServicio
                                .ObtenerAsync(cliente, configuracion, "GESTION_BECAS_DESEMBOLSOS", ct);
                            if (sobre.Tipo == "BecaSuspendida")
                                entrega = sobre with { BaseFinanciera = await LeerBaseAsync(mensaje.Correlacion, ct) };
                        }
                        solicitud.Content = JsonContent.Create(entrega, options: Json);
                        using var respuesta = await cliente.SendAsync(solicitud, ct);
                        if (!respuesta.IsSuccessStatusCode)
                            throw new HttpRequestException(
                                $"Destino '{destino}' devolvió {(int)respuesta.StatusCode} ({respuesta.StatusCode}).");
                    }
                }

                mensaje.ProcesadoEn = reloj.Ahora;
                mensaje.UltimoError = null;
                entregados++;
            }
            catch (Exception ex) when (ex is not OperationCanceledException || !ct.IsCancellationRequested)
            {
                mensaje.UltimoError = ex.Message;
                logger.LogWarning(
                    ex,
                    "Fallo al despachar mensaje de outbox {MensajeId} ({Tipo}), intento {Intento}",
                    mensaje.Id,
                    mensaje.Tipo,
                    mensaje.Intentos);
            }
        }

        await db.SaveChangesAsync(ct);
        await tx.CommitAsync(ct);
        return entregados;
    }

    // Una entrega tardía puede haberse confirmado mientras el mensaje esperaba un reintento.
    private async Task<SobreDeEvento?> FiltrarAlertasAsync(SobreDeEvento sobre, CancellationToken ct)
    {
        if (sobre.Tipo is "ConfiguracionDeReporteAcademicoFaltante" or "ConsecuenciaPorReporteNoEntregadoPropuesta") return sobre;
        var resumen = sobre.Tipo == "ResumenDeReportesAcademicosNoEntregados";
        var items = resumen ? sobre.Contenido.GetProperty("becas").EnumerateArray().ToArray() : [sobre.Contenido];
        var ids = items.Select(x => x.GetProperty("becaId").GetGuid()).ToArray();
        var recibidos = await (from s in db.Set<SeguimientoFila>()
            join r in db.Set<ReporteFila>().FromSqlRaw("SELECT * FROM reportes_academicos WHERE datos->>'Estado' IN ('Recibido','Evaluado')")
                on s.Id equals r.SeguimientoId
            where ids.Contains(s.BecaId) && r.EsVigente
            select new { s.BecaId, s.PeriodoAcademicoId }).ToListAsync(ct);
        var completos = recibidos.Select(x => (x.BecaId, x.PeriodoAcademicoId)).ToHashSet();
        var becas = items.Where(x => !completos.Contains((x.GetProperty("becaId").GetGuid(),
            x.GetProperty("periodoAcademicoId").GetGuid()))).ToArray();
        if (becas.Length == 0) return null;
        if (becas.Length == items.Length) return sobre;
        var contenido = System.Text.Json.Nodes.JsonNode.Parse(sobre.Contenido.GetRawText())!.AsObject();
        contenido["becas"] = JsonSerializer.SerializeToNode(becas);
        return sobre with { Contenido = JsonSerializer.SerializeToElement(contenido) };
    }

    private async Task<SobreDeEvento[]?> LeerBaseAsync(string? correlacion, CancellationToken ct)
    {
        var filas = await db.OutboxMensajes.AsNoTracking().Where(m => m.Correlacion == correlacion
            && (m.Tipo == "BecaOtorgada" || m.Tipo == "BecaActivada")).ToListAsync(ct);
        if (filas.Count != 2 || filas.Select(m => m.Tipo).Distinct().Count() != 2)
        {
            logger.LogWarning("HU45.EvidenciaDeBaseAusente para la beca {Beca}", correlacion);
            return null;
        }
        return filas.OrderByDescending(m => m.Tipo == "BecaOtorgada").Select(m => new SobreDeEvento(
            m.Id, m.Tipo, m.Origen, m.OcurridoEn, m.Correlacion, JsonSerializer.Deserialize<JsonElement>(m.Contenido))).ToArray();
    }

    private Uri? ResolverDestino(string prefijo)
    {
        var url = configuracion[$"{prefijo}_EVENTOS_URL"];
        if (string.IsNullOrWhiteSpace(url))
            return null;
        if (!Uri.TryCreate(url.Trim(), UriKind.Absolute, out var destino)
            || destino.Scheme is not ("http" or "https") || destino.UserInfo.Length != 0)
            throw new InvalidOperationException($"{prefijo}_EVENTOS_URL debe ser una URL HTTP o HTTPS sin credenciales.");
        return destino;
    }

    private async Task EntregarConJwtAsync(Uri destino, string prefijo, SobreDeEvento sobre, CancellationToken ct)
    {
        var keycloak = configuracion["KEYCLOAK_URL"];
        var realm = configuracion["KEYCLOAK_REALM"];
        var clienteId = configuracion[$"{prefijo}_CLIENT_ID"];
        var secreto = configuracion[$"{prefijo}_CLIENT_SECRET"];
        if (new[] { keycloak, realm, clienteId, secreto }.Any(string.IsNullOrWhiteSpace))
            throw new HttpRequestException($"Falta la configuración de Keycloak o las credenciales de {prefijo}.");

        using var cliente = httpClientFactory.CreateClient(NombreHttpClientProgramas);
        using var credenciales = new FormUrlEncodedContent(new Dictionary<string, string>
        {
            ["grant_type"] = "client_credentials",
            ["client_id"] = clienteId!,
            ["client_secret"] = secreto!
        });
        using var respuestaToken = await cliente.PostAsync(
            $"{keycloak!.Trim().TrimEnd('/')}/realms/{Uri.EscapeDataString(realm!)}/protocol/openid-connect/token", credenciales, ct);
        respuestaToken.EnsureSuccessStatusCode();
        var token = await respuestaToken.Content.ReadFromJsonAsync<TokenDeServicio>(ct);
        if (string.IsNullOrWhiteSpace(token?.AccessToken))
            throw new HttpRequestException($"Keycloak no devolvió el token para entregar {sobre.Tipo}.");

        using var solicitud = new HttpRequestMessage(HttpMethod.Post, destino)
        {
            Content = JsonContent.Create(sobre, options: Json)
        };
        solicitud.Headers.Authorization = new AuthenticationHeaderValue("Bearer", token.AccessToken);
        using var respuesta = await cliente.SendAsync(solicitud, ct);
        respuesta.EnsureSuccessStatusCode();
    }

    private sealed record TokenDeServicio(
        [property: JsonPropertyName("access_token")] string AccessToken);
    public static IReadOnlyList<Uri> ResolverDestinos(IConfiguration configuracion)
    {
        var crudo = configuracion["EVENTOS_DESTINOS"] ?? configuracion["GestionDeBecas:EventosDestinos"];
        crudo = string.Join(";", crudo, configuracion["GESTION_BECAS_DESEMBOLSOS_EVENTOS_URL"]);

        var lista = new List<Uri>();
        foreach (var fragmento in crudo.Split([',', ';'], StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries))
        {
            if (!Uri.TryCreate(fragmento, UriKind.Absolute, out var uri))
                continue;

            if (string.IsNullOrEmpty(uri.AbsolutePath) || uri.AbsolutePath == "/")
            {
                var builder = new UriBuilder(uri) { Path = "/internos/eventos" };
                uri = builder.Uri;
            }

            lista.Add(uri);
        }

        return lista.Distinct().ToArray();
    }
}

/// <summary>Registra en Hangfire la tarea recurrente que despacha el outbox cuando Hangfire está habilitado.</summary>
internal sealed class ProgramadorDeOutboxHostedService(IRecurringJobManager recurringJobs,
    IConfiguration configuracion, IHostEnvironment ambiente) : IHostedService
{
    public const string IdTrabajoRecurrente = "gestion-becas-despachar-outbox";

    public Task StartAsync(CancellationToken cancellationToken)
    {
        var zona = new RecurringJobOptions { TimeZone = TimeZoneInfo.FindSystemTimeZoneById(configuracion["Fundacion:ZonaHoraria"] ?? "America/Caracas") };
        recurringJobs.AddOrUpdate<ProcesoDeInicioDePausas>("gestion-becas-inicio-pausas",
            p => p.Ejecutar(CancellationToken.None), "1 0 * * *", zona);
        recurringJobs.AddOrUpdate<ProcesoDeConclusion>("gestion-becas-cierre-ventanas",
            p => p.Ejecutar(false, CancellationToken.None), configuracion["ConclusionDeBecas:CronCierre"] ?? "5 0 * * *", zona);
        recurringJobs.AddOrUpdate<ProcesoDeConclusion>("gestion-becas-fin-periodo",
            p => p.Ejecutar(true, CancellationToken.None), configuracion["ConclusionDeBecas:CronFin"] ?? "30 0 * * *", zona);

        const string alertas = "gestion-becas-alertar-reportes-no-entregados";
        var opciones = configuracion.GetSection("GESTION_BECAS_ALERTAS_REPORTE");
        if (bool.TryParse(opciones["HABILITADO"], out var habilitado) && habilitado)
            recurringJobs.AddOrUpdate<Seguimiento.ProcesoDeAlertasDeReporte>(alertas,
                p => p.Ejecutar(CancellationToken.None), string.IsNullOrWhiteSpace(opciones["CRON"]) ? "0 8 * * *" : opciones["CRON"]!,
                new RecurringJobOptions { TimeZone = TimeZoneInfo.FindSystemTimeZoneById(configuracion["Fundacion:ZonaHoraria"] ?? "America/Caracas") });
        else recurringJobs.RemoveIfExists(alertas);

        const string consultas = "gestion-becas-consultar-universidades";
        if (bool.TryParse(configuracion["GESTION_BECAS_CONSULTAS:HABILITADO"], out var activo) && activo)
            recurringJobs.AddOrUpdate<Universidades.ProcesoDeConsultasAcademicas>(consultas,
                p => p.Ejecutar(CancellationToken.None), string.IsNullOrWhiteSpace(configuracion["GESTION_BECAS_CONSULTAS:CRON"]) ? Cron.Minutely() : configuracion["GESTION_BECAS_CONSULTAS:CRON"]!);
        else recurringJobs.RemoveIfExists(consultas);

        recurringJobs.AddOrUpdate<Renovaciones.RecuperarLiberacionesDeRenovacion>(
            "gestion-becas-liberar-renovaciones", r => r.EjecutarAsync(CancellationToken.None), "* * * * *");
        recurringJobs.AddOrUpdate<Renovaciones.RecuperarReservasDeRenovacion>(
            "gestion-becas-recuperar-renovaciones", r => r.EjecutarAsync(CancellationToken.None), "* * * * *");
        recurringJobs.AddOrUpdate<DespachadorDeOutbox>(
            IdTrabajoRecurrente,
            d => d.DespacharPendientesAsync(CancellationToken.None),
            "*/15 * * * * *");

        if (EmisionDeEnsayo.Habilitado(configuracion, ambiente) || EmisionDeEnsayo.EscritorHabilitado(configuracion))
            recurringJobs.AddOrUpdate<EmisionDeEnsayo>(EmisionDeEnsayo.TrabajoDeRecuperacion,
                emision => emision.RecuperarPendientesAsync(CancellationToken.None), Cron.Minutely());
        else
            recurringJobs.RemoveIfExists(EmisionDeEnsayo.TrabajoDeRecuperacion);

        if (EmisionDeEnsayo.EscritorHabilitado(configuracion))
            recurringJobs.AddOrUpdate<EmisionDeEnsayo>(EmisionDeEnsayo.TrabajoDeVencimiento,
                emision => emision.VencerOfertasAsync(CancellationToken.None), "*/15 * * * * *");
        else
            recurringJobs.RemoveIfExists(EmisionDeEnsayo.TrabajoDeVencimiento);

        return Task.CompletedTask;
    }

    public Task StopAsync(CancellationToken cancellationToken) => Task.CompletedTask;
}
