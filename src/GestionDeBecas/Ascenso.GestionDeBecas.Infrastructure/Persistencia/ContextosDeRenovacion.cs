using System.Text.Json;
using Ascenso.GestionDeBecas.Application.Renovaciones;
using Ascenso.GestionDeBecas.Domain.CicloDeVida.Becas;
using Ascenso.GestionDeBecas.Domain.Comun;
using Microsoft.EntityFrameworkCore;

namespace Ascenso.GestionDeBecas.Infrastructure.Persistencia;

public sealed record DatosParaRenovacion(long Version, Guid PeriodoVigenteId, Guid PeriodoSiguienteId,
    string PeriodoSiguiente, DateTimeOffset Desde, DateTimeOffset Hasta, [property: System.Text.Json.Serialization.JsonRequired] decimal? Monto, string? Moneda,
    decimal PromedioMinimo, Guid CoordinadorId, bool ConflictoDeInteres,
    IReadOnlyList<ReglaDePermanencia> Condiciones, bool? HayConsecuenciaPendiente);

public sealed class ContextosDeRenovacion(GestionDeBecasDbContext db, ReportesAcademicosCertificados reportes, TimeZoneInfo zona)
    : IContextosDeRenovacion
{
    private static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web);

    public async Task<bool> RegistrarAsync(Guid becaId, DatosParaRenovacion datos, CancellationToken ct)
    {
        var periodo = PeriodoAcademico.Crear(datos.PeriodoSiguiente);
        var monto = Dinero.Crear(datos.Monto ?? 0, datos.Moneda ?? "");
        if (becaId == Guid.Empty || datos.Version <= 0 || datos.PeriodoVigenteId == Guid.Empty
            || datos.PeriodoSiguienteId == Guid.Empty || datos.PeriodoSiguienteId == datos.PeriodoVigenteId
            || periodo.EsFallo || (datos.Monto.HasValue && (monto.EsFallo || !monto.Valor.EsPositivo))
            || datos.Monto >= 10_000_000_000_000_000m || datos.Desde >= datos.Hasta || datos.CoordinadorId == Guid.Empty
            || datos.PromedioMinimo is < 0 or > 20
            || datos.Condiciones is null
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

    public async Task<ContextoDeRenovacion?> ObtenerAsync(Beca beca, CancellationToken ct, bool bloquear = true)
    {
        var origen = await LeerAsync(db, beca, bloquear, zona, ct);
        if (origen == null) return null;
        var (datos, ventana) = origen.Value;
        var reporte = await reportes.ObtenerAsync(beca, ct);
        var evaluacion = reporte is { MatriculaVigente: true } && datos.HayConsecuenciaPendiente is bool pendiente
            ? EvaluadorDePermanencia.Evaluar(beca, datos.PeriodoVigenteId,
                reporte.Promedio / reporte.EscalaMaxima * 20, datos.Condiciones,
                reporte.Valores, pendiente)?.Evaluacion
            : null;

        return new ContextoDeRenovacion(ventana, datos.Monto.HasValue ? Dinero.Crear(datos.Monto.Value, datos.Moneda!).Valor : null,
            datos.PromedioMinimo, evaluacion, datos.CoordinadorId, datos.ConflictoDeInteres);
    }

    internal static async Task<(DatosParaRenovacion, VentanaDeRenovacion)?> LeerAsync(
        GestionDeBecasDbContext db, Beca beca, bool bloquear, TimeZoneInfo zona, CancellationToken ct)
    {
        FormattableString consulta = bloquear
            ? (FormattableString)$"SELECT datos::text FROM contextos_de_renovacion WHERE beca_id = {beca.Id.Valor} AND periodo_vigente_id = {beca.PeriodoAcademicoId} FOR UPDATE"
            : $"SELECT datos::text FROM contextos_de_renovacion WHERE beca_id = {beca.Id.Valor} AND periodo_vigente_id = {beca.PeriodoAcademicoId}";
        var fila = await db.Database.SqlQuery<string>(consulta).ToListAsync(ct);
        if (fila.Count == 0) return null;
        var datos = JsonSerializer.Deserialize<DatosParaRenovacion>(fila.Single(), Json)!;
        var oficial = await db.Set<VentanaDeRenovacionFila>().AsNoTracking().SingleOrDefaultAsync(
            v => v.ProgramaId == beca.ProgramaId.Valor && v.PeriodoAcademicoId == datos.PeriodoSiguienteId, ct);
        var periodo = PeriodoAcademico.Crear(datos.PeriodoSiguiente).Valor;
        if (periodo <= beca.PeriodoActual || oficial != null && oficial.Periodo != periodo.Codigo) return null;
        return (datos, new VentanaDeRenovacion(beca.ProgramaId, datos.PeriodoSiguienteId, periodo,
            TimeZoneInfo.ConvertTime(oficial?.Desde ?? datos.Desde, zona), TimeZoneInfo.ConvertTime(oficial?.Hasta ?? datos.Hasta, zona)));
    }
}
