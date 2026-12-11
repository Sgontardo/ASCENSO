using Ascenso.Desembolsos.Application.Revisiones;
using Ascenso.Desembolsos.Domain.Revisiones;
using Microsoft.EntityFrameworkCore;

namespace Ascenso.Desembolsos.Infrastructure.Persistencia;

internal static class MapeoDeRevisiones
{
    internal const string SuspensionVigenteId = "SuspensionVigenteId";

    public static void Configurar(ModelBuilder mb)
    {
        mb.Entity<RevisionDeSuspension>(e =>
        {
            e.ToTable("revisiones_de_suspension");
            e.HasKey(r => r.SuspensionId);
            e.Ignore(r => r.EventosPendientes);
            e.Property(r => r.Estado).HasConversion<string>();
            e.Property<uint>("xmin").HasColumnType("xid").IsRowVersion();
            e.HasIndex(r => new { r.Estado, r.FechaDeRevision });
            e.HasIndex(r => r.BecaId);
        });
        mb.Entity<BecaParaPagosFila>().Property<Guid?>(SuspensionVigenteId)
            .HasComputedColumnSql("(suspension::jsonb ->> 'SuspensionId')::uuid", stored: true);
        mb.Entity<AlertaDeRevisionDto>(e =>
        {
            e.ToTable("alertas_de_revision_de_suspension");
            e.Property<long>("Id").ValueGeneratedOnAdd();
            e.HasKey("Id");
            e.HasOne<RevisionDeSuspension>().WithMany().HasForeignKey(a => a.SuspensionId);
            e.HasIndex(a => new { a.ProgramaId, a.GeneradaEn });
        });
        mb.Entity<AplicarFechaDeRevisionModificada>(e =>
        {
            e.ToTable("posposiciones_de_revision_pendientes");
            e.HasKey(c => c.SuspensionId);
        });
        mb.Entity<CierreDeRevisionFila>(e =>
        {
            e.ToTable("cierres_de_revision");
            e.HasKey(c => c.BecaId);
        });
    }
}

internal sealed class CierreDeRevisionFila
{
    public Guid BecaId { get; init; }
    public long Version { get; set; }
}
