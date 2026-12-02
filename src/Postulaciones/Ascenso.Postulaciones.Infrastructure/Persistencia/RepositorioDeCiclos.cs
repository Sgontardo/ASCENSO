using System.Text.Json;
using Ascenso.Postulaciones.Application.Abstracciones;
using Ascenso.Postulaciones.Application.Ciclos;
using Ascenso.Postulaciones.Domain.Ciclos;
using Microsoft.EntityFrameworkCore;

namespace Ascenso.Postulaciones.Infrastructure.Persistencia;

public sealed class CicloRegistro
{
    public Guid Id { get; set; }
    public Guid ProgramaId { get; set; }
    public Guid PeriodoAcademicoId { get; set; }
    public string PeriodoAcademico { get; set; } = string.Empty;
    public DateTimeOffset Apertura { get; set; }
    public DateTimeOffset Cierre { get; set; }
    public DateTimeOffset LimiteSubsanacion { get; set; }
    public int Cupo { get; set; }
    public decimal? PromedioMinimo { get; set; }
    public decimal? UmbralIngreso { get; set; }
    public EstadoCiclo Estado { get; set; }
    public bool CierreProcesado { get; set; }
    public bool SubsanacionProcesada { get; set; }
    public string? TotalesCierre { get; set; }
    public string Documentos { get; set; } = string.Empty;
    public string Elegibilidad { get; set; } = string.Empty;
    public uint Version { get; set; }
}

internal sealed class RepositorioDeCiclos(PostulacionesDbContext db) : IRepositorioDeCiclos
{
    internal const string RestriccionVentanas = "ex_ciclos_ventana_de_programa";
    private static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web);

    public async Task<CicloPostulacion?> ObtenerPorIdAsync(Guid id, CancellationToken ct)
    {
        var fila = await db.Ciclos.SingleOrDefaultAsync(c => c.Id == id, ct);
        return fila is null ? null : Restaurar(fila);
    }

    internal static CicloPostulacion Restaurar(CicloRegistro fila) =>
        CicloPostulacion.Restaurar(fila.Id, fila.ProgramaId, fila.PeriodoAcademicoId,
            fila.PeriodoAcademico, fila.Apertura, fila.Cierre, fila.LimiteSubsanacion, fila.Cupo, fila.PromedioMinimo,
            fila.UmbralIngreso, JsonSerializer.Deserialize<DocumentoRequerido[]>(fila.Documentos, Json)!,
            JsonSerializer.Deserialize<ElegibilidadHeredada>(fila.Elegibilidad, Json)!, fila.Estado, fila.CierreProcesado,
            fila.TotalesCierre is null ? null : JsonSerializer.Deserialize<TotalesDeCierre>(fila.TotalesCierre, Json));

    public Task<Guid?> BuscarSuperpuestoAsync(Guid programaId, VentanaCiclo ventana, Guid? excluir, CancellationToken ct) =>
        BuscarSuperpuesto(db, programaId, ventana.Apertura, ventana.Cierre, excluir, ct);

    internal static Task<Guid?> BuscarSuperpuesto(PostulacionesDbContext db, Guid programaId,
        DateTimeOffset apertura, DateTimeOffset cierre, Guid? excluir, CancellationToken ct) =>
        db.Ciclos.AsNoTracking().Where(c => c.ProgramaId == programaId && (excluir == null || c.Id != excluir)
            && c.Apertura < cierre && apertura < c.Cierre).OrderBy(c => c.Apertura).Select(c => (Guid?)c.Id).FirstOrDefaultAsync(ct);

    public async Task<IReadOnlyList<Guid>> ObtenerPendientesAsync(DateTimeOffset ahora, CancellationToken ct) =>
        await db.Ciclos.AsNoTracking()
            .Where(c => (c.Estado == EstadoCiclo.Programado && c.Apertura <= ahora)
                || (c.Estado == EstadoCiclo.Abierto && c.Cierre <= ahora))
            .OrderBy(c => c.Apertura).Select(c => c.Id).ToListAsync(ct);

    public async Task AgregarAsync(CicloPostulacion ciclo, string actor, CancellationToken ct)
    {
        var fila = new CicloRegistro
        {
            Id = ciclo.Id, ProgramaId = ciclo.ProgramaId,
            Elegibilidad = JsonSerializer.Serialize(ciclo.Elegibilidad, Json)
        };
        CopiarDatos(ciclo, fila);
        await db.Ciclos.AddAsync(fila, ct);
        RegistrarEventos(ciclo, actor);
    }

    public async Task ActualizarAsync(CicloPostulacion ciclo, string actor, CancellationToken ct)
    {
        // Find reutiliza la fila rastreada durante la lectura y preserva el xmin original.
        var fila = await db.Ciclos.FindAsync([ciclo.Id], ct)
            ?? throw new InvalidOperationException("El ciclo no está en la unidad de trabajo.");
        CopiarDatos(ciclo, fila);
        RegistrarEventos(ciclo, actor);
    }

    private static void CopiarDatos(CicloPostulacion ciclo, CicloRegistro fila)
    {
        fila.PeriodoAcademicoId = ciclo.PeriodoAcademicoId;
        fila.PeriodoAcademico = ciclo.PeriodoAcademico;
        fila.Apertura = ciclo.Ventana.Apertura;
        fila.Cierre = ciclo.Ventana.Cierre;
        fila.LimiteSubsanacion = ciclo.Ventana.LimiteSubsanacion;
        fila.Cupo = ciclo.Cupo.Valor;
        fila.PromedioMinimo = ciclo.Criterios.PromedioMinimo;
        fila.UmbralIngreso = ciclo.Criterios.UmbralIngreso;
        fila.Estado = ciclo.Estado;
        fila.Documentos = JsonSerializer.Serialize(ciclo.Documentos, Json);
    }

    private void RegistrarEventos(CicloPostulacion ciclo, string actor)
    {
        foreach (var evento in ciclo.ExtraerEventos())
        {
            var nombre = evento.GetType().Name;
            var datos = JsonSerializer.Serialize(new
            {
                cicloId = ciclo.Id, ciclo.ProgramaId, ciclo.PeriodoAcademicoId,
                ciclo.Ventana.Apertura, ciclo.Ventana.Cierre, ciclo.Ventana.LimiteSubsanacion
            }, Json);
            db.Bitacora.Add(new BitacoraRegistro
            {
                Id = evento.EventoId, Actor = actor, Evento = nombre, Entidad = nameof(CicloPostulacion),
                EntidadId = ciclo.Id, DatosJson = datos, OcurridoEn = evento.OcurridoEn
            });

            if (evento is CicloDePostulacionCerrado)
            {
                db.Outbox.Add(new OutboxRegistro
                {
                    EventoId = evento.EventoId, Nombre = "CierreDeCicloRegistrado", Actor = actor,
                    ProgramaId = ciclo.ProgramaId, OcurridoEn = evento.OcurridoEn, DatosJson = datos
                });
            }
        }
    }
}

internal sealed class LectorDeCiclos(IRepositorioDeCiclos ciclos, IReloj reloj) : ICiclosLectura
{
    public async Task<CicloResumenDto?> ObtenerCicloAsync(Guid cicloId, CancellationToken cancellationToken = default)
    {
        var ciclo = await ciclos.ObtenerPorIdAsync(cicloId, cancellationToken);
        return ciclo is null
            ? null
            : new CicloResumenDto(ciclo.Id, ciclo.ProgramaId, ciclo.PeriodoAcademico,
                ciclo.PeriodoAcademicoId, ciclo.AdmiteEnvio(reloj.AhoraUtc));
    }
}
