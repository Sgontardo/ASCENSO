using Ascenso.Comunicaciones.Domain.Comun;
using Ascenso.Comunicaciones.Domain.Notificaciones;
using Ascenso.Comunicaciones.Domain.Recordatorios;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using Microsoft.EntityFrameworkCore.Storage.ValueConversion;
using Microsoft.EntityFrameworkCore;

namespace Ascenso.Comunicaciones.Infrastructure.Persistencia;

/// <summary>
/// Contexto de escritura del microservicio (esquema "comunicaciones", nombres en snake_case).
/// Concurrencia optimista con la columna de sistema xmin en cada raíz de agregado.
/// </summary>
public sealed class ComunicacionesDbContext : DbContext
{
    public const string Esquema = "comunicaciones";

    /// <summary>Nombre de la propiedad sombra que EF Core mapea a la columna de sistema xmin.</summary>
    public const string Version = "Version";

    public ComunicacionesDbContext(DbContextOptions<ComunicacionesDbContext> options) : base(options) { }

    public DbSet<Notificacion> Notificaciones => Set<Notificacion>();
    public DbSet<Plazo> Plazos => Set<Plazo>();
    public DbSet<PoliticaDeComunicacion> PoliticasDeComunicacion => Set<PoliticaDeComunicacion>();
    public DbSet<RegistroDeBitacora> Bitacora => Set<RegistroDeBitacora>();
    public DbSet<MensajeDeOutbox> Outbox => Set<MensajeDeOutbox>();
    public DbSet<EventoRecibido> EventosRecibidos => Set<EventoRecibido>();

    protected override void ConfigureConventions(ModelConfigurationBuilder configuracion)
    {
        configuracion.Properties<UsuarioId>().HaveConversion<UsuarioIdConverter>();
        configuracion.Properties<NotificacionId>().HaveConversion<NotificacionIdConverter>();
        configuracion.Properties<PlazoId>().HaveConversion<PlazoIdConverter>();
    }

    protected override void OnModelCreating(ModelBuilder modelo)
    {
        modelo.HasDefaultSchema(Esquema);
        modelo.Ignore<IEventoDeDominio>();

        modelo.Entity<Notificacion>(MapearNotificacion);
        modelo.Entity<Plazo>(MapearPlazo);
        modelo.Entity<PoliticaDeComunicacion>(MapearPoliticaDeComunicacion);

        MapearInfraestructuraComun(modelo);
    }

    /// <summary>
    /// Notificaciones (HU-62): los value objects como tipos complejos (columnas de la misma fila) y las entregas en su
    /// tabla. El índice único (evento de origen, destinatario, tipo) garantiza I-N2 aunque dos procesos compitan.
    /// </summary>
    private static void MapearNotificacion(EntityTypeBuilder<Notificacion> notificacion)
    {
        notificacion.ToTable("notificacion");
        notificacion.HasKey(n => n.Id);
        notificacion.Property(n => n.Id).ValueGeneratedNever();
        notificacion.Property(n => n.Tipo).HasMaxLength(100).IsRequired();
        notificacion.Property<uint>(Version).IsRowVersion();
        notificacion.Ignore(n => n.EventosPendientes);
        notificacion.Ignore(n => n.Estado);

        notificacion.ComplexProperty(n => n.EventoOrigen, evento =>
        {
            evento.Property(e => e.Id).HasColumnName("evento_origen_id");
            evento.Property(e => e.Nombre).HasColumnName("evento_origen_nombre").HasMaxLength(100);
            evento.Property(e => e.OcurridoEn).HasColumnName("evento_origen_ocurrido_en");
        });
        notificacion.ComplexProperty(n => n.Destinatario, destinatario =>
        {
            destinatario.Property(d => d.CuentaId).HasColumnName("destinatario_cuenta_id");
            destinatario.Property(d => d.Tipo).HasColumnName("destinatario_tipo").HasConversion<string>().HasMaxLength(20);
            destinatario.Property(d => d.Nombre).HasColumnName("destinatario_nombre").HasMaxLength(200);
            destinatario.Property(d => d.Correo).HasColumnName("destinatario_correo").HasMaxLength(254);
            destinatario.Ignore(d => d.TieneCorreo);
        });
        notificacion.ComplexProperty(n => n.Contenido, contenido =>
        {
            contenido.Property(c => c.QueOcurrio).HasColumnName("que_ocurrio").HasMaxLength(ContenidoDeNotificacion.LongitudMaxima);
            contenido.Property(c => c.Enlace).HasColumnName("enlace").HasMaxLength(300);
            contenido.ComplexProperty(c => c.Accion, accion =>
            {
                accion.Property(a => a.Descripcion).HasColumnName("accion_esperada").HasMaxLength(300);
                accion.Property(a => a.FechaLimite).HasColumnName("fecha_limite");
            });
        });

        notificacion.OwnsMany(n => n.Entregas, entrega =>
        {
            entrega.ToTable("entrega");
            entrega.WithOwner().HasForeignKey("NotificacionId");
            entrega.HasKey(e => e.Id);
            entrega.Property(e => e.Id).ValueGeneratedNever();
            entrega.Property(e => e.Canal).HasConversion<string>().HasMaxLength(20);
            entrega.Property(e => e.Estado).HasConversion<string>().HasMaxLength(20);
            entrega.Property(e => e.UltimoError).HasMaxLength(Entrega.LongitudMaximaDelError);
            entrega.HasIndex(e => new { e.Estado, e.ProximoIntentoEn });
        });
        notificacion.Navigation(n => n.Entregas).HasField("_entregas").UsePropertyAccessMode(PropertyAccessMode.Field);
    }

