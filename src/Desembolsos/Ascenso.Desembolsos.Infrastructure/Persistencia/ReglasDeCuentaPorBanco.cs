using Ascenso.Desembolsos.Application.Abstracciones;
using Ascenso.Desembolsos.Domain.DatosDePago;
using Microsoft.EntityFrameworkCore;

namespace Ascenso.Desembolsos.Infrastructure.Persistencia;

/// <summary>Lee las reglas de cuenta por banco de la tabla configurable (decisión 3 del diseño).</summary>
public sealed class ReglasDeCuentaPorBanco : IReglasDeCuentaPorBanco
{
    private readonly DesembolsosDbContext _db;

    public ReglasDeCuentaPorBanco(DesembolsosDbContext db) => _db = db;

    public async Task<ReglaDeCuenta?> ObtenerAsync(string banco, CancellationToken ct)
    {
        var nombre = banco.Trim().ToLower();

        var fila = await _db.ReglasDeCuenta.AsNoTracking()
            .Where(x => x.Banco.ToLower() == nombre)
            .OrderBy(x => x.Banco)
            .FirstOrDefaultAsync(ct);

        return fila is null ? null : new ReglaDeCuenta(fila.Longitud, fila.PatronRegex);
    }
}
