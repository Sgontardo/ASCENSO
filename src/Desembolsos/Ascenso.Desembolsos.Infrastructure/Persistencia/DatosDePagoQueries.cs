using Ascenso.Desembolsos.Application.Abstracciones;
using Ascenso.Desembolsos.Application.DatosDePago;
using Ascenso.Desembolsos.Domain.Comun;
using Ascenso.Desembolsos.Domain.DatosDePago;
using Microsoft.EntityFrameworkCore;

namespace Ascenso.Desembolsos.Infrastructure.Persistencia;

/// <summary>Lectura: selecciona solo columnas enmascaradas; numero_cifrado nunca se consulta.</summary>
public sealed class DatosDePagoQueries : IDatosDePagoQueries
{
    private readonly DesembolsosDbContext _db;

    public DatosDePagoQueries(DesembolsosDbContext db) => _db = db;

    public async Task<DatosDePagoDto?> ObtenerMisDatosAsync(BecarioId becarioId, CancellationToken ct)
    {
        var fila = await _db.DatosDePago.AsNoTracking()
            .Where(x => x.BecarioId == becarioId.Valor)
            .Select(x => new
            {
                x.Banco, x.TipoDeCuenta, x.UltimosCuatro, x.TitularNombre,
                x.TitularIdentificacion, x.TitularTerceroConfirmado, x.RegistradoEn
            })
            .SingleOrDefaultAsync(ct);

        return fila is null
            ? null
            : new DatosDePagoDto(
                fila.Banco, fila.TipoDeCuenta, DatosBancarios.Enmascarar(fila.UltimosCuatro),
                fila.TitularNombre, fila.TitularIdentificacion, fila.TitularTerceroConfirmado, fila.RegistradoEn);
    }

    public async Task<HistorialDatosDePagoDto?> ObtenerHistorialAsync(BecarioId becarioId, CancellationToken ct)
    {
        var v = await _db.DatosDePago.AsNoTracking()
            .Where(x => x.BecarioId == becarioId.Valor)
            .Select(x => new
            {
                x.Banco, x.TipoDeCuenta, x.UltimosCuatro, x.TitularNombre,
                x.TitularIdentificacion, x.TitularTerceroConfirmado, x.RegistradoEn, x.ActualizadoEn
            })
            .SingleOrDefaultAsync(ct);
        if (v is null)
            return null;

        // Del más reciente al más antiguo. numero_cifrado nunca se consulta.
        var anteriores = await _db.DatosDePagoHistorial.AsNoTracking()
            .Where(h => h.BecarioId == becarioId.Valor)
            .OrderByDescending(h => h.VigenteHasta)
            .Select(h => new
            {
                h.Banco, h.TipoDeCuenta, h.UltimosCuatro, h.TitularNombre,
                h.TitularIdentificacion, h.TitularTerceroConfirmado, h.VigenteDesde, h.VigenteHasta
            })
            .ToListAsync(ct);

        return new HistorialDatosDePagoDto(
            new DatosDePagoDto(
                v.Banco, v.TipoDeCuenta, DatosBancarios.Enmascarar(v.UltimosCuatro),
                v.TitularNombre, v.TitularIdentificacion, v.TitularTerceroConfirmado, v.RegistradoEn),
            v.ActualizadoEn,
            anteriores.Select(h => new RegistroHistoricoDePagoDto(
                h.Banco, h.TipoDeCuenta, DatosBancarios.Enmascarar(h.UltimosCuatro),
                h.TitularNombre, h.TitularIdentificacion, h.TitularTerceroConfirmado,
                h.VigenteDesde, h.VigenteHasta)).ToList());
    }
}
