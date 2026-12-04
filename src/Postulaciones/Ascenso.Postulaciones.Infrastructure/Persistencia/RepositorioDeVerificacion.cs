using System.Text.Json;
using Ascenso.Postulaciones.Application.Abstracciones;
using Ascenso.Postulaciones.Application.Documentos;
using Ascenso.Postulaciones.Domain.Ciclos;
using Ascenso.Postulaciones.Domain.Comun;
using Ascenso.Postulaciones.Domain.Postulaciones;
using Microsoft.EntityFrameworkCore;

namespace Ascenso.Postulaciones.Infrastructure.Persistencia;

public sealed class ConflictoDeInteresRegistro
{
    public Guid DeclaranteId { get; set; }
    public Guid PersonaId { get; set; }
    public DateTimeOffset Desde { get; set; }
}

internal sealed class VerificacionPersistencia(PostulacionesDbContext db, IReloj reloj, ICifradorDeDatos cifrador)
    : IRepositorioDeVerificacion, IConflictosDeInteres
{
    private static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web);

    public async Task<IReadOnlyList<CicloDeVerificacion>> CiclosAsync(CancellationToken ct) =>
        await db.Ciclos.AsNoTracking().Where(c => db.Postulaciones.Any(p =>
            p.CicloId == c.Id && (p.Estado == EstadoPostulacion.EnVerificacion || p.Estado == EstadoPostulacion.NoElegible)))
            .OrderByDescending(c => c.Cierre)
            .Select(c => new CicloDeVerificacion(c.Id, c.ProgramaId, c.PeriodoAcademico, c.Cierre)).ToListAsync(ct);

    public Task<Guid?> ProgramaDeCicloAsync(Guid id, CancellationToken ct) =>
        db.Ciclos.Where(c => c.Id == id).Select(c => (Guid?)c.ProgramaId).SingleOrDefaultAsync(ct);

    public Task<Guid?> ProgramaDePostulacionAsync(Guid id, CancellationToken ct) =>
        db.Postulaciones.Where(p => p.Id == id).Select(p => (Guid?)p.ProgramaId).SingleOrDefaultAsync(ct);

    public async Task<IReadOnlyList<FilaDeVerificacion>> BandejaAsync(Guid ciclo, Guid coordinador, CancellationToken ct) =>
        await (from p in db.Postulaciones.AsNoTracking()
               join perfil in db.Postulantes on p.PostulanteId equals perfil.Id
               where p.CicloId == ciclo && (p.Estado == EstadoPostulacion.EnVerificacion || p.Estado == EstadoPostulacion.NoElegible)
                   && !db.ConflictosDeInteres.Any(c => c.DeclaranteId == coordinador &&
                       (c.PersonaId == perfil.Id || c.PersonaId.ToString() == perfil.CuentaId.ToLower()))
               orderby p.Numero, p.Id
               select new FilaDeVerificacion(p.Id, p.Numero, perfil.TipoIdentificacion + "-" + perfil.NumeroIdentificacion,
                   p.Documentos.SelectMany(d => d.Versiones).Count(v => v.Vigente && v.Estado == EstadoDocumento.Cargado),
                   p.Documentos.SelectMany(d => d.Versiones).Count(v => v.Vigente && v.Estado == EstadoDocumento.Aprobado),
                   p.Documentos.SelectMany(d => d.Versiones).Count(v => v.Vigente && v.Estado == EstadoDocumento.Rechazado), p.Estado.ToString()))
            .ToListAsync(ct);

    public Task<bool> ExisteAsync(Guid coordinador, Guid postulante, string cuentaPostulante, CancellationToken ct)
    {
        var cuenta = Guid.TryParse(cuentaPostulante, out var id) ? id : postulante;
        return db.ConflictosDeInteres.AnyAsync(c => c.DeclaranteId == coordinador
            && (c.PersonaId == postulante || c.PersonaId == cuenta), ct);
    }

    public async Task RegistrarAsync(Guid evento, Guid declarante, Guid persona, DateTimeOffset desde, CancellationToken ct)
    {
        await using var transaccion = await db.Database.BeginTransactionAsync(ct);
        await BloquearConflictosAsync(db, declarante, ct);
        var ahora = reloj.AhoraUtc;
        var nuevo = await db.Database.ExecuteSqlInterpolatedAsync($"""
            INSERT INTO postulaciones.eventos_procesados (evento_id, procesado_en)
            VALUES ({evento}, {ahora}) ON CONFLICT (evento_id) DO NOTHING
            """, ct);
        if (nuevo != 0)
            await db.Database.ExecuteSqlInterpolatedAsync($"""
                INSERT INTO postulaciones.conflictos_de_interes (declarante_id, persona_id, desde)
                VALUES ({declarante}, {persona}, {desde})
                ON CONFLICT (declarante_id, persona_id) DO NOTHING
                """, ct);
        await transaccion.CommitAsync(ct);
    }

    public Task<Result<DetalleDeVerificacion>> DetalleAsync(Guid id, Guid coordinador, CancellationToken ct) =>
        LeerAsync(id, coordinador, null, ct);

    public async Task<Result<DetalleDeVerificacion>> DecidirAsync(Guid id, Guid coordinador, DecisionDocumental decision, CancellationToken ct)
    {
        await using var transaccion = await db.Database.BeginTransactionAsync(ct);
        await BloquearConflictosAsync(db, coordinador, ct);
        if (!await PostulacionesPersistencia.BloquearFilaAsync(db, id, null, ct))
            return VerificarDocumentos.NoEncontrado;
        var resultado = await LeerAsync(id, coordinador, decision, ct);
        if (resultado.EsExitoso)
        {
            await db.SaveChangesAsync(ct);
            await transaccion.CommitAsync(ct);
        }
        return resultado;
    }

    private async Task<Result<DetalleDeVerificacion>> LeerAsync(Guid id, Guid coordinador, DecisionDocumental? decision, CancellationToken ct)
    {
        var datos = await (from p in db.Postulaciones.AsNoTracking()
                           join perfil in db.Postulantes on p.PostulanteId equals perfil.Id
                           join ciclo in db.Ciclos on p.CicloId equals ciclo.Id
                           where p.Id == id
                           select new { p.PostulanteId, p.ProgramaId, p.CicloId, p.Numero, p.Estado, p.Version, p.MotivoNoElegible, perfil.CuentaId,
                               perfil.TipoIdentificacion, perfil.NumeroIdentificacion,
                               Limite = p.FechaLimitePropia ?? ciclo.LimiteSubsanacion }).SingleOrDefaultAsync(ct);
        if (datos is null) return VerificarDocumentos.NoEncontrado;
        if (await ExisteAsync(coordinador, datos.PostulanteId, datos.CuentaId, ct)) return VerificarDocumentos.Conflicto;
        var ahora = reloj.AhoraUtc;
        var plazo = RevisionDocumental.ValidarPlazo(datos.Estado, datos.Limite, ahora);
        if (datos.Estado is not (EstadoPostulacion.EnVerificacion or EstadoPostulacion.NoElegible) || decision is not null && plazo.EsFallido)
            return plazo.Error;

        var documentos = await db.DocumentosDePostulacion.Where(d => d.PostulacionId == id)
            .Include(d => d.Versiones).OrderBy(d => d.Tipo).ToListAsync(ct);
        var copia = await db.CopiasDePerfil.Where(c => c.PostulacionId == id)
            .Select(c => c.CopiaCifrada).SingleOrDefaultAsync(ct);
        var condicion = copia is null ? null
            : JsonSerializer.Deserialize<CopiaPerfil>(cifrador.Descifrar(copia), Json)?.CondicionAcademica;
        if (decision is not null)
        {
            var documento = documentos.FirstOrDefault(d => d.Tipo == decision.Tipo ||
                Guid.TryParse(decision.Tipo, out var documentoId) && d.Id == documentoId);
            if (documento is null) return VerificarDocumentos.NoEncontrado;
            var version = documento.Versiones.SingleOrDefault(v => v.Vigente);
            var vigente = RevisionDocumental.ValidarVersion(decision.Version, version?.Numero, version?.Estado);
            if (vigente.EsFallido) return vigente.Error;
            if (decision.Aprueba && CicloPostulacion.EsConstanciaAcademica(documento.Tipo) && (!decision.AcreditaCondicion || condicion is null))
                return Error.Validacion("Documento.CondicionNoConfirmada", "Confirma que la constancia acredita la condición académica declarada.");
            string? motivo = null;
            if (!decision.Aprueba)
            {
                var validado = MotivoRechazo.Crear(decision.Motivo);
                if (validado.EsFallido) return validado.Error;
                motivo = validado.Valor.Valor;
            }
            version!.Estado = decision.Aprueba ? EstadoDocumento.Aprobado : EstadoDocumento.Rechazado;
            version.RevisorId = coordinador;
            version.RevisadaEn = ahora;
            version.MotivoRechazo = motivo;
            RegistrarDecision(id, datos.ProgramaId, datos.PostulanteId, documento, version, datos.Limite, coordinador, ahora);
        }
        var noElegible = datos.Estado == EstadoPostulacion.NoElegible;
        var motivoNoElegible = noElegible && datos.MotivoNoElegible is not null
            ? JsonSerializer.Deserialize<MotivoNoElegible>(datos.MotivoNoElegible, Json) : null;
        return new DetalleDeVerificacion(id, datos.Numero, $"{datos.TipoIdentificacion}-{datos.NumeroIdentificacion}",
            condicion, datos.Limite, plazo.EsExitoso, documentos.Where(d => d.Obligatorio)
                .All(d => d.Versiones.Any(v => v.Vigente && v.Estado == EstadoDocumento.Aprobado)),
            documentos.Select(d => new DocumentoDto(d.Id, d.Tipo, d.Obligatorio,
                (d.Versiones.SingleOrDefault(v => v.Vigente)?.Estado ?? EstadoDocumento.SinCargar).ToString(),
                false, d.Versiones.OrderByDescending(v => v.Numero).Select(RepositorioDeDocumentos.Dto).ToArray())).ToArray(),
            datos.Estado.ToString(), datos.Version, datos.CicloId, motivoNoElegible);
    }

    internal static Task BloquearConflictosAsync(PostulacionesDbContext db, Guid coordinador, CancellationToken ct) =>
        db.Database.ExecuteSqlInterpolatedAsync($"""
            SELECT pg_advisory_xact_lock(hashtextextended({$"verificacion:{coordinador:D}"}, 0))
            """, ct);

    private void RegistrarDecision(Guid id, Guid programa, Guid persona, DocumentoDePostulacionRegistro documento,
        VersionDeDocumentoRegistro version, DateTimeOffset limite, Guid coordinador, DateTimeOffset ahora)
    {
        var nombre = version.Estado == EstadoDocumento.Aprobado ? "DocumentoAprobado" : "DocumentoRechazado";
        var evento = Guid.NewGuid();
        var datos = JsonSerializer.Serialize(new
        {
            postulacionId = id, documentoId = documento.Id, documento.Tipo, nombreDocumento = documento.Tipo,
            version = version.Numero, coordinadorId = coordinador, programaId = programa, personaId = persona,
            motivo = version.MotivoRechazo, fechaLimiteSubsanacion = limite, revisadaEn = ahora
        }, Json);
        db.Bitacora.Add(new BitacoraRegistro { Id = evento, Actor = coordinador.ToString(), Evento = nombre,
            Entidad = "Postulacion", EntidadId = id, DatosJson = datos, OcurridoEn = ahora });
        db.Outbox.Add(new OutboxRegistro { EventoId = evento, Actor = coordinador.ToString(), Nombre = nombre,
            ProgramaId = programa, PersonaId = persona, DatosJson = datos, OcurridoEn = ahora });
    }
}
