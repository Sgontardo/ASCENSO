using Ascenso.GestionDeBecas.Application.Periodos;
using Ascenso.GestionDeBecas.Domain.Comun;
using Microsoft.EntityFrameworkCore;

namespace Ascenso.GestionDeBecas.Infrastructure.Persistencia;

/// <summary>
/// Lectura de solo lectura del uso de un periodo en Gestión de Becas (CA-78.6, §8.1), siempre con
/// <c>AsNoTracking()</c>. Compara por texto normalizado <c>AAAA-N</c> sin resolver contra Calendario.
/// </summary>
public sealed class ConsultaUsoDePeriodo(GestionDeBecasDbContext db) : IConsultaUsoDePeriodo
{
    public async Task<string?> MotivoDeUsoAsync(string codigoNormalizado, CancellationToken ct = default)
    {
        var codigos = Variantes(codigoNormalizado);
        if (await db.Becas.AsNoTracking().AnyAsync(b => codigos.Contains(b.PeriodoActual), ct))
            return "El periodo tiene becas ligadas";
        if (await db.Renovaciones.AsNoTracking().AnyAsync(r => codigos.Contains(r.Periodo), ct))
            return "El periodo tiene renovaciones ligadas";
        if (await db.Set<SeguimientoFila>().AsNoTracking().AnyAsync(s => codigos.Contains(s.Periodo), ct))
            return "El periodo tiene seguimientos académicos ligados";
        if (await db.Set<VentanaDeRenovacionFila>().AsNoTracking().AnyAsync(v => codigos.Contains(v.Periodo), ct))
            return "El periodo tiene ventanas de renovación ligadas";
        return null;
    }

    private static string[] Variantes(string codigoNormalizado)
    {
        var periodo = PeriodoAcademico.Crear(codigoNormalizado);
        if (periodo.EsFallo)
            return [codigoNormalizado];

        var romano = periodo.Valor.Numero switch
        {
            1 => "I",
            2 => "II",
            3 => "III",
            4 => "IV",
            _ => null
        };
        return romano is null
            ? [codigoNormalizado]
            : [codigoNormalizado, $"{periodo.Valor.Anio}-{romano}"];
    }
}
