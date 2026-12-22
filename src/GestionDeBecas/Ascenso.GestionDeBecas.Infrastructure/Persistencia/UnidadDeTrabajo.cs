using Ascenso.GestionDeBecas.Application.Abstracciones;
using Ascenso.GestionDeBecas.Domain.CicloDeVida.Becas.Eventos;
using Ascenso.GestionDeBecas.Domain.Comun;
using Ascenso.GestionDeBecas.Infrastructure.Mensajeria;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Storage;

namespace Ascenso.GestionDeBecas.Infrastructure.Persistencia;

public sealed class RelojDelSistema : IReloj
{
    public DateTimeOffset Ahora => DateTimeOffset.UtcNow;
}

public sealed class BitacoraDeAuditoria(GestionDeBecasDbContext db, IReloj reloj) : IBitacoraDeAuditoria
{
    public Task RegistrarAsync(EntradaDeBitacora entrada, CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(entrada);

        db.Bitacora.Add(new BitacoraFila
        {
            Id = Guid.NewGuid(),
            EventoId = entrada.EventoId,
            AgregadoId = entrada.AgregadoId,
            TipoDeEvento = entrada.TipoDeEvento,
            ActorId = entrada.ActorId,
            ActorRol = entrada.ActorRol,
            Justificacion = entrada.Justificacion,
            OcurridoEn = entrada.OcurridoEn.ToUniversalTime(),
            RegistradoEn = reloj.Ahora,
            Datos = entrada.DatosJson,
        });

        return Task.CompletedTask;
    }
}

public sealed class RegistroDeEventosProcesados(GestionDeBecasDbContext db) : IRegistroDeEventosProcesados
{
    public Task<bool> YaFueProcesadoAsync(Guid eventoId, string manejador, CancellationToken ct = default) =>
        db.EventosProcesados.AsNoTracking().AnyAsync(x => x.Manejador == manejador && x.EventoId == eventoId, ct);

    public Task MarcarProcesadoAsync(Guid eventoId, string manejador, DateTimeOffset procesadoEn, CancellationToken ct = default)
    {
        db.EventosProcesados.Add(new EventoProcesadoFila
        {
            Manejador = manejador,
            EventoId = eventoId,
            ProcesadoEn = procesadoEn,
        });
        return Task.CompletedTask;
    }
}

