using Becas.Infrastructure.Persistence.Conversiones;
using System.Text.Json;
using Becas.Domain.Donantes;
using Becas.Domain.Programas;
using Becas.Infrastructure.Persistence.Entities;
using Microsoft.EntityFrameworkCore;

namespace Becas.Infrastructure.Persistence;

public class BecasDbContext : DbContext
{
    public BecasDbContext(DbContextOptions<BecasDbContext> options) : base(options)
    {
    }

    public DbSet<ProgramaDeBeca> Programas => Set<ProgramaDeBeca>();
    public DbSet<Aporte> Aportes => Set<Aporte>();
    public DbSet<AjusteDeAporte> AjustesDeAporte => Set<AjusteDeAporte>();
    public DbSet<Donante> Donantes => Set<Donante>();
    public DbSet<BitacoraEntryEntity> Bitacora => Set<BitacoraEntryEntity>();

    /// <summary>Índice único de la identificación del donante (CA-29.1); <see cref="UnitOfWork"/> traduce su violación.</summary>
    public const string IndiceIdentificacionDelDonante = "IX_Donantes_IdentificacionNormalizada";

    /// <summary>HU-29 (CA-29.4): los aportes y los ajustes no se modifican ni se borran, tampoco desde la persistencia.</summary>
    protected override void OnConfiguring(DbContextOptionsBuilder optionsBuilder)
        => optionsBuilder.AddInterceptors(InmutabilidadDeAportesInterceptor.Instancia);

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        base.OnModelCreating(modelBuilder);

        // ── 3.1.1 Configuración de ProgramaDeBeca ──────────────────────────
        modelBuilder.Entity<ProgramaDeBeca>(builder =>
        {
            builder.ToTable("ProgramasDeBeca");
            builder.HasKey(p => p.Id);

            // Value Object NombrePrograma con HasConversion
            builder.Property(p => p.Nombre)
                .HasConversion(
                    v => v.Valor,
                    s => NombrePrograma.Crear(s).Valor)
                .HasMaxLength(120)
                .IsRequired();

            // Shadow Property para NombreNormalizado con índice único (PeriodoInicioId, NombreNormalizado) (3.1.3)
            builder.Property<string>("NombreNormalizado")
                .HasMaxLength(120)
                .IsRequired();

            builder.HasIndex("PeriodoInicioId", "NombreNormalizado")
                .IsUnique();

            builder.Property(p => p.Descripcion)
                .HasMaxLength(1000);

            builder.Property(p => p.PeriodoInicioId)
                .IsRequired();

            // Value Objects Cupo y Duracion
            builder.Property(p => p.Cupo)
                .HasConversion(
                    v => v.Valor,
                    i => Cupo.Crear(i).Valor)
                .IsRequired();

            builder.Property(p => p.Duracion)
                .HasConversion(
                    v => v.Valor,
                    i => DuracionEnPeriodos.Crear(i).Valor)
                .IsRequired();

            builder.Property(p => p.Estado)
                .HasConversion<int>()
                .IsRequired();

            builder.Property(p => p.CoordinadorId)
                .IsRequired();

            builder.Property(p => p.PermiteAcumulacion)
                .IsRequired();

            builder.Property(p => p.ExigeCompromiso)
                .IsRequired();

            // PresupuestoTotal es un getter derivado: ignorar en BD
            builder.Ignore(p => p.PresupuestoTotal);
            builder.Ignore(p => p.EventosDominio);

            // ── HU-28 (tarea 4.2): revisión de la Dirección ─────────────────────
            // La versión de revisión es el token de concurrencia: dos decisiones (o guardados) sobre la misma
            // versión → la segunda falla con DbUpdateConcurrencyException (design HU-28, decisión 3).
            builder.Property(p => p.VersionDeRevision)
                .IsConcurrencyToken()
                .IsRequired();

            builder.Property(p => p.EnviadoAAprobacionEn);

            builder.Property(p => p.UltimasObservaciones)
                .HasConversion(HistorialDeRevisionesJson.ConvertidorDeObservaciones)
                .HasMaxLength(Observaciones.LargoMaximo)
                .IsRequired(false);

            // HistorialDeRevisiones es una vista de solo lectura; lo que se persiste es su lista interna, como JSON.
            builder.Ignore(p => p.HistorialDeRevisiones);
            builder.Property<List<DecisionDeRevision>>("_historialDeRevisiones")
                .HasColumnName("HistorialDeRevisiones")
                .HasConversion(HistorialDeRevisionesJson.Convertidor, HistorialDeRevisionesJson.Comparador)
                .UsePropertyAccessMode(PropertyAccessMode.Field)
                .IsRequired();

            // HU-27 (tarea 4.2): configuración como documento JSON reconstruido con las fábricas del dominio.
            builder.Property(p => p.Configuracion)
                .HasColumnName("Configuracion")
                .HasConversion(ConfiguracionDelProgramaJson.Convertidor, ConfiguracionDelProgramaJson.Comparador)
                .IsRequired(false);

            // Cobertura (Strategy) con discriminador y serialización de parámetros
            builder.Property(p => p.Cobertura)
                .HasConversion(
                    c => SerializarCobertura(c),
                    s => DeserializarCobertura(s))
                .HasColumnName("Cobertura")
                .IsRequired();

            // Relación con Aporte (3.1.2)
            builder.HasMany(p => p.Aportes)
                .WithOne()
                .HasForeignKey(a => a.ProgramaId)
                .OnDelete(DeleteBehavior.Cascade);

            builder.Navigation(p => p.Aportes)
                .UsePropertyAccessMode(PropertyAccessMode.Field);

            // HU-29 (tarea 4.2): los ajustes son filas propias, nunca cambios sobre el aporte original.
            builder.HasMany(p => p.Ajustes)
                .WithOne()
                .HasForeignKey(a => a.ProgramaId)
                .OnDelete(DeleteBehavior.Cascade);

            builder.Navigation(p => p.Ajustes)
                .UsePropertyAccessMode(PropertyAccessMode.Field);
        });

