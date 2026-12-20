using Ascenso.Desembolsos.Application.Abstracciones;
using Ascenso.Desembolsos.Domain.DatosDePago;
using Microsoft.EntityFrameworkCore;

namespace Ascenso.Desembolsos.Infrastructure.Persistencia;

/// <summary>Reglas adicionales aprobadas para bancos sin fila en la tabla de reglas.</summary>
public sealed class CatalogoBancario
{
    private readonly Dictionary<string, ReglaDeCuenta> reglas = new(StringComparer.OrdinalIgnoreCase);
    public bool EsDesarrollo { get; }
    public bool TieneReglas => reglas.Count > 0;

    public CatalogoBancario(string? json, bool esDesarrollo)
    {
        EsDesarrollo = esDesarrollo;
        if (string.IsNullOrWhiteSpace(json)) return;

        using var documento = System.Text.Json.JsonDocument.Parse(json);
        foreach (var propiedad in documento.RootElement.EnumerateObject())
        {
            var banco = propiedad.Name.Trim();
            if (banco.Length is 0 or > 100 || EsEjemplo(banco) ||
                !propiedad.Value.TryGetInt32(out var longitud) || longitud is < 4 or > 40 ||
                !reglas.TryAdd(banco, new ReglaDeCuenta(longitud, null)))
                throw new InvalidOperationException("DESEMBOLSOS_BANCOS_JSON contiene una regla inválida o repetida.");
        }
    }

    public static bool EsEjemplo(string banco) => banco.Equals("Banco Uno", StringComparison.OrdinalIgnoreCase);
    public ReglaDeCuenta? Buscar(string banco) => reglas.GetValueOrDefault(banco.Trim());
}

public sealed class ReglasDeCuentaPorBanco : IReglasDeCuentaPorBanco
{
    private readonly DesembolsosDbContext _db;
    private readonly CatalogoBancario? _catalogo;

    public ReglasDeCuentaPorBanco(DesembolsosDbContext db, CatalogoBancario? catalogo = null)
    {
        _db = db;
        _catalogo = catalogo;
    }

    public async Task<ReglaDeCuenta?> ObtenerAsync(string banco, CancellationToken ct)
    {
        if (_catalogo is { EsDesarrollo: false } && CatalogoBancario.EsEjemplo(banco.Trim()))
            return null;
        var nombre = banco.Trim().ToLowerInvariant();

        var fila = await _db.ReglasDeCuenta.AsNoTracking()
            .Where(x => x.Banco.ToLower() == nombre)
            .OrderBy(x => x.Banco)
            .FirstOrDefaultAsync(ct);

        return fila is null ? _catalogo?.Buscar(banco) : new ReglaDeCuenta(fila.Longitud, fila.PatronRegex);
    }
}
