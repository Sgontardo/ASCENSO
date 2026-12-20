using System.Text.Json;
using Ascenso.Desembolsos.Application.Abstracciones;
using Ascenso.Desembolsos.Application.ReportesFinancieros;
using Ascenso.Desembolsos.Infrastructure.Persistencia;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
namespace Ascenso.Desembolsos.Infrastructure.ReportesFinancieros;

public sealed class ReportesRepository(DesembolsosDbContext db, IReloj reloj) : IReportes
{
    static Criterios Filtros(ReporteFinancieroFila fila) => JsonSerializer.Deserialize<Criterios>(fila.Criterios)!;
    public async Task Agregar(SolicitudGuardada s, CancellationToken ct)
    {
        db.ReportesFinancieros.Add(new()
        {
            Id = s.Id,
            SolicitanteId = s.Usuario,
            Rol = s.Rol,
            SegundoPlano = s.SegundoPlano,
            Criterios = JsonSerializer.Serialize(s.Criterios),
            SolicitadoEn = reloj.Ahora
        });
        await db.SaveChangesAsync(ct);
    }

    public async Task<ReporteGuardado?> Buscar(Guid id, CancellationToken ct)
    {
        var f = await db.ReportesFinancieros.AsNoTracking().SingleOrDefaultAsync(x => x.Id == id, ct);
        if (f == null) return null;
        return new(f.SolicitanteId, new(id, f.Estado, Filtros(f), f.FechaDeCorte,
            f.Resultado == null ? null : JsonSerializer.Deserialize<ReporteFinancieroDto[]>(f.Resultado)), f.RutaArchivo, f.ExpiraEn);
    }

    public async Task<SolicitudGuardada?> Iniciar(Guid id, CancellationToken ct)
    {
        var ahora = reloj.Ahora;
        var n = await db.ReportesFinancieros.Where(x => x.Id == id && x.Estado == "Pendiente")
            .ExecuteUpdateAsync(u => u.SetProperty(x => x.Estado, "EnProceso").SetProperty(x => x.IniciadoEn, ahora), ct);
        if (n == 0) return null;
        var f = await db.ReportesFinancieros.SingleAsync(x => x.Id == id, ct);
        await db.Entry(f).ReloadAsync(ct);
        return new(id, f.SolicitanteId, f.Rol, Filtros(f), f.SegundoPlano);
    }

    public async Task Completar(RespuestaReporte r, string? ruta, CancellationToken ct)
    {
        var f = await db.ReportesFinancieros.SingleAsync(x => x.Id == r.Id, ct);
        var ahora = reloj.Ahora;
        f.FechaDeCorte = r.FechaDeCorte;
        f.Estado = r.Estado;
        f.Resultado = JsonSerializer.Serialize(r.Filas);
        f.RutaArchivo = ruta;
        f.ExpiraEn = ruta != null ? ahora.AddDays(30) : null;
        if (ruta != null)
        {
            db.Bitacora.Add(new()
            {
                Id = Guid.NewGuid(),
                Evento = "ReporteFinancieroExportado",
                ActorId = f.SolicitanteId,
                ActorRol = f.Rol,
                CorrelacionId = f.Id.ToString(),
                OcurridoEn = ahora,
                DatosJson = JsonSerializer.Serialize(new
                {
                    reporteId = f.Id,
                    usuarioId = f.SolicitanteId,
                    criterios = r.Criterios,
                    formato = r.Criterios.Formato,
                    fechaDeCorte = r.FechaDeCorte
                })
            });
        }
        if (f.SegundoPlano)
            db.Outbox.Add(new()
            {
                Id = f.Id,
                TipoEvento = "ReporteFinancieroListo",
                CreadoEn = ahora,
                PayloadJson = JsonSerializer.Serialize(new
                {
                    reporteId = f.Id,
                    usuarioId = f.SolicitanteId,
                    formato = r.Criterios.Formato,
                    fechaDeCorte = r.FechaDeCorte,
                    estado = r.Estado,
                    archivoDisponible = ruta != null
                })
            });
        await db.SaveChangesAsync(ct);
    }

    public async Task Fallar(Guid id, CancellationToken ct)
    {
        await db.ReportesFinancieros.Where(x => x.Id == id && x.Estado == "EnProceso")
            .ExecuteUpdateAsync(u => u.SetProperty(x => x.Estado, "Fallido"), ct);
    }
}