    /// <summary>Bitácora local, outbox e inbox: las tres tablas técnicas que tienen todos los servicios.</summary>
    /// <summary>
    /// Recordatorios (HU-63): las antelaciones ya recordadas y las de la política son listas de enteros (integer[]
    /// de PostgreSQL). Un solo plazo Pendiente por tipo y referencia.
    /// </summary>
    private static void MapearPlazo(EntityTypeBuilder<Plazo> plazo)
    {
        plazo.ToTable("plazo");
        plazo.HasKey(p => p.Id);
        plazo.Property(p => p.Id).ValueGeneratedNever();
        plazo.Property(p => p.Tipo).HasConversion<string>().HasMaxLength(30);
        plazo.Property(p => p.TipoDeResponsable).HasConversion<string>().HasMaxLength(20);
        plazo.Property(p => p.Estado).HasConversion<string>().HasMaxLength(20);
        plazo.Ignore(p => p.RecordatoriosEnviados);
        plazo.Property<List<int>>("_recordatoriosEnviados").HasColumnName("recordatorios_enviados");
        plazo.Ignore(p => p.Evaluaciones);
        plazo.Ignore(p => p.Pendientes);
        plazo.Property<List<Guid>>("_evaluaciones").HasColumnName("evaluaciones");
        plazo.HasIndex(p => new { p.Tipo, p.ReferenciaId }).IsUnique().HasFilter("estado = 'Pendiente'");
        plazo.HasIndex(p => new { p.Estado, p.FechaLimite });
        plazo.HasIndex(p => p.AsignacionesSinAvisar).HasFilter("asignaciones_sin_avisar > 0");
        plazo.Property<uint>(Version).IsRowVersion();
        plazo.Ignore(p => p.EventosPendientes);
    }

    private static void MapearPoliticaDeComunicacion(EntityTypeBuilder<PoliticaDeComunicacion> politica)
    {
        politica.ToTable("politica_de_comunicacion");
        politica.HasKey(p => p.ProgramaId);
        politica.Property(p => p.ProgramaId).ValueGeneratedNever();
        politica.Ignore(p => p.Antelaciones);
        politica.Ignore(p => p.AntelacionesAnteriores);
        politica.Property<List<int>>("_dias").HasColumnName("antelaciones");
        politica.Property<List<int>>("_diasAnteriores").HasColumnName("antelaciones_anteriores");
        politica.Ignore(p => p.AntelacionesDelComite);
        politica.Property<List<int>>("_horasDelComite").HasColumnName("antelaciones_del_comite");
        politica.Property<uint>(Version).IsRowVersion();
        politica.Ignore(p => p.EventosPendientes);
    }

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

internal sealed class UsuarioIdConverter() : ValueConverter<UsuarioId, Guid>(id => id.Valor, valor => new UsuarioId(valor));
internal sealed class NotificacionIdConverter() : ValueConverter<NotificacionId, Guid>(id => id.Valor, valor => new NotificacionId(valor));
internal sealed class PlazoIdConverter() : ValueConverter<PlazoId, Guid>(id => id.Valor, valor => new PlazoId(valor));
