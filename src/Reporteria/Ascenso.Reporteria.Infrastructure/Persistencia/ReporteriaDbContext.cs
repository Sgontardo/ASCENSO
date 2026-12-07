using Ascenso.Reporteria.Domain.Bitacora;
using System.Text.Json;
using Ascenso.Reporteria.Domain.Comun;
using Ascenso.Reporteria.Domain.Consentimientos;
using Ascenso.Reporteria.Domain.Exportaciones;
using Ascenso.Reporteria.Domain.Impacto;
using Ascenso.Reporteria.Domain.Institucional;
using Ascenso.Reporteria.Infrastructure.Indicadores;
using Ascenso.Reporteria.Infrastructure.Institucional;
using Ascenso.Reporteria.Infrastructure.Impacto;
using Microsoft.EntityFrameworkCore.ChangeTracking;
using Microsoft.EntityFrameworkCore;

namespace Ascenso.Reporteria.Infrastructure.Persistencia;

/// <summary>
/// Contexto de escritura del microservicio (esquema "reporteria", nombres en snake_case).
/// Concurrencia optimista con la columna de sistema xmin en cada raíz de agregado.
/// </summary>
public sealed class ReporteriaDbContext : DbContext
{
    public const string Esquema = "reporteria";

    /// <summary>Nombre de la propiedad sombra que EF Core mapea a la columna de sistema xmin.</summary>
    public const string Version = "Version";

    public ReporteriaDbContext(DbContextOptions<ReporteriaDbContext> options) : base(options) { }

    public DbSet<RegistroDeBitacora> RegistrosDeBitacora => Set<RegistroDeBitacora>();
    public DbSet<MensajeDeOutbox> Outbox => Set<MensajeDeOutbox>();
    public DbSet<EventoRecibido> EventosRecibidos => Set<EventoRecibido>();
    public DbSet<ExportacionParaAuditoria> Exportaciones => Set<ExportacionParaAuditoria>();
    public DbSet<PaqueteGuardado> Paquetes => Set<PaqueteGuardado>();
    public DbSet<BecaProyectada> Becas => Set<BecaProyectada>();
    public DbSet<DesembolsoProyectado> Desembolsos => Set<DesembolsoProyectado>();
    public DbSet<AporteProyectado> Aportes => Set<AporteProyectado>();
    public DbSet<PresupuestoProyectado> Presupuestos => Set<PresupuestoProyectado>();
    public DbSet<DocumentoProyectado> Documentos => Set<DocumentoProyectado>();
    public DbSet<BecarioProyectado> Becarios => Set<BecarioProyectado>();
    public DbSet<DonanteProyectado> Donantes => Set<DonanteProyectado>();
    public DbSet<ConsentimientoDePresentacion> Consentimientos => Set<ConsentimientoDePresentacion>();
    public DbSet<ReporteDeImpacto> ReportesDeImpacto => Set<ReporteDeImpacto>();
    public DbSet<ProgramacionDeReporteDeImpacto> ProgramacionesDeImpacto => Set<ProgramacionDeReporteDeImpacto>();
    public DbSet<ExportacionDeReporte> ExportacionesDeReporte => Set<ExportacionDeReporte>();

    protected override void OnModelCreating(ModelBuilder modelo)
    {
        modelo.HasDefaultSchema(Esquema);
        modelo.Ignore<IEventoDeDominio>();

        MapearInfraestructuraComun(modelo);
        MapearBitacora(modelo);
        MapearExportaciones(modelo);
        MapearProyeccionesDeAuditoria(modelo);
        MapearConsentimientos(modelo);
        MapearImpacto(modelo);
        MapearInstitucional(modelo);
        modelo.Entity<RiesgoDeBecaProyectado>(riesgo =>
        {
            riesgo.ToTable("riesgo_de_beca");
            riesgo.HasKey(r => r.BecaId);
            riesgo.Property(r => r.BecaId).ValueGeneratedNever();
        });
    }

