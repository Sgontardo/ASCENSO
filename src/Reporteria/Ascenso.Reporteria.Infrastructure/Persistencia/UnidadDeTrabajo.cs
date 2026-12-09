using System.Text.Json;
using Ascenso.Reporteria.Application.Abstracciones;
using Ascenso.Reporteria.Application.Bitacora;
using Ascenso.Reporteria.Domain.Comun;
using Ascenso.Reporteria.Infrastructure.Contexto;
using Ascenso.Reporteria.Infrastructure.Mensajeria;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Storage;
using Npgsql;

namespace Ascenso.Reporteria.Infrastructure.Persistencia;

/// <summary>
/// Unidad de trabajo: en la misma transacción guarda los agregados, un registro sellado de la bitácora de auditoría
/// por evento y un mensaje de outbox por evento. Si algo falla, no se confirma nada ("no se confirma una decisión sin
/// su registro", HU-70 FA-1 y CA-70.4). Este servicio es la Auditoría: sus propias decisiones van directo a la cadena.
/// </summary>
internal sealed class UnidadDeTrabajo : IUnidadDeTrabajo
{
    private readonly ReporteriaDbContext _db;
    private readonly ContextoDeEjecucion _usuario;
    private readonly ICadenaDeBitacora _cadena;
    private readonly ICorrelacion _correlacion;
    private readonly IReloj _reloj;
    private readonly SerializadorDeEventos _serializador;

    public UnidadDeTrabajo(
        ReporteriaDbContext db, ContextoDeEjecucion usuario, ICadenaDeBitacora cadena, ICorrelacion correlacion,
        IReloj reloj, SerializadorDeEventos serializador)
    {
        _db = db;
        _usuario = usuario;
        _cadena = cadena;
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

        foreach (var entrada in conEventos)
        {
            // Un cambio solo en entidades internas también debe chequear la versión de la raíz.
            if (entrada.State == EntityState.Unchanged)
                entrada.State = EntityState.Modified;

            foreach (var evento in entrada.Entity.EventosPendientes)
            {
                var contenido = _serializador.Serializar(evento);
                var tipo = SerializadorDeEventos.NombreDe(evento.GetType());

                await RegistrarEnLaBitacora(evento, tipo, entrada.Entity.GetType().Name, contenido, ct);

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
            // Otra persona creó lo mismo al mismo tiempo (índice único): gana la primera, la segunda recibe 409.
            throw new ConflictoDeConcurrenciaException(ex);
        }

        foreach (var entrada in conEventos)
            entrada.Entity.LimpiarEventos();
    }

    /// <summary>El evento se lee con el mismo contrato que los registros de los otros servicios.</summary>
    private async Task RegistrarEnLaBitacora(IEventoDeDominio evento, string tipo, string agregado, string contenido, CancellationToken ct)
    {
        using var datos = JsonDocument.Parse(contenido);
        var fila = JsonSerializer.SerializeToElement(new
        {
            eventoId = evento.EventoId,
            evento = tipo,
            agregado,
            actorId = _usuario.Id.Valor,
            actorRol = _usuario.Rol,
            proceso = _usuario.Proceso,
            ocurridoEn = evento.OcurridoEn,
            datos = datos.RootElement
        });
        var recibido = LectorDeRegistroRecibido.Leer(fila, Auditoria.Origen, evento.OcurridoEn, _reloj.Ahora);
        var entrada = recibido.EsExito ? FabricaDeEntradas.Crear(recibido.Valor, _correlacion.Id) : recibido.Error;
        if (entrada.EsFallo)
            throw new InvalidOperationException($"El evento {tipo} no se puede registrar en la bitácora: {entrada.Error}");
        await _cadena.AgregarAsync(entrada.Valor, ct);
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
