using Ascenso.Reporteria.Domain.Bitacora;
using Ascenso.Reporteria.Domain.Comun;
using Microsoft.EntityFrameworkCore;

namespace Ascenso.Reporteria.Infrastructure.Persistencia;

/// <summary>
/// Contexto de escritura del microservicio (esquema "reporteria", nombres en snake_case).
/// Concurrencia optimista con la columna de sistema xmin en cada raíz de agregado.
/// </summary>
public sealed class ReporteriaDbContext : DbContext
{
    public const string Esquema = "reporteria";

    /// <summary>Nombre de la propiedad sombra que EF Core mapea a la columna de sistema xmin.</summary>
    public const string Version = "Version";

    public ReporteriaDbContext(DbContextOptions<ReporteriaDbContext> options) : base(options) { }

    public DbSet<RegistroDeBitacora> RegistrosDeBitacora => Set<RegistroDeBitacora>();
    public DbSet<MensajeDeOutbox> Outbox => Set<MensajeDeOutbox>();
    public DbSet<EventoRecibido> EventosRecibidos => Set<EventoRecibido>();

    protected override void OnModelCreating(ModelBuilder modelo)
    {
        modelo.HasDefaultSchema(Esquema);
        modelo.Ignore<IEventoDeDominio>();

        MapearInfraestructuraComun(modelo);
        MapearBitacora(modelo);
    }

    /// <summary>
    /// Bitácora de auditoría consolidada (HU-70). Sin versión de fila: nunca se actualiza. La migración agrega el
    /// disparador que rechaza UPDATE, DELETE y TRUNCATE. Los datos van como texto (no jsonb) porque forman parte del
    /// sello y jsonb reordena las claves.
    /// </summary>
    private static void MapearBitacora(ModelBuilder modelo)
    {
        modelo.Entity<RegistroDeBitacora>(registro =>
        {
            registro.ToTable("registro_de_bitacora");
            registro.HasKey(r => r.Id);
            registro.Property(r => r.Id).ValueGeneratedNever();
            registro.HasIndex(r => r.Secuencia).IsUnique();
            registro.HasIndex(r => r.ClaveDeIdempotencia).IsUnique();
            registro.HasIndex(r => new { r.ProgramaId, r.OcurridoEn });
            registro.HasIndex(r => r.PersonaAfectadaId);
            registro.HasIndex(r => new { r.EntidadTipo, r.EntidadId });
            registro.HasIndex(r => r.ActorUsuarioId);
            registro.HasIndex(r => r.Accion);
            registro.Property(r => r.Origen).HasMaxLength(100);
            registro.Property(r => r.ActorTipo).HasConversion<string>().HasMaxLength(20);
            registro.Property(r => r.ActorNombre).HasMaxLength(200);
            registro.Property(r => r.ActorRol).HasMaxLength(100);
            registro.Property(r => r.Accion).HasMaxLength(150);
            registro.Property(r => r.EntidadTipo).HasMaxLength(100);
            registro.Property(r => r.EntidadId).HasMaxLength(200);
            registro.Property(r => r.EstadoAnterior).HasMaxLength(100);
            registro.Property(r => r.EstadoNuevo).HasMaxLength(100);
            registro.Property(r => r.Justificacion).HasMaxLength(4000);
            registro.Property(r => r.Datos).HasColumnType("text");
            registro.Property(r => r.Correlacion).HasMaxLength(100);
            registro.Property(r => r.HashAnterior).HasMaxLength(64).IsFixedLength();
            registro.Property(r => r.Hash).HasMaxLength(64).IsFixedLength();
            registro.Ignore(r => r.Actor);
        });
    }

    /// <summary>Outbox e inbox: las tablas técnicas de mensajería.</summary>
    private static void MapearInfraestructuraComun(ModelBuilder modelo)
    {
        modelo.Entity<MensajeDeOutbox>(outbox =>
        {
            outbox.ToTable("outbox");
            outbox.HasKey(o => o.Id);
            outbox.Property(o => o.Id).ValueGeneratedNever();
            outbox.Property(o => o.Tipo).HasMaxLength(300);
            outbox.Property(o => o.Contenido).HasColumnType("jsonb");
            outbox.Property(o => o.Correlacion).HasMaxLength(100);
            outbox.HasIndex(o => new { o.ProcesadoEn, o.OcurridoEn });
        });

        modelo.Entity<EventoRecibido>(recibido =>
        {
            recibido.ToTable("eventos_recibidos");
            recibido.HasKey(r => r.EventoId);
            recibido.Property(r => r.EventoId).ValueGeneratedNever();
            recibido.Property(r => r.Tipo).HasMaxLength(300);
            recibido.Property(r => r.Origen).HasMaxLength(100);
            recibido.Property(r => r.Correlacion).HasMaxLength(100);
            recibido.Property(r => r.Contenido).HasColumnType("jsonb");
            recibido.HasIndex(r => new { r.ProcesadoEn, r.RecibidoEn });
        });
    }
}
