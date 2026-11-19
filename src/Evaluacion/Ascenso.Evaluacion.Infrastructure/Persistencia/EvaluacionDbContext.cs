using Ascenso.Evaluacion.Domain.Comites;
using Ascenso.Evaluacion.Domain.Comun;
using Microsoft.EntityFrameworkCore;

namespace Ascenso.Evaluacion.Infrastructure.Persistencia;

using Evaluacion = Ascenso.Evaluacion.Domain.Evaluaciones.Evaluacion;

/// <summary>
/// Contexto de escritura del microservicio (esquema "evaluacion", nombres en snake_case).
/// Concurrencia optimista con la columna de sistema xmin en cada raíz de agregado (D-A2-05).
/// </summary>
public sealed class EvaluacionDbContext : DbContext
{
    public const string Esquema = "evaluacion";

    /// <summary>Nombre de la propiedad sombra que EF Core mapea a la columna de sistema xmin.</summary>
    public const string Version = "Version";

    public EvaluacionDbContext(DbContextOptions<EvaluacionDbContext> options) : base(options) { }

    public DbSet<ComiteEvaluador> Comites => Set<ComiteEvaluador>();
    public DbSet<Evaluacion> Evaluaciones => Set<Evaluacion>();
    public DbSet<RegistroDeBitacora> Bitacora => Set<RegistroDeBitacora>();
    public DbSet<MensajeDeOutbox> Outbox => Set<MensajeDeOutbox>();
    public DbSet<EventoProcesado> EventosProcesados => Set<EventoProcesado>();

    protected override void ConfigureConventions(ModelConfigurationBuilder configuracion)
    {
        configuracion.Properties<ProgramaId>().HaveConversion<ProgramaIdConverter>();
        configuracion.Properties<UsuarioId>().HaveConversion<UsuarioIdConverter>();
        configuracion.Properties<CicloId>().HaveConversion<CicloIdConverter>();
        configuracion.Properties<PostulacionId>().HaveConversion<PostulacionIdConverter>();
        configuracion.Properties<EvaluacionId>().HaveConversion<EvaluacionIdConverter>();
    }

    protected override void OnModelCreating(ModelBuilder modelo)
    {
        modelo.HasDefaultSchema(Esquema);
        modelo.Ignore<IEventoDeDominio>();

        modelo.Entity<ComiteEvaluador>(comite =>
        {
            comite.ToTable("comite_evaluador");
            comite.HasKey(c => c.ProgramaId);
            comite.Property(c => c.ProgramaId).ValueGeneratedNever();
            comite.Property(c => c.JefaturaId);
            comite.Property<uint>(Version).IsRowVersion();
            comite.Ignore(c => c.EventosPendientes);
            comite.Ignore(c => c.CumpleMinimoDeMiembros);

            comite.OwnsMany(c => c.Miembros, miembro =>
            {
                miembro.ToTable("miembro_del_comite");
                miembro.WithOwner().HasForeignKey("ProgramaId");
                miembro.HasKey("ProgramaId", nameof(MiembroDelComite.UsuarioId));
                miembro.Property(m => m.UsuarioId).ValueGeneratedNever();
                miembro.Property(m => m.Nombre).HasMaxLength(200).IsRequired();
                miembro.Property(m => m.Tipo).HasConversion<string>().HasMaxLength(20);
                miembro.HasIndex(m => m.UsuarioId);
            });
            comite.Navigation(c => c.Miembros).HasField("_miembros").UsePropertyAccessMode(PropertyAccessMode.Field);
        });

        modelo.Entity<Evaluacion>(evaluacion =>
        {
            evaluacion.ToTable("evaluacion");
            evaluacion.HasKey(e => e.Id);
            evaluacion.Property(e => e.Id).ValueGeneratedNever();
            evaluacion.Property(e => e.Estado).HasConversion<string>().HasMaxLength(20);
            evaluacion.Property(e => e.MotivoDeAnulacion).HasConversion<string>().HasMaxLength(30);
            evaluacion.Property<uint>(Version).IsRowVersion();
            evaluacion.Ignore(e => e.EventosPendientes);
            evaluacion.Ignore(e => e.EsValida);
            evaluacion.HasIndex(e => new { e.EvaluadorId, e.ProgramaId, e.Estado });
            evaluacion.HasIndex(e => new { e.ProgramaId, e.Estado });
        });

        modelo.Entity<RegistroDeBitacora>(bitacora =>
        {
            bitacora.ToTable("bitacora");
            bitacora.HasKey(b => b.Id);
            bitacora.Property(b => b.Id).UseIdentityAlwaysColumn();
            bitacora.HasIndex(b => b.EventoId).IsUnique();
            bitacora.HasIndex(b => new { b.ProgramaId, b.OcurridoEn });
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

        modelo.Entity<EventoProcesado>(procesado =>
        {
            procesado.ToTable("eventos_procesados");
            procesado.HasKey(p => new { p.EventoId, p.Manejador });
            procesado.Property(p => p.Manejador).HasMaxLength(200);
        });
    }
}
