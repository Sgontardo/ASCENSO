using Ascenso.Postulaciones.Domain.Ciclos;
using Microsoft.EntityFrameworkCore;

namespace Ascenso.Postulaciones.Infrastructure.Persistencia;

public sealed class PostulanteRegistro
{
    public Guid Id { get; set; }
    public string CuentaId { get; set; } = string.Empty;
    public string TipoIdentificacion { get; set; } = string.Empty;
    public string NumeroIdentificacion { get; set; } = string.Empty;
    public string Correo { get; set; } = string.Empty;
    public string Telefono { get; set; } = string.Empty;
    public string Direccion { get; set; } = string.Empty;
    public Guid UniversidadId { get; set; }
    public Guid CarreraId { get; set; }
    public string PeriodoAcademico { get; set; } = string.Empty;
    public string CondicionAcademica { get; set; } = string.Empty;
    public string IngresoFamiliarCifrado { get; set; } = string.Empty;
    public string IntegrantesCifrado { get; set; } = string.Empty;
    public DateTimeOffset CreadoEn { get; set; }
    public DateTimeOffset ActualizadoEn { get; set; }
    public uint Version { get; set; }
}

public sealed class BitacoraRegistro
{
    public Guid Id { get; set; }
    public string Actor { get; set; } = string.Empty;
    public string Evento { get; set; } = string.Empty;
    public string Entidad { get; set; } = string.Empty;
    public Guid EntidadId { get; set; }
    public string DatosJson { get; set; } = "{}";
    public DateTimeOffset OcurridoEn { get; set; }
}

public sealed class OutboxRegistro
{
    public Guid EventoId { get; set; }
    public string Nombre { get; set; } = string.Empty;
    public int Version { get; set; } = 1;
    public DateTimeOffset OcurridoEn { get; set; }
    public string Actor { get; set; } = string.Empty;
    public Guid? ProgramaId { get; set; }
    public Guid? PersonaId { get; set; }
    public string DatosJson { get; set; } = "{}";
    public DateTimeOffset? ProcesadoEn { get; set; }
}

public sealed class EventoProcesadoRegistro
{
    public Guid EventoId { get; set; }
    public DateTimeOffset ProcesadoEn { get; set; }
}

public sealed class PostulacionesDbContext(DbContextOptions<PostulacionesDbContext> options) : DbContext(options)
{
    public const string Esquema = "postulaciones";

    public DbSet<PostulanteRegistro> Postulantes => Set<PostulanteRegistro>();
    public DbSet<CicloRegistro> Ciclos => Set<CicloRegistro>();
    public DbSet<PostulacionRegistro> Postulaciones => Set<PostulacionRegistro>();
    public DbSet<VersionDeDocumentoRegistro> VersionesDeDocumento => Set<VersionDeDocumentoRegistro>();
    public DbSet<DocumentoDePostulacionRegistro> DocumentosDePostulacion => Set<DocumentoDePostulacionRegistro>();
    public DbSet<ArchivoHuerfanoRegistro> ArchivosHuerfanos => Set<ArchivoHuerfanoRegistro>();
    public DbSet<CopiaPerfilRegistro> CopiasDePerfil => Set<CopiaPerfilRegistro>();
    public DbSet<CambioDeEstadoRegistro> CambiosDePostulacion => Set<CambioDeEstadoRegistro>();
    public DbSet<BitacoraRegistro> Bitacora => Set<BitacoraRegistro>();
    public DbSet<OutboxRegistro> Outbox => Set<OutboxRegistro>();
    public DbSet<EventoProcesadoRegistro> EventosProcesados => Set<EventoProcesadoRegistro>();
    public DbSet<EventoIgnoradoRegistro> EventosIgnorados => Set<EventoIgnoradoRegistro>();
    public DbSet<ConflictoDeInteresRegistro> ConflictosDeInteres => Set<ConflictoDeInteresRegistro>();
    public DbSet<RankingEmitidoRegistro> RankingsEmitidos => Set<RankingEmitidoRegistro>();

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        modelBuilder.HasDefaultSchema(Esquema);
        ConfiguracionDePostulaciones.Configurar(modelBuilder);
        modelBuilder.Entity<EventoIgnoradoRegistro>(e =>
        {
            e.ToTable("eventos_ignorados");
            e.HasKey(x => x.EventoId);
            e.Property(x => x.Tipo).HasMaxLength(64);
            e.Property(x => x.Motivo).HasMaxLength(64);
        });
        modelBuilder.Entity<RankingEmitidoRegistro>(e =>
        {
            e.ToTable("rankings_emitidos");
            e.HasKey(r => r.CicloId);
        });
        modelBuilder.Entity<ConflictoDeInteresRegistro>(e =>
        {
            e.ToTable("conflictos_de_interes");
            e.HasKey(c => new { c.DeclaranteId, c.PersonaId });
        });
        modelBuilder.Entity<ArchivoHuerfanoRegistro>(e =>
        {
            e.ToTable("archivos_huerfanos");
            e.HasKey(a => a.Ruta);
            e.HasIndex(a => a.RegistradoEn);
        });

