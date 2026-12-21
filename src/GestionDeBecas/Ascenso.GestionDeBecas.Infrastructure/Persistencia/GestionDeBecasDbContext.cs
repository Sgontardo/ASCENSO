using Ascenso.GestionDeBecas.Domain.Comun;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Design;

namespace Ascenso.GestionDeBecas.Infrastructure.Persistencia;

public sealed class GestionDeBecasDbContext(DbContextOptions<GestionDeBecasDbContext> options) : DbContext(options)
{
    private readonly List<RaizDeAgregado> _agregadosModificados = [];

    public DbSet<BecaFila> Becas => Set<BecaFila>();
    public DbSet<RenovacionFila> Renovaciones => Set<RenovacionFila>();
    public DbSet<BitacoraFila> Bitacora => Set<BitacoraFila>();
    public DbSet<OutboxMensajeFila> OutboxMensajes => Set<OutboxMensajeFila>();
    public DbSet<EventoProcesadoFila> EventosProcesados => Set<EventoProcesadoFila>();

    internal void RegistrarAgregado(RaizDeAgregado agregado)
    {
        if (!_agregadosModificados.Contains(agregado))
            _agregadosModificados.Add(agregado);
    }

    internal IReadOnlyList<IEventoDeDominio> ExtraerEventosDeAgregados()
    {
        var eventos = new List<IEventoDeDominio>();
        foreach (var agregado in _agregadosModificados)
            eventos.AddRange(agregado.ExtraerEventos());

        _agregadosModificados.Clear();
        return eventos;
    }

    internal void LimpiarAgregados()
    {
        foreach (var agregado in _agregadosModificados)
            agregado.LimpiarEventos();

        _agregadosModificados.Clear();
    }

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        modelBuilder.Entity<ConsultaUniversitaria>(b =>
        {
            b.ToTable("consultas_academicas_universitarias");
            b.HasIndex(x => new { x.BecaId, x.PeriodoId, x.Dia }).IsUnique();
        });
        modelBuilder.Entity<RevisionUniversitaria>().ToTable("respuestas_academicas_para_revision");
        modelBuilder.Entity<PeriodoReporteFila>(b =>
        {
            b.ToTable("periodos_de_reporte");
            b.HasIndex(x => new { x.PeriodoAcademicoId, x.ProgramaId }).IsUnique().AreNullsDistinct(false);
        });
        modelBuilder.Entity<AvisoFila>(b =>
        {
            b.ToTable("avisos_de_reporte", t => t.HasCheckConstraint("ck_aviso_positivo", "numero_de_aviso > 0 AND dias_de_atraso > 0"));
            b.HasIndex(x => new { x.BecaId, x.PeriodoAcademicoId, x.Dia }).IsUnique();
            b.HasIndex(x => new { x.BecaId, x.PeriodoAcademicoId, x.NumeroDeAviso }).IsUnique();
            b.HasIndex(x => x.EventoId).IsUnique();
            b.HasIndex(x => x.EventoResumenId);
            b.HasOne<SeguimientoFila>().WithMany().HasForeignKey(x => x.SeguimientoId).OnDelete(DeleteBehavior.Restrict);
        });
        modelBuilder.Entity<EvaluacionFila>(b =>
        {
            b.ToTable("evaluaciones_permanencia");
            b.Property(x => x.ResultadosCondiciones).HasColumnType("jsonb");
            b.HasIndex(x => x.ReporteId).IsUnique();
            b.HasIndex(x => new { x.SeguimientoId, x.EvaluadaEn });
            b.HasOne<SeguimientoFila>().WithMany().HasForeignKey(x => x.SeguimientoId).OnDelete(DeleteBehavior.Restrict);
            b.HasOne<ReporteFila>().WithMany().HasForeignKey(x => x.ReporteId).OnDelete(DeleteBehavior.Restrict);
        });
        modelBuilder.Entity<Domain.Seguimiento.ConsecuenciaPropuesta>(b =>
        {
            b.ToTable("consecuencias_propuestas");
            b.HasIndex(x => x.SeguimientoId).IsUnique().HasFilter("origen = 'ReporteNoEntregado'");
            b.HasIndex(x => new { x.Origen, x.OrigenId }).IsUnique();
            b.HasOne<SeguimientoFila>().WithMany().HasForeignKey(x => x.SeguimientoId).OnDelete(DeleteBehavior.Restrict);
        });
        modelBuilder.Entity<SeguimientoFila>(b =>
        {
            b.ToTable("seguimientos_academicos");
            b.Property(x => x.Xmin).IsRowVersion();
            b.HasIndex(x => new { x.BecaId, x.Periodo }).IsUnique();
            b.HasIndex(x => new { x.BecaId, x.PeriodoAcademicoId }).IsUnique();
            b.HasOne<BecaFila>().WithMany().HasForeignKey(x => x.BecaId).OnDelete(DeleteBehavior.Restrict);
        });
        modelBuilder.Entity<ReporteFila>(b =>
        {
            b.ToTable("reportes_academicos");
            b.Property(x => x.Datos).HasColumnType("jsonb");
            b.HasIndex(x => new { x.SeguimientoId, x.Version }).IsUnique();
            b.HasIndex(x => x.SeguimientoId).IsUnique().HasFilter("es_vigente");
            b.HasOne<SeguimientoFila>().WithMany().HasForeignKey(x => x.SeguimientoId).OnDelete(DeleteBehavior.Restrict);
        });
        modelBuilder.Entity<Domain.CicloDeVida.Becas.SolicitudDePausa>(b =>
        {
            b.ToTable("solicitudes_de_pausa", t =>
            {
                t.HasCheckConstraint("ck_pausa_aplicacion", "(aplicada_en IS NULL OR no_aplicable_en IS NULL) AND (aplicada_en IS NULL) = (suspension_id IS NULL) AND (no_aplicable_en IS NULL) = (causa_no_aplicacion IS NULL)");
                t.HasCheckConstraint("ck_pausa_fechas", "fin > inicio AND duracion_maxima_aplicada_en_dias >= fin - inicio + 1");
                t.HasCheckConstraint("ck_pausa_estado", "estado IN ('Pendiente','Aprobada','Rechazada','Retirada')");
                t.HasCheckConstraint("ck_pausa_retiro", "(estado = 'Retirada') = (retirada_en IS NOT NULL) AND (retirada_en IS NULL) = (retirada_por IS NULL)");
            });
            b.HasKey(p => p.Id);
            b.Property(p => p.Estado).HasConversion<string>();
            b.HasOne<BecaFila>().WithMany().HasForeignKey(p => p.BecaId).OnDelete(DeleteBehavior.Restrict);
            b.HasIndex(p => new { p.Inicio, p.Id }).HasFilter("estado = 'Aprobada' AND aplicada_en IS NULL AND no_aplicable_en IS NULL");
            b.HasIndex(p => new { p.BecaId, p.SolicitadaEn });
            b.HasIndex(p => p.BecaId).IsUnique().HasFilter("estado = 'Pendiente'");
        });