    /// <summary>Consolidado institucional (HU-69): exportaciones, sus archivos y la proyección de postulaciones.</summary>
    private static void MapearInstitucional(ModelBuilder modelo)
    {
        modelo.Entity<ExportacionDeReporte>(exportacion =>
        {
            exportacion.ToTable("exportacion_de_reporte");
            exportacion.HasKey(e => e.Id);
            exportacion.Property(e => e.Id).ValueGeneratedNever();
            exportacion.Property(e => e.SolicitanteId).HasConversion(id => id.Valor, valor => new UsuarioId(valor));
            exportacion.Property(e => e.Periodo).HasMaxLength(20);
            exportacion.Property(e => e.Agrupar).HasConversion<string>().HasMaxLength(20);
            exportacion.Property(e => e.Formato).HasConversion<string>().HasMaxLength(10);
            exportacion.Property(e => e.Estado).HasConversion<string>().HasMaxLength(20);
            exportacion.Property(e => e.Motivo).HasMaxLength(500);
            exportacion.Ignore(e => e.Filtros);
            exportacion.HasIndex(e => new { e.Estado, e.EnSegundoPlano });
            exportacion.Property<uint>(Version).IsRowVersion();
        });

        modelo.Entity<ArchivoInstitucionalGuardado>(archivo =>
        {
            archivo.ToTable("archivo_de_reporte_institucional");
            archivo.HasKey(a => a.ExportacionId);
            archivo.Property(a => a.ExportacionId).ValueGeneratedNever();
        });

        modelo.Entity<PostulacionProyectada>(postulacion =>
        {
            postulacion.ToTable("postulacion_proyectada");
            postulacion.HasKey(p => p.PostulacionId);
            postulacion.Property(p => p.PostulacionId).ValueGeneratedNever();
            postulacion.Property(p => p.Estado).HasMaxLength(30);
            postulacion.HasIndex(p => p.CicloId);
            postulacion.HasIndex(p => new { p.ProgramaId, p.Fecha });
        });
    }

    /// <summary>Reporte de impacto (HU-68), su PDF, los enlaces del donante, las programaciones y sus proyecciones.</summary>
    private static void MapearImpacto(ModelBuilder modelo)
    {
        var json = new JsonSerializerOptions(JsonSerializerDefaults.Web);
        ValueComparer<T> Comparador<T>() where T : class => new(
            (a, b) => JsonSerializer.Serialize(a, json) == JsonSerializer.Serialize(b, json),
            v => JsonSerializer.Serialize(v, json).GetHashCode(),
            v => JsonSerializer.Deserialize<T>(JsonSerializer.Serialize(v, json), json)!);

        modelo.Entity<ReporteDeImpacto>(reporte =>
        {
            reporte.ToTable("reporte_de_impacto");
            reporte.HasKey(r => r.Id);
            reporte.Property(r => r.Id).ValueGeneratedNever();
            reporte.Property(r => r.NombreDelDonante).HasMaxLength(200);
            reporte.Property(r => r.Periodo).HasMaxLength(20);
            reporte.Property(r => r.Estado).HasConversion<string>().HasMaxLength(20);
            reporte.Property(r => r.EnviadoA).HasMaxLength(320);
            reporte.Property(r => r.Aviso).HasMaxLength(500);
            reporte.Property(r => r.Contenido)
                .HasColumnType("jsonb")
                .HasConversion(c => JsonSerializer.Serialize(c, json), t => JsonSerializer.Deserialize<ContenidoDelReporte>(t, json)!,
                    Comparador<ContenidoDelReporte>());
            reporte.Property<List<Guid>>("_programas")
                .HasColumnName("programas")
                .HasColumnType("jsonb")
                .HasConversion(l => JsonSerializer.Serialize(l, json), t => JsonSerializer.Deserialize<List<Guid>>(t, json) ?? new List<Guid>(),
                    Comparador<List<Guid>>());
            reporte.Ignore(r => r.Programas);
            reporte.Ignore(r => r.GeneradoPor);
            reporte.HasIndex(r => new { r.DonanteId, r.FechaDeCorte });
            reporte.Property<uint>(Version).IsRowVersion();
        });

        modelo.Entity<ProgramacionDeReporteDeImpacto>(programacion =>
        {
            programacion.ToTable("programacion_de_reporte_de_impacto");
            programacion.HasKey(p => p.Id);
            programacion.Property(p => p.Id).ValueGeneratedNever();
            programacion.Property(p => p.CreadaPor).HasConversion(id => id.Valor, valor => new UsuarioId(valor));
            programacion.Property(p => p.NombreDelDonante).HasMaxLength(200);
            programacion.Property(p => p.Correo).HasMaxLength(320);
            programacion.Property<List<Guid>>("_programas")
                .HasColumnName("programas")
                .HasColumnType("jsonb")
                .HasConversion(l => JsonSerializer.Serialize(l, json), t => JsonSerializer.Deserialize<List<Guid>>(t, json) ?? new List<Guid>(),
                    Comparador<List<Guid>>());
            programacion.Ignore(p => p.Programas);
            programacion.Ignore(p => p.ClaveDeProgramas);
            programacion.HasIndex(p => new { p.DonanteId, p.Activa });
            programacion.Property<uint>(Version).IsRowVersion();
        });

        modelo.Entity<PdfDeReporte>(pdf =>
        {
            pdf.ToTable("pdf_de_reporte_de_impacto");
            pdf.HasKey(p => p.ReporteId);
            pdf.Property(p => p.ReporteId).ValueGeneratedNever();
        });

        modelo.Entity<EnlaceDeReporte>(enlace =>
        {
            enlace.ToTable("enlace_de_reporte_de_impacto");
            enlace.HasKey(e => e.HashDelToken);
            enlace.Property(e => e.HashDelToken).HasMaxLength(64);
            enlace.HasIndex(e => e.ReporteId);
        });

        modelo.Entity<EjecucionProgramada>(ejecucion =>
        {
            ejecucion.ToTable("ejecucion_programada");
            ejecucion.HasKey(e => new { e.ProgramacionId, e.Periodo });
            ejecucion.Property(e => e.Periodo).HasMaxLength(20);
            ejecucion.Property(e => e.Estado).HasMaxLength(20);
            ejecucion.Property(e => e.Error).HasMaxLength(500);
            ejecucion.HasIndex(e => e.Estado);
        });

        modelo.Entity<OfertaProyectada>(oferta =>
        {
            oferta.ToTable("oferta_proyectada");
            oferta.HasKey(o => o.OfertaId);
            oferta.Property(o => o.OfertaId).ValueGeneratedNever();
        });

        modelo.Entity<NombreProyectado>(nombre =>
        {
            nombre.ToTable("nombre_proyectado");
            nombre.HasKey(n => new { n.Tipo, n.Id });
            nombre.Property(n => n.Tipo).HasMaxLength(20);
            nombre.Property(n => n.Nombre).HasMaxLength(200);
        });

        modelo.Entity<PromedioProyectado>(promedio =>
        {
            promedio.ToTable("promedio_proyectado");
            promedio.HasKey(p => new { p.BecaId, p.Periodo });
            promedio.Property(p => p.Periodo).HasMaxLength(20);
            promedio.Property(p => p.Promedio).HasPrecision(6, 2);
        });
    }

