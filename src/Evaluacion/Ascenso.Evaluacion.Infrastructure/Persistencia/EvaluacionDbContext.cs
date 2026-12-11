using System.Text.Json;
using Ascenso.Evaluacion.Domain.Ciclos;
using Ascenso.Evaluacion.Domain.Comites;
using Ascenso.Evaluacion.Domain.Comun;
using Ascenso.Evaluacion.Domain.ListasDeEspera;
using Ascenso.Evaluacion.Domain.Rankings;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.ChangeTracking;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Ascenso.Evaluacion.Infrastructure.Persistencia;

using Evaluacion = Ascenso.Evaluacion.Domain.Evaluaciones.Evaluacion;

/// <summary>
/// Contexto de escritura del microservicio (esquema "evaluacion", nombres en snake_case).
/// Concurrencia optimista con la columna de sistema xmin en cada raíz de agregado (D-A2-05).
/// </summary>
public sealed class EvaluacionDbContext : DbContext
{
    public const string Esquema = "evaluacion";

    /// <summary>Nombre de la propiedad sombra que EF Core mapea a la columna de sistema xmin.</summary>
    public const string Version = "Version";

    public EvaluacionDbContext(DbContextOptions<EvaluacionDbContext> options) : base(options) { }

    public DbSet<ComiteEvaluador> Comites => Set<ComiteEvaluador>();
    public DbSet<CicloDeEvaluacion> Ciclos => Set<CicloDeEvaluacion>();
    public DbSet<Evaluacion> Evaluaciones => Set<Evaluacion>();
    public DbSet<Ranking> Rankings => Set<Ranking>();
    public DbSet<ListaDeEspera> ListasDeEspera => Set<ListaDeEspera>();
    public DbSet<RegistroDeBitacora> Bitacora => Set<RegistroDeBitacora>();
    public DbSet<MensajeDeOutbox> Outbox => Set<MensajeDeOutbox>();
    public DbSet<EventoProcesado> EventosProcesados => Set<EventoProcesado>();

    protected override void ConfigureConventions(ModelConfigurationBuilder configuracion)
    {
        configuracion.Properties<ProgramaId>().HaveConversion<ProgramaIdConverter>();
        configuracion.Properties<UsuarioId>().HaveConversion<UsuarioIdConverter>();
        configuracion.Properties<CicloId>().HaveConversion<CicloIdConverter>();
        configuracion.Properties<PostulacionId>().HaveConversion<PostulacionIdConverter>();
        configuracion.Properties<PostulanteId>().HaveConversion<PostulanteIdConverter>();
        configuracion.Properties<EvaluacionId>().HaveConversion<EvaluacionIdConverter>();
        configuracion.Properties<CriterioId>().HaveConversion<CriterioIdConverter>();
        configuracion.Properties<CasoLimiteId>().HaveConversion<CasoLimiteIdConverter>();
    }

