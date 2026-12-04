using System.Diagnostics;
using System.Text.Json;
using Ascenso.Desembolsos.Application.Abstracciones;
using Ascenso.Desembolsos.Domain.Comun;
using Ascenso.Desembolsos.Infrastructure.Mensajeria;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Storage;

namespace Ascenso.Desembolsos.Infrastructure.Persistencia;

/// <summary>
/// Datos + bitácora + outbox en una sola transacción (RN-03). Si algo falla, no se confirma nada.
/// </summary>
public sealed class UnidadDeTrabajo : IUnidadDeTrabajo
{
    private readonly DesembolsosDbContext _db;
    private readonly RegistroDeAgregados _registro;
    private readonly IUsuarioActual _usuario;
    private readonly IReloj _reloj;
    private IDbContextTransaction? _transaccion;

    public UnidadDeTrabajo(
        DesembolsosDbContext db, RegistroDeAgregados registro, IUsuarioActual usuario, IReloj reloj)
    {
        _db = db;
        _registro = registro;
        _usuario = usuario;
        _reloj = reloj;
    }

    public async Task IniciarTransaccionAsync(CancellationToken ct)
    {
        if (_transaccion is not null)
            throw new InvalidOperationException("Ya hay una transacción activa: un comando, una transacción.");

        _transaccion = await _db.Database.BeginTransactionAsync(ct);
    }

    public async Task ConfirmarAsync(CancellationToken ct)
    {
        if (_transaccion is null)
            throw new InvalidOperationException("No hay una transacción iniciada.");

        var ahora = _reloj.Ahora;
        var correlacion = Activity.Current?.Id ?? Guid.NewGuid().ToString("N");

        foreach (var evento in _registro.ExtraerEventos())
        {
            var tipo = evento.GetType();
            // Los eventos llevan solo ids y datos mínimos: nunca el número de cuenta completo.
            var json = JsonSerializer.Serialize(evento, tipo, OpcionesDeMensajeria.Json);

            _db.Bitacora.Add(new BitacoraFila
            {
                Id = evento.EventoId,
                Evento = tipo.Name,
                ActorId = _usuario.UsuarioId.Valor,
                ActorRol = _usuario.Rol,
                BecarioId = (evento as IEventoDeBecario)?.BecarioId.Valor,
                DatosJson = json,
                OcurridoEn = ahora,
                CorrelacionId = correlacion
            });

            _db.Outbox.Add(new OutboxFila
            {
                Id = evento.EventoId,
                TipoEvento = tipo.Name,
                PayloadJson = json,
                CreadoEn = ahora
            });
        }

        try
        {
            await _db.SaveChangesAsync(ct);
            await _transaccion.CommitAsync(ct);
        }
        catch (DbUpdateException ex) when (ErroresDePersistencia.Traducir(ex) is { } error)
        {
            throw new ErrorDeNegocioException(error);
        }

        await _transaccion.DisposeAsync();
        _transaccion = null;
    }

    public async Task RevertirAsync(CancellationToken ct)
    {
        if (_transaccion is not null)
        {
            try { await _transaccion.RollbackAsync(ct); }
            finally
            {
                await _transaccion.DisposeAsync();
                _transaccion = null;
            }
        }

        _db.ChangeTracker.Clear();
        _registro.ExtraerEventos(); // descarta los eventos pendientes
    }
}