/// <summary>
/// Persiste los cambios del agregado, la bitácora inmutable y los mensajes del outbox
/// dentro de una única transacción de PostgreSQL (design.md §7).
/// </summary>
public sealed class UnidadDeTrabajo(
    GestionDeBecasDbContext db,
    IBitacoraDeAuditoria bitacora,
    TraductorDeEventosDeOutbox traductor,
    IReloj reloj, Application.Seguimiento.IAlmacenDeArchivos? archivos = null)
    : IUnidadDeTrabajo, IAsyncDisposable
{
    private IDbContextTransaction? _transaccion;

    public async Task IniciarTransaccionAsync(CancellationToken ct = default)
    {
        _transaccion ??= await db.Database.BeginTransactionAsync(ct);
    }

    public async Task ConfirmarAsync(CancellationToken ct = default)
    {
        _transaccion ??= await db.Database.BeginTransactionAsync(ct);

        try
        {
            await PersistirEnTransaccionAsync(ct);
            // Una desconexión durante COMMIT deja resultado incierto. No borrar referencias posiblemente confirmadas.
            if (archivos is AlmacenDeArchivos almacen) almacen.Confirmadas();
            await _transaccion.CommitAsync(ct);
            await LiberarTransaccionAsync();
        }
        catch
        {
            await RevertirAsync(ct);
            throw;
        }
    }

    internal async Task PersistirEnTransaccionAsync(CancellationToken ct)
    {
        var eventos = db.ExtraerEventosDeAgregados();
        var ahora = reloj.Ahora;

        for (var indice = 0; indice < eventos.Count; indice++)
        {
            var evento = eventos[indice];
            var instanteRegistro = ahora.AddMicroseconds(indice);
            var mensaje = traductor.Traducir(evento);
            if (evento is Domain.Seguimiento.ReporteAcademicoCertificadoPorUniversidad { Contenido.Pendientes.Length: 0 })
            {
                var contenidoProyeccion = System.Text.Json.Nodes.JsonNode.Parse(mensaje.ContenidoJson)!.AsObject();
                contenidoProyeccion["escalaMaxima"] = 20;
                db.OutboxMensajes.Add(new OutboxMensajeFila
                {
                    Id = Guid.NewGuid(),
                    Tipo = "ProyeccionAcademicaCertificada",
                    Origen = TraductorDeEventosDeOutbox.OrigenDelServicio,
                    OcurridoEn = evento.OcurridoEn.ToUniversalTime(),
                    Correlacion = mensaje.Correlacion,
                    Contenido = contenidoProyeccion.ToJsonString(),
                    CreadoEn = instanteRegistro
                });
            }

            if (evento is IEventoConDecision auditado)
            {
                await bitacora.RegistrarAsync(
                    new EntradaDeBitacora(
                        evento.EventoId,
                        auditado.AgregadoId,
                        mensaje.Tipo,
                        auditado.Decision.ActorId,
                        auditado.Decision.Rol,
                        auditado.Decision.Justificacion,
                        evento.OcurridoEn,
                        evento is EventoDePausa pausa
                            ? System.Text.Json.JsonSerializer.Serialize(new { pausa.SolicitudId, pausa.BecaId, pausa.Inicio, pausa.Fin, pausa.Instante },
                                new System.Text.Json.JsonSerializerOptions(System.Text.Json.JsonSerializerDefaults.Web))
                            : mensaje.ContenidoJson),
                    ct);
                if (evento is BecaSuspendida { Tipo: Domain.CicloDeVida.Becas.TipoDeSuspension.PausaSolicitada } or EventoDePausa or EventoDeConclusion or RenovacionSolicitada or ResultadoPresupuestario or RenovacionAprobada or BecaRenovada or RenovacionRechazada)
                {
                    using var doc = System.Text.Json.JsonDocument.Parse(mensaje.ContenidoJson);
                    db.OutboxMensajes.Add(new OutboxMensajeFila
                    {
                        Id = Guid.NewGuid(), Tipo = "RegistroDeBitacora",
                        Origen = TraductorDeEventosDeOutbox.OrigenDelServicio,
                        OcurridoEn = evento.OcurridoEn.ToUniversalTime(), CreadoEn = instanteRegistro,
                        Correlacion = mensaje.Correlacion,
                        Contenido = System.Text.Json.JsonSerializer.Serialize(new
                        {
                            registroId = evento.EventoId, accion = mensaje.Tipo, ocurridoEn = evento.OcurridoEn,
                            actor = auditado.Decision.Rol == "Sistema" || evento is ResultadoPresupuestario or BecaConcluida or RenovacionNoSolicitada
                                ? (object)new { tipo = "Sistema", nombre = "Gestión de Becas", rol = "Sistema" }
                                : new { tipo = "Usuario", usuarioId = auditado.Decision.ActorId, rol = auditado.Decision.Rol },
                            entidad = new { tipo = "Beca", id = auditado.AgregadoId.ToString() },
                            justificacion = auditado.Decision.Justificacion, programaId = evento is SolicitudTardiaAutorizada tardia
                                ? tardia.ProgramaId : doc.RootElement.GetProperty("programaId").GetGuid(),
                            datos = evento is EventoDePausa p
                                ? (object)new { solicitudId = p.SolicitudId, becaId = p.BecaId, inicio = p.Inicio, fin = p.Fin,
                                    personaId = p.PersonaId, coordinadorId = p.CoordinadorId, causa = (p as PausaNoAplicada)?.Causa,
                                    estado = p switch { PausaSolicitada => "Pendiente", SolicitudDePausaRetirada => "Retirada",
                                        PausaRechazada => "Rechazada", _ => "Aprobada" } }
                                : doc.RootElement
                        })
                    });
                    // Programas publica la confirmación presupuestaria a sus propios consumidores.
                    if (evento is PresupuestoReservado) continue;
                }
                var consecuencia = (evento as Domain.Seguimiento.EventoDeConsecuencia)?.Contenido;
                var alerta = evento as Domain.Seguimiento.ReporteAcademicoNoEntregado;
                var permanencia = (evento as Domain.Seguimiento.EventoDePermanencia)?.Contenido;
                if (consecuencia != null || permanencia != null || alerta != null || evento is Domain.Seguimiento.ReporteAcademicoRecibido or Domain.Seguimiento.ReporteAcademicoTardio or Domain.Seguimiento.EventoUniversitario)
                {
                    using var documento = System.Text.Json.JsonDocument.Parse(mensaje.ContenidoJson);
                    db.OutboxMensajes.Add(new OutboxMensajeFila
                    {
                        Id = Guid.NewGuid(),
                        Tipo = "RegistroDeBitacora",
                        Origen = TraductorDeEventosDeOutbox.OrigenDelServicio,
                        OcurridoEn = evento.OcurridoEn.ToUniversalTime(),
                        CreadoEn = instanteRegistro,
                        Correlacion = mensaje.Correlacion,
                        Contenido = System.Text.Json.JsonSerializer.Serialize(new
                        {
                            registroId = evento.EventoId,
                            accion = mensaje.Tipo,
                            ocurridoEn = evento.OcurridoEn,
                            actor = permanencia != null || alerta != null ? (object)new { tipo = "Sistema", nombre = "Gestión de Becas", rol = "Sistema" } : evento is Domain.Seguimiento.EventoUniversitario
                                ? (object)new { tipo = "Sistema", nombre = $"Universidad {auditado.Decision.ActorId}", rol = "Universidad" }
                                : new { tipo = "Usuario", usuarioId = auditado.Decision.ActorId, rol = auditado.Decision.Rol },
                            entidad = new { tipo = "SeguimientoAcademico", id = auditado.AgregadoId.ToString() },
                            programaId = documento.RootElement.GetProperty("programaId"),
                            justificacion = consecuencia == null ? null : auditado.Decision.Justificacion,
                            estadoNuevo = consecuencia != null || permanencia != null || alerta != null || evento is Domain.Seguimiento.EventoUniversitario ? mensaje.Tipo : "Recibido",
                            datos = consecuencia != null ? (object)new {
                                becaId = consecuencia.BecaId, propuestaId = consecuencia.PropuestaId,
                                original = consecuencia.Original, elegida = consecuencia.Elegida,
                                periodoAcademicoId = consecuencia.PeriodoAcademicoId, instante = consecuencia.Instante
                            } : permanencia != null ? (object)new {
                                becaId = permanencia.BecaId, periodoAcademicoId = permanencia.PeriodoAcademicoId,
                                periodo = permanencia.Periodo, evaluacionId = permanencia.EvaluacionId,
                                reporteId = permanencia.ReporteId, consecuencia = permanencia.Consecuencia,
                                condicionesIncumplidas = permanencia.CondicionesIncumplidas.Select(x => x.Nombre),
                                incidencia = permanencia.Incidencia, instante = permanencia.Instante
                            } : alerta != null ? (object)new { becaId = alerta.Contenido.BecaId,
                                periodoAcademicoId = alerta.Contenido.PeriodoAcademicoId, periodo = alerta.Contenido.Periodo,
                                numeroDeAviso = alerta.Contenido.NumeroDeAviso, diasDeAtraso = alerta.Contenido.DiasDeAtraso,
                                instante = alerta.Contenido.Instante } : new { becaId = mensaje.Correlacion, periodo = documento.RootElement.GetProperty("periodo") }
                        })
                    });
                }
            }

            // El cambio de beca o el llamado ya notifica al becario. La decisión viaja en RegistroDeBitacora.
            if (evento is Domain.Seguimiento.ConsecuenciaConfirmada or Domain.Seguimiento.ConsecuenciaAjustada)
                continue;
            db.OutboxMensajes.Add(new OutboxMensajeFila
            {
                Id = evento.EventoId,
                Tipo = mensaje.Tipo,
                Origen = TraductorDeEventosDeOutbox.OrigenDelServicio,
                OcurridoEn = evento.OcurridoEn.ToUniversalTime(),
                Correlacion = mensaje.Correlacion,
                Contenido = mensaje.ContenidoJson,
                CreadoEn = instanteRegistro,
                ProcesadoEn = null,
                Intentos = 0,
            });
        }

        await db.SaveChangesAsync(ct);
    }

    public async Task RevertirAsync(CancellationToken ct = default)
    {
        if (archivos != null) await archivos.Compensar();
        db.LimpiarAgregados();
        db.ChangeTracker.Clear();

        if (_transaccion is not null)
        {
            try
            {
                await _transaccion.RollbackAsync(ct);
            }
            catch
            {
                // Si la conexión o transacción ya abortó, aseguramos igualmente la liberación.
            }
            finally
            {
                await LiberarTransaccionAsync();
            }
        }
    }

    public async ValueTask DisposeAsync() => await LiberarTransaccionAsync();

    private async Task LiberarTransaccionAsync()
    {
        if (_transaccion is not null)
        {
            await _transaccion.DisposeAsync();
            _transaccion = null;
        }
    }
}