        modelBuilder.Entity<CicloRegistro>(e =>
        {
            e.HasIndex(c => c.LimiteSubsanacion)
                .HasFilter("estado = 3 AND cierre_procesado AND NOT subsanacion_procesada")
                .HasDatabaseName("ix_ciclos_subsanacion_pendiente");
            e.ToTable("ciclos");
            e.HasKey(c => c.Id);
            e.Property(c => c.PeriodoAcademico).HasMaxLength(32).IsRequired();
            e.Property(c => c.Documentos).HasColumnType("jsonb").IsRequired();
            e.Property(c => c.Elegibilidad).HasColumnType("jsonb").IsRequired();
            e.Property(c => c.TotalesCierre).HasColumnType("jsonb");
            e.HasIndex(c => c.Cierre).HasFilter($"estado = {(int)EstadoCiclo.Cerrado} AND NOT cierre_procesado")
                .HasDatabaseName("ix_ciclos_cierre_pendiente");
            e.Property(c => c.Version).HasColumnName("xmin").IsRowVersion();
            e.HasIndex(c => new { c.Estado, c.Apertura });
            e.HasIndex(c => new { c.Estado, c.Cierre });
        });

        modelBuilder.Entity<PostulanteRegistro>(e =>
        {
            e.ToTable("postulantes");
            e.HasKey(x => x.Id);
            e.Property(x => x.CuentaId).HasMaxLength(128).IsRequired();
            e.Property(x => x.TipoIdentificacion).HasMaxLength(4).IsRequired();
            e.Property(x => x.NumeroIdentificacion).HasMaxLength(32).IsRequired();
            e.Property(x => x.Correo).HasMaxLength(256).IsRequired();
            e.Property(x => x.Telefono).HasMaxLength(64).IsRequired();
            e.Property(x => x.Direccion).HasMaxLength(500).IsRequired();
            e.Property(x => x.PeriodoAcademico).HasMaxLength(32).IsRequired();
            e.Property(x => x.CondicionAcademica).HasMaxLength(32).IsRequired();
            e.Property(x => x.IngresoFamiliarCifrado).IsRequired();
            e.Property(x => x.IntegrantesCifrado).IsRequired();
            e.Property(x => x.Version).IsRowVersion();

            e.HasIndex(x => x.CuentaId).IsUnique().HasDatabaseName("ux_postulantes_cuenta_id");
            e.HasIndex(x => new { x.TipoIdentificacion, x.NumeroIdentificacion })
                .IsUnique()
                .HasDatabaseName("ux_postulantes_identificacion");
        });

        modelBuilder.Entity<BitacoraRegistro>(e =>
        {
            e.ToTable("bitacora");
            e.HasKey(x => x.Id);
            e.Property(x => x.Actor).HasMaxLength(128).IsRequired();
            e.Property(x => x.Evento).HasMaxLength(128).IsRequired();
            e.Property(x => x.Entidad).HasMaxLength(64).IsRequired();
            e.Property(x => x.DatosJson).HasColumnType("jsonb").IsRequired();
        });

        modelBuilder.Entity<OutboxRegistro>(e =>
        {
            e.ToTable("outbox");
            e.HasKey(x => x.EventoId);
            e.Property(x => x.Nombre).HasMaxLength(128).IsRequired();
            e.Property(x => x.Actor).HasMaxLength(128).IsRequired();
            e.Property(x => x.DatosJson).HasColumnType("jsonb").IsRequired();
            e.HasIndex(x => x.ProcesadoEn);
        });

        modelBuilder.Entity<EventoProcesadoRegistro>(e =>
        {
            e.ToTable("eventos_procesados");
            e.HasKey(x => x.EventoId);
        });
    }
}
