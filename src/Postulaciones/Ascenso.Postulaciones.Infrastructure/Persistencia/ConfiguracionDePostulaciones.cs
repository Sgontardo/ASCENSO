using Microsoft.EntityFrameworkCore;

namespace Ascenso.Postulaciones.Infrastructure.Persistencia;

internal static class ConfiguracionDePostulaciones
{
    public static void Configurar(ModelBuilder modelo)
    {
        modelo.Entity<PostulacionRegistro>(e =>
        {
            e.Property(p => p.MotivoNoElegible).HasColumnType("jsonb");
            e.HasIndex(p => p.FechaLimitePropia).HasFilter("estado = 'EnVerificacion' AND fecha_limite_propia IS NOT NULL")
                .HasDatabaseName("ix_postulaciones_subsanacion_propia");
            e.ToTable("postulaciones");
            e.HasKey(p => p.Id);
            e.Property(p => p.Estado).HasConversion<string>().HasMaxLength(24);
            e.Property(p => p.Numero).HasMaxLength(15);
            e.Property(p => p.Version).HasColumnName("xmin").IsRowVersion();
            e.HasIndex(p => new { p.PostulanteId, p.CicloId }).IsUnique()
                .HasFilter("estado NOT IN ('Retirada', 'SinEfecto')").HasDatabaseName(PostulacionesPersistencia.IndiceVigente);
            e.HasIndex(p => p.Numero).IsUnique().HasDatabaseName("ux_postulaciones_numero");
            e.HasIndex(p => p.CicloId);
            e.HasIndex(p => new { p.CicloId, p.Estado });
            e.HasOne<PostulanteRegistro>().WithMany().HasForeignKey(p => p.PostulanteId).OnDelete(DeleteBehavior.Restrict);
            e.HasOne<CicloRegistro>().WithMany().HasForeignKey(p => p.CicloId).OnDelete(DeleteBehavior.Restrict);
        });
        modelo.Entity<DocumentoDePostulacionRegistro>(e =>
        {
            e.ToTable("postulacion_documentos");
            e.HasKey(d => d.Id);
            e.HasIndex(d => new { d.PostulacionId, d.Tipo }).IsUnique();
            e.HasOne<PostulacionRegistro>().WithMany(p => p.Documentos).HasForeignKey(d => d.PostulacionId);
        });
        modelo.Entity<VersionDeDocumentoRegistro>(e =>
        {
            e.Property(v => v.MotivoRechazo).HasMaxLength(500);
            e.ToTable("postulacion_versiones_documento");
            e.HasKey(v => v.Id);
            e.HasIndex(v => new { v.DocumentoId, v.Numero }).IsUnique();
            e.HasIndex(v => v.DocumentoId).IsUnique().HasFilter("vigente").HasDatabaseName("ux_postulacion_documento_vigente");
            e.HasIndex(v => v.ReferenciaArchivo);
            e.Property(v => v.NombreOriginal).HasMaxLength(255);
            e.Property(v => v.TipoMime).HasMaxLength(80);
            e.Property(v => v.Sha256).HasMaxLength(64);
            e.Property(v => v.Estado).HasConversion<string>().HasMaxLength(16);
            e.HasOne<DocumentoDePostulacionRegistro>().WithMany(d => d.Versiones).HasForeignKey(v => v.DocumentoId);
        });
        modelo.Entity<CopiaPerfilRegistro>(e =>
        {
            e.ToTable("postulacion_copias_perfil");
            e.HasKey(c => c.PostulacionId);
            e.HasOne<PostulacionRegistro>().WithOne().HasForeignKey<CopiaPerfilRegistro>(c => c.PostulacionId);
        });
        modelo.Entity<CambioDeEstadoRegistro>(e =>
        {
            e.ToTable("postulacion_cambios_estado");
            e.HasKey(c => c.Id);
            e.Property(c => c.Anterior).HasConversion<string>().HasMaxLength(24);
            e.Property(c => c.Nuevo).HasConversion<string>().HasMaxLength(24);
            e.Property(c => c.Actor).HasMaxLength(128);
            e.HasOne<PostulacionRegistro>().WithMany().HasForeignKey(c => c.PostulacionId);
        });
    }
}
