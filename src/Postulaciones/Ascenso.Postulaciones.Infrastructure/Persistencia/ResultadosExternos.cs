using System.Text.Json;
using Ascenso.Postulaciones.Application.Abstracciones;
using Ascenso.Postulaciones.Application.Postulaciones;
using Ascenso.Postulaciones.Domain.Postulaciones;
using Microsoft.EntityFrameworkCore;

namespace Ascenso.Postulaciones.Infrastructure.Persistencia;

public sealed class EventoIgnoradoRegistro
{
    public Guid EventoId { get; set; }
    public Guid PostulacionId { get; set; }
    public string Tipo { get; set; } = "";
    public string Motivo { get; set; } = "";
    public DateTimeOffset RegistradoEn { get; set; }
}

internal sealed class ResultadosExternos(PostulacionesDbContext db, IReloj reloj) : IResultadosExternos
{
    private static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web);

    public async Task RegistrarAsync(ResultadoExterno evento, CancellationToken ct)
    {
        await using var transaccion = await db.Database.BeginTransactionAsync(ct);
        var ahora = reloj.AhoraUtc;
        var nuevo = await db.Database.ExecuteSqlInterpolatedAsync($"""
            INSERT INTO postulaciones.eventos_procesados (evento_id, procesado_en)
            VALUES ({evento.EventoId}, {ahora}) ON CONFLICT (evento_id) DO NOTHING
            """, ct);
        if (nuevo == 0) return;
        var existe = await PostulacionesPersistencia.BloquearFilaAsync(db, evento.PostulacionId, null, ct);
        var fila = existe ? await db.Postulaciones.SingleAsync(p => p.Id == evento.PostulacionId, ct) : null;
        if (fila is null)
            Ignorar("PostulacionNoEncontrada");
        else if (fila.ProgramaId != evento.ProgramaId || fila.CicloId != evento.CicloId || fila.PostulanteId != evento.PostulanteId)
            Ignorar("ExpedienteNoCoincide");
        else
        {
            var postulacion = PostulacionesPersistencia.Restaurar(fila);
            var aplicado = evento.OfertaId is Guid oferta
                ? postulacion.Otorgar(oferta, evento.OcurridoEn) : postulacion.Rechazar(evento.OcurridoEn);
            if (aplicado) RegistrarResultado(fila, postulacion, evento);
            else Ignorar("EstadoNoPermiteResultado");
        }
        await db.SaveChangesAsync(ct);
        await transaccion.CommitAsync(ct);

        void Ignorar(string motivo) => db.EventosIgnorados.Add(new()
        {
            EventoId = evento.EventoId, PostulacionId = evento.PostulacionId, Tipo = evento.Tipo,
            Motivo = motivo, RegistradoEn = ahora
        });
    }

    private void RegistrarResultado(PostulacionRegistro fila, Postulacion postulacion, ResultadoExterno evento)
    {
        fila.Estado = postulacion.Estado;
        fila.OfertaId = postulacion.OfertaId;
        var cambio = postulacion.UltimoCambio!;
        PostulacionesPersistencia.AgregarCambioDeEstado(db, fila.Id, cambio);
        var nombre = fila.OfertaId.HasValue ? "PostulacionOtorgada" : evento.Tipo;
        var datos = JsonSerializer.Serialize(new
        {
            postulacionId = fila.Id, fila.ProgramaId, fila.CicloId, personaId = fila.PostulanteId, fila.PostulanteId,
            fila.OfertaId, fila.Numero, eventoOrigenId = evento.EventoId, eventoOrigen = evento.Tipo,
            estadoAnterior = cambio.Anterior.ToString(), estadoNuevo = cambio.Nuevo.ToString()
        }, Json);
        var registroId = Guid.NewGuid();
        db.Bitacora.Add(new() { Id = registroId, Entidad = nameof(Postulacion), EntidadId = fila.Id,
            Actor = cambio.Actor, Evento = nombre, OcurridoEn = cambio.Fecha, DatosJson = datos });
        if (fila.OfertaId.HasValue)
            db.Outbox.Add(new() { EventoId = registroId, Nombre = nombre, Actor = cambio.Actor, OcurridoEn = cambio.Fecha,
                ProgramaId = fila.ProgramaId, PersonaId = fila.PostulanteId, DatosJson = datos });
    }
}
