using Ascenso.Evaluacion.Application.Abstracciones;
using Ascenso.Evaluacion.Domain.Comun;
using Ascenso.Evaluacion.Infrastructure.Mensajeria;
using Microsoft.EntityFrameworkCore;
using Npgsql;
using Microsoft.EntityFrameworkCore.Storage;

namespace Ascenso.Evaluacion.Infrastructure.Persistencia;

/// <summary>
/// Unidad de trabajo (D-A2-03, D-A2-09): en la misma transacción guarda los agregados, una fila de
/// bitácora por evento y un mensaje de outbox por evento. Si algo falla, no se confirma nada.
/// </summary>
internal sealed class UnidadDeTrabajo : IUnidadDeTrabajo
{
    private readonly EvaluacionDbContext _db;
    private readonly IUsuarioActual _usuario;
    private readonly ICorrelacion _correlacion;
    private readonly IReloj _reloj;
    private readonly SerializadorDeEventos _serializador;

    public UnidadDeTrabajo(
        EvaluacionDbContext db, IUsuarioActual usuario, ICorrelacion correlacion, IReloj reloj,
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
            // Un cambio solo en entidades internas (p. ej. un miembro) también debe chequear la versión de la raíz.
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
                    ProgramaId = SerializadorDeEventos.ProgramaDe(evento),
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
            // Otra persona creó lo mismo al mismo tiempo, p. ej. dos asignaciones simultáneas del mismo
            // evaluador a la misma postulación (RD-50, índice único): gana la primera, la segunda recibe 409.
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