        modelBuilder.Entity<AvanceDeConclusion>(b =>
        {
            b.ToTable("avance_de_conclusion");
            b.HasKey(x => new { x.BecaId, x.PeriodoId, x.Proceso, x.Dia });
            b.HasOne<BecaFila>().WithMany().HasForeignKey(x => x.BecaId).OnDelete(DeleteBehavior.Restrict);
        });

        modelBuilder.Entity<BecaFila>(b =>
        {
            b.ToTable("becas");
            b.HasKey(x => x.Id);

            b.Property(x => x.OfertaId).IsRequired();
            b.Property(x => x.BecarioId).IsRequired();
            b.Property(x => x.PersonaId).IsRequired();
            b.Property(x => x.ProgramaId).IsRequired();
            b.Property(x => x.UniversidadId).IsRequired();
            b.Property(x => x.PeriodoActual).HasMaxLength(16).IsRequired();
            b.Property(x => x.PeriodoAcademicoId).IsRequired();
            b.Property(x => x.MontoAprobadoDelPeriodo).HasPrecision(18, 2).IsRequired();
            b.Property(x => x.Moneda).HasMaxLength(3).IsRequired();
            b.Property(x => x.DuracionEnPeriodos).IsRequired();
            b.Property(x => x.CompromisoExigido).IsRequired();
            b.Property(x => x.CompromisoAprobado).IsRequired();
            b.Property(x => x.Estado).HasMaxLength(32).IsRequired();
            b.Property(x => x.PeriodosCubiertos).IsRequired();
            b.Property(x => x.VersionDeEstado).IsRequired();
            b.Property(x => x.Xmin).IsRowVersion();

            b.HasIndex(x => x.OfertaId).IsUnique().HasDatabaseName("ix_becas_oferta_id");
            b.HasIndex(x => x.BecarioId).HasDatabaseName("ix_becas_becario_id");
        });

        modelBuilder.Entity<VentanaDeRenovacionFila>(v =>
        {
            v.ToTable("ventanas_de_renovacion", t => t.HasCheckConstraint("ck_ventana_fechas", "desde < hasta"));
            v.HasKey(x => new { x.ProgramaId, x.PeriodoAcademicoId });
            v.HasIndex(x => x.EventoId).IsUnique();
            v.Property(x => x.Periodo).HasMaxLength(16);
        });

