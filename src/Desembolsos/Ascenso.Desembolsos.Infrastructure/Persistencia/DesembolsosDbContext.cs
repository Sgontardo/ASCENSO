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
    public DbSet<OutboxFila> Outbox => Set<OutboxFila>();
    public DbSet<EventoProcesadoFila> EventosProcesados => Set<EventoProcesadoFila>();

    protected override void OnModelCreating(ModelBuilder mb)
    {
        mb.HasDefaultSchema(Esquema);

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
        });

        mb.Entity<EventoProcesadoFila>(e =>
        {
            e.ToTable("eventos_procesados");
            e.HasKey(x => new { x.Manejador, x.EventoId });
        });
    }
}