    protected override void OnModelCreating(ModelBuilder modelo)
    {
        modelo.HasDefaultSchema(Esquema);
        modelo.Ignore<IEventoDeDominio>();

        modelo.Entity<ComiteEvaluador>(comite =>
        {
            comite.ToTable("comite_evaluador");
            comite.HasKey(c => c.ProgramaId);
            comite.Property(c => c.ProgramaId).ValueGeneratedNever();
            comite.Property(c => c.JefaturaId);
            comite.Property<uint>(Version).IsRowVersion();
            comite.Ignore(c => c.EventosPendientes);
            comite.Ignore(c => c.CumpleMinimoDeMiembros);

            comite.OwnsMany(c => c.Miembros, miembro =>
            {
                miembro.ToTable("miembro_del_comite");
                miembro.WithOwner().HasForeignKey("ProgramaId");
                miembro.HasKey("ProgramaId", nameof(MiembroDelComite.UsuarioId));
                miembro.Property(m => m.UsuarioId).ValueGeneratedNever();
                miembro.Property(m => m.Nombre).HasMaxLength(200).IsRequired();
                miembro.Property(m => m.Tipo).HasConversion<string>().HasMaxLength(20);
                miembro.HasIndex(m => m.UsuarioId);
            });
            comite.Navigation(c => c.Miembros).HasField("_miembros").UsePropertyAccessMode(PropertyAccessMode.Field);
        });

        modelo.Entity<CicloDeEvaluacion>(MapearCiclo);
        modelo.Entity<Ranking>(MapearRanking);
        modelo.Entity<ListaDeEspera>(MapearListaDeEspera);

        modelo.Entity<Evaluacion>(evaluacion =>
        {
            evaluacion.ToTable("evaluacion", t => t.HasCheckConstraint(
                "ck_evaluacion_forma_adicional",
                "(es_adicional AND fecha_limite_adicional IS NOT NULL) " +
                "OR (NOT es_adicional AND fecha_limite_adicional IS NULL)"));
            evaluacion.HasKey(e => e.Id);
            evaluacion.Property(e => e.Id).ValueGeneratedNever();
            evaluacion.Property(e => e.Estado).HasConversion<string>().HasMaxLength(20);
            evaluacion.Property(e => e.MotivoDeAnulacion).HasConversion<string>().HasMaxLength(30);
            evaluacion.Property<uint>(Version).IsRowVersion();
            evaluacion.Ignore(e => e.EventosPendientes);
            evaluacion.Ignore(e => e.EsValida);
            evaluacion.Ignore(e => e.PuedeVerExpediente);

            // HU-17: declaración de conflicto en la misma tabla (owned, null mientras el evaluador no declare).
            evaluacion.OwnsOne(e => e.Declaracion, declaracion =>
            {
                declaracion.Property(d => d.TieneConflicto).HasColumnName("tiene_conflicto");
                declaracion.Property(d => d.Causa).HasColumnName("causa_conflicto").HasConversion<string>().HasMaxLength(30);
                declaracion.Property(d => d.Explicacion).HasColumnName("explicacion_conflicto").HasMaxLength(1000)
                    .HasConversion(j => j!.Texto, texto => Justificacion.Crear(texto).Valor);
                declaracion.Property(d => d.DeclaradaEn).HasColumnName("declarada_en");
            });
            // HU-18: puntaje del evaluador (numeric(5,2), 0–100) y fechas del borrador y del envío.
            evaluacion.Property(e => e.Puntaje).HasColumnName("puntaje").HasPrecision(5, 2)
                .HasConversion(p => p!.Valor, v => Puntaje.Crear(v).Valor);
            evaluacion.Property(e => e.BorradorGuardadoEn).HasColumnName("borrador_guardado_en");
            evaluacion.Property(e => e.EnviadaEn).HasColumnName("enviada_en");

            // HU-22: la adicional se distingue de la ordinaria; su fecha límite propia es un VO anidado y la marca de
            // aviso es técnica (RD-91, RD-94).
            evaluacion.Property(e => e.EsAdicional).HasColumnName("es_adicional");
            evaluacion.Property(e => e.VencimientoNotificadoEn).HasColumnName("vencimiento_notificado_en");
            evaluacion.OwnsOne(e => e.FechaLimiteAdicional, fecha =>
                fecha.Property(f => f.Valor).HasColumnName("fecha_limite_adicional"));

            // HU-18: notas por criterio (1:N). Cada guardado las reemplaza; la versión (xmin) es la de la raíz.
            evaluacion.OwnsMany(e => e.Notas, nota =>
            {
                nota.ToTable("nota_de_criterio");
                nota.WithOwner().HasForeignKey("EvaluacionId");
                nota.HasKey("EvaluacionId", nameof(Domain.Evaluaciones.NotaDeCriterio.CriterioId));
                nota.Property(n => n.CriterioId).HasColumnName("criterio_id").ValueGeneratedNever();
                nota.Property(n => n.Puntuacion).HasColumnName("puntuacion").HasPrecision(5, 2);
                nota.Property(n => n.Comentario).HasColumnName("comentario").HasMaxLength(Comentario.LargoMaximo)
                    .HasConversion(c => c!.Texto, texto => Comentario.Crear(texto).Valor);
                nota.Ignore(n => n.EstaCompleta);
            });
            evaluacion.Navigation(e => e.Notas).HasField("_notas").UsePropertyAccessMode(PropertyAccessMode.Field);

            // La bandeja del evaluador (HU-17) usa el índice (evaluador_id, programa_id, estado) de la HU-14.
            // RD-50: un evaluador no tiene dos evaluaciones de la misma postulación, aunque una esté Anulada.
            // También resuelve dos asignaciones simultáneas del mismo par (la segunda falla → 409).
            evaluacion.HasIndex(e => new { e.PostulacionId, e.EvaluadorId }).IsUnique();
            // RD-52: conflictos de un postulante en el ciclo.
            evaluacion.HasIndex(e => new { e.CicloId, e.PostulanteId });
            evaluacion.HasIndex(e => new { e.EvaluadorId, e.ProgramaId, e.Estado });
            evaluacion.HasIndex(e => new { e.ProgramaId, e.Estado });
        });

        modelo.Entity<RegistroDeBitacora>(bitacora =>
        {
            bitacora.ToTable("bitacora");
            bitacora.HasKey(b => b.Id);
            bitacora.Property(b => b.Id).UseIdentityAlwaysColumn();
            bitacora.HasIndex(b => b.EventoId).IsUnique();
            bitacora.HasIndex(b => new { b.ProgramaId, b.OcurridoEn });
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

        modelo.Entity<EventoProcesado>(procesado =>
        {
            procesado.ToTable("eventos_procesados");
            procesado.HasKey(p => new { p.EventoId, p.Manejador });
            procesado.Property(p => p.Manejador).HasMaxLength(200);
        });
    }

    /// <summary>
    /// Ciclo de evaluación (HU-15): la rúbrica es una entidad interna en su propia tabla (1:1) y los criterios
    /// otra (1:N). Los Value Objects se guardan como numeric(5,2) (RD-43). La versión (xmin) es la de la raíz:
    /// la unidad de trabajo la chequea aunque solo cambie la rúbrica.
    /// </summary>
    private static void MapearCiclo(EntityTypeBuilder<CicloDeEvaluacion> ciclo)
    {
        ciclo.ToTable("ciclo_de_evaluacion");
        ciclo.HasKey(c => c.Id);
        ciclo.Property(c => c.Id).HasColumnName("ciclo_id").ValueGeneratedNever();
        ciclo.Property(c => c.AperturaDelCiclo);
        ciclo.Property(c => c.VencimientoNotificadoEn).HasColumnName("vencimiento_notificado_en");
        ciclo.Property<uint>(Version).IsRowVersion();
        ciclo.Ignore(c => c.EventosPendientes);
        ciclo.Ignore(c => c.EsPrimeraAsignacion);
        ciclo.Ignore(c => c.RevisionAbierta);
        ciclo.HasIndex(c => new { c.ProgramaId, c.AperturaDelCiclo });

        ciclo.OwnsOne(c => c.Rubrica, rubrica =>
        {
            rubrica.ToTable("rubrica");
            rubrica.WithOwner().HasForeignKey("CicloId");
            rubrica.HasKey("CicloId");
            rubrica.Property(r => r.Estado).HasConversion<string>().HasMaxLength(20);
            rubrica.Property(r => r.Umbral).HasColumnName("umbral_discrepancia").HasPrecision(5, 2)
                .HasConversion(u => u!.Puntos, v => UmbralDeDiscrepancia.Crear(v).Valor);
            rubrica.Property(r => r.PuntajeMinimo).HasColumnName("puntaje_minimo").HasPrecision(5, 2)
                .HasConversion(m => m!.Valor, v => PuntajeMinimoDeAprobacion.Crear(v).Valor);
            rubrica.Ignore(r => r.EstaCongelada);

            rubrica.OwnsMany(r => r.Criterios, criterio =>
            {
                criterio.ToTable("criterio");
                criterio.WithOwner().HasForeignKey("CicloId");
                criterio.HasKey("CicloId", nameof(Criterio.Id));
                criterio.Property(k => k.Id).HasColumnName("criterio_id").ValueGeneratedNever();
                criterio.Property(k => k.Orden);
                criterio.Property(k => k.Nombre).HasMaxLength(100).IsRequired();
                criterio.Property(k => k.Descripcion).HasMaxLength(1000).IsRequired();
                criterio.Property(k => k.Peso).HasPrecision(5, 2)
                    .HasConversion(p => p.Valor, v => Peso.Crear(v).Valor);
                criterio.OwnsOne(k => k.Rango, rango =>
                {
                    rango.Property(r => r.Minimo).HasColumnName("rango_min").HasPrecision(5, 2);
                    rango.Property(r => r.Maximo).HasColumnName("rango_max").HasPrecision(5, 2);
                });
                criterio.Navigation(k => k.Rango).IsRequired();
            });
            rubrica.Navigation(r => r.Criterios).HasField("_criterios").UsePropertyAccessMode(PropertyAccessMode.Field);
        });
        ciclo.Navigation(c => c.Rubrica).IsRequired();

        // HU-16: periodo de revisión en la misma tabla del ciclo (owned 1:1), con la fecha límite como VO anidado.
        ciclo.OwnsOne(c => c.Periodo, periodo =>
        {
            periodo.Property(p => p.Estado).HasColumnName("estado_periodo").HasConversion<string>().HasMaxLength(20);
            periodo.Property(p => p.FechaDeCierre).HasColumnName("fecha_de_cierre_revision");
            periodo.Ignore(p => p.EstaAbierto);
            periodo.Ignore(p => p.EstaCerrado);
            periodo.OwnsOne(p => p.FechaLimite, fecha =>
                fecha.Property(f => f.Valor).HasColumnName("fecha_limite_revision"));
        });
        ciclo.Navigation(c => c.Periodo).IsRequired();

        // HU-16 FA-1, RD-53: una excepción de evaluador único por postulación y ciclo.
        ciclo.OwnsMany(c => c.Excepciones, excepcion =>
        {
            excepcion.ToTable("excepcion_evaluador_unico");
            excepcion.WithOwner().HasForeignKey("CicloId");
            excepcion.HasKey("CicloId", nameof(ExcepcionDeEvaluadorUnico.PostulacionId));
            excepcion.Property(e => e.PostulacionId).ValueGeneratedNever();
            excepcion.Property(e => e.Justificacion).HasMaxLength(1000).IsRequired()
                .HasConversion(j => j.Texto, texto => Justificacion.Crear(texto).Valor);
            excepcion.Property(e => e.CoordinadorId);
            excepcion.Property(e => e.AutorizadaEn);
        });
        ciclo.Navigation(c => c.Excepciones).HasField("_excepciones").UsePropertyAccessMode(PropertyAccessMode.Field);
    }

    /// <summary>Ranking del ciclo (HU-20): PK ciclo_id, posiciones y casos límite en tablas propias.</summary>
    private static void MapearRanking(EntityTypeBuilder<Ranking> ranking)
    {
        ranking.ToTable("ranking");
        ranking.HasKey(r => r.CicloId);
        ranking.Property(r => r.CicloId).HasColumnName("ciclo_id").ValueGeneratedNever();
        ranking.Property(r => r.ProgramaId).HasColumnName("programa_id");
        ranking.Property(r => r.Estado).HasConversion<string>().HasMaxLength(20);
        ranking.Property(r => r.PuntajeMinimoAplicado).HasPrecision(5, 2);
        ranking.Property(r => r.Alerta).HasMaxLength(500);
        ranking.Property(r => r.PeriodoAcademicoId).HasColumnName("periodo_academico_id");
        ranking.Property<uint>(Version).IsRowVersion();

        ranking.Ignore(r => r.EventosPendientes);
        ranking.Ignore(r => r.Seleccionadas);
        ranking.Ignore(r => r.DetalleSeleccionadas);
        ranking.Ignore(r => r.ParaListaDeEspera);
        ranking.Ignore(r => r.BajoPuntajeMinimo);
        ranking.Ignore(r => r.PuedeEmitirse);

        ranking.OwnsOne(r => r.Condiciones, cond =>
        {
            cond.Property(c => c.CupoDelCiclo).HasColumnName("cupo_del_ciclo");
            cond.Property(c => c.PresupuestoDisponible).HasColumnName("presupuesto_disponible").HasPrecision(12, 2)
                .HasConversion(d => d.Valor, v => Dinero.Crear(v).Valor);
        });
        ranking.Navigation(r => r.Condiciones).IsRequired();

        ranking.OwnsOne(r => r.LineaDeCorte, corte =>
        {
            corte.Property(l => l.UltimaPosicionDentro).HasColumnName("ultima_posicion_dentro");
            corte.Property(l => l.CupoUsado).HasColumnName("cupo_usado");
            corte.Property(l => l.PresupuestoUsado).HasColumnName("presupuesto_usado").HasPrecision(12, 2)
                .HasConversion(d => d.Valor, v => Dinero.Crear(v).Valor);
        });
        ranking.Navigation(r => r.LineaDeCorte).IsRequired();

        ranking.OwnsOne(r => r.VigenciaListaDeEspera, vig =>
            vig.Property(v => v.Hasta).HasColumnName("vigencia_lista_de_espera"));

        ranking.OwnsMany(r => r.Posiciones, pos =>
        {
            pos.ToTable("posicion_en_ranking");
            pos.WithOwner().HasForeignKey("CicloId");
            pos.HasKey("CicloId", nameof(PosicionEnRanking.PostulacionId));
            pos.Property(p => p.PostulacionId).HasColumnName("postulacion_id").ValueGeneratedNever();
            pos.Property(p => p.PostulanteId).HasColumnName("postulante_id");
            pos.Property(p => p.NombreDelPostulante).HasMaxLength(200).IsRequired();
            pos.Property(p => p.Identificacion).HasColumnName("identificacion").HasMaxLength(100)
                .HasDefaultValue(string.Empty);
            pos.Property(p => p.UniversidadId).HasColumnName("universidad_id");
            pos.Property(p => p.CarreraId).HasColumnName("carrera_id");
            pos.Property(p => p.PuntajeConsolidado).HasPrecision(5, 2)
                .HasConversion(p => p.Valor, v => Puntaje.Crear(v).Valor);
            pos.Property(p => p.MontoEstimado).HasPrecision(12, 2)
                .HasConversion(d => d.Valor, v => Dinero.Crear(v).Valor);
            pos.Property(p => p.Ubicacion).HasConversion<string>().HasMaxLength(30);
            pos.Ignore(p => p.TieneDiscrepanciaSinResolver);

            pos.OwnsOne(p => p.Discrepancia, disc =>
            {
                disc.Property(d => d.Diferencia).HasColumnName("discrepancia_diferencia").HasPrecision(5, 2);
                disc.Property(d => d.Resuelta).HasColumnName("discrepancia_resuelta");
                disc.Property(d => d.FormaDeResolucion).HasColumnName("discrepancia_forma").HasMaxLength(40);
                disc.Property(d => d.Justificacion).HasColumnName("discrepancia_justificacion").HasMaxLength(1000);
            });
        });
        ranking.Navigation(r => r.Posiciones).HasField("_posiciones").UsePropertyAccessMode(PropertyAccessMode.Field);

        var comparadorIds = new ValueComparer<IReadOnlyList<PostulacionId>>(
            (a, b) => a != null && b != null && a.SequenceEqual(b),
            c => c.Aggregate(0, (h, v) => HashCode.Combine(h, v.GetHashCode())),
            c => c.ToList());

        var comparadorJustificaciones = new ValueComparer<IReadOnlyDictionary<PostulacionId, string>>(
            (a, b) => a != null && b != null && a.Count == b.Count
                      && a.All(kv => b.ContainsKey(kv.Key) && b[kv.Key] == kv.Value),
            c => c.Aggregate(0, (h, kv) => HashCode.Combine(h, kv.Key.GetHashCode(), kv.Value.GetHashCode())),
            c => (IReadOnlyDictionary<PostulacionId, string>)c.ToDictionary(kv => kv.Key, kv => kv.Value));

        ranking.OwnsMany(r => r.CasosLimite, caso =>
        {
            caso.ToTable("caso_limite");
            caso.WithOwner().HasForeignKey("CicloId");
            caso.HasKey("CicloId", nameof(CasoLimite.Id));
            caso.Property(c => c.Id).HasColumnName("caso_limite_id").ValueGeneratedNever();
            caso.Property(c => c.Tipo).HasConversion<string>().HasMaxLength(40);
            caso.Property(c => c.PostulacionesInvolucradas)
                .HasColumnName("postulaciones_involucradas")
                .HasColumnType("jsonb")
                .HasConversion(
                    ids => JsonSerializer.Serialize(ids.Select(x => x.Valor).ToList(), (JsonSerializerOptions?)null),
                    json => (IReadOnlyList<PostulacionId>)(JsonSerializer.Deserialize<List<Guid>>(json, (JsonSerializerOptions?)null) ?? new List<Guid>())
                        .Select(g => new PostulacionId(g)).ToList())
                .Metadata.SetValueComparer(comparadorIds);
            caso.Property(c => c.PresupuestoRestante).HasPrecision(12, 2)
                .HasConversion(d => d!.Valor, v => Dinero.Crear(v).Valor);
            caso.Ignore(c => c.BloqueaEmision);

            // HU-23: resolución del caso límite, aditiva y nullable (CA-23.6, RD-96 a RD-98).
            caso.OwnsOne(c => c.Resolucion, resolucion =>
            {
                resolucion.Property(r => r.DecisorId).HasColumnName("decisor_id");
                resolucion.Property(r => r.Rol).HasColumnName("decisor_rol").HasConversion<string>().HasMaxLength(40);
                resolucion.Property(r => r.Seleccionadas)
                    .HasColumnName("resolucion_seleccionadas")
                    .HasColumnType("jsonb")
                    .HasConversion(
                        ids => JsonSerializer.Serialize(ids.Select(x => x.Valor).ToList(), (JsonSerializerOptions?)null),
                        json => (IReadOnlyList<PostulacionId>)(JsonSerializer.Deserialize<List<Guid>>(json, (JsonSerializerOptions?)null) ?? new List<Guid>())
                            .Select(g => new PostulacionId(g)).ToList())
                    .Metadata.SetValueComparer(comparadorIds);
                resolucion.Property(r => r.JustificacionesPorPostulacion)
                    .HasColumnName("resolucion_justificaciones")
                    .HasColumnType("jsonb")
                    .HasConversion(
                        mapa => JsonSerializer.Serialize(
                            mapa.ToDictionary(kv => kv.Key.Valor, kv => kv.Value), (JsonSerializerOptions?)null),
                        json => (IReadOnlyDictionary<PostulacionId, string>)(JsonSerializer.Deserialize<Dictionary<Guid, string>>(json, (JsonSerializerOptions?)null) ?? new Dictionary<Guid, string>())
                            .ToDictionary(kv => new PostulacionId(kv.Key), kv => kv.Value))
                    .Metadata.SetValueComparer(comparadorJustificaciones);
                resolucion.Property(r => r.JustificacionGeneral)
                    .HasColumnName("resolucion_justificacion_general").HasMaxLength(1000);
                resolucion.Property(r => r.ResueltoEn).HasColumnName("resuelto_en");
            });
        });
        ranking.Navigation(r => r.CasosLimite).HasField("_casosLimite").UsePropertyAccessMode(PropertyAccessMode.Field);
    }

    /// <summary>
    /// Lista de espera del ciclo (HU-24, RD-102 a RD-105): PK ciclo_id, vigencia en la misma tabla y entradas en
    /// su propia tabla con posición única por ciclo. El índice (esta_cerrada, vigencia_hasta) queda preparado para
    /// el cierre automático de HU-25.
    /// </summary>
    private static void MapearListaDeEspera(EntityTypeBuilder<ListaDeEspera> lista)
    {
        lista.ToTable("lista_de_espera");
        lista.HasKey(l => l.CicloId);
        lista.Property(l => l.CicloId).HasColumnName("ciclo_id").ValueGeneratedNever();
        lista.Property(l => l.ProgramaId).HasColumnName("programa_id");
        lista.Property(l => l.Vigencia)
            .HasColumnName("vigencia_hasta")
            .HasConversion(v => v.Hasta, v => VigenciaDeListaDeEspera.Crear(v, DateOnly.MinValue).Valor);
        lista.Property(l => l.EstaCerrada).HasColumnName("esta_cerrada");
        lista.Property(l => l.ConformadaEn).HasColumnName("conformada_en");
        lista.Property(l => l.CerradaEn).HasColumnName("cerrada_en");
        lista.Property(l => l.PeriodoAcademicoId).HasColumnName("periodo_academico_id");
        lista.Property<uint>(Version).IsRowVersion();

        lista.Ignore(l => l.EventosPendientes);
        lista.HasIndex(l => new { l.EstaCerrada, l.Vigencia });

        lista.OwnsMany(l => l.Entradas, entrada =>
        {
            entrada.ToTable("entrada_de_lista_de_espera");
            entrada.WithOwner().HasForeignKey("CicloId");
            entrada.HasKey("CicloId", nameof(EntradaDeListaDeEspera.PostulacionId));
            entrada.Property(e => e.PostulacionId).HasColumnName("postulacion_id").ValueGeneratedNever();
            entrada.Property(e => e.PostulanteId).HasColumnName("postulante_id");
            entrada.Property(e => e.NombreDelPostulante).HasColumnName("nombre_del_postulante")
                .HasMaxLength(200).IsRequired();
            entrada.Property(e => e.Identificacion).HasColumnName("identificacion").HasMaxLength(100)
                .HasDefaultValue(string.Empty);
            entrada.Property(e => e.UniversidadId).HasColumnName("universidad_id");
            entrada.Property(e => e.CarreraId).HasColumnName("carrera_id");
            entrada.Property(e => e.Posicion).HasColumnName("posicion");
            entrada.Property(e => e.PuntajeConsolidado).HasColumnName("puntaje_consolidado").HasPrecision(5, 2)
                .HasConversion(p => p.Valor, v => Puntaje.Crear(v).Valor);
            entrada.Property(e => e.MontoEstimado).HasColumnName("monto_estimado").HasPrecision(12, 2)
                .HasConversion(d => d.Valor, v => Dinero.Crear(v).Valor);
            entrada.Property(e => e.Estado).HasColumnName("estado").HasConversion<string>().HasMaxLength(20);
            entrada.Property(e => e.PropuestaEn).HasColumnName("propuesta_en");
            entrada.Property(e => e.MontoLiberadoPropuesta).HasColumnName("monto_liberado_propuesta").HasPrecision(12, 2)
                .HasConversion(d => d!.Valor, v => Dinero.Crear(v).Valor);
            entrada.Property(e => e.LlamadaEn).HasColumnName("llamada_en");
            entrada.Property(e => e.OfertaQueOriginoLlamadaId).HasColumnName("oferta_que_origino_llamada_id");
            entrada.HasIndex("CicloId", nameof(EntradaDeListaDeEspera.Posicion)).IsUnique();
        });
        lista.Navigation(l => l.Entradas).HasField("_entradas").UsePropertyAccessMode(PropertyAccessMode.Field);
    }
}