        modelBuilder.Entity<RenovacionFila>(r =>
        {
            r.Property(x => x.Decision).HasColumnType("jsonb");
            r.HasIndex(x => x.OperacionDeLiberacionId).IsUnique();
            r.HasIndex(x => x.ProximaLiberacionEn);
            r.ToTable("renovaciones", t => t.HasCheckConstraint("ck_renovacion_reserva", """
                (resultado_de_reserva = 'MontoPendienteDeCalcular' AND monto IS NULL AND moneda IS NULL AND reserva_id IS NULL)
                OR (monto IS NOT NULL AND monto > 0 AND moneda IS NOT NULL AND
                    ((resultado_de_reserva = 'Reservado' AND reserva_id IS NOT NULL)
                    OR (resultado_de_reserva IN ('ReservaSolicitada','SinReserva') AND reserva_id IS NULL)))
                """));
            r.HasIndex(x => x.OperacionDeReservaId).IsUnique();
            r.HasIndex(x => x.ProximoIntentoEn);
            r.HasKey(x => x.Id);
            r.HasOne<BecaFila>().WithMany().HasForeignKey(x => x.BecaId).OnDelete(DeleteBehavior.Restrict);
            r.HasIndex(x => new { x.BecaId, x.PeriodoAcademicoId }).IsUnique();
            r.Property(x => x.Periodo).HasMaxLength(16);
            r.Property(x => x.Moneda).HasMaxLength(3);
            r.Property(x => x.Monto).HasPrecision(18, 2);
            r.Property(x => x.Estado).HasMaxLength(32);
        });

        modelBuilder.Entity<BitacoraFila>(b =>
        {
            b.ToTable("bitacora");
            b.HasKey(x => x.Id);

            b.Property(x => x.EventoId).IsRequired();
            b.Property(x => x.AgregadoId).IsRequired();
            b.Property(x => x.TipoDeEvento).HasMaxLength(128).IsRequired();
            b.Property(x => x.ActorId).IsRequired();
            b.Property(x => x.ActorRol).HasMaxLength(64).IsRequired();
            b.Property(x => x.Justificacion).HasMaxLength(1000).IsRequired();
            b.Property(x => x.OcurridoEn).IsRequired();
            b.Property(x => x.RegistradoEn).IsRequired();
            b.Property(x => x.Datos).HasColumnType("jsonb").IsRequired();

            b.HasIndex(x => x.EventoId).IsUnique().HasDatabaseName("ix_bitacora_evento_id");
            b.HasIndex(x => x.AgregadoId).HasDatabaseName("ix_bitacora_agregado_id");
            b.HasIndex(x => new { x.AgregadoId, x.OcurridoEn, x.EventoId })
                .HasDatabaseName("ix_bitacora_agregado_id_ocurrido_en_evento_id");
        });

        modelBuilder.Entity<OutboxMensajeFila>(b =>
        {
            b.ToTable("outbox_mensajes");
            b.HasKey(x => x.Id);

            b.Property(x => x.Tipo).HasMaxLength(128).IsRequired();
            b.Property(x => x.Origen).HasMaxLength(128).IsRequired();
            b.Property(x => x.OcurridoEn).IsRequired();
            b.Property(x => x.Correlacion).HasMaxLength(128);
            b.Property(x => x.Contenido).HasColumnType("jsonb").IsRequired();
            b.Property(x => x.CreadoEn).IsRequired();
            b.Property(x => x.ProcesadoEn);
            b.Property(x => x.Intentos).IsRequired();
            b.Property(x => x.UltimoError);

            b.HasIndex(x => new { x.ProcesadoEn, x.CreadoEn }).HasDatabaseName("ix_outbox_pendientes");
        });

        modelBuilder.Entity<EventoProcesadoFila>(b =>
        {
            b.ToTable("eventos_procesados");
            b.HasKey(x => new { x.Manejador, x.EventoId });

            b.Property(x => x.Manejador).HasMaxLength(128).IsRequired();
            b.Property(x => x.EventoId).IsRequired();
            b.Property(x => x.ProcesadoEn).IsRequired();
        });
    }
}

/// <summary>Fábrica en tiempo de diseño para ejecutar <c>dotnet ef migrations</c> sin levantar el host HTTP.</summary>
public sealed class GestionDeBecasDbContextFactory : IDesignTimeDbContextFactory<GestionDeBecasDbContext>
{
    public GestionDeBecasDbContext CreateDbContext(string[] args)
    {
        var host = Environment.GetEnvironmentVariable("POSTGRES_HOST") ?? "localhost";
        var port = Environment.GetEnvironmentVariable("POSTGRES_PORT") ?? "5432";
        var db = Environment.GetEnvironmentVariable("POSTGRES_DB") ?? "ascenso_seguimiento";
        var user = Environment.GetEnvironmentVariable("POSTGRES_USER") ?? "postgres";
        var pass = Environment.GetEnvironmentVariable("POSTGRES_PASSWORD") ?? "postgres";

        var connectionString = Environment.GetEnvironmentVariable("ConnectionStrings__GestionDeBecas")
            ?? $"Host={host};Port={port};Database={db};Username={user};Password={pass}";

        var optionsBuilder = new DbContextOptionsBuilder<GestionDeBecasDbContext>();
        optionsBuilder
            .UseNpgsql(connectionString)
            .UseSnakeCaseNamingConvention();

        return new GestionDeBecasDbContext(optionsBuilder.Options);
    }
}
