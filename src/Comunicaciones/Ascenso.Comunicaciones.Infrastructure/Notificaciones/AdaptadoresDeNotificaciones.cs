using Ascenso.Comunicaciones.Application.Notificaciones;
using Ascenso.Comunicaciones.Domain.Comun;
using Ascenso.Comunicaciones.Domain.Notificaciones;
using Ascenso.Comunicaciones.Infrastructure.Persistencia;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;

namespace Ascenso.Comunicaciones.Infrastructure.Notificaciones;

internal sealed class NotificacionesRepository : INotificacionesRepository
{
    private readonly ComunicacionesDbContext _db;

    public NotificacionesRepository(ComunicacionesDbContext db) => _db = db;

    public Task<bool> ExisteAsync(Guid eventoOrigenId, UsuarioId destinatario, string tipo, CancellationToken ct = default) =>
        _db.Notificaciones.AnyAsync(n => n.EventoOrigen.Id == eventoOrigenId && n.Destinatario.CuentaId == destinatario && n.Tipo == tipo, ct);

    public Task<Notificacion?> ObtenerAsync(NotificacionId id, CancellationToken ct = default) =>
        _db.Notificaciones.SingleOrDefaultAsync(n => n.Id == id, ct);

    public void Agregar(Notificacion notificacion) => _db.Notificaciones.Add(notificacion);
}

internal sealed class LecturaDeNotificaciones : ILecturaDeNotificaciones
{
    private readonly ComunicacionesDbContext _db;
    private readonly CatalogoDeNotificaciones _catalogo;

    public LecturaDeNotificaciones(ComunicacionesDbContext db, CatalogoDeNotificaciones catalogo)
    {
        _db = db;
        _catalogo = catalogo;
    }

    public async Task<PaginaDeNotificaciones> DelUsuarioAsync(UsuarioId usuario, int pagina, int tamano, CancellationToken ct = default)
    {
        var delUsuario = _db.Notificaciones.AsNoTracking().Where(n => n.Destinatario.CuentaId == usuario);
        var total = await delUsuario.CountAsync(ct);
        var noLeidas = await delUsuario.CountAsync(n => n.LeidaEn == null, ct);
        var notificaciones = await delUsuario
            .OrderBy(n => n.LeidaEn != null).ThenByDescending(n => n.CreadaEn)
            .Skip((pagina - 1) * tamano).Take(tamano)
            .ToListAsync(ct);
        return new PaginaDeNotificaciones(notificaciones.Select(ADto).ToList(), total, noLeidas, pagina, tamano);
    }

    public async Task<NotificacionDto?> PorIdAsync(NotificacionId id, CancellationToken ct = default) =>
        await _db.Notificaciones.AsNoTracking().SingleOrDefaultAsync(n => n.Id == id, ct) is { } n ? ADto(n) : null;

    public async Task<IReadOnlyList<NotificacionId>> PendientesDeEnvioAsync(DateTimeOffset ahora, int lote, CancellationToken ct = default) =>
        await _db.Notificaciones.AsNoTracking()
            .Where(n => n.Entregas.Any(e => e.Estado == EstadoDeEntrega.Pendiente && e.ProximoIntentoEn <= ahora))
            .OrderBy(n => n.CreadaEn)
            .Select(n => n.Id)
            .Take(lote)
            .ToListAsync(ct);

    private NotificacionDto ADto(Notificacion n) => new(
        n.Id.Valor, n.Tipo, _catalogo.TituloDe(n.Tipo), n.Contenido.QueOcurrio, n.Contenido.Accion.Descripcion,
        n.Contenido.Accion.FechaLimite, n.Contenido.Enlace, n.Estado, n.CreadaEn, n.LeidaEn);
}

/// <summary>Reintentos de envío: <c>Notificaciones:MaximoDeIntentos</c> (3 por defecto, RD-20).</summary>
internal sealed class PoliticaDeReintentos : IPoliticaDeReintentos
{
    public const string Clave = "Notificaciones:MaximoDeIntentos";

    public PoliticaDeReintentos(IConfiguration configuracion) =>
        MaximoDeIntentos = Math.Max(1, configuracion.GetValue(Clave, Notificacion.MaximoDeIntentosPorDefecto));

    public int MaximoDeIntentos { get; }
}

/// <summary>
/// Mientras el Área 3 no publique los canales adicionales de cada programa (FA-3), solo se usa el correo y la
/// plataforma. El dominio ya admite SMS cuando llegue ese contrato.
/// </summary>
internal sealed class SinCanalesAdicionales : ICanalesDelPrograma
{
    public Task<IReadOnlyList<Canal>> AdicionalesAsync(Guid? programaId, CancellationToken ct = default) =>
        Task.FromResult<IReadOnlyList<Canal>>(Array.Empty<Canal>());
}

/// <summary>Sin servidor de tiempo real (procesos de fondo y pruebas): no empuja nada.</summary>
internal sealed class EmisorEnTiempoRealNulo : IEmisorEnTiempoReal
{
    public Task EmitirAsync(UsuarioId destinatario, NotificacionDto notificacion, CancellationToken ct = default) => Task.CompletedTask;
}
