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
}
