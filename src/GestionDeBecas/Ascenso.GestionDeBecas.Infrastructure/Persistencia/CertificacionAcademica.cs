using Ascenso.GestionDeBecas.Application.Abstracciones;
using Ascenso.GestionDeBecas.Application.Seguimiento;
using Ascenso.GestionDeBecas.Domain.Comun;
using Ascenso.GestionDeBecas.Domain.Seguimiento;
using Microsoft.EntityFrameworkCore;
namespace Ascenso.GestionDeBecas.Infrastructure.Persistencia;

internal class ConsultaUniversitaria
{
    public Guid Id { get; set; }
    public Guid BecaId { get; set; }
    public Guid PeriodoId { get; set; }
    public DateOnly Dia { get; set; }
    public int Intentos { get; set; }
    public DateTimeOffset? Proxima { get; set; }
    public string Estado { get; set; } = "Reservada";
}
internal class RevisionUniversitaria
{
    public Guid Id { get; set; }
    public Guid ConsultaId { get; set; }
    public required string Respuesta { get; set; }
    public DateTimeOffset RecibidaEn { get; set; }
}

public sealed class CertificacionAcademica(GestionDeBecasDbContext db, ReportesAcademicosCertificados certificados,
    ISeguimientos repo, IConfiguracionDelPrograma programas, UnidadDeTrabajo unidad, IReloj reloj)
{
    public async Task<bool> RegistrarAsync(Guid id, Guid periodo, ReporteAcademicoCertificado r, CancellationToken ct,
        ConfiguracionAcademica? config = null)
    {
        var b = await db.Becas.AsNoTracking().SingleOrDefaultAsync(x => x.Id == id && x.UniversidadId == r.UniversidadId && x.PeriodoAcademicoId == periodo, ct);
        if (b == null || r.Valores == null || r.Valores.Values.Any(x => x == null)) return false;
        var abiertos = db.Set<SeguimientoFila>().Where(x => x.BecaId == id && x.PeriodoAcademicoId == periodo);
        if (config == null && await abiertos.AnyAsync(ct))
        {
            var resultado = await programas.Obtener(b.ProgramaId, b.UniversidadId, ct);
            if (!resultado.EsFallo) config = resultado.Valor;
        }
        await unidad.IniciarTransaccionAsync(ct);
        if (!await certificados.RegistrarAsync(id, periodo, r, ct))
        {
            await unidad.RevertirAsync(ct);
            return false;
        }
        var fila = await abiertos.SingleOrDefaultAsync(ct);
        // Renovación puede recibir el certificado antes de la apertura o de disponer de D5.
        if (fila != null && fila.VersionCertificada < r.Version && config != null && (r.MatriculaVigente || r.EstadoMatricula != null))
        {
            var ctx = await repo.Buscar(b.PersonaId, fila.Periodo, id, null, true, ct);
            var d = ContextoDeDecision.Crear(b.UniversidadId, "Universidad", reloj.Ahora, "Certificación académica").Valor;
            if (ctx.EsFallo || ctx.Valor.Certificado == null || ctx.Valor.Seguimiento.RecibirReporteCertificado(
                new(ctx.Valor.Certificado), config, d, b.BecarioId, b.PersonaId, b.ProgramaId, b.UniversidadId).EsFallo)
            {
                await unidad.RevertirAsync(ct);
                return false;
            }
            var s = ctx.Valor.Seguimiento;
            EvaluarPermanencia.AlRecibir(ctx.Valor, config);
            fila.VersionCertificada = r.Version;
            fila.Discrepancia = s.Discrepancia;
            fila.SinCertificacion = false;
            fila.RetiroInformado |= r.EstadoMatricula == "Retirado";
            if (s.EventosPendientes.Count > 0) await repo.Guardar(s, ct);
        }
        await unidad.ConfirmarAsync(ct);
        return true;
    }
}
