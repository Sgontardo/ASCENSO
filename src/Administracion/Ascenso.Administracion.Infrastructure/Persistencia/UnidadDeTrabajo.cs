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
                var actor = await ActorDeAsync(evento, ct);
                var contenido = _serializador.Serializar(evento);
                var tipo = SerializadorDeEventos.NombreDe(evento.GetType());

                _db.Bitacora.Add(new RegistroDeBitacora
                {
                    EventoId = evento.EventoId,
                    Evento = tipo,
                    Agregado = entrada.Entity.GetType().Name,
                    ActorId = actor.Id,
                    ActorRol = actor.Rol,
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
                        actorId = actor.Id,
                        actorRol = actor.Rol,
                        actorNombre = actor.Nombre,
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

    /// <summary>
    /// Quién aparece en la bitácora (HU-70 paso 2, HU-71): quien llama, con su nombre; o, en un hecho de la propia
    /// persona que trae un proceso o un servicio (sesión con dos pasos que llega de Keycloak, acceso denegado que
    /// informa Reportería), esa persona con su rol y su nombre.
    /// </summary>
    private async Task<ActorDeLaBitacora> ActorDeAsync(IEventoDeDominio evento, CancellationToken ct)
    {
        if (evento is IHechoDeLaPersona hecho && hecho.UsuarioId != _usuario.Id)
        {
            var persona = await PersonaAsync(hecho.UsuarioId.Valor, ct);
            return new ActorDeLaBitacora(hecho.UsuarioId.Valor, persona?.Rol ?? RolDesconocido, persona?.Nombre);
        }

        return new ActorDeLaBitacora(_usuario.Id.Valor, _usuario.Rol, (await PersonaAsync(_usuario.Id.Valor, ct))?.Nombre);
    }

    private const string RolDesconocido = "Desconocido";
    private readonly Dictionary<Guid, Persona?> _personas = new();

    private async Task<Persona?> PersonaAsync(Guid id, CancellationToken ct)
    {
        if (id == Guid.Empty) return null;
        if (_personas.TryGetValue(id, out var conocida)) return conocida;

        var usuarioId = new UsuarioId(id);
        var persona = await _db.Usuarios.AsNoTracking().Where(u => u.Id == usuarioId)
                          .Select(u => new Persona(u.Tipo, u.Nombre)).FirstOrDefaultAsync(ct)
                      ?? await _db.Cuentas.AsNoTracking().Where(c => c.Id == usuarioId)
                          .Select(c => new Persona(c.EsBecario ? "Becario" : "Postulante", c.Nombre)).FirstOrDefaultAsync(ct);
        _personas[id] = persona;
        return persona;
    }

    private sealed record ActorDeLaBitacora(Guid Id, string Rol, string? Nombre);

    private sealed record Persona(string Rol, string Nombre);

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