    /// <summary>Consentimiento de presentación (HU-67): uno por beca, con su historial completo.</summary>
    private static void MapearConsentimientos(ModelBuilder modelo)
    {
        var json = new JsonSerializerOptions(JsonSerializerDefaults.Web) { Converters = { new System.Text.Json.Serialization.JsonStringEnumConverter() } };
        modelo.Entity<ConsentimientoDePresentacion>(consentimiento =>
        {
            consentimiento.ToTable("consentimiento_de_presentacion");
            consentimiento.HasKey(c => c.BecaId);
            consentimiento.Property(c => c.BecaId).ValueGeneratedNever();
            consentimiento.Property(c => c.Estado).HasConversion<string>().HasMaxLength(20);
            consentimiento.HasIndex(c => new { c.ProgramaId, c.Estado });
            consentimiento.HasIndex(c => c.BecarioId);
            consentimiento.Property<List<CambioDeConsentimiento>>("_historial")
                .HasColumnName("historial")
                .HasColumnType("jsonb")
                .HasConversion(
                    lista => JsonSerializer.Serialize(lista, json),
                    texto => JsonSerializer.Deserialize<List<CambioDeConsentimiento>>(texto, json) ?? new List<CambioDeConsentimiento>(),
                    new ValueComparer<List<CambioDeConsentimiento>>(
                        (a, b) => JsonSerializer.Serialize(a, json) == JsonSerializer.Serialize(b, json),
                        l => JsonSerializer.Serialize(l, json).GetHashCode(),
                        l => JsonSerializer.Deserialize<List<CambioDeConsentimiento>>(JsonSerializer.Serialize(l, json), json)!));
            consentimiento.Ignore(c => c.Historial);
            consentimiento.Ignore(c => c.Vigente);
            consentimiento.Property<uint>(Version).IsRowVersion();
        });

        modelo.Entity<BecarioProyectado>(becario =>
        {
            becario.ToTable("becario_proyectado");
            becario.HasKey(b => b.BecarioId);
            becario.Property(b => b.BecarioId).ValueGeneratedNever();
            becario.HasIndex(b => b.UsuarioId);
            becario.Property(b => b.Nombre).HasMaxLength(200);
        });

        modelo.Entity<DonanteProyectado>(donante =>
        {
            donante.ToTable("donante_proyectado");
            donante.HasKey(d => d.DonanteId);
            donante.Property(d => d.DonanteId).ValueGeneratedNever();
            donante.Property(d => d.Nombre).HasMaxLength(200);
            donante.Property(d => d.Tipo).HasMaxLength(50);
        });
    }

