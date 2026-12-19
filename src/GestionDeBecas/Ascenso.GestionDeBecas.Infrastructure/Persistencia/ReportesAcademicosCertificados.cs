using System.Text.Json;
using Ascenso.GestionDeBecas.Domain.CicloDeVida.Becas;
using Microsoft.EntityFrameworkCore;

namespace Ascenso.GestionDeBecas.Infrastructure.Persistencia;

public sealed record ReporteAcademicoCertificado(long Version, Guid UniversidadId, decimal Promedio,
    decimal EscalaMaxima, int MateriasAprobadas, int MateriasReprobadas, bool MatriculaVigente,
    string ReferenciaDeCertificacion, IReadOnlyDictionary<string, ValorAcademico> Valores, [property: System.Text.Json.Serialization.JsonIgnore(Condition = System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)] string? EstadoMatricula = null);

public sealed class ReportesAcademicosCertificados(GestionDeBecasDbContext db) : Application.CicloDeVida.IConstanciasDeMatricula
{
    private static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web);

    public async Task<bool> RegistrarAsync(Guid becaId, Guid periodoId, ReporteAcademicoCertificado reporte, CancellationToken ct)
    {
        if (becaId == Guid.Empty || periodoId == Guid.Empty || reporte.Version <= 0
            || reporte.EstadoMatricula != null && (!Domain.Seguimiento.EstadoDeMatricula.Valido(reporte.EstadoMatricula)
                || reporte.MatriculaVigente != (reporte.EstadoMatricula == "Inscrito"))
            || reporte.UniversidadId == Guid.Empty || reporte.EscalaMaxima <= 0
            || reporte.Promedio < 0 || reporte.Promedio > reporte.EscalaMaxima
            || reporte.MateriasAprobadas < 0 || reporte.MateriasReprobadas < 0
            || string.IsNullOrWhiteSpace(reporte.ReferenciaDeCertificacion)
            || reporte.ReferenciaDeCertificacion.Length > 1024 || reporte.Valores is null)
            return false;

        var contenido = JsonSerializer.Serialize(reporte, Json);
        var afectadas = await db.Database.ExecuteSqlInterpolatedAsync($"""
            INSERT INTO reportes_academicos_certificados (beca_id, periodo_academico_id, version, datos)
            SELECT id, {periodoId}, {reporte.Version}, CAST({contenido} AS jsonb)
            FROM becas WHERE id = {becaId} AND universidad_id = {reporte.UniversidadId}
                AND periodo_academico_id = {periodoId}
                AND estado IN ('Activa', 'Renovada', 'Suspendida')
            FOR UPDATE
            ON CONFLICT (beca_id, periodo_academico_id) DO UPDATE SET version = EXCLUDED.version, datos = EXCLUDED.datos
            WHERE reportes_academicos_certificados.version < EXCLUDED.version
                OR (reportes_academicos_certificados.version = EXCLUDED.version
                    AND reportes_academicos_certificados.datos = EXCLUDED.datos)
            """, ct);
        return afectadas == 1;
    }

    public async Task<bool> VerificadaAsync(Beca beca, Guid periodo, string referencia, CancellationToken ct)
    {
        var r = await LeerAsync(beca, periodo, ct);
        return r is { MatriculaVigente: true, EstadoMatricula: null or "Inscrito" } &&
            r.UniversidadId == beca.UniversidadId.Valor && r.ReferenciaDeCertificacion == referencia;
    }

    internal Task<ReporteAcademicoCertificado?> ObtenerAsync(Beca beca, CancellationToken ct)
        => LeerAsync(beca, beca.PeriodoAcademicoId, ct);

    private async Task<ReporteAcademicoCertificado?> LeerAsync(Beca beca, Guid periodo, CancellationToken ct)
    {
        var datos = await db.Database.SqlQuery<string>($"""
            SELECT datos::text AS "Value" FROM reportes_academicos_certificados
            WHERE beca_id = {beca.Id.Valor} AND periodo_academico_id = {periodo}
            """).SingleOrDefaultAsync(ct);
        return datos is null ? null : JsonSerializer.Deserialize<ReporteAcademicoCertificado>(datos, Json);
    }
}
