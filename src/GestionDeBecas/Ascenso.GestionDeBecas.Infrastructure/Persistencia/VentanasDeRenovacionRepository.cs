using Ascenso.GestionDeBecas.Application.Renovaciones;
using Microsoft.EntityFrameworkCore;
using Npgsql;

namespace Ascenso.GestionDeBecas.Infrastructure.Persistencia;

public sealed class VentanasDeRenovacionRepository(GestionDeBecasDbContext db) : IVentanasDeRenovacion
{
    public async Task<bool> GuardarAsync(RegistrarVentanaDeRenovacion e, CancellationToken ct)
    {
        try
        {
            return await db.Database.ExecuteSqlInterpolatedAsync($"""
                INSERT INTO ventanas_de_renovacion AS v
                    (programa_id, periodo_academico_id, evento_id, periodo, desde, hasta, version)
                VALUES ({e.ProgramaId}, {e.PeriodoAcademicoId}, {e.EventoId}, {e.Periodo},
                        {e.Desde.ToUniversalTime()}, {e.Hasta.ToUniversalTime()}, {e.Version})
                ON CONFLICT (programa_id, periodo_academico_id) DO UPDATE
                SET desde = EXCLUDED.desde, hasta = EXCLUDED.hasta, version = EXCLUDED.version,
                    evento_id = CASE WHEN v.version < EXCLUDED.version THEN EXCLUDED.evento_id ELSE v.evento_id END
                WHERE v.periodo = EXCLUDED.periodo AND
                    ((v.version < EXCLUDED.version AND v.evento_id <> EXCLUDED.evento_id)
                     OR (v.version = EXCLUDED.version AND v.desde = EXCLUDED.desde AND v.hasta = EXCLUDED.hasta))
                """, ct) == 1;
        }
        catch (PostgresException ex) when (ex.SqlState == PostgresErrorCodes.UniqueViolation) { return false; }
    }
}