        // ── 3.1.2 Configuración de Aporte ──────────────────────────────────
        modelBuilder.Entity<Aporte>(builder =>
        {
            builder.ToTable("Aportes");
            builder.HasKey(a => a.Id);
            // El id lo genera el dominio: un aporte nuevo descubierto en la colección se inserta, nunca se actualiza.
            builder.Property(a => a.Id).ValueGeneratedNever();

            builder.Property(a => a.ProgramaId)
                .IsRequired();

            builder.Property(a => a.DonanteId)
                .IsRequired();

            builder.Property(a => a.Monto)
                .HasConversion(
                    v => v.Valor,
                    d => Dinero.Crear(d).Valor)
                .HasPrecision(18, 2)
                .IsRequired();

            builder.Property(a => a.FechaRegistro)
                .IsRequired();

            // HU-29: datos completos del aporte (periodo, fecha del aporte, referencia del acuerdo y quién lo registró).
            builder.Property(a => a.PeriodoAcademicoId)
                .IsRequired();

            builder.Property(a => a.FechaDelAporte)
                .IsRequired();

            builder.Property(a => a.ReferenciaDelAcuerdo)
                .HasMaxLength(Aporte.LargoMaximoDeReferencia)
                .IsRequired();

            builder.Property(a => a.RegistradoPor)
                .IsRequired();
        });

        // ── HU-29: AjusteDeAporte (inmutable, tabla propia) ─────────────────
        modelBuilder.Entity<AjusteDeAporte>(builder =>
        {
            builder.ToTable("AjustesDeAporte");
            builder.HasKey(a => a.Id);
            builder.Property(a => a.Id).ValueGeneratedNever();

            builder.Property(a => a.ProgramaId).IsRequired();
            builder.Property(a => a.AporteOriginalId).IsRequired();

            builder.HasOne<Aporte>()
                .WithMany()
                .HasForeignKey(a => a.AporteOriginalId)
                .OnDelete(DeleteBehavior.Restrict);

            builder.Property(a => a.Monto)
                .HasConversion(v => v.Valor, d => MontoDeAjuste.Crear(d).Valor)
                .HasPrecision(18, 2)
                .IsRequired();

            builder.Property(a => a.Justificacion)
                .HasConversion(v => v.Valor, s => Justificacion.Crear(s).Valor)
                .HasMaxLength(1000)
                .IsRequired();

            builder.Property(a => a.RegistradoEn).IsRequired();
            builder.Property(a => a.RegistradoPor).IsRequired();
        });

