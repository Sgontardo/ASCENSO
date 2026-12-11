using System.Text.Json;
using Ascenso.GestionDeBecas.Application.Renovaciones;
using Ascenso.GestionDeBecas.Domain.CicloDeVida.Becas;
using Ascenso.GestionDeBecas.Domain.Comun;
using Microsoft.EntityFrameworkCore;

namespace Ascenso.GestionDeBecas.Infrastructure.Persistencia;

public sealed record ReporteParaRenovacion(decimal Promedio, IReadOnlyDictionary<string, ValorAcademico> Valores,
    bool HayConsecuenciaPendiente);

public sealed record DatosParaRenovacion(long Version, Guid PeriodoVigenteId, Guid PeriodoSiguienteId,
    string PeriodoSiguiente, DateTimeOffset Desde, DateTimeOffset Hasta, decimal Monto, string Moneda,
    decimal PromedioMinimo, Guid CoordinadorId, bool ConflictoDeInteres,
    IReadOnlyList<ReglaDePermanencia> Condiciones, ReporteParaRenovacion? Reporte);

public sealed class ContextosDeRenovacion(GestionDeBecasDbContext db) : IContextosDeRenovacion
{
    private static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web);

    public async Task<bool> RegistrarAsync(Guid becaId, DatosParaRenovacion datos, CancellationToken ct)
    {
        var periodo = PeriodoAcademico.Crear(datos.PeriodoSiguiente);
        var monto = Dinero.Crear(datos.Monto, datos.Moneda);
        if (becaId == Guid.Empty || datos.Version <= 0 || datos.PeriodoVigenteId == Guid.Empty
            || datos.PeriodoSiguienteId == Guid.Empty || datos.PeriodoSiguienteId == datos.PeriodoVigenteId
            || periodo.EsFallo || monto.EsFallo || !monto.Valor.EsPositivo
            || datos.Monto >= 10_000_000_000_000_000m || datos.Desde >= datos.Hasta || datos.CoordinadorId == Guid.Empty
            || datos.PromedioMinimo is < 0 or > 20
            || datos.Reporte?.Promedio is < 0 or > 20 || datos.Condiciones is null
            || datos.Condiciones.Any(c => c is null || string.IsNullOrWhiteSpace(c.Nombre)
                || !Enum.IsDefined(c.Tipo) || c.Minimo > c.Maximo))
            return false;

        var contenido = JsonSerializer.Serialize(datos, Json);
        var afectadas = await db.Database.ExecuteSqlInterpolatedAsync($"""
            INSERT INTO contextos_de_renovacion (beca_id, periodo_vigente_id, version, datos)
            SELECT id, {datos.PeriodoVigenteId}, {datos.Version}, CAST({contenido} AS jsonb)
            FROM becas WHERE id = {becaId}
            ON CONFLICT (beca_id, periodo_vigente_id) DO UPDATE SET version = EXCLUDED.version, datos = EXCLUDED.datos
            WHERE contextos_de_renovacion.version < EXCLUDED.version
                OR (contextos_de_renovacion.version = EXCLUDED.version AND contextos_de_renovacion.datos = EXCLUDED.datos)
            """, ct);
        return afectadas == 1;
    }

    public async Task<ContextoDeRenovacion?> ObtenerAsync(Beca beca, CancellationToken ct)
    {
        var fila = await db.Database.SqlQuery<string>($"""
            SELECT datos::text AS "Value" FROM contextos_de_renovacion
            WHERE beca_id = {beca.Id.Valor} AND periodo_vigente_id = {beca.PeriodoAcademicoId}
            FOR UPDATE
            """).ToListAsync(ct);
        if (fila.Count == 0)
            return null;

        var datos = JsonSerializer.Deserialize<DatosParaRenovacion>(fila.Single(), Json)!;
        var ventana = new VentanaDeRenovacion(beca.ProgramaId, datos.PeriodoSiguienteId,
            PeriodoAcademico.Crear(datos.PeriodoSiguiente).Valor, datos.Desde, datos.Hasta);
        var evaluacion = datos.Reporte is { Valores: not null } reporte
            ? EvaluadorDePermanencia.Evaluar(beca, datos.PeriodoVigenteId, reporte.Promedio, datos.Condiciones,
                reporte.Valores, reporte.HayConsecuenciaPendiente)?.Evaluacion
            : null;

        return new ContextoDeRenovacion(ventana, Dinero.Crear(datos.Monto, datos.Moneda).Valor,
            datos.PromedioMinimo, evaluacion, datos.CoordinadorId, datos.ConflictoDeInteres);
    }
}