    /// <summary>Exportación para auditoría (HU-72) y su paquete.</summary>
    private static void MapearExportaciones(ModelBuilder modelo)
    {
        var json = new JsonSerializerOptions(JsonSerializerDefaults.Web);
        modelo.Entity<ExportacionParaAuditoria>(exportacion =>
        {
            exportacion.ToTable("exportacion_para_auditoria");
            exportacion.HasKey(e => e.Id);
            exportacion.Property(e => e.Id).ValueGeneratedNever();
            exportacion.Property(e => e.SolicitanteId).HasConversion(id => id.Valor, valor => new UsuarioId(valor));
            exportacion.Property(e => e.SolicitanteRol).HasMaxLength(100);
            exportacion.Property(e => e.Periodo).HasMaxLength(20);
            exportacion.Property(e => e.Estado).HasConversion<string>().HasMaxLength(20);
            exportacion.Property(e => e.Motivo).HasMaxLength(500);
            exportacion.Property<List<DocumentoFaltante>>("_faltantes")
                .HasColumnName("faltantes")
                .HasColumnType("jsonb")
                .HasConversion(
                    lista => JsonSerializer.Serialize(lista, json),
                    texto => JsonSerializer.Deserialize<List<DocumentoFaltante>>(texto, json) ?? new List<DocumentoFaltante>(),
                    new ValueComparer<List<DocumentoFaltante>>(
                        (a, b) => a!.SequenceEqual(b!), l => l.Aggregate(0, (h, d) => HashCode.Combine(h, d)), l => l.ToList()));
            exportacion.Ignore(e => e.Faltantes);
            exportacion.Ignore(e => e.Filtros);
            exportacion.HasIndex(e => new { e.SolicitanteId, e.SolicitadaEn });
            exportacion.HasIndex(e => e.Estado);
            exportacion.Property<uint>(Version).IsRowVersion();
        });

        modelo.Entity<PaqueteGuardado>(paquete =>
        {
            paquete.ToTable("paquete_de_auditoria");
            paquete.HasKey(p => p.ExportacionId);
            paquete.Property(p => p.ExportacionId).ValueGeneratedNever();
        });
    }

