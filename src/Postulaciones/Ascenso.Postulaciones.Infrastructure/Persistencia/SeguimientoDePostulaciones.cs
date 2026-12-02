using System.Data;
using System.Text.Json;
using Ascenso.Postulaciones.Application.Ciclos;
using Ascenso.Postulaciones.Application.Documentos;
using Ascenso.Postulaciones.Application.Postulaciones;
using Ascenso.Postulaciones.Domain.Ciclos;
using Ascenso.Postulaciones.Domain.Postulaciones;
using Microsoft.EntityFrameworkCore;

namespace Ascenso.Postulaciones.Infrastructure.Persistencia;

internal sealed class SeguimientoDePostulaciones(PostulacionesDbContext db, IPostulacionesPersistencia postulaciones,
    IRepositorioDeCiclos ciclos, IRepositorioDeDocumentos documentos) : ISeguimientoDePostulaciones
{
    private static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web);

    public async Task<IReadOnlyList<PostulacionResumenDto>> ListarAsync(Guid postulante, DateTimeOffset ahora, CancellationToken ct)
    {
        var filas = await (from p in db.Postulaciones.AsNoTracking()
                           join c in db.Ciclos on p.CicloId equals c.Id
                           where p.PostulanteId == postulante
                           let ultimo = db.CambiosDePostulacion.Where(x => x.PostulacionId == p.Id).Max(x => (DateTimeOffset?)x.Fecha)
                               ?? p.RecibidaEn ?? p.CreadaEn
                           orderby ultimo == null, ultimo descending, p.Id
                           select new { p.Id, p.Numero, p.ProgramaId, p.CicloId, p.Estado, c.Elegibilidad, c.PeriodoAcademico,
                               c.Apertura, c.Cierre, EstadoCiclo = c.Estado, Ultimo = ultimo }).ToListAsync(ct);
        return filas.Select(f => new PostulacionResumenDto(f.Id, f.Numero, f.ProgramaId,
            JsonSerializer.Deserialize<ElegibilidadHeredada>(f.Elegibilidad, Json)?.NombrePrograma,
            f.CicloId, f.PeriodoAcademico, EstadoVisibleDePostulacion.Nombre(f.Estado), f.Ultimo, f.Cierre,
            f.Estado == EstadoPostulacion.EnPreparacion && Postulacion.ValidarVentana(f.EstadoCiclo, f.Apertura, f.Cierre, ahora).EsExitoso)).ToArray();
    }

    public async Task<DetalleDeSeguimiento?> ObtenerPropiaAsync(Guid id, Guid postulante, string cuenta, CancellationToken ct)
    {
        await using var lectura = await db.Database.BeginTransactionAsync(IsolationLevel.RepeatableRead, ct);
        var postulacion = await postulaciones.ObtenerAsync(id, postulante, ct);
        if (postulacion is null) return null;
        var ciclo = await ciclos.ObtenerPorIdAsync(postulacion.CicloId, ct);
        var expediente = await documentos.ConsultarAsync(id, cuenta, ct);
        if (ciclo is null || expediente is null) return null;
        var historial = await HistorialAsync(id, ct);
        await lectura.CommitAsync(ct);
        return new(postulacion, ciclo, expediente, historial);
    }

    private async Task<HistorialDePostulacion> HistorialAsync(Guid id, CancellationToken ct)
    {
        var creada = await db.Postulaciones.Where(p => p.Id == id).Select(p => p.CreadaEn).SingleAsync(ct);
        var cambios = await db.CambiosDePostulacion.AsNoTracking().Where(c => c.PostulacionId == id)
            .OrderBy(c => c.Fecha).ThenBy(c => c.Id).Select(c => new { c.Nuevo, c.Fecha }).ToListAsync(ct);
        return new(creada, cambios.Select(c => new EtapaDePostulacion(EstadoVisibleDePostulacion.Nombre(c.Nuevo), c.Fecha)).ToArray());
    }
}
