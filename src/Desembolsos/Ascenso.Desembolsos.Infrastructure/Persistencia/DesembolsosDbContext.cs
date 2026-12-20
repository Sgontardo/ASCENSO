using Microsoft.EntityFrameworkCore;

namespace Ascenso.Desembolsos.Infrastructure.Persistencia;

public sealed class DesembolsosDbContext : DbContext
{
    public const string Esquema = "desembolsos";

    public DesembolsosDbContext(DbContextOptions<DesembolsosDbContext> options) : base(options) { }

    public DbSet<DatosDePagoFila> DatosDePago => Set<DatosDePagoFila>();
    public DbSet<DatosDePagoHistorialFila> DatosDePagoHistorial => Set<DatosDePagoHistorialFila>();
    public DbSet<ReglaDeCuentaFila> ReglasDeCuenta => Set<ReglaDeCuentaFila>();
    public DbSet<BitacoraFila> Bitacora => Set<BitacoraFila>();
    public DbSet<ReporteFinancieroFila> ReportesFinancieros => Set<ReporteFinancieroFila>();
    public DbSet<OutboxFila> Outbox => Set<OutboxFila>();
    public DbSet<OutboxEntregaFila> OutboxEntregas => Set<OutboxEntregaFila>();
    public DbSet<EventoProcesadoFila> EventosProcesados => Set<EventoProcesadoFila>();
    public DbSet<CalendarioFila> Calendarios => Set<CalendarioFila>();
    public DbSet<DesembolsoFila> Desembolsos => Set<DesembolsoFila>();
    public DbSet<BecaParaPagosFila> BecasParaPagos => Set<BecaParaPagosFila>();
    public DbSet<ConciliacionDePagoFila> ConciliacionesDePago => Set<ConciliacionDePagoFila>();

