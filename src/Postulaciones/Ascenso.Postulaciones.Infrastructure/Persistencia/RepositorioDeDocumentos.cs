using System.Text.Json;
using Ascenso.Postulaciones.Application.Abstracciones;
using Ascenso.Postulaciones.Application.Documentos;
using Ascenso.Postulaciones.Domain.Ciclos;
using Ascenso.Postulaciones.Domain.Comun;
using Ascenso.Postulaciones.Domain.Postulaciones;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using Npgsql;

namespace Ascenso.Postulaciones.Infrastructure.Persistencia;

public sealed class ArchivoHuerfanoRegistro
{
    public string Ruta { get; set; } = "";
    public DateTimeOffset RegistradoEn { get; set; }
}

internal sealed class RepositorioDeDocumentos(PostulacionesDbContext db, IReloj reloj, ILogger<RepositorioDeDocumentos> log)
    : IRepositorioDeDocumentos
{
    private static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web);

    public async Task<ExpedienteDocumental?> ConsultarAsync(Guid id, string? cuenta, CancellationToken ct)
    {
        var cabecera = await (from p in db.Postulaciones.AsNoTracking()
                              join perfil in db.Postulantes.AsNoTracking() on p.PostulanteId equals perfil.Id
                              join ciclo in db.Ciclos.AsNoTracking() on p.CicloId equals ciclo.Id
                              where p.Id == id && (cuenta == null || perfil.CuentaId == cuenta)
                              select new { p.Id, p.ProgramaId, p.PostulanteId, perfil.CuentaId, p.Estado, ciclo.Apertura, ciclo.Cierre,
                                  EstadoCiclo = ciclo.Estado, ciclo.LimiteSubsanacion, p.FechaLimitePropia }).SingleOrDefaultAsync(ct);
        if (cabecera is null) return null;
        var lista = await db.DocumentosDePostulacion.AsNoTracking().Where(d => d.PostulacionId == id).Include(d => d.Versiones)
            .OrderBy(d => d.Tipo).ToListAsync(ct);
        var ahora = reloj.AhoraUtc;
        return new ExpedienteDocumental(id, cabecera.ProgramaId, cabecera.PostulanteId, cabecera.CuentaId, cabecera.Estado,
            cabecera.EstadoCiclo != EstadoCiclo.Cerrado && cabecera.Apertura <= ahora && ahora < cabecera.Cierre,
            lista.Select(d => new DocumentoAlmacenado(d.Id, d.Tipo, d.Obligatorio,
                d.Versiones.OrderByDescending(v => v.Numero).Select(v =>
                    new VersionAlmacenada(Dto(v), v.ReferenciaArchivo)).ToArray())).ToArray(),
            cabecera.LimiteSubsanacion, cabecera.FechaLimitePropia);
    }

    public async Task ReservarCargaAsync(string ruta, DateTimeOffset ahora, CancellationToken ct)
    {
        db.ArchivosHuerfanos.Add(new ArchivoHuerfanoRegistro { Ruta = ruta, RegistradoEn = ahora });
        await db.SaveChangesAsync(ct);
    }

    public async Task<Result<VersionDocumento>> ConfirmarCargaAsync(RegistroDeCarga carga, CancellationToken ct)
    {
        try
        {
            await using var transaccion = await db.Database.BeginTransactionAsync(ct);
            if (!await PostulacionesPersistencia.BloquearFilaAsync(db, carga.PostulacionId, carga.CuentaId, ct))
                return GestionDeDocumentos.FueraDeAlcance;
            var expediente = await ConsultarAsync(carga.PostulacionId, carga.CuentaId, ct);
            var documento = expediente?.Documentos.FirstOrDefault(d => d.Id == carga.DocumentoId);
            if (expediente is null || documento is null) return GestionDeDocumentos.FueraDeAlcance;
            var anterior = documento.Versiones.FirstOrDefault(v => v.Version.Vigente)?.Version;
            if (carga.Numero != 1 + (documento.Versiones.Count == 0 ? 0 : documento.Versiones.Max(v => v.Version.Numero)))
                return Error.Conflicto("Documento.CargaConcurrente", "Otra carga modificó el documento. Actualiza el estado y reintenta.");

            var ahora = reloj.AhoraUtc;
            var permiso = expediente.ValidarCarga(documento, carga.CoordinadorDeSubsanacion.HasValue, ahora);
            if (permiso.EsFallido) return permiso.Error;
            var limite = ahora.Subtract(GestionDeDocumentos.EsperaDeLimpieza);
            var reservaVigente = await db.ArchivosHuerfanos.Where(a => a.Ruta == carga.Ruta && a.RegistradoEn > limite)
                .ExecuteDeleteAsync(ct);
            if (reservaVigente == 0)
                return Error.ServicioNoDisponible("Documento.CargaVencida", "La carga venció. Selecciona el archivo e intenta de nuevo.");

            if (anterior is not null)
                await db.VersionesDeDocumento.Where(v => v.DocumentoId == documento.Id && v.Vigente)
                    .ExecuteUpdateAsync(s => s.SetProperty(v => v.Vigente, false), ct);

            var nueva = new VersionDeDocumentoRegistro
            {
                Id = Guid.NewGuid(), DocumentoId = documento.Id, Numero = carga.Numero, Vigente = true,
                ReferenciaArchivo = carga.Ruta, CargadaEn = ahora, NombreOriginal = carga.Archivo.NombreOriginal,
                TipoMime = carga.Archivo.TipoMime, Tamano = carga.Archivo.Tamano, Sha256 = carga.Archivo.Sha256
            };
            db.VersionesDeDocumento.Add(nueva);
            AgregarEventos(expediente, documento, carga, anterior?.Numero, ahora);
            await db.SaveChangesAsync(ct);
            await transaccion.CommitAsync(ct);
            return Dto(nueva);
        }
        catch (Exception ex) when (!ct.IsCancellationRequested && ex is (DbUpdateException or NpgsqlException))
        {
            log.LogWarning("No se confirmó una versión documental. Tipo de error {Tipo}.", ex.GetType().Name);
            return Error.ServicioNoDisponible("Documento.RegistroNoDisponible", "No se pudo confirmar la carga. Actualiza el estado e intenta de nuevo.");
        }
    }

    public async Task<IReadOnlyList<string>> RutasHuerfanasAsync(DateTimeOffset limite, CancellationToken ct) =>
        await db.ArchivosHuerfanos.AsNoTracking().Where(a => a.RegistradoEn <= limite
            && !db.VersionesDeDocumento.Any(v => v.ReferenciaArchivo == a.Ruta))
            .OrderBy(a => a.RegistradoEn).Select(a => a.Ruta).ToListAsync(ct);

    public Task QuitarHuerfanoAsync(string ruta, CancellationToken ct) =>
        db.ArchivosHuerfanos.Where(a => a.Ruta == ruta).ExecuteDeleteAsync(ct);

    private void AgregarEventos(ExpedienteDocumental expediente, DocumentoAlmacenado documento, RegistroDeCarga carga,
        int? anterior, DateTimeOffset ahora)
    {
        var id = Guid.NewGuid();
        var nombre = anterior is null ? "DocumentoCargado" : "DocumentoReemplazado";
        var datos = JsonSerializer.Serialize(new
        {
            postulacionId = expediente.Id, documentoId = documento.Id, documento.Tipo,
            versionAnterior = anterior, version = carga.Numero, cargadaEn = ahora,
            eraRechazado = carga.CoordinadorDeSubsanacion.HasValue && anterior.HasValue,
            coordinadorId = carga.CoordinadorDeSubsanacion, programaId = expediente.ProgramaId,
            personaId = expediente.PostulanteId, fechaLimiteSubsanacion = expediente.FechaLimiteVigente
        }, Json);
        db.Bitacora.Add(new BitacoraRegistro { Id = id, Actor = carga.CuentaId, Evento = nombre, Entidad = "Postulacion",
            EntidadId = expediente.Id, DatosJson = datos, OcurridoEn = ahora });
        db.Outbox.Add(new OutboxRegistro { EventoId = id, Actor = carga.CuentaId, Nombre = nombre,
            ProgramaId = expediente.ProgramaId, PersonaId = expediente.PostulanteId, DatosJson = datos, OcurridoEn = ahora });
    }

    internal static VersionDocumento Dto(VersionDeDocumentoRegistro v) =>
        new(v.Numero, v.NombreOriginal, v.TipoMime, v.Tamano, v.CargadaEn, v.Estado, v.Vigente,
            v.RevisorId, v.RevisadaEn, v.MotivoRechazo);
}
