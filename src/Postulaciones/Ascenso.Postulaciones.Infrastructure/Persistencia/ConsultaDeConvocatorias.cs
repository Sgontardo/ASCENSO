using System.Text.Json;
using Ascenso.Postulaciones.Application.Convocatorias;
using Ascenso.Postulaciones.Domain.Ciclos;
using Microsoft.EntityFrameworkCore;

namespace Ascenso.Postulaciones.Infrastructure.Persistencia;

internal sealed class ConsultaDeConvocatorias(PostulacionesDbContext db) : IConsultaDeConvocatorias
{
    private static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web);

    public Task<IReadOnlyList<ConvocatoriaLeida>> AbiertasAsync(DateTimeOffset ahora, CancellationToken ct) =>
        LeerResumenesAsync(Abiertas(ahora).OrderBy(c => c.Cierre).ThenBy(c => c.Id), ct);

    public Task<IReadOnlyList<ConvocatoriaLeida>> ProximasAsync(DateTimeOffset ahora, CancellationToken ct) =>
        LeerResumenesAsync(db.Ciclos.AsNoTracking().Where(c => c.Estado == EstadoCiclo.Programado && ahora < c.Apertura)
            .OrderBy(c => c.Apertura).ThenBy(c => c.Id), ct);

    public async Task<DetalleConvocatoriaLeido?> DetalleAsync(Guid id, DateTimeOffset ahora, CancellationToken ct)
    {
        var fila = await Abiertas(ahora).Where(c => c.Id == id).Select(c => new
        {
            Resumen = new ResumenPersistido(c.Id, c.ProgramaId, c.PeriodoAcademico, c.Apertura, c.Cierre, c.Cupo, c.Elegibilidad),
            c.LimiteSubsanacion, c.PromedioMinimo, c.UmbralIngreso, c.Documentos
        }).SingleOrDefaultAsync(ct);
        return fila is null ? null : new DetalleConvocatoriaLeido(fila.Resumen.Convertir(), fila.LimiteSubsanacion,
            fila.PromedioMinimo, fila.UmbralIngreso, JsonSerializer.Deserialize<DocumentoRequerido[]>(fila.Documentos, Json)!);
    }

    public Task<PerfilAcademicoParaConvocatoria?> PerfilAsync(string cuentaId, CancellationToken ct) =>
        db.Postulantes.AsNoTracking().Where(p => p.CuentaId == cuentaId)
            .Select(p => new PerfilAcademicoParaConvocatoria(p.UniversidadId, p.CarreraId)).SingleOrDefaultAsync(ct);

    private IQueryable<CicloRegistro> Abiertas(DateTimeOffset ahora) => db.Ciclos.AsNoTracking().Where(c =>
        (c.Estado == EstadoCiclo.Programado || c.Estado == EstadoCiclo.Abierto)
        && c.Apertura <= ahora && ahora < c.Cierre);

    private static async Task<IReadOnlyList<ConvocatoriaLeida>> LeerResumenesAsync(
        IQueryable<CicloRegistro> ciclos, CancellationToken ct)
    {
        var filas = await ciclos.Select(c => new ResumenPersistido(c.Id, c.ProgramaId, c.PeriodoAcademico,
            c.Apertura, c.Cierre, c.Cupo, c.Elegibilidad)).ToListAsync(ct);
        return filas.Select(f => f.Convertir()).ToArray();
    }

    private sealed record ResumenPersistido(Guid Id, Guid ProgramaId, string Periodo, DateTimeOffset Apertura,
        DateTimeOffset Cierre, int Cupo, string Elegibilidad)
    {
        public ConvocatoriaLeida Convertir() => new(Id, ProgramaId, Periodo, Apertura, Cierre, Cupo,
            JsonSerializer.Deserialize<ElegibilidadHeredada>(Elegibilidad, Json)!);
    }
}