    protected override void OnModelCreating(ModelBuilder mb)
    {
        mb.HasDefaultSchema(Esquema);
        mb.Entity<OutboxEntregaFila>(e =>
        {
            e.ToTable("outbox_entregas");
            e.HasKey(x => new { x.OutboxId, x.Destino });
            e.Property(x => x.Destino).HasMaxLength(500).IsRequired();
            e.Property(x => x.Estado).HasMaxLength(30).IsRequired();
            e.Property(x => x.UltimoError).HasMaxLength(2000);
            e.HasIndex(x => new { x.Destino, x.Estado });
            e.HasOne<OutboxFila>()
                .WithMany()
                .HasForeignKey(x => x.OutboxId)
                .OnDelete(DeleteBehavior.Cascade);
        });
        mb.Entity<ReporteFinancieroFila>(e =>
        {
            e.ToTable("reportes_financieros");
            e.HasKey(x => x.Id);
            e.Property(x => x.Criterios).HasColumnType("jsonb");
            e.Property(x => x.Resultado).HasColumnType("jsonb");
            e.Property(x => x.IniciadoEn).IsConcurrencyToken();
            e.HasIndex(x => new { x.SolicitanteId, x.SolicitadoEn });
            e.HasIndex(x => new { x.Estado, x.SolicitadoEn });
            e.HasIndex(x => x.ExpiraEn);
        });
        MapeoDeRevisiones.Configurar(mb);
        mb.Entity<SuspensionPendienteFila>(e =>
        {
            e.ToTable("suspensiones_pendientes");
            e.HasKey(x => x.EventoId);
            e.HasIndex(x => new { x.BecaId, x.VersionDeEstado });
        });

        mb.Entity<DatosDePagoFila>(e =>
        {
            e.ToTable("datos_de_pago");
            e.HasKey(x => x.BecarioId);
            e.Property(x => x.Banco).HasMaxLength(100).IsRequired();
            e.Property(x => x.TipoDeCuenta).HasMaxLength(20).IsRequired();
            e.Property(x => x.NumeroCifrado).IsRequired();
            e.Property(x => x.UltimosCuatro).HasMaxLength(4).IsRequired();
            e.Property(x => x.TitularNombre).HasMaxLength(200).IsRequired();
            e.Property(x => x.TitularIdentificacion).HasMaxLength(30).IsRequired();
            e.Property(x => x.IdentificacionDelBecario).HasMaxLength(30);
            // Token de concurrencia optimista: columna de sistema xmin de PostgreSQL.
            e.Property<uint>("xmin").HasColumnName("xmin").HasColumnType("xid")
                .ValueGeneratedOnAddOrUpdate().IsConcurrencyToken();
        });

        mb.Entity<DatosDePagoHistorialFila>(e =>
        {
            e.ToTable("datos_de_pago_historial");
            e.HasKey(x => x.Id);
            e.Property(x => x.Banco).HasMaxLength(100).IsRequired();
            e.Property(x => x.TipoDeCuenta).HasMaxLength(20).IsRequired();
            e.Property(x => x.NumeroCifrado).IsRequired();
            e.Property(x => x.UltimosCuatro).HasMaxLength(4).IsRequired();
            e.Property(x => x.TitularNombre).HasMaxLength(200).IsRequired();
            e.Property(x => x.TitularIdentificacion).HasMaxLength(30).IsRequired();
            // Restrict: el historial nunca se borra en cascada (es de solo inserción).
            e.HasOne<DatosDePagoFila>().WithMany().HasForeignKey(x => x.BecarioId)
                .OnDelete(DeleteBehavior.Restrict);
            e.HasIndex(x => new { x.BecarioId, x.VigenteHasta });
        });

        mb.Entity<ReglaDeCuentaFila>(e =>
        {
            e.ToTable("reglas_de_cuenta_por_banco");
            e.HasKey(x => x.Banco);
            e.Property(x => x.Banco).HasMaxLength(100);
        });

        mb.Entity<BitacoraFila>(e =>
        {
            e.ToTable("bitacora");
            e.HasKey(x => x.Id);
            e.Property(x => x.DatosJson).HasColumnType("jsonb");
            e.HasIndex(x => x.OcurridoEn);
        });

        mb.Entity<OutboxFila>(e =>
        {
            e.ToTable("outbox");
            e.HasKey(x => x.Id);
            e.Property(x => x.PayloadJson).HasColumnType("jsonb");
            e.HasIndex(x => x.ProcesadoEn);
            e.HasIndex(x => new { x.TipoEvento, x.ProcesadoEn });
        });

        mb.Entity<EventoProcesadoFila>(e =>
        {
            e.ToTable("eventos_procesados");
            e.HasKey(x => new { x.Manejador, x.EventoId });
        });

        mb.Entity<CalendarioFila>(e =>
        {
            e.ToTable("calendarios_de_desembolsos");
            e.HasKey(x => x.CalendarioId);
            e.HasIndex(x => x.BecarioId);
            e.Property(x => x.Periodo).HasMaxLength(10).IsRequired();
            e.Property(x => x.Modalidad).HasMaxLength(40).IsRequired();
            e.Property(x => x.MontoAprobado).HasPrecision(18, 2);
            e.Property(x => x.Moneda).HasMaxLength(3).IsRequired();
            // Un calendario por beca y periodo, comparando el periodo normalizado (2026-1 == 2026-I).
            e.HasIndex(x => new { x.BecaId, x.PeriodoAnio, x.PeriodoNumero })
                .IsUnique().HasDatabaseName("ux_calendarios_beca_periodo");
            e.Property<uint>("xmin").HasColumnName("xmin").HasColumnType("xid")
                .ValueGeneratedOnAddOrUpdate().IsConcurrencyToken();
        });

        mb.Entity<DesembolsoFila>(e =>
        {
            e.ToTable("desembolsos");
            e.HasKey(x => x.DesembolsoId);
            e.Property(x => x.Monto).HasPrecision(18, 2);
            e.Property(x => x.DestinatarioTipo).HasMaxLength(30).IsRequired();
            e.Property(x => x.Estado).HasMaxLength(20).IsRequired();
            e.Property(x => x.EsRemanenteParcial).HasDefaultValue(false);
            e.Property(x => x.PagoMonto).HasPrecision(18, 2);
            e.Property(x => x.PagoMoneda).HasMaxLength(3);
            e.Property(x => x.PagoMetodo).HasMaxLength(50);
            e.Property(x => x.PagoReferencia).HasMaxLength(120);
            e.Property(x => x.PagoDestinatarioTipo).HasMaxLength(30);
            e.Property(x => x.PagoCuentaDestinoEnmascarada).HasMaxLength(60);
            e.Property(x => x.FallaMotivo).HasMaxLength(500);
            e.Property(x => x.DevolucionMonto).HasPrecision(18, 2);
            e.Property(x => x.DevolucionMoneda).HasMaxLength(3);
            e.Property(x => x.DevolucionMotivo).HasMaxLength(500);
            e.Property(x => x.DevolucionReferencia).HasMaxLength(120);
            e.Property(x => x.CausaDeCancelacion).HasMaxLength(30);
            e.HasOne<CalendarioFila>().WithMany().HasForeignKey(x => x.CalendarioId)
                .OnDelete(DeleteBehavior.Restrict);
            e.HasOne<DesembolsoFila>().WithMany().HasForeignKey(x => x.DesembolsoOrigenId)
                .OnDelete(DeleteBehavior.Restrict);
            e.HasIndex(x => x.CalendarioId);
            e.HasIndex(x => x.Estado);
            e.HasIndex(x => new { x.Estado, x.FechaProgramada });
        });

        mb.Entity<ConciliacionDePagoFila>(e =>
        {
            e.ToTable("conciliaciones_de_pago");
            e.HasKey(x => x.Id);
            e.Property(x => x.Monto).HasPrecision(18, 2);
            e.Property(x => x.Moneda).HasMaxLength(3).IsRequired();
            e.Property(x => x.EstadoDeLaBeca).HasMaxLength(20).IsRequired();
            e.HasOne<DesembolsoFila>().WithMany().HasForeignKey(x => x.DesembolsoId)
                .OnDelete(DeleteBehavior.Restrict);
            e.HasIndex(x => x.DesembolsoId).IsUnique().HasDatabaseName("ux_conciliaciones_desembolso");
            e.HasIndex(x => x.BecaId);
            e.HasIndex(x => new { x.Pendiente, x.DetectadaEn });
            e.Property<uint>("xmin").HasColumnName("xmin").HasColumnType("xid")
                .ValueGeneratedOnAddOrUpdate().IsConcurrencyToken();
        });

        mb.Entity<BecaParaPagosFila>(e =>
        {
            e.ToTable("becas_para_pagos");
            e.HasKey(x => x.BecaId);
            e.HasIndex(x => x.BecarioId);
            e.HasIndex(x => x.ProgramaId);
            e.Property(x => x.Estado).HasMaxLength(20).IsRequired();
            e.Property(x => x.MontoAprobadoDelPeriodo).HasPrecision(18, 2);
            e.Property(x => x.Moneda).HasMaxLength(3).IsRequired();
            e.Property(x => x.Periodo).HasMaxLength(10).IsRequired();
            e.HasIndex(x => new { x.PeriodoAnio, x.PeriodoNumero, x.Estado });
        });
    }
}
