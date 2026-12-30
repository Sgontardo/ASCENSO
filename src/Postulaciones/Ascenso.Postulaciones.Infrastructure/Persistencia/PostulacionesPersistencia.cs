using System.Text.Json;
using Ascenso.Postulaciones.Application.Abstracciones;
using Ascenso.Postulaciones.Application.Postulaciones;
using Ascenso.Postulaciones.Domain.Ciclos;
using Ascenso.Postulaciones.Domain.Comun;
using Ascenso.Postulaciones.Domain.Postulaciones;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Storage;

namespace Ascenso.Postulaciones.Infrastructure.Persistencia;

public sealed class PostulacionRegistro
{
    public Guid Id { get; set; }
    public Guid PostulanteId { get; set; }
    public Guid CicloId { get; set; }
    public Guid ProgramaId { get; set; }
    public Guid? BecaAcumuladaId { get; set; }
    public DateTimeOffset? FechaLimitePropia { get; set; }
    public string? MotivoNoElegible { get; set; }
    public EstadoPostulacion Estado { get; set; }
    public string? Numero { get; set; }
    public DateTimeOffset? RecibidaEn { get; set; }
    public DateTimeOffset? CreadaEn { get; set; }
    public Guid? OfertaId { get; set; }
    public uint Version { get; set; }
    public List<DocumentoDePostulacionRegistro> Documentos { get; set; } = [];
}

public sealed class DocumentoDePostulacionRegistro
{
    public Guid Id { get; set; }
    public Guid PostulacionId { get; set; }
    public string Tipo { get; set; } = "";
    public bool Obligatorio { get; set; }
    public List<VersionDeDocumentoRegistro> Versiones { get; set; } = [];
}

public sealed class VersionDeDocumentoRegistro
{
    public Guid Id { get; set; }
    public Guid DocumentoId { get; set; }
    public int Numero { get; set; }
    public string ReferenciaArchivo { get; set; } = "";
    public DateTimeOffset CargadaEn { get; set; }
    public bool Vigente { get; set; }
    public string NombreOriginal { get; set; } = "";
    public string TipoMime { get; set; } = "application/octet-stream";
    public long Tamano { get; set; }
    public string Sha256 { get; set; } = "";
    public EstadoDocumento Estado { get; set; } = EstadoDocumento.Cargado;
    public Guid? RevisorId { get; set; }
    public DateTimeOffset? RevisadaEn { get; set; }
    public string? MotivoRechazo { get; set; }
}

public sealed class CopiaPerfilRegistro
{
    public Guid PostulacionId { get; set; }
    public string CopiaCifrada { get; set; } = "";
}

public sealed class CambioDeEstadoRegistro
{
    public Guid Id { get; set; }
    public Guid PostulacionId { get; set; }
    public EstadoPostulacion Anterior { get; set; }
    public EstadoPostulacion Nuevo { get; set; }
    public DateTimeOffset Fecha { get; set; }
    public string Actor { get; set; } = "";
}

