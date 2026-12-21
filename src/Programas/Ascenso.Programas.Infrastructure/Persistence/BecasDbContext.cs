using Ascenso.Programas.Domain.Compromisos;
using Ascenso.Programas.Domain.Becarios;
using Ascenso.Programas.Domain.Ofertas;
using Ascenso.Programas.Domain.Programas.Reservas;
using Ascenso.Programas.Infrastructure.Persistence.Conversiones;
using System.Text.Json;
using Ascenso.Programas.Domain.Donantes;
using Ascenso.Programas.Domain.Programas;
using Ascenso.Programas.Domain.Universidades;
using Ascenso.Programas.Infrastructure.Persistence.Entities;
using Microsoft.EntityFrameworkCore;

namespace Ascenso.Programas.Infrastructure.Persistence;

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
    public DbSet<MensajeDeOutbox> Outbox => Set<MensajeDeOutbox>();
    public DbSet<EventoProcesado> EventosProcesados => Set<EventoProcesado>();
    public DbSet<UsoDeCosto> UsosDeCostos => Set<UsoDeCosto>();
    public DbSet<VistaPresupuestoDePrograma> VistaDePresupuesto => Set<VistaPresupuestoDePrograma>();
    public DbSet<OfertaDeBeca> Ofertas => Set<OfertaDeBeca>();
    public DbSet<Becario> Becarios => Set<Becario>();
    public DbSet<CompromisoDelBecario> Compromisos => Set<CompromisoDelBecario>();
    public DbSet<EstadoDeBeca> EstadosDeBeca => Set<EstadoDeBeca>();
    public DbSet<ConflictoDeInteres> ConflictosDeInteres => Set<ConflictoDeInteres>();
    public DbSet<HistorialPostulacionFila> HistorialPostulaciones => Set<HistorialPostulacionFila>();
    public DbSet<HistorialBecaFila> HistorialBecas => Set<HistorialBecaFila>();
    public DbSet<HistorialDesembolsoFila> HistorialDesembolsos => Set<HistorialDesembolsoFila>();
    public DbSet<HistorialReporteFila> HistorialReportes => Set<HistorialReporteFila>();
    public DbSet<PostulacionSeleccionadaFila> PostulacionesSeleccionadas => Set<PostulacionSeleccionadaFila>();
    public DbSet<UniversidadAliada> Universidades => Set<UniversidadAliada>();
    public DbSet<Convenio> Convenios => Set<Convenio>();

    /// <summary>Índice único del RIF de la universidad (CA-30.2); <see cref="UnitOfWork"/> traduce su violación.</summary>
    public const string IndiceIdentificacionDeUniversidad = "ix_universidades_aliadas_identificacion_normalizada";

    /// <summary>Índice único de la identificación del donante (CA-29.1); <see cref="UnitOfWork"/> traduce su violación.</summary>
    public const string IndiceIdentificacionDelDonante = "ix_donantes_identificacion_normalizada";

    /// <summary>Esquema propio del servicio dentro de la base ascenso_programas (design decisión 2).</summary>
    public const string Esquema = "programas";
    public const string IndiceOfertaVigentePorPostulacion = "ix_ofertas_de_beca_postulacion_vigente";

    /// <summary>
    /// Configuración común del proveedor: PostgreSQL, nombres en snake_case e historial de migraciones en el esquema
    /// del servicio. La usan la aplicación, la fábrica de diseño y las pruebas.
    /// </summary>
    public static T Opciones<T>(T opciones, string cadena) where T : DbContextOptionsBuilder
    {
        opciones
            .UseNpgsql(cadena, npgsql => npgsql.MigrationsHistoryTable("__ef_migrations_history", Esquema))
            .UseSnakeCaseNamingConvention();
        return opciones;
    }

    /// <summary>HU-29 (CA-29.4): los aportes y los ajustes no se modifican ni se borran, tampoco desde la persistencia.</summary>
    protected override void OnConfiguring(DbContextOptionsBuilder optionsBuilder)
        => optionsBuilder.AddInterceptors(InmutabilidadDeAportesInterceptor.Instancia);

    /// <summary>
    /// PostgreSQL guarda <see cref="DateTimeOffset"/> como timestamptz y solo acepta desplazamiento 0: todas las fechas
    /// se normalizan a UTC al guardar (p. ej. una FechaDelAporte enviada con -04:00).
    /// </summary>
    protected override void ConfigureConventions(ModelConfigurationBuilder configuracion)
    {
        configuracion.Properties<DateTimeOffset>().HaveConversion<Conversiones.DateTimeOffsetAUtc>();
        configuracion.Properties<DateTimeOffset?>().HaveConversion<Conversiones.DateTimeOffsetAUtc>();
    }

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        base.OnModelCreating(modelBuilder);
        modelBuilder.HasDefaultSchema(Esquema);

        // ── 3.1.1 Configuración de ProgramaDeBeca ──────────────────────────
        modelBuilder.Entity<ProgramaDeBeca>(builder =>
        {
            builder.ToTable("programas_de_beca");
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
                .HasColumnName("historial_de_revisiones")
                .HasColumnType("jsonb")
                .HasConversion(HistorialDeRevisionesJson.Convertidor, HistorialDeRevisionesJson.Comparador)
                .UsePropertyAccessMode(PropertyAccessMode.Field)
                .IsRequired();

            builder.Property<List<MovimientoDeDesembolso>>("_movimientosDeDesembolso")
                .HasColumnName("movimientos_de_desembolso")
                .HasColumnType("jsonb")
                .HasDefaultValueSql("'[]'::jsonb")
                .HasConversion(MovimientosDeDesembolsoJson.Convertidor, MovimientosDeDesembolsoJson.Comparador)
                .UsePropertyAccessMode(PropertyAccessMode.Field)
                .IsRequired();

            // HU-27 (tarea 4.2): configuración como documento JSON reconstruido con las fábricas del dominio.
            builder.Property(p => p.Configuracion)
                .HasColumnName("configuracion")
                .HasColumnType("jsonb")
                .HasConversion(ConfiguracionDelProgramaJson.Convertidor, ConfiguracionDelProgramaJson.Comparador)
                .IsRequired(false);

            // Cobertura (Strategy) con discriminador y serialización de parámetros
            builder.Property(p => p.Cobertura)
                .HasConversion(
                    c => SerializarCobertura(c),
                    s => DeserializarCobertura(s))
                .HasColumnName("cobertura")
                .HasColumnType("jsonb")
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

            // HU-33: reservas de presupuesto y cupo (Vigentes y Liberadas).
            builder.HasMany(p => p.Reservas)
                .WithOne()
                .HasForeignKey(r => r.ProgramaId)
                .OnDelete(DeleteBehavior.Cascade);

            builder.Navigation(p => p.Reservas)
                .UsePropertyAccessMode(PropertyAccessMode.Field);
        });

        // ── HU-34: ofertas de beca ─────────────────────────────────────────
        modelBuilder.Entity<OfertaDeBeca>(builder =>
        {
            builder.ToTable("ofertas_de_beca");
            builder.HasKey(o => o.Id);
            builder.Property(o => o.Id).ValueGeneratedNever();
            builder.Ignore(o => o.EventosDominio);
            builder.Property(o => o.Origen).HasConversion<string>().HasMaxLength(20).IsRequired();
            builder.Property(o => o.Estado).HasConversion<string>().HasMaxLength(20).IsRequired();
            builder.Property(o => o.TipoDeCobertura).HasConversion<string>().HasMaxLength(20).IsRequired();
            builder.Property(o => o.CostoDeReferenciaAplicado).HasPrecision(18, 2);
            builder.Property(o => o.MontoPorPeriodo).HasConversion(v => v.Valor, d => Dinero.Crear(d).Valor).HasPrecision(18, 2).IsRequired();
            builder.Ignore(o => o.Condiciones);
            builder.Property<List<string>>("_condiciones").HasColumnName("condiciones").UsePropertyAccessMode(PropertyAccessMode.Field).IsRequired();
            builder.OwnsOne(o => o.Carta, c =>
            {
                c.Property(x => x.Ruta).HasColumnName("carta_ruta").HasMaxLength(500).IsRequired();
                c.Property(x => x.TipoMime).HasColumnName("carta_tipo").HasMaxLength(100).IsRequired();
                c.Property(x => x.TamanoEnBytes).HasColumnName("carta_tamano").IsRequired();
            });
            builder.Navigation(o => o.Carta).IsRequired();
            builder.Property(o => o.MotivoDeRechazo).HasMaxLength(500);
            builder.Property(o => o.Version).IsConcurrencyToken().IsRequired();
            // INV-OFE-02: una sola oferta Emitida o Aceptada por postulación.
            builder.HasIndex(o => o.PostulacionId).IsUnique().HasFilter("estado IN ('Emitida', 'Aceptada')")
                .HasDatabaseName(IndiceOfertaVigentePorPostulacion);
            builder.HasIndex(o => new { o.PostulanteId, o.Estado });
            builder.HasIndex(o => new { o.Estado, o.FechaLimiteDeRespuesta });
        });

        // HU-35: becario (uno por postulante, INV-BCR-01) y compromiso del becario.
        modelBuilder.Entity<Becario>(builder =>
        {
            builder.ToTable("becarios");
            builder.HasKey(b => b.Id);
            builder.Property(b => b.Id).ValueGeneratedNever();
            builder.Ignore(b => b.EventosDominio);
            builder.Property(b => b.Identificacion).HasMaxLength(30).IsRequired();
            // HU-68: el nombre viaja en el evento BecarioHabilitado; no requiere columna nueva (sin migración).
            builder.Ignore(b => b.Nombre);
            builder.HasIndex(b => b.PostulanteId).IsUnique();
        });

        modelBuilder.Entity<CompromisoDelBecario>(builder =>
        {
            builder.ToTable("compromisos_del_becario");
            builder.HasKey(c => c.Id);
            builder.Property(c => c.Id).ValueGeneratedNever();
            builder.Ignore(c => c.EventosDominio);
            builder.Ignore(c => c.HabilitaDesembolsos);
            builder.Property(c => c.TextoDeObligaciones).HasMaxLength(10_000).IsRequired();
            builder.Property(c => c.Estado).HasConversion<string>().HasMaxLength(20).IsRequired();
            builder.Property(c => c.Version).IsConcurrencyToken().IsRequired();
            builder.HasIndex(c => c.BecaId).IsUnique();
            // HU-37: versiones del compromiso (INV-COM-04); la lista pública es una vista ordenada del campo.
            builder.Ignore(c => c.Versiones);
            builder.Ignore(c => c.MotivoDelUltimoRechazo);
            builder.HasMany<VersionDelCompromiso>("_versiones").WithOne().HasForeignKey(v => v.CompromisoId).OnDelete(DeleteBehavior.Cascade);
            builder.Navigation("_versiones").UsePropertyAccessMode(PropertyAccessMode.Field);
            builder.HasIndex(c => new { c.ProgramaId, c.Estado });
        });

        modelBuilder.Entity<VersionDelCompromiso>(builder =>
        {
            builder.ToTable("versiones_del_compromiso");
            builder.HasKey(v => v.Id);
            builder.Property(v => v.Id).ValueGeneratedNever();
            builder.OwnsOne(v => v.Archivo, a =>
            {
                a.Property(x => x.Ruta).HasColumnName("archivo_ruta").HasMaxLength(500).IsRequired();
                a.Property(x => x.TipoMime).HasColumnName("archivo_tipo").HasMaxLength(100).IsRequired();
                a.Property(x => x.TamanoEnBytes).HasColumnName("archivo_tamano").IsRequired();
            });
            builder.Navigation(v => v.Archivo).IsRequired();
            builder.Property(v => v.Resultado).HasConversion<string>().HasMaxLength(20);
            builder.Property(v => v.MotivoDeRechazo).HasMaxLength(1000);
            builder.HasIndex(v => new { v.CompromisoId, v.Numero }).IsUnique();
        });

        // ── HU-39: historial de becas (modelo de lectura) ───────────────────
        modelBuilder.Entity<HistorialPostulacionFila>(builder =>
        {
            builder.ToTable("historial_postulaciones");
            builder.HasKey(p => p.PostulacionId);
            builder.Property(p => p.PostulacionId).ValueGeneratedNever();
            builder.Property(p => p.Identificacion).HasMaxLength(30).IsRequired();
            builder.Property(p => p.Estado).HasMaxLength(30).IsRequired();
            builder.Property(p => p.Motivo).HasMaxLength(1000);
            builder.HasIndex(p => p.Identificacion);
            builder.HasIndex(p => new { p.ProgramaId, p.PeriodoAcademicoId });
        });

        modelBuilder.Entity<HistorialBecaFila>(builder =>
        {
            builder.ToTable("historial_becas");
            builder.HasKey(b => b.BecaId);
            builder.Property(b => b.BecaId).ValueGeneratedNever();
            builder.Property(b => b.Identificacion).HasMaxLength(30).IsRequired();
            builder.Property(b => b.Cobertura).HasMaxLength(20).IsRequired();
            builder.Property(b => b.Estado).HasMaxLength(20).IsRequired();
            builder.Property(b => b.MontoPorPeriodo).HasPrecision(18, 2);
            builder.Property(b => b.Motivo).HasMaxLength(1000);
            builder.HasIndex(b => b.Identificacion);
            builder.HasIndex(b => b.PostulanteId);
            builder.HasIndex(b => new { b.ProgramaId, b.PeriodoAcademicoId });
        });

        modelBuilder.Entity<HistorialDesembolsoFila>(builder =>
        {
            builder.ToTable("historial_desembolsos");
            builder.HasKey(d => d.DesembolsoId);
            builder.Property(d => d.DesembolsoId).ValueGeneratedNever();
            builder.Property(d => d.Monto).HasPrecision(18, 2);
            builder.Property(d => d.MontoDevuelto).HasPrecision(18, 2);
            builder.HasIndex(d => d.BecaId);
        });

        modelBuilder.Entity<HistorialReporteFila>(builder =>
        {
            builder.ToTable("historial_reportes");
            builder.HasKey(r => r.Id);
            builder.Property(r => r.Id).ValueGeneratedNever();
            builder.Property(r => r.Resultado).HasMaxLength(30).IsRequired();
            builder.HasIndex(r => r.BecaId);
        });

        // HU-38 (RN-02): réplica de los conflictos de interés declarados (Área 7).
        modelBuilder.Entity<ConflictoDeInteres>(builder =>
        {
            builder.ToTable("conflictos_de_interes");
            builder.HasKey(c => c.Id);
            builder.Property(c => c.Id).ValueGeneratedNever();
            builder.HasIndex(c => new { c.DeclaranteId, c.PersonaId }).IsUnique();
        });

        // HU-37: réplica del estado de la beca (Área 5).
        modelBuilder.Entity<EstadoDeBeca>(builder =>
        {
            builder.ToTable("estados_de_beca");
            builder.HasKey(e => e.BecaId);
            builder.Property(e => e.BecaId).ValueGeneratedNever();
            builder.Property(e => e.Estado).HasMaxLength(20).IsRequired();
        });

        // HU-34: bandeja de postulaciones seleccionadas (modelo de lectura alimentado por el Área 2).
        modelBuilder.Entity<PostulacionSeleccionadaFila>(builder =>
        {
            builder.ToTable("postulaciones_seleccionadas");
            builder.HasKey(p => p.PostulacionId);
            builder.Property(p => p.PostulacionId).ValueGeneratedNever();
            builder.Property(p => p.NombreDelPostulante).HasMaxLength(200).IsRequired();
            builder.Property(p => p.Identificacion).HasMaxLength(30).IsRequired();
            builder.Property(p => p.Origen).HasConversion<string>().HasMaxLength(20).IsRequired();
            builder.HasIndex(p => new { p.ProgramaId, p.AtendidaEn });
        });

        // ── HU-32: modelo de lectura del presupuesto (CQRS) ─────────────────
        modelBuilder.Entity<VistaPresupuestoDePrograma>(builder =>
        {
            builder.ToTable("vista_presupuesto_de_programas");
            builder.HasKey(v => v.ProgramaId);
            builder.Property(v => v.ProgramaId).ValueGeneratedNever();
            builder.Property(v => v.Nombre).HasMaxLength(120).IsRequired();
            builder.Property(v => v.Estado).HasMaxLength(30).IsRequired();
            foreach (var monto in new[] { nameof(VistaPresupuestoDePrograma.PresupuestoTotal), nameof(VistaPresupuestoDePrograma.OfertasEmitidas),
                         nameof(VistaPresupuestoDePrograma.BecasSinDesembolsar), nameof(VistaPresupuestoDePrograma.RenovacionesPendientes),
                         nameof(VistaPresupuestoDePrograma.Comprometido), nameof(VistaPresupuestoDePrograma.Desembolsado),
                         nameof(VistaPresupuestoDePrograma.Disponible) })
                builder.Property(monto).HasPrecision(18, 2);
            builder.HasIndex(v => v.CoordinadorId);
        });

        // ── HU-33: reservas de presupuesto ─────────────────────────────────
        modelBuilder.Entity<ReservaDePresupuesto>(builder =>
        {
            builder.ToTable("reservas_de_presupuesto");
            builder.HasKey(r => r.Id);
            builder.Property(r => r.Id).ValueGeneratedNever();
            builder.Property(r => r.Origen).HasConversion<string>().HasMaxLength(20).IsRequired();
            builder.Property(r => r.Estado).HasConversion<string>().HasMaxLength(20).IsRequired();
            builder.Property(r => r.MontoReservado).HasConversion(v => v.Valor, d => Dinero.Crear(d).Valor).HasPrecision(18, 2).IsRequired();
            builder.Property(r => r.MontoDesembolsado).HasConversion(v => v.Valor, d => Dinero.Crear(d).Valor).HasPrecision(18, 2).IsRequired();
            builder.Property(r => r.MontoLiberadoOriginal).HasPrecision(18, 2);
            builder.Property(r => r.ReservadaEn).IsRequired();
            builder.Ignore(r => r.EstaVigente);
            builder.Ignore(r => r.Pendiente);
            // Idempotencia (design decisión 3): una operación produce a lo sumo una reserva.
            builder.HasIndex(r => r.OperacionId).IsUnique();
            builder.HasIndex(r => new { r.ProgramaId, r.OrigenId });
        });

        // ── 3.1.2 Configuración de Aporte ──────────────────────────────────
        modelBuilder.Entity<Aporte>(builder =>
        {
            builder.ToTable("aportes");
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
            builder.ToTable("ajustes_de_aporte");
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
            builder.ToTable("donantes");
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
                id.Property(i => i.Valor).HasColumnName("identificacion").HasMaxLength(20).IsRequired();
                id.Property(i => i.Normalizada).HasColumnName("identificacion_normalizada").HasMaxLength(20).IsRequired();
                id.Property(i => i.Tipo).HasColumnName("identificacion_tipo").HasConversion<int>().IsRequired();
                id.Ignore(i => i.Enmascarada);
                id.HasIndex(i => i.Normalizada).IsUnique().HasDatabaseName(IndiceIdentificacionDelDonante);
            });
            builder.Navigation(d => d.Identificacion).IsRequired();

            builder.OwnsOne(d => d.Contacto, c =>
            {
                c.Property(x => x.Persona).HasColumnName("contacto_persona").HasMaxLength(150).IsRequired();
                c.Property(x => x.Correo).HasColumnName("contacto_correo").HasMaxLength(254).IsRequired();
                c.Property(x => x.Telefono).HasColumnName("contacto_telefono").HasMaxLength(30).IsRequired();
            });
            builder.Navigation(d => d.Contacto).IsRequired();

            builder.Ignore(d => d.EventosDominio);
            builder.Ignore(d => d.PuedeAportar);
        });

        // ── HU-30: UniversidadAliada con convenios, carreras y costos ────────
        modelBuilder.Entity<UniversidadAliada>(builder =>
        {
            builder.ToTable("universidades_aliadas");
            builder.HasKey(u => u.Id);
            builder.Property(u => u.Id).ValueGeneratedNever();

            builder.Property(u => u.Nombre)
                .HasConversion(v => v.Valor, s => NombreDeUniversidad.Crear(s).Valor)
                .HasMaxLength(200)
                .IsRequired();

            builder.OwnsOne(u => u.Identificacion, id =>
            {
                id.Property(i => i.Valor).HasColumnName("identificacion").HasMaxLength(20).IsRequired();
                id.Property(i => i.Normalizada).HasColumnName("identificacion_normalizada").HasMaxLength(20).IsRequired();
                id.HasIndex(i => i.Normalizada).IsUnique().HasDatabaseName(IndiceIdentificacionDeUniversidad);
            });
            builder.Navigation(u => u.Identificacion).IsRequired();

            builder.OwnsOne(u => u.Contacto, c =>
            {
                c.Property(x => x.Nombre).HasColumnName("contacto_nombre").HasMaxLength(150).IsRequired();
                c.Property(x => x.Cargo).HasColumnName("contacto_cargo").HasMaxLength(100).IsRequired();
                c.Property(x => x.Correo).HasColumnName("contacto_correo").HasMaxLength(254).IsRequired();
                c.Property(x => x.Telefono).HasColumnName("contacto_telefono").HasMaxLength(30).IsRequired();
            });
            builder.Navigation(u => u.Contacto).IsRequired();

            // Datos bancarios cifrados en una sola columna (design decisión 4).
            builder.Property(u => u.DatosBancarios)
                .HasColumnName("datos_bancarios")
                .HasConversion(DatosBancariosCifrados.Convertidor)
                .IsRequired();

            builder.OwnsOne(u => u.Integracion, i =>
            {
                i.Property(x => x.UrlDeLaApi).HasColumnName("integracion_url").HasMaxLength(500);
                i.Property(x => x.FormatoDeNotas).HasColumnName("integracion_formato").HasConversion<int>();
                i.Property(x => x.EscalaMinima).HasColumnName("integracion_escala_minima").HasPrecision(6, 2);
                i.Property(x => x.EscalaMaxima).HasColumnName("integracion_escala_maxima").HasPrecision(6, 2);
            });

            builder.Property(u => u.RegistradaEn).IsRequired();
            builder.Property(u => u.Version).IsConcurrencyToken().IsRequired();

            builder.HasMany(u => u.Convenios).WithOne().HasForeignKey(c => c.UniversidadId).OnDelete(DeleteBehavior.Cascade);
            builder.Navigation(u => u.Convenios).UsePropertyAccessMode(PropertyAccessMode.Field);
            builder.HasMany(u => u.Carreras).WithOne().HasForeignKey(c => c.UniversidadId).OnDelete(DeleteBehavior.Cascade);
            builder.Navigation(u => u.Carreras).UsePropertyAccessMode(PropertyAccessMode.Field);
            builder.HasMany(u => u.Costos).WithOne().HasForeignKey(c => c.UniversidadId).OnDelete(DeleteBehavior.Cascade);
            builder.Navigation(u => u.Costos).UsePropertyAccessMode(PropertyAccessMode.Field);

            builder.Ignore(u => u.ConvenioVigente);
            builder.Ignore(u => u.CarrerasActivas);
            builder.Ignore(u => u.EventosDominio);
        });

        modelBuilder.Entity<Convenio>(builder =>
        {
            builder.ToTable("convenios");
            builder.HasKey(c => c.Id);
            builder.Property(c => c.Id).ValueGeneratedNever();
            builder.Property(c => c.Resumen)
                .HasConversion(v => v.Valor, s => ResumenDelConvenio.Crear(s).Valor)
                .HasMaxLength(2_000)
                .IsRequired();
            builder.OwnsOne(c => c.Documento, d =>
            {
                d.Property(x => x.Ruta).HasColumnName("documento_ruta").HasMaxLength(500).IsRequired();
                d.Property(x => x.TipoMime).HasColumnName("documento_tipo").HasMaxLength(100).IsRequired();
                d.Property(x => x.TamanoEnBytes).HasColumnName("documento_tamano").IsRequired();
            });
            builder.Navigation(c => c.Documento).IsRequired();
            builder.OwnsOne(c => c.Vigencia, v =>
            {
                v.Property(x => x.Inicio).HasColumnName("inicio").IsRequired();
                v.Property(x => x.Fin).HasColumnName("fin").IsRequired();
            });
            builder.Navigation(c => c.Vigencia).IsRequired();
            builder.Property(c => c.Estado).HasConversion<int>().IsRequired();
            builder.Property(c => c.RegistradoEn).IsRequired();
        });

        modelBuilder.Entity<CarreraDelConvenio>(builder =>
        {
            builder.ToTable("carreras_del_convenio");
            builder.HasKey(c => c.Id);
            builder.Property(c => c.Id).ValueGeneratedNever();
            builder.Property(c => c.Nombre)
                .HasConversion(v => v.Valor, s => NombreDeCarrera.Crear(s).Valor)
                .HasMaxLength(150)
                .IsRequired();
            builder.Property(c => c.AgregadaEn).IsRequired();
            builder.Ignore(c => c.EstaActiva);
        });

        modelBuilder.Entity<CostoDeMatriculaDeReferencia>(builder =>
        {
            builder.ToTable("costos_de_matricula");
            builder.HasKey(c => c.Id);
            builder.Property(c => c.Id).ValueGeneratedNever();
            builder.Property(c => c.Monto)
                .HasConversion(v => v.Valor, d => Dinero.Crear(d).Valor)
                .HasPrecision(18, 2)
                .IsRequired();
            builder.HasIndex(c => new { c.UniversidadId, c.CarreraId, c.PeriodoAcademicoId }).IsUnique();
            builder.Property(c => c.RegistradoEn).IsRequired();
            builder.HasMany(c => c.Correcciones).WithOne().HasForeignKey(k => k.CostoId).OnDelete(DeleteBehavior.Cascade);
            builder.Navigation(c => c.Correcciones).UsePropertyAccessMode(PropertyAccessMode.Field);
        });

        // HU-31 FA-1: historial de correcciones de cada costo.
        modelBuilder.Entity<CorreccionDeCosto>(builder =>
        {
            builder.ToTable("correcciones_de_costo");
            builder.HasKey(k => k.Id);
            builder.Property(k => k.Id).ValueGeneratedNever();
            builder.Property(k => k.MontoAnterior).HasConversion(v => v.Valor, d => Dinero.Crear(d).Valor).HasPrecision(18, 2).IsRequired();
            builder.Property(k => k.MontoNuevo).HasConversion(v => v.Valor, d => Dinero.Crear(d).Valor).HasPrecision(18, 2).IsRequired();
            builder.Property(k => k.Justificacion)
                .HasConversion(v => v.Valor, s => Justificacion.Crear(s).Valor)
                .HasMaxLength(1000)
                .IsRequired();
            builder.Property(k => k.RegistradoPor).IsRequired();
            builder.Property(k => k.RegistradoEn).IsRequired();
        });

        // HU-31 CA-31.4: usos del costo en cálculos (los registran las HU de oferta, renovación y desembolso).
        modelBuilder.Entity<UsoDeCosto>(builder =>
        {
            builder.ToTable("usos_de_costos");
            builder.HasKey(u => u.Id);
            builder.Property(u => u.Id).ValueGeneratedNever();
            builder.Property(u => u.Origen).HasMaxLength(50).IsRequired();
            builder.HasIndex(u => new { u.UniversidadId, u.CarreraId, u.PeriodoAcademicoId });
        });

        // ── Cambio técnico: outbox (D-A3-01) y eventos recibidos (design decisiones 6 y 8) ──
        modelBuilder.Entity<MensajeDeOutbox>(builder =>
        {
            builder.ToTable("outbox");
            builder.HasKey(m => m.Id);
            builder.Property(m => m.Id).ValueGeneratedNever();
            builder.Property(m => m.Tipo).HasMaxLength(100).IsRequired();
            builder.Property(m => m.Correlacion).HasMaxLength(100).IsRequired();
            builder.Property(m => m.Contenido).HasColumnType("jsonb").IsRequired();
            builder.Property(m => m.UltimoError).HasMaxLength(2000);
            // El despachador busca los pendientes en orden de ocurrencia.
            builder.HasIndex(m => new { m.EnviadoEn, m.OcurridoEn });
        });

        modelBuilder.Entity<EventoProcesado>(builder =>
        {
            builder.ToTable("eventos_procesados");
            builder.HasKey(e => e.EventoId);
            builder.Property(e => e.EventoId).ValueGeneratedNever();
            builder.Property(e => e.Tipo).HasMaxLength(100).IsRequired();
            builder.Property(e => e.Origen).HasMaxLength(100).IsRequired();
        });

        // ── Bitácora (specs/bitacora-auditoria.spec.md) ─────────────────────
        modelBuilder.Entity<BitacoraEntryEntity>(builder =>
        {
            builder.ToTable("bitacora_auditoria");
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
