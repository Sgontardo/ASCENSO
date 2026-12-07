using Ascenso.Administracion.Domain.Comun;
using Microsoft.EntityFrameworkCore;

namespace Ascenso.Administracion.Infrastructure.Persistencia;

/// <summary>
/// Contexto de escritura del microservicio (esquema "administracion", nombres en snake_case).
/// Concurrencia optimista con la columna de sistema xmin en cada raíz de agregado.
/// </summary>
public sealed class AdministracionDbContext : DbContext
{
    public const string Esquema = "administracion";

    /// <summary>Nombre de la propiedad sombra que EF Core mapea a la columna de sistema xmin.</summary>
    public const string Version = "Version";

    public AdministracionDbContext(DbContextOptions<AdministracionDbContext> options) : base(options) { }

    public DbSet<RegistroDeBitacora> Bitacora => Set<RegistroDeBitacora>();
    public DbSet<MensajeDeOutbox> Outbox => Set<MensajeDeOutbox>();
    public DbSet<EventoRecibido> EventosRecibidos => Set<EventoRecibido>();

    protected override void ConfigureConventions(ModelConfigurationBuilder configuracion)
    {
        configuracion.Properties<UsuarioId>().HaveConversion<UsuarioIdConverter>();
    }

    protected override void OnModelCreating(ModelBuilder modelo)
    {
        modelo.HasDefaultSchema(Esquema);
        modelo.Ignore<IEventoDeDominio>();

        MapearInfraestructuraComun(modelo);
    }

    /// <summary>Bitácora local, outbox e inbox: las tres tablas técnicas que tienen todos los servicios.</summary>
    private static void MapearInfraestructuraComun(ModelBuilder modelo)
    {
        modelo.Entity<RegistroDeBitacora>(bitacora =>
        {
            bitacora.ToTable("bitacora");
            bitacora.HasKey(b => b.Id);
            bitacora.Property(b => b.Id).UseIdentityAlwaysColumn();
            bitacora.HasIndex(b => b.EventoId).IsUnique();
            bitacora.HasIndex(b => b.OcurridoEn);
            bitacora.Property(b => b.Evento).HasMaxLength(100);
            bitacora.Property(b => b.Agregado).HasMaxLength(100);
            bitacora.Property(b => b.ActorRol).HasMaxLength(100).IsRequired();
            bitacora.Property(b => b.Datos).HasColumnType("jsonb");
            bitacora.Property(b => b.Correlacion).HasMaxLength(100);
        });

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