        // ── HU-29: Donante ──────────────────────────────────────────────────
        modelBuilder.Entity<Donante>(builder =>
        {
            builder.ToTable("Donantes");
            builder.HasKey(d => d.Id);
            builder.Property(d => d.Id).ValueGeneratedNever();

            builder.Property(d => d.Nombre)
                .HasConversion(v => v.Valor, s => NombreODenominacion.Crear(s).Valor)
                .HasMaxLength(150)
                .IsRequired();

            builder.Property(d => d.Tipo).HasConversion<int>().IsRequired();
            builder.Property(d => d.Estado).HasConversion<int>().IsRequired();
            builder.Property(d => d.RegistradoEn).IsRequired();

            // Identificación tal como se escribió, normalizada (única, CA-29.1) y su tipo.
            builder.OwnsOne(d => d.Identificacion, id =>
            {
                id.Property(i => i.Valor).HasColumnName("Identificacion").HasMaxLength(20).IsRequired();
                id.Property(i => i.Normalizada).HasColumnName("IdentificacionNormalizada").HasMaxLength(20).IsRequired();
                id.Property(i => i.Tipo).HasColumnName("IdentificacionTipo").HasConversion<int>().IsRequired();
                id.Ignore(i => i.Enmascarada);
                id.HasIndex(i => i.Normalizada).IsUnique().HasDatabaseName(IndiceIdentificacionDelDonante);
            });
            builder.Navigation(d => d.Identificacion).IsRequired();

            builder.OwnsOne(d => d.Contacto, c =>
            {
                c.Property(x => x.Persona).HasColumnName("ContactoPersona").HasMaxLength(150).IsRequired();
                c.Property(x => x.Correo).HasColumnName("ContactoCorreo").HasMaxLength(254).IsRequired();
                c.Property(x => x.Telefono).HasColumnName("ContactoTelefono").HasMaxLength(30).IsRequired();
            });
            builder.Navigation(d => d.Contacto).IsRequired();

            builder.Ignore(d => d.EventosDominio);
            builder.Ignore(d => d.PuedeAportar);
        });

        // ── Bitácora (specs/bitacora-auditoria.spec.md) ─────────────────────
        modelBuilder.Entity<BitacoraEntryEntity>(builder =>
        {
            builder.ToTable("BitacoraAuditoria");
            builder.HasKey(b => b.Id);

            builder.Property(b => b.Evento)
                .HasMaxLength(100)
                .IsRequired();

            builder.Property(b => b.ActorRol)
                .HasMaxLength(50)
                .IsRequired();

            builder.Property(b => b.Justificacion)
                .HasMaxLength(1000)
                .IsRequired();

            builder.Property(b => b.FechaHora)
                .IsRequired();
        });
    }

    public override int SaveChanges()
    {
        ActualizarSombras();
        return base.SaveChanges();
    }

    public override Task<int> SaveChangesAsync(CancellationToken cancellationToken = default)
    {
        ActualizarSombras();
        return base.SaveChangesAsync(cancellationToken);
    }

    private void ActualizarSombras()
    {
        foreach (var entry in ChangeTracker.Entries<ProgramaDeBeca>())
        {
            if (entry.State is EntityState.Added or EntityState.Modified)
            {
                entry.Property("NombreNormalizado").CurrentValue = entry.Entity.Nombre.Normalizado;
            }
        }
    }

    private static string SerializarCobertura(Cobertura cobertura)
    {
        var dto = cobertura switch
        {
            CoberturaTotal => new CoberturaPersistenceModel(TipoCobertura.Total, null, null),
            CoberturaParcial cp => new CoberturaPersistenceModel(TipoCobertura.Parcial, cp.Porcentaje, null),
            CoberturaMontoFijo cmf => new CoberturaPersistenceModel(TipoCobertura.MontoFijo, null, cmf.Monto.Valor),
            _ => throw new InvalidOperationException("Tipo de cobertura no soportado.")
        };
        return JsonSerializer.Serialize(dto);
    }

    private static Cobertura DeserializarCobertura(string json)
    {
        var model = JsonSerializer.Deserialize<CoberturaPersistenceModel>(json)
            ?? throw new InvalidOperationException("No se pudo deserializar la cobertura.");

        return model.Tipo switch
        {
            TipoCobertura.Total => Cobertura.Total(),
            TipoCobertura.Parcial => Cobertura.Parcial(model.Porcentaje!.Value).Valor,
            TipoCobertura.MontoFijo => Cobertura.MontoFijo(Dinero.Crear(model.MontoFijo!.Value).Valor).Valor,
            _ => throw new InvalidOperationException($"Tipo de cobertura desconocido: {model.Tipo}")
        };
    }

    private sealed record CoberturaPersistenceModel(TipoCobertura Tipo, int? Porcentaje, decimal? MontoFijo);
}
