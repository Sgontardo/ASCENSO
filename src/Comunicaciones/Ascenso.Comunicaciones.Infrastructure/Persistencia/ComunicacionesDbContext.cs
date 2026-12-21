using System.Text.Json;
using Ascenso.Comunicaciones.Domain.Comun;
using Ascenso.Comunicaciones.Domain.Consultas;
using Ascenso.Comunicaciones.Infrastructure.Consultas;
using Ascenso.Comunicaciones.Domain.Notificaciones;
using Ascenso.Comunicaciones.Domain.Recordatorios;
using Ascenso.Comunicaciones.Infrastructure.Recordatorios;
using Microsoft.EntityFrameworkCore.ChangeTracking;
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

    /// <summary>Opciones estables (camelCase) para la columna jsonb de los lotes pendientes de aviso.</summary>
    internal static readonly JsonSerializerOptions OpcionesJsonDeLotes = new(JsonSerializerDefaults.Web);

    public ComunicacionesDbContext(DbContextOptions<ComunicacionesDbContext> options) : base(options) { }

    public DbSet<Notificacion> Notificaciones => Set<Notificacion>();
    public DbSet<Plazo> Plazos => Set<Plazo>();
    public DbSet<BecaVigenteParaPlazos> BecasVigentesParaPlazos => Set<BecaVigenteParaPlazos>();
    public DbSet<PoliticaDeComunicacion> PoliticasDeComunicacion => Set<PoliticaDeComunicacion>();
    public DbSet<Consulta> Consultas => Set<Consulta>();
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
        modelo.Entity<BecaVigenteParaPlazos>(MapearBecaVigenteParaPlazos);
        modelo.Entity<PoliticaDeComunicacion>(MapearPoliticaDeComunicacion);
        modelo.Entity<Consulta>(MapearConsulta);
        MapearProyeccionesDeConsultas(modelo);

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
            contenido.Property(c => c.QueOcurrio).HasColumnName("que_ocurrio");
            contenido.Property(c => c.Enlace).HasColumnName("enlace").HasMaxLength(300);
            contenido.ComplexProperty(c => c.Accion, accion =>
            {
                accion.Property(a => a.Descripcion).HasColumnName("accion_esperada");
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
        plazo.Property(p => p.Periodo).HasMaxLength(20);
        plazo.Ignore(p => p.RecordatoriosEnviados);
        plazo.Property<List<int>>("_recordatoriosEnviados").HasColumnName("recordatorios_enviados");
        plazo.Ignore(p => p.Evaluaciones);
        plazo.Ignore(p => p.Pendientes);
        plazo.Property<List<Guid>>("_evaluaciones").HasColumnName("evaluaciones");
        plazo.Property<List<LoteDeAvisoPendiente>>("_lotesPendientes")
            .HasColumnName("lotes_sin_avisar")
            .HasColumnType("jsonb")
            .HasDefaultValueSql("'[]'::jsonb")
            .HasConversion(new LotesDeAvisoPendienteConverter(), new LotesDeAvisoPendienteComparer());
        plazo.HasIndex(p => new { p.Tipo, p.ReferenciaId }).IsUnique().HasFilter("estado = 'Pendiente'");
        plazo.HasIndex(p => new { p.Estado, p.FechaLimite });
        plazo.HasIndex(p => p.AsignacionesSinAvisar).HasFilter("asignaciones_sin_avisar > 0");
        plazo.Property<uint>(Version).IsRowVersion();
        plazo.Ignore(p => p.EventosPendientes);
    }

    private static void MapearBecaVigenteParaPlazos(EntityTypeBuilder<BecaVigenteParaPlazos> beca)
    {
        beca.ToTable("beca_vigente_para_plazos");
        beca.HasKey(b => b.BecaId);
        beca.Property(b => b.BecaId).ValueGeneratedNever();
        beca.HasIndex(b => new { b.Vigente, b.ProgramaId });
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

    /// <summary>
    /// Consultas (HU-65/66): los mensajes en su tabla; el índice único (consulta, idCliente) impide duplicar un mensaje
    /// reenviado tras una reconexión aunque lleguen dos a la vez (I-C5).
    /// </summary>
    private static void MapearConsulta(EntityTypeBuilder<Consulta> consulta)
    {
        consulta.ToTable("consulta");
        consulta.HasKey(c => c.Id);
        consulta.Property(c => c.Id).ValueGeneratedNever();
        consulta.Property(c => c.Asunto).HasMaxLength(Consulta.LongitudMaximaDelAsunto);
        consulta.Property(c => c.Estado).HasConversion<string>().HasMaxLength(20);
        consulta.Property(c => c.TipoDeSolicitante).HasConversion<string>().HasMaxLength(20);
        consulta.Property(c => c.TipoDeExpediente).HasConversion<string>().HasMaxLength(20);
        consulta.Property(c => c.DerivadaA).HasMaxLength(40);
        consulta.Property<uint>(Version).IsRowVersion();
        consulta.Ignore(c => c.EventosPendientes);
        consulta.Ignore(c => c.Solicitante);
        consulta.Ignore(c => c.Expediente);
        consulta.HasIndex(c => c.SolicitanteId);
        consulta.HasIndex(c => new { c.ProgramaId, c.Estado });

        consulta.OwnsMany(c => c.Mensajes, mensaje =>
        {
            mensaje.ToTable("mensaje_de_consulta");
            mensaje.WithOwner().HasForeignKey("ConsultaId");
            mensaje.HasKey(m => m.Id);
            mensaje.Property(m => m.Id).ValueGeneratedNever();
            mensaje.Property(m => m.RolDelAutor).HasMaxLength(40);
            mensaje.Property(m => m.Texto).HasMaxLength(MensajeDeConsulta.LongitudMaxima);
            mensaje.Property(m => m.NombreDelAdjunto).HasMaxLength(AdjuntoDeMensaje.LongitudMaximaDelNombre);
            mensaje.Property(m => m.TipoDelAdjunto).HasMaxLength(40);
            mensaje.Ignore(m => m.EsDelSolicitante);
            mensaje.HasIndex("ConsultaId", nameof(MensajeDeConsulta.IdCliente)).IsUnique().HasFilter("id_cliente IS NOT NULL");
        });
        consulta.Navigation(c => c.Mensajes).HasField("_mensajes").UsePropertyAccessMode(PropertyAccessMode.Field);
    }

    /// <summary>Lo que las consultas saben de las otras áreas por sus eventos, y el contenido de los adjuntos.</summary>
    private static void MapearProyeccionesDeConsultas(ModelBuilder modelo)
    {
        modelo.Entity<ExpedienteConocido>(e =>
        {
            e.ToTable("expediente_conocido");
            e.HasKey(x => new { x.Tipo, x.Id });
            e.Property(x => x.Tipo).HasConversion<string>().HasMaxLength(20);
            e.HasIndex(x => x.BecarioId);
        });
        modelo.Entity<CuentaDeBecario>(e =>
        {
            e.ToTable("cuenta_de_becario");
            e.HasKey(x => x.BecarioId);
            e.Property(x => x.BecarioId).ValueGeneratedNever();
        });
        modelo.Entity<ConflictoConocido>(e =>
        {
            e.ToTable("conflicto_conocido");
            e.HasKey(x => new { x.DeclaranteId, x.PostulanteId });
        });
        modelo.Entity<AlternoConocido>(e =>
        {
            e.ToTable("alterno_conocido");
            e.HasKey(x => new { x.PostulanteId, x.AlternoId });
            e.HasIndex(x => x.AlternoId);
        });
        modelo.Entity<AdjuntoDeConsultaGuardado>(e =>
        {
            e.ToTable("adjunto_de_consulta");
            e.HasKey(x => x.AdjuntoId);
            e.Property(x => x.AdjuntoId).ValueGeneratedNever();
            e.HasIndex(x => x.ConsultaId);
        });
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

/// <summary>Serializa los lotes pendientes de aviso como JSON camelCase estable en la columna jsonb.</summary>
internal sealed class LotesDeAvisoPendienteConverter()
    : ValueConverter<List<LoteDeAvisoPendiente>, string>(
        lotes => JsonSerializer.Serialize(lotes, ComunicacionesDbContext.OpcionesJsonDeLotes),
        json => string.IsNullOrWhiteSpace(json)
            ? new List<LoteDeAvisoPendiente>()
            : JsonSerializer.Deserialize<List<LoteDeAvisoPendiente>>(json, ComunicacionesDbContext.OpcionesJsonDeLotes)
              ?? new List<LoteDeAvisoPendiente>());

/// <summary>Detecta mutaciones in-place de la lista (y de sus evaluaciones) comparando el JSON serializado.</summary>
internal sealed class LotesDeAvisoPendienteComparer()
    : ValueComparer<List<LoteDeAvisoPendiente>>(
        (izquierda, derecha) => Serializar(izquierda) == Serializar(derecha),
        lista => Serializar(lista).GetHashCode(StringComparison.Ordinal),
        lista => JsonSerializer.Deserialize<List<LoteDeAvisoPendiente>>(
            Serializar(lista), ComunicacionesDbContext.OpcionesJsonDeLotes) ?? new List<LoteDeAvisoPendiente>())
{
    private static string Serializar(List<LoteDeAvisoPendiente>? lista) =>
        JsonSerializer.Serialize(lista ?? new List<LoteDeAvisoPendiente>(), ComunicacionesDbContext.OpcionesJsonDeLotes);
}
