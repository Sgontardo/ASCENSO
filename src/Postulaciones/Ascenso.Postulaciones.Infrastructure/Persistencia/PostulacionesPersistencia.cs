using System.Text.Json;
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
    public EstadoPostulacion Estado { get; set; }
    public string? Numero { get; set; }
    public DateTimeOffset? RecibidaEn { get; set; }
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

internal sealed class PostulacionesPersistencia(PostulacionesDbContext db, ICifradorDeDatos cifrador) : IPostulacionesPersistencia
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

    public async Task AgregarAsync(Postulacion p, CicloPostulacion ciclo, string actor, DateTimeOffset ahora, CancellationToken ct)
    {
        await db.Postulaciones.AddAsync(new PostulacionRegistro
        {
            Id = p.Id, PostulanteId = p.PostulanteId, CicloId = p.CicloId, ProgramaId = p.ProgramaId,
            BecaAcumuladaId = p.BecaAcumuladaId, Estado = p.Estado,
            Documentos = p.Documentos.Select(d => new DocumentoDePostulacionRegistro
            {
                Id = d.Id, Tipo = d.Tipo, Obligatorio = d.Obligatorio
            }).ToList()
        }, ct);
        AgregarEvento(p, "PostulacionIniciada", actor, ahora, new
        {
            postulacionId = p.Id, p.CicloId, p.ProgramaId, personaId = p.PostulanteId, cierre = ciclo.Ventana.Cierre
        });
    }

    public async Task<Result<PostulacionDto>> ConBloqueoAsync(Guid id, string cuentaId,
        Func<Postulacion?, Task<Result<PostulacionDto>>> ejecutar, CancellationToken ct)
    {
        await using var transaccion = await db.Database.BeginTransactionAsync(ct);
        var ids = await db.Database.SqlQuery<Guid>($"""
            SELECT p.id AS "Value" FROM postulaciones.postulaciones p
            JOIN postulaciones.postulantes perfil ON perfil.id = p.postulante_id
            WHERE p.id = {id} AND perfil.cuenta_id = {cuentaId}
            FOR UPDATE OF p
            """).ToListAsync(ct);
        var fila = ids.Count == 0 ? null : await db.Postulaciones.Include(p => p.Documentos)
            .ThenInclude(d => d.Versiones.Where(v => v.Vigente)).SingleAsync(p => p.Id == id, ct);

        var resultado = await ejecutar(fila is null ? null : Restaurar(fila));
        if (resultado.EsExitoso)
        {
            await db.SaveChangesAsync(ct);
            await transaccion.CommitAsync(ct);
        }
        return resultado;
    }

    public async Task<int?> SiguienteNumeroAsync(int anio, CancellationToken ct)
    {
        await using var comando = db.Database.GetDbConnection().CreateCommand();
        comando.Transaction = db.Database.CurrentTransaction!.GetDbTransaction();
        comando.CommandText = """
            INSERT INTO postulaciones.numeros_de_postulacion (anio, ultimo) VALUES (@anio, 1)
            ON CONFLICT (anio) DO UPDATE SET ultimo = numeros_de_postulacion.ultimo + 1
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
        db.CambiosDePostulacion.Add(new CambioDeEstadoRegistro
        {
            Id = Guid.NewGuid(), PostulacionId = p.Id, Anterior = cambio.Anterior, Nuevo = cambio.Nuevo,
            Actor = cambio.Actor, Fecha = cambio.Fecha
        });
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

    private static Postulacion Restaurar(PostulacionRegistro fila) => Postulacion.Restaurar(
        fila.Id, fila.PostulanteId, fila.CicloId, fila.ProgramaId, fila.BecaAcumuladaId, fila.Estado, fila.Numero, fila.RecibidaEn,
        fila.Documentos.OrderBy(d => d.Tipo, StringComparer.Ordinal).Select(d => new DocumentoPostulacion(
            d.Id, d.Tipo, d.Obligatorio, d.Versiones.Any(v => v.Vigente))).ToArray());
}