internal sealed class PostulacionesPersistencia(PostulacionesDbContext db, ICifradorDeDatos cifrador,
    IUnidadDeTrabajo unidad, IReloj reloj) : IPostulacionesPersistencia
{
    internal const string IndiceVigente = "ux_postulaciones_vigente";
    private static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web);

    public Task<Guid?> BuscarVigenteAsync(Guid postulanteId, Guid cicloId, CancellationToken ct) =>
        BuscarVigenteAsync(db, postulanteId, cicloId, ct);

    internal static Task<Guid?> BuscarVigenteAsync(PostulacionesDbContext db, Guid postulanteId, Guid cicloId, CancellationToken ct) =>
        db.Postulaciones.AsNoTracking().Where(p => p.PostulanteId == postulanteId && p.CicloId == cicloId
            && p.Estado != EstadoPostulacion.Retirada && p.Estado != EstadoPostulacion.SinEfecto)
            .Select(p => (Guid?)p.Id).FirstOrDefaultAsync(ct);

    public async Task<Postulacion?> ObtenerAsync(Guid id, Guid postulanteId, CancellationToken ct)
    {
        var fila = await db.Postulaciones.AsNoTracking().Include(p => p.Documentos).ThenInclude(d => d.Versiones.Where(v => v.Vigente))
            .SingleOrDefaultAsync(p => p.Id == id && p.PostulanteId == postulanteId, ct);
        return fila is null ? null : Restaurar(fila);
    }

    public async Task<Result> AgregarAsync(Postulacion p, CicloPostulacion ciclo, string actor, CancellationToken ct)
    {
        await using var transaccion = await db.Database.BeginTransactionAsync(ct);
        // Un inicio que ya validó el expediente no puede insertarse después del cierre del ciclo.
        var ids = await db.Database.SqlQuery<Guid>($"""
            SELECT id AS "Value" FROM postulaciones.ciclos WHERE id = {ciclo.Id} FOR SHARE
            """).ToListAsync(ct);
        if (ids.Count == 0)
            return Result.Fallo(Error.NoEncontrado("Ciclo.NoEncontrado", "No se encontró el ciclo de postulación."));
        var fechas = await db.Ciclos.AsNoTracking().Where(c => c.Id == ciclo.Id)
            .Select(c => new { c.Estado, c.Apertura, c.Cierre }).SingleAsync(ct);
        var ahora = reloj.AhoraUtc;
        var ventana = Postulacion.ValidarVentana(fechas.Estado, fechas.Apertura, fechas.Cierre, ahora);
        if (ventana.EsFallido) return ventana;

        await db.Postulaciones.AddAsync(new PostulacionRegistro
        {
            Id = p.Id, PostulanteId = p.PostulanteId, CicloId = p.CicloId, ProgramaId = p.ProgramaId,
            BecaAcumuladaId = p.BecaAcumuladaId, Estado = p.Estado, CreadaEn = ahora,
            Documentos = p.Documentos.Select(d => new DocumentoDePostulacionRegistro
            {
                Id = d.Id, Tipo = d.Tipo, Obligatorio = d.Obligatorio
            }).ToList()
        }, ct);
        AgregarEvento(p, "PostulacionIniciada", actor, ahora, new
        {
            postulacionId = p.Id, p.CicloId, p.ProgramaId, personaId = p.PostulanteId, cierre = ciclo.Ventana.Cierre
        });
        await unidad.GuardarCambiosAsync(ct);
        await transaccion.CommitAsync(ct);
        return Result.Exito();
    }

    public async Task<Result<T>> ConBloqueoAsync<T>(Guid id, string cuentaId,
        Func<Postulacion?, Task<Result<T>>> ejecutar, CancellationToken ct)
    {
        await using var transaccion = await db.Database.BeginTransactionAsync(ct);
        var bloqueada = await BloquearFilaAsync(db, id, cuentaId, ct);
        var fila = !bloqueada ? null : await db.Postulaciones.Include(p => p.Documentos)
            .ThenInclude(d => d.Versiones.Where(v => v.Vigente)).SingleAsync(p => p.Id == id, ct);

        var resultado = await ejecutar(fila is null ? null : Restaurar(fila));
        if (resultado.EsExitoso)
        {
            await db.SaveChangesAsync(ct);
            await transaccion.CommitAsync(ct);
        }
        return resultado;
    }

    internal static async Task<bool> BloquearFilaAsync(PostulacionesDbContext db, Guid id, string? cuentaId, CancellationToken ct)
    {
        var ids = await db.Database.SqlQuery<Guid>($"""
            SELECT p.id AS "Value" FROM postulaciones.postulaciones p
            JOIN postulaciones.postulantes perfil ON perfil.id = p.postulante_id
            WHERE p.id = {id} AND (CAST({cuentaId} AS text) IS NULL OR perfil.cuenta_id = {cuentaId})
            FOR UPDATE OF p
            """).ToListAsync(ct);
        return ids.Count != 0;
    }

    public async Task<int?> SiguienteNumeroAsync(int anio, CancellationToken ct)
    {
        await using var comando = db.Database.GetDbConnection().CreateCommand();
        comando.Transaction = db.Database.CurrentTransaction!.GetDbTransaction();
        // Las postulaciones importadas pueden tener número sin haber actualizado el contador anual.
        // El UPSERT conserva la asignación atómica incluso cuando llegan envíos concurrentes.
        comando.CommandText = """
            INSERT INTO postulaciones.numeros_de_postulacion (anio, ultimo)
            SELECT @anio, siguiente
            FROM (
                SELECT COALESCE(MAX(RIGHT(numero, 6)::integer), 0) + 1 AS siguiente
                FROM postulaciones.postulaciones
                WHERE numero ~ ('^POS-' || CAST(@anio AS text) || '-[0-9]{6}$')
            ) existentes
            WHERE siguiente <= 999999
            ON CONFLICT (anio) DO UPDATE
            SET ultimo = GREATEST(numeros_de_postulacion.ultimo + 1, EXCLUDED.ultimo)
            WHERE numeros_de_postulacion.ultimo < 999999
            RETURNING ultimo
            """;
        var parametro = comando.CreateParameter();
        parametro.ParameterName = "anio";
        parametro.Value = anio;
        comando.Parameters.Add(parametro);
        return await comando.ExecuteScalarAsync(ct) as int?;
    }

    public async Task RegistrarRecepcionAsync(Postulacion p, CicloPostulacion ciclo, CancellationToken ct)
    {
        var fila = (await db.Postulaciones.FindAsync([p.Id], ct))!;
        fila.Estado = p.Estado;
        fila.Numero = p.Numero;
        fila.RecibidaEn = p.RecibidaEn;
        var copia = p.Copia!;
        var cambio = p.UltimoCambio!;
        db.CopiasDePerfil.Add(new CopiaPerfilRegistro
        {
            PostulacionId = p.Id, CopiaCifrada = cifrador.Cifrar(JsonSerializer.Serialize(copia, Json))
        });
        AgregarCambioDeEstado(db, p.Id, cambio);
        var datos = new
        {
            postulacionId = p.Id, p.Numero, p.CicloId, p.ProgramaId, personaId = p.PostulanteId,
            nombrePrograma = ciclo.Elegibilidad.NombrePrograma, p.RecibidaEn,
            documentosEnviados = p.Documentos.Where(d => d.Cargado).Select(d => d.Tipo).ToArray(),
            proximoPaso = "Verificación documental después del cierre del ciclo.", copia.UniversidadId, copia.CarreraId
        };
        var eventoId = AgregarEvento(p, "PostulacionRecibida", cambio.Actor, cambio.Fecha, datos);
        db.Bitacora.Add(new BitacoraRegistro
        {
            Id = eventoId, Actor = cambio.Actor, Evento = "PostulacionRecibida",
            Entidad = nameof(Postulacion), EntidadId = p.Id, DatosJson = JsonSerializer.Serialize(datos, Json),
            OcurridoEn = cambio.Fecha
        });
    }

    public async Task RegistrarRetiroAsync(Postulacion p, PostulacionRetirada evento, CancellationToken ct)
    {
        var fila = (await db.Postulaciones.FindAsync([p.Id], ct))!;
        var cambio = p.UltimoCambio!;
        fila.Estado = cambio.Nuevo;
        AgregarCambioDeEstado(db, p.Id, cambio);
        var referencias = await (from perfil in db.Postulantes
                                 from ciclo in db.Ciclos
                                 where perfil.Id == p.PostulanteId && ciclo.Id == p.CicloId
                                 select new { perfil.TipoIdentificacion, perfil.NumeroIdentificacion, ciclo.PeriodoAcademicoId })
            .SingleAsync(ct);
        var datos = new
        {
            postulacionId = p.Id, p.PostulanteId, personaId = p.PostulanteId, p.CicloId, p.ProgramaId, p.Numero,
            referencias.PeriodoAcademicoId, identificacion = $"{referencias.TipoIdentificacion}-{referencias.NumeroIdentificacion}",
            estadoPrevio = evento.EstadoPrevio.ToString(), estado = p.Estado.ToString(), evento.Motivo, evento.AvisarCoordinador,
            p.RecibidaEn, fecha = cambio.Fecha
        };
        var id = AgregarEvento(p, nameof(PostulacionRetirada), cambio.Actor, cambio.Fecha, datos);
        db.Bitacora.Add(new()
        {
            Id = id, Entidad = nameof(Postulacion), EntidadId = p.Id, Actor = cambio.Actor,
            Evento = nameof(PostulacionRetirada), OcurridoEn = cambio.Fecha,
            DatosJson = JsonSerializer.Serialize(new { datos.postulacionId, datos.PostulanteId, datos.CicloId, datos.ProgramaId,
                datos.estadoPrevio, datos.estado, datos.Motivo, datos.AvisarCoordinador }, Json)
        });
    }

    internal static void AgregarCambioDeEstado(PostulacionesDbContext db, Guid postulacionId, CambioDeEstado cambio) =>
        db.CambiosDePostulacion.Add(new CambioDeEstadoRegistro
        {
            Id = Guid.NewGuid(), PostulacionId = postulacionId, Anterior = cambio.Anterior, Nuevo = cambio.Nuevo,
            Actor = cambio.Actor, Fecha = cambio.Fecha
        });

    private Guid AgregarEvento(Postulacion p, string nombre, string actor, DateTimeOffset fecha, object datos)
    {
        var id = Guid.NewGuid();
        db.Outbox.Add(new OutboxRegistro
        {
            EventoId = id, Nombre = nombre, Actor = actor, OcurridoEn = fecha,
            ProgramaId = p.ProgramaId, PersonaId = p.PostulanteId, DatosJson = JsonSerializer.Serialize(datos, Json)
        });
        return id;
    }

    internal static Postulacion Restaurar(PostulacionRegistro fila) => Postulacion.Restaurar(
        fila.Id, fila.PostulanteId, fila.CicloId, fila.ProgramaId, fila.BecaAcumuladaId, fila.Estado, fila.Numero, fila.RecibidaEn,
        fila.Documentos.OrderBy(d => d.Tipo, StringComparer.Ordinal).Select(d => new DocumentoPostulacion(
            d.Id, d.Tipo, d.Obligatorio, d.Versiones.Any(v => v.Vigente))).ToArray(),
        fila.MotivoNoElegible is null ? null : JsonSerializer.Deserialize<MotivoNoElegible>(fila.MotivoNoElegible, Json),
        fila.FechaLimitePropia, fila.OfertaId);
}
