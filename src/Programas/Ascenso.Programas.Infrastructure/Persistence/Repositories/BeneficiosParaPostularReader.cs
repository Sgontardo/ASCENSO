using Ascenso.Programas.Application.Abstractions;
using Ascenso.Programas.Application.Historial;
using Ascenso.Programas.Domain.Historial;
using Ascenso.Programas.Domain.Ofertas;
using Ascenso.Programas.Domain.Programas;
using Microsoft.EntityFrameworkCore;

namespace Ascenso.Programas.Infrastructure.Persistence.Repositories;

public sealed class BeneficiosParaPostularReader(BecasDbContext db, IReloj reloj) : IBeneficiosParaPostular
{
    private static readonly string[] EstadosVigentes =
        [EstadosDeBeca.Otorgada, EstadosDeBeca.Activa, EstadosDeBeca.Suspendida, EstadosDeBeca.Renovada];

    public async Task<IReadOnlyList<BeneficioParaPostularDto>> ConsultarAsync(string identificacion, CancellationToken ct)
    {
        var becas = db.HistorialBecas.AsNoTracking()
            .Where(b => Enumerable.Contains(EstadosVigentes, b.Estado)
                && b.Identificacion.Replace("-", "").Replace(".", "").Replace(" ", "").ToUpper() == identificacion)
            .Select(b => new { Id = b.BecaId, b.ProgramaId, b.PeriodoAcademicoId, b.EsCompleta, b.Estado });

        var postulaciones = db.HistorialPostulaciones.AsNoTracking()
            .Where(p => p.Identificacion.Replace("-", "").Replace(".", "").Replace(" ", "").ToUpper() == identificacion)
            .Select(p => p.PostulacionId)
            .Union(db.PostulacionesSeleccionadas.AsNoTracking()
                .Where(p => p.Identificacion != null
                    && p.Identificacion.Replace("-", "").Replace(".", "").Replace(" ", "").ToUpper() == identificacion)
                .Select(p => p.PostulacionId));

        var ahora = reloj.Ahora;
        var ofertas = db.Ofertas.AsNoTracking()
            .Where(o => o.Estado == EstadoOferta.Emitida && o.FechaLimiteDeRespuesta >= ahora
                && postulaciones.Contains(o.PostulacionId))
            .Select(o => new { o.Id, o.ProgramaId, o.PeriodoAcademicoId,
                EsCompleta = o.TipoDeCobertura == TipoCobertura.Total, Estado = EstadosDeBeca.Otorgada });

        // Una sola consulta conserva la vista de la oferta emitida o de la beca que la reemplaza al aceptar.
        var beneficios = await becas.Concat(ofertas).OrderBy(b => b.Id).ToListAsync(ct);
        var programasIds = beneficios.Select(b => b.ProgramaId).Distinct().ToArray();
        var programas = await db.Programas.AsNoTracking()
            .Where(p => Enumerable.Contains(programasIds, p.Id)).ToListAsync(ct);
        var nombres = programas.ToDictionary(p => p.Id, p => p.Nombre.Valor);

        return beneficios.Select(b => new BeneficioParaPostularDto(b.Id, b.ProgramaId,
            nombres.GetValueOrDefault(b.ProgramaId) ?? b.ProgramaId.ToString("D"),
            b.PeriodoAcademicoId, b.EsCompleta, b.Estado)).ToArray();
    }
}
