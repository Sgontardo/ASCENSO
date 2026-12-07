using Ascenso.Administracion.Domain.Autorizacion;
using Ascenso.Administracion.Domain.Calendario;
using Ascenso.Administracion.Domain.Comun;
using Ascenso.Administracion.Domain.Conflictos;
using Ascenso.Administracion.Domain.Cuentas;
using Ascenso.Administracion.Infrastructure.Cuentas;
using Ascenso.Administracion.Domain.Usuarios;
using Ascenso.Administracion.Domain.Verificacion;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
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

    public DbSet<CalendarioAcademico> Calendarios => Set<CalendarioAcademico>();
    public DbSet<ConflictoDeInteres> ConflictosDeInteres => Set<ConflictoDeInteres>();
    public DbSet<ResponsableAlterno> ResponsablesAlternos => Set<ResponsableAlterno>();
    public DbSet<CodigoDeVerificacion> CodigosDeVerificacion => Set<CodigoDeVerificacion>();
    public DbSet<Usuario> Usuarios => Set<Usuario>();
    public DbSet<TipoDeUsuario> TiposDeUsuario => Set<TipoDeUsuario>();
    public DbSet<AccesoDenegadoRegistrado> AccesosDenegados => Set<AccesoDenegadoRegistrado>();
    public DbSet<Cuenta> Cuentas => Set<Cuenta>();
    public DbSet<EventoDeIdentidadProcesado> EventosDeIdentidadProcesados => Set<EventoDeIdentidadProcesado>();
    public DbSet<RegistroDeBitacora> Bitacora => Set<RegistroDeBitacora>();
    public DbSet<MensajeDeOutbox> Outbox => Set<MensajeDeOutbox>();
    public DbSet<EventoRecibido> EventosRecibidos => Set<EventoRecibido>();

    protected override void ConfigureConventions(ModelConfigurationBuilder configuracion)
    {
        configuracion.Properties<UsuarioId>().HaveConversion<UsuarioIdConverter>();
        configuracion.Properties<PeriodoId>().HaveConversion<PeriodoIdConverter>();
        configuracion.Properties<ConflictoId>().HaveConversion<ConflictoIdConverter>();
        configuracion.Properties<PersonaId>().HaveConversion<PersonaIdConverter>();
        configuracion.Properties<ResponsableAlternoId>().HaveConversion<ResponsableAlternoIdConverter>();
        configuracion.Properties<CodigoDeVerificacionId>().HaveConversion<CodigoDeVerificacionIdConverter>();
        configuracion.Properties<AccesoDenegadoId>().HaveConversion<AccesoDenegadoIdConverter>();
        configuracion.Properties<CodigoDePeriodo>().HaveConversion<CodigoDePeriodoConverter>().HaveMaxLength(10);
    }

    protected override void OnModelCreating(ModelBuilder modelo)
    {
        modelo.HasDefaultSchema(Esquema);
        modelo.Ignore<IEventoDeDominio>();

        modelo.Entity<CalendarioAcademico>(MapearCalendario);
        modelo.Entity<ConflictoDeInteres>(MapearConflicto);
        modelo.Entity<ResponsableAlterno>(MapearResponsableAlterno);
        modelo.Entity<CodigoDeVerificacion>(MapearCodigoDeVerificacion);
        modelo.Entity<TipoDeUsuario>(MapearTipoDeUsuario);
        modelo.Entity<Usuario>(MapearUsuario);
        modelo.Entity<AccesoDenegadoRegistrado>(MapearAccesoDenegado);
        modelo.Entity<Cuenta>(MapearCuenta);
        modelo.Entity<EventoDeIdentidadProcesado>(MapearEventoDeIdentidadProcesado);
        MapearInfraestructuraComun(modelo);
    }

    /// <summary>
    /// Calendario académico (HU-78): una fila raíz con su versión (xmin) y los periodos en su propia tabla.
    /// El código del periodo es único (I-CA2).
    /// </summary>
    private static void MapearCalendario(EntityTypeBuilder<CalendarioAcademico> calendario)
    {
        calendario.ToTable("calendario_academico");
        calendario.HasKey(c => c.Id);
        calendario.Property(c => c.Id).ValueGeneratedNever();
        calendario.Property(c => c.AvisoDePeriodoFaltanteEnviadoPara).HasMaxLength(10);
        calendario.Property<uint>(Version).IsRowVersion();
        calendario.Ignore(c => c.EventosPendientes);
        calendario.Ignore(c => c.Actual);

        calendario.OwnsMany(c => c.Periodos, periodo =>
        {
            periodo.ToTable("periodo_academico");
            periodo.WithOwner().HasForeignKey("CalendarioId");
            periodo.HasKey(p => p.Id);
            periodo.Property(p => p.Id).ValueGeneratedNever();
            periodo.Property(p => p.Codigo).IsRequired();
            periodo.HasIndex(p => p.Codigo).IsUnique();
            periodo.Property(p => p.Estado).HasConversion<string>().HasMaxLength(20);
            periodo.OwnsOne(p => p.Rango, rango =>
            {
                rango.Property(r => r.Inicio).HasColumnName("fecha_inicio");
                rango.Property(r => r.Fin).HasColumnName("fecha_fin");
            });
            periodo.Navigation(p => p.Rango).IsRequired();
        });
        calendario.Navigation(c => c.Periodos).HasField("_periodos").UsePropertyAccessMode(PropertyAccessMode.Field);
    }

    /// <summary>
    /// Conflictos de interés (HU-79): uno por (declarante, postulante), garantizado por un índice único (I-CI2).
    /// Sin versión de concurrencia porque nunca se modifican (I-CI1).
    /// </summary>
    private static void MapearConflicto(EntityTypeBuilder<ConflictoDeInteres> conflicto)
    {
        conflicto.ToTable("conflicto_de_interes");
        conflicto.HasKey(c => c.Id);
        conflicto.Property(c => c.Id).ValueGeneratedNever();
        conflicto.HasIndex(c => new { c.DeclaranteId, c.PostulanteId }).IsUnique();
        conflicto.HasIndex(c => c.PostulanteId);
        conflicto.Property(c => c.RolDelDeclarante).HasConversion<string>().HasMaxLength(30);
        conflicto.Property(c => c.Causa).HasConversion<string>().HasMaxLength(30);
        conflicto.Property(c => c.Explicacion).HasMaxLength(ConflictoDeInteres.LongitudMaximaDeExplicacion).IsRequired();
        conflicto.Ignore(c => c.EventosPendientes);
        conflicto.Ignore(c => c.RequiereResponsableAlterno);
    }

    /// <summary>Reasignaciones de responsable (HU-79): una por conflicto, con versión (xmin) para la asignación.</summary>
    private static void MapearResponsableAlterno(EntityTypeBuilder<ResponsableAlterno> reasignacion)
    {
        reasignacion.ToTable("responsable_alterno");
        reasignacion.HasKey(r => r.Id);
        reasignacion.Property(r => r.Id).ValueGeneratedNever();
        reasignacion.HasIndex(r => r.ConflictoId).IsUnique();
        reasignacion.HasOne<ConflictoDeInteres>().WithMany().HasForeignKey(r => r.ConflictoId).OnDelete(DeleteBehavior.Restrict);
        reasignacion.HasIndex(r => new { r.Estado, r.CreadoEn });
        reasignacion.Property(r => r.RolDelOriginal).HasConversion<string>().HasMaxLength(30);
        reasignacion.Property(r => r.Estado).HasConversion<string>().HasMaxLength(30);
        reasignacion.Property<uint>(Version).IsRowVersion();
        reasignacion.Ignore(r => r.EventosPendientes);
    }

    /// <summary>Bitácora local, outbox e inbox: las tres tablas técnicas que tienen todos los servicios.</summary>
    private static void MapearCodigoDeVerificacion(EntityTypeBuilder<CodigoDeVerificacion> codigo)
    {
        codigo.ToTable("codigo_de_verificacion");
        codigo.HasKey(c => c.Id);
        codigo.Property(c => c.Id).ValueGeneratedNever();
        codigo.Property(c => c.Operacion).HasMaxLength(CodigoDeVerificacion.LongitudMaximaDeOperacion).IsRequired();
        codigo.Property(c => c.Huella).HasMaxLength(CodigoDeVerificacion.LongitudMaximaDeHuella).IsRequired();
        codigo.Property(c => c.Sal).IsRequired();
        codigo.Property(c => c.Hash).IsRequired();
        codigo.Property(c => c.Estado).HasConversion<string>().HasMaxLength(20);
        codigo.HasIndex(c => new { c.ActorId, c.Operacion, c.Huella, c.EmitidoEn });
        codigo.HasIndex(c => new { c.ActorId, c.EmitidoEn });
        codigo.Property<uint>(Version).IsRowVersion();
        codigo.Ignore(c => c.EventosPendientes);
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

    /// <summary>
    /// Usuarios internos (HU-75): mismo id que en Keycloak, correo único (I-U1) y nunca se borran (I-U3).
    /// El alcance va como tipo + lista de programas (uuid[]).
    /// </summary>
    private static void MapearUsuario(EntityTypeBuilder<Usuario> usuario)
    {
        usuario.ToTable("usuario");
        usuario.HasKey(u => u.Id);
        usuario.Property(u => u.Id).ValueGeneratedNever();
        usuario.Property(u => u.Correo).HasConversion(c => c.Valor, v => Correo.Restaurar(v)).HasMaxLength(254).IsRequired();
        usuario.HasIndex(u => u.Correo).IsUnique();
        usuario.Property(u => u.Nombre).HasMaxLength(Usuario.LongitudMaximaDelNombre).IsRequired();
        usuario.Property(u => u.Clase).HasConversion<string>().HasMaxLength(20);
        usuario.Property(u => u.Tipo).HasMaxLength(60).IsRequired();
        usuario.HasIndex(u => new { u.Tipo, u.Estado });
        usuario.HasOne<TipoDeUsuario>().WithMany().HasForeignKey(u => u.Tipo).OnDelete(DeleteBehavior.Restrict);
        usuario.Property(u => u.AlcanceTipo).HasConversion<string>().HasMaxLength(20).HasColumnName("alcance");
        usuario.Property<List<Guid>>("_programas").HasColumnName("programas").HasColumnType("uuid[]");
        usuario.Property(u => u.Institucion).HasMaxLength(200);
        usuario.Property(u => u.Estado).HasConversion<string>().HasMaxLength(20);
        usuario.Property(u => u.MotivoDeDesactivacion).HasMaxLength(Usuario.LongitudMaximaDelMotivo);
        usuario.Property<uint>(Version).IsRowVersion();
        usuario.Ignore(u => u.Alcance);
        usuario.Ignore(u => u.EventosPendientes);
        usuario.Ignore(u => u.EsDireccionActiva);
    }

    /// <summary>
    /// Tipos de usuario (HU-76): el código es la llave y lo guarda cada usuario. Los permisos van como text[]. Un tipo
    /// eliminado queda archivado porque los usuarios desactivados siguen apuntando a él. Los cuatro base los siembra la
    /// migración Hu76TiposDeUsuario (no HasData: cada migración nueva volvería a pisar los permisos que editó la Dirección).
    /// </summary>
    private static void MapearTipoDeUsuario(EntityTypeBuilder<TipoDeUsuario> tipo)
    {
        tipo.ToTable("tipo_de_usuario");
        tipo.HasKey(t => t.Codigo);
        tipo.Property(t => t.Codigo).HasMaxLength(60).ValueGeneratedNever();
        tipo.Property(t => t.Nombre).HasMaxLength(TipoDeUsuario.LongitudMaximaDelNombre).IsRequired();
        tipo.Property<List<string>>("_permisos").HasColumnName("permisos").HasColumnType("text[]");
        tipo.Property<uint>(Version).IsRowVersion();
        tipo.Ignore(t => t.Permisos);
        tipo.Ignore(t => t.RequiereSegundoFactor);
        tipo.Ignore(t => t.EsDireccion);
        tipo.Ignore(t => t.EsDeComite);
        tipo.Ignore(t => t.RolDelRealm);
        tipo.Ignore(t => t.EventosPendientes);
    }

    /// <summary>Cuentas de postulantes y becarios (HU-73): mismo id que en Keycloak y correo único.</summary>
    private static void MapearCuenta(EntityTypeBuilder<Cuenta> cuenta)
    {
        cuenta.ToTable("cuenta");
        cuenta.HasKey(c => c.Id);
        cuenta.Property(c => c.Id).ValueGeneratedNever();
        cuenta.Property(c => c.Correo).HasConversion(c => c.Valor, v => Correo.Restaurar(v)).HasMaxLength(254).IsRequired();
        cuenta.HasIndex(c => c.Correo).IsUnique();
        cuenta.Property(c => c.Nombre).HasMaxLength(Cuenta.LongitudMaximaDelNombre).IsRequired();
        cuenta.Property(c => c.Estado).HasConversion<string>().HasMaxLength(30);
        cuenta.Property<uint>(Version).IsRowVersion();
        cuenta.Ignore(c => c.Roles);
        cuenta.Ignore(c => c.EventosPendientes);
    }

    /// <summary>Eventos de Keycloak ya traducidos a la bitácora (HU-73, HU-74).</summary>
    private static void MapearEventoDeIdentidadProcesado(EntityTypeBuilder<EventoDeIdentidadProcesado> evento)
    {
        evento.ToTable("evento_de_identidad_procesado");
        evento.HasKey(e => e.Clave);
        evento.Property(e => e.Clave).HasMaxLength(300);
        evento.Property(e => e.Tipo).HasMaxLength(60).IsRequired();
        evento.HasIndex(e => e.Instante);
    }

    /// <summary>Accesos denegados (HU-77): se cuentan por usuario en una ventana de 10 minutos; nunca se modifican.</summary>
    private static void MapearAccesoDenegado(EntityTypeBuilder<AccesoDenegadoRegistrado> acceso)
    {
        acceso.ToTable("acceso_denegado");
        acceso.HasKey(a => a.Id);
        acceso.Property(a => a.Id).ValueGeneratedNever();
        acceso.Property(a => a.Operacion).HasMaxLength(AccesoDenegadoRegistrado.LongitudMaxima).IsRequired();
        acceso.Property(a => a.Servicio).HasMaxLength(AccesoDenegadoRegistrado.LongitudMaxima).IsRequired();
        acceso.Property(a => a.Motivo).HasConversion<string>().HasMaxLength(30);
        acceso.HasIndex(a => new { a.UsuarioId, a.OcurridoEn });
        acceso.Ignore(a => a.EventosPendientes);
    }
}
