using System.Text.Json;
using Ascenso.Administracion.Application.Abstracciones;
using Ascenso.Administracion.Domain.Comun;
using Ascenso.Administracion.Infrastructure.Mensajeria;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Storage;
using Npgsql;

namespace Ascenso.Administracion.Infrastructure.Persistencia;

/// <summary>
/// Unidad de trabajo: en la misma transacción guarda los agregados, una fila de bitácora por evento y un
/// mensaje de outbox por evento. Si algo falla, no se confirma nada ("no se confirma una decisión sin su
/// registro", HU-70 FA-1, resuelto con outbox local según el DDD del proyecto §7.3).
/// </summary>
internal sealed class UnidadDeTrabajo : IUnidadDeTrabajo
{
    private readonly AdministracionDbContext _db;
    private readonly IUsuarioActual _usuario;
    private readonly ICorrelacion _correlacion;
    private readonly IReloj _reloj;
    private readonly SerializadorDeEventos _serializador;

    public UnidadDeTrabajo(
        AdministracionDbContext db, IUsuarioActual usuario, ICorrelacion correlacion, IReloj reloj,
        SerializadorDeEventos serializador)
    {
        _db = db;
        _usuario = usuario;
        _correlacion = correlacion;
        _reloj = reloj;
        _serializador = serializador;
    }

    public async Task<ITransaccion> IniciarTransaccionAsync(CancellationToken ct = default) =>
        new TransaccionEf(await _db.Database.BeginTransactionAsync(ct));

    public async Task ConfirmarAsync(CancellationToken ct = default)
    {
        _db.ChangeTracker.DetectChanges();
        var conEventos = _db.ChangeTracker.Entries<RaizDeAgregado>()
            .Where(e => e.Entity.EventosPendientes.Count > 0)
            .ToList();

        var registradoEn = _reloj.Ahora;
        foreach (var entrada in conEventos)
        {
            // Un cambio solo en entidades internas también debe chequear la versión de la raíz.
            if (entrada.State == EntityState.Unchanged)
                entrada.State = EntityState.Modified;

            foreach (var evento in entrada.Entity.EventosPendientes)
            {
                var contenido = _serializador.Serializar(evento);
                var tipo = SerializadorDeEventos.NombreDe(evento.GetType());

                _db.Bitacora.Add(new RegistroDeBitacora
                {
                    EventoId = evento.EventoId,
                    Evento = tipo,
                    Agregado = entrada.Entity.GetType().Name,
                    ActorId = _usuario.Id.Valor,
                    ActorRol = _usuario.Rol,
                    Datos = contenido,
                    OcurridoEn = evento.OcurridoEn,
                    RegistradoEn = registradoEn,
                    Correlacion = _correlacion.Id
                });

                _db.Outbox.Add(new MensajeDeOutbox
                {
                    Id = evento.EventoId,
                    Tipo = tipo,
                    Contenido = contenido,
                    OcurridoEn = evento.OcurridoEn,
                    Correlacion = _correlacion.Id
                });

                // HU-70/HU-71 (contrato §10.1 y RD-25): además del evento de dominio, se publica la fila local
                // como RegistroDeBitacora en la misma transacción, sin datos sensibles.
                _db.Outbox.Add(new MensajeDeOutbox
                {
                    Id = Guid.NewGuid(),
                    Tipo = "RegistroDeBitacora",
                    Contenido = JsonSerializer.Serialize(new
                    {
                        eventoId = evento.EventoId,
                        evento = tipo,
                        agregado = entrada.Entity.GetType().Name,
                        actorId = _usuario.Id.Valor,
                        actorRol = _usuario.Rol,
                        ocurridoEn = evento.OcurridoEn,
                        datos = contenido
                    }, SerializadorDeEventos.Opciones),
                    OcurridoEn = evento.OcurridoEn,
                    Correlacion = _correlacion.Id
                });
            }
        }

        try
        {
            await _db.SaveChangesAsync(ct);
        }
        catch (DbUpdateConcurrencyException ex)
        {
            throw new ConflictoDeConcurrenciaException(ex);
        }
        catch (DbUpdateException ex) when (ex.InnerException is PostgresException { SqlState: PostgresErrorCodes.UniqueViolation })
        {
            // Otra persona creó lo mismo al mismo tiempo (índice único): gana la primera, la segunda recibe 409.
            throw new ConflictoDeConcurrenciaException(ex);
        }

        foreach (var entrada in conEventos)
            entrada.Entity.LimpiarEventos();
    }

    private sealed class TransaccionEf : ITransaccion
    {
        private readonly IDbContextTransaction _transaccion;
        private bool _terminada;

        public TransaccionEf(IDbContextTransaction transaccion) => _transaccion = transaccion;

        public async Task CompletarAsync(CancellationToken ct = default)
        {
            await _transaccion.CommitAsync(ct);
            _terminada = true;
        }

        public async Task RevertirAsync(CancellationToken ct = default)
        {
            if (_terminada) return;
            await _transaccion.RollbackAsync(ct);
            _terminada = true;
        }

        public ValueTask DisposeAsync() => _transaccion.DisposeAsync();
    }
}