    /// <summary>Proyecciones financieras y documentales para la auditoría externa (HU-72).</summary>
    private static void MapearProyeccionesDeAuditoria(ModelBuilder modelo)
    {
        modelo.Entity<BecaProyectada>(beca =>
        {
            beca.ToTable("beca_proyectada");
            beca.HasKey(b => b.BecaId);
            beca.Property(b => b.BecaId).ValueGeneratedNever();
            beca.HasIndex(b => b.ProgramaId);
            beca.HasIndex(b => b.BecarioId);
            beca.Property(b => b.Estado).HasMaxLength(20).HasDefaultValue("Otorgada");
        });

        modelo.Entity<DesembolsoProyectado>(desembolso =>
        {
            desembolso.ToTable("desembolso_proyectado");
            desembolso.HasKey(d => d.DesembolsoId);
            desembolso.Property(d => d.DesembolsoId).ValueGeneratedNever();
            desembolso.Property(d => d.Monto).HasPrecision(18, 2);
            desembolso.Property(d => d.MontoDevuelto).HasPrecision(18, 2);
            desembolso.Property(d => d.Moneda).HasMaxLength(10);
            desembolso.Property(d => d.Referencia).HasMaxLength(200);
            desembolso.Property(d => d.DestinatarioTipo).HasMaxLength(50);
            desembolso.Property(d => d.CuentaEnmascarada).HasMaxLength(20);
            desembolso.HasIndex(d => d.BecaId);
            desembolso.HasIndex(d => d.PagadoEn);
        });

        modelo.Entity<AporteProyectado>(aporte =>
        {
            aporte.ToTable("aporte_proyectado");
            aporte.HasKey(a => a.AporteId);
            aporte.Property(a => a.AporteId).ValueGeneratedNever();
            aporte.Property(a => a.Monto).HasPrecision(18, 2);
            aporte.Property(a => a.Justificacion).HasMaxLength(2000);
            aporte.HasIndex(a => new { a.ProgramaId, a.RegistradoEn });
            aporte.HasIndex(a => a.DonanteId);
        });

        modelo.Entity<PresupuestoProyectado>(presupuesto =>
        {
            presupuesto.ToTable("presupuesto_proyectado");
            presupuesto.HasKey(p => p.ProgramaId);
            presupuesto.Property(p => p.ProgramaId).ValueGeneratedNever();
            foreach (var monto in new[] { nameof(PresupuestoProyectado.Total), nameof(PresupuestoProyectado.Comprometido),
                         nameof(PresupuestoProyectado.Desembolsado), nameof(PresupuestoProyectado.Disponible) })
                presupuesto.Property<decimal>(monto).HasPrecision(18, 2);
        });

        modelo.Entity<DocumentoProyectado>(documento =>
        {
            documento.ToTable("documento_de_soporte");
            documento.HasKey(d => new { d.Tipo, d.ReferenciaId });
            documento.Property(d => d.Tipo).HasMaxLength(50);
            documento.Property(d => d.Descripcion).HasMaxLength(300);
            documento.HasIndex(d => new { d.ProgramaId, d.Fecha });
            documento.HasIndex(d => d.BecaId);
        });
    }

    /// <summary>
    /// Bitácora de auditoría consolidada (HU-70). Sin versión de fila: nunca se actualiza. La migración agrega el
    /// disparador que rechaza UPDATE, DELETE y TRUNCATE. Los datos van como texto (no jsonb) porque forman parte del
    /// sello y jsonb reordena las claves.
    /// </summary>
    private static void MapearBitacora(ModelBuilder modelo)
    {
        modelo.Entity<RegistroDeBitacora>(registro =>
        {
            registro.ToTable("registro_de_bitacora");
            registro.HasKey(r => r.Id);
            registro.Property(r => r.Id).ValueGeneratedNever();
            registro.HasIndex(r => r.Secuencia).IsUnique();
            registro.HasIndex(r => r.ClaveDeIdempotencia).IsUnique();
            registro.HasIndex(r => new { r.ProgramaId, r.OcurridoEn });
            registro.HasIndex(r => r.PersonaAfectadaId);
            registro.HasIndex(r => new { r.EntidadTipo, r.EntidadId });
            registro.HasIndex(r => r.ActorUsuarioId);
            registro.HasIndex(r => r.Accion);
            registro.Property(r => r.Origen).HasMaxLength(100);
            registro.Property(r => r.ActorTipo).HasConversion<string>().HasMaxLength(20);
            registro.Property(r => r.ActorNombre).HasMaxLength(200);
            registro.Property(r => r.ActorRol).HasMaxLength(100);
            registro.Property(r => r.Accion).HasMaxLength(150);
            registro.Property(r => r.EntidadTipo).HasMaxLength(100);
            registro.Property(r => r.EntidadId).HasMaxLength(200);
            registro.Property(r => r.EstadoAnterior).HasMaxLength(100);
            registro.Property(r => r.EstadoNuevo).HasMaxLength(100);
            registro.Property(r => r.Justificacion).HasMaxLength(4000);
            registro.Property(r => r.Datos).HasColumnType("text");
            registro.Property(r => r.Correlacion).HasMaxLength(100);
            registro.Property(r => r.HashAnterior).HasMaxLength(64).IsFixedLength();
            registro.Property(r => r.Hash).HasMaxLength(64).IsFixedLength();
            registro.Ignore(r => r.Actor);
        });
    }

    /// <summary>Outbox e inbox: las tablas técnicas de mensajería.</summary>
    private static void MapearInfraestructuraComun(ModelBuilder modelo)
    {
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
