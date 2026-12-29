using System.Net.Http.Json;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using Ascenso.GestionDeBecas.Application.LineaDeTiempo;
using Ascenso.GestionDeBecas.Application.Pausas;
using Ascenso.GestionDeBecas.Application.Seguimiento;
using Ascenso.GestionDeBecas.Domain.CicloDeVida.Becas;
using Ascenso.GestionDeBecas.Domain.Comun;
using Ascenso.GestionDeBecas.Infrastructure.Otorgamiento;
using Microsoft.EntityFrameworkCore;

namespace Ascenso.GestionDeBecas.Infrastructure.Persistencia;

internal sealed class FuenteLocalDeLineaDeTiempo(GestionDeBecasDbContext db, ILectorDeJustificante almacen,
    ConsultasDeOtorgamiento consultas, EmisionDeEnsayo otorgamiento) : IFuenteDeLineaDeTiempo
{
    public Task<FichaBeca[]> Becas(Guid? persona, Guid? id, CancellationToken ct) =>
        db.Becas.AsNoTracking().Where(b => (!persona.HasValue || b.PersonaId == persona) &&
            (!id.HasValue || b.Id == id)).OrderByDescending(b => b.PeriodoActual).ThenBy(b => b.Id)
            .Select(b => new FichaBeca(b.Id,b.PersonaId,b.ProgramaId,b.OfertaId,b.Estado,b.PeriodoActual,
                b.CompromisoExigido,b.CompromisoAprobado)).ToArrayAsync(ct);

    private sealed record Version(Guid CompromisoId, int Numero, string ArchivoRuta, string ArchivoTipo);
    private async Task<(OfertaDelTitular? Carta, Guid? Compromiso, List<Version> Versiones)> Otorgamiento(
        FichaBeca beca, CancellationToken ct)
    {
        // Las instalaciones de primera etapa aún no tienen las tablas de Otorgamiento.
        var existe = await db.Database.SqlQueryRaw<bool>("""
            SELECT to_regclass('ofertas_de_beca') IS NOT NULL AND
                to_regclass('compromisos_del_becario') IS NOT NULL AND
                to_regclass('versiones_del_compromiso') IS NOT NULL AS "Value"
            """).SingleAsync(ct);
        if (!existe) return (null, null, []);
        var oferta = await consultas.OfertaAsync(beca.OfertaId, beca.PersonaId, ct);
        if (oferta?.BecaId != beca.Id || oferta.ProgramaId != beca.ProgramaId) return (null, null, []);
        var compromiso = await db.Database.SqlQuery<Guid?>($"""
            SELECT id AS "Value" FROM compromisos_del_becario
            WHERE beca_id = {beca.Id} AND oferta_id = {beca.OfertaId} AND programa_id = {beca.ProgramaId}
            """).SingleOrDefaultAsync(ct);
        if (compromiso == null) return (oferta, null, []);
        var versiones = await db.Database.SqlQuery<Version>($"""
            SELECT compromiso_id, numero, archivo_ruta, archivo_tipo FROM versiones_del_compromiso
            WHERE compromiso_id = {compromiso.Value}
            """).ToListAsync(ct);
        return (oferta, compromiso, versiones);
    }

    private static string? Texto(JsonElement datos, string nombre) =>
        datos.ValueKind == JsonValueKind.Object && datos.TryGetProperty(nombre, out var v) &&
            v.ValueKind == JsonValueKind.String ? v.GetString() : null;
    private static Guid? Identificador(JsonElement datos, string nombre) =>
        Guid.TryParse(Texto(datos,nombre),out var id) ? id : null;
    private static int? Numero(JsonElement datos, string nombre) =>
        datos.ValueKind == JsonValueKind.Object && datos.TryGetProperty(nombre,out var v) &&
            v.ValueKind == JsonValueKind.Number && v.TryGetInt32(out var n) ? n : null;

    private static Referencia Documento(Guid evento, string clase, string ruta, string? mime = null)
    {
        var hash = SHA256.HashData(Encoding.UTF8.GetBytes($"{evento:N}/{clase}/{ruta}"));
        return new(new Guid(hash.AsSpan(0,16)), clase, ruta, mime);
    }

    public async Task<Hecho[]> Hitos(FichaBeca b, CancellationToken ct)
    {
        var seguimientos = await db.Set<SeguimientoFila>().AsNoTracking().Where(s => s.BecaId == b.Id)
            .ToDictionaryAsync(s => s.Id, ct);
        var ids = seguimientos.Keys.ToArray();
        var reportes = await db.Set<ReporteFila>().AsNoTracking().Where(r => ids.Contains(r.SeguimientoId))
            .ToDictionaryAsync(r => r.Id, ct);
        var pausas = await db.Set<SolicitudDePausa>().AsNoTracking().Where(p => p.BecaId == b.Id)
            .Select(p => new {p.Id,p.PeriodoAcademicoId,p.Justificante}).ToDictionaryAsync(p => p.Id, ct);
        var renovaciones = await db.Renovaciones.AsNoTracking().Where(r => r.BecaId == b.Id)
            .Select(r => new { r.Id,r.PeriodoAcademicoId,r.Periodo }).ToDictionaryAsync(r => r.Id, ct);
        var periodos = seguimientos.Values.ToDictionary(s => s.PeriodoAcademicoId, s => s.Periodo);
        foreach (var r in renovaciones.Values) periodos.TryAdd(r.PeriodoAcademicoId, r.Periodo);
        var (oferta, compromiso, versiones) = await Otorgamiento(b, ct);
        var agregados = ids.Append(b.Id).ToList();
        if (b.OfertaId != Guid.Empty && oferta != null) agregados.Add(b.OfertaId);
        if (compromiso.HasValue) agregados.Add(compromiso.Value);
        var filas = await db.Bitacora.AsNoTracking().Where(f => agregados.Contains(f.AgregadoId))
            .OrderBy(f => f.OcurridoEn).ThenBy(f => f.EventoId).ToListAsync(ct);
        var resultado = new List<Hecho>();
        foreach (var f in filas)
        {
            using var doc = JsonDocument.Parse(f.Datos);
            var datos = doc.RootElement;
            var tipo = f.TipoDeEvento;
            if (Identificador(datos,"becaId") is Guid otra && otra != b.Id) continue;
            if (f.AgregadoId == b.OfertaId && tipo is not ("OfertaEmitida" or "OfertaAceptada")) continue;
            if (f.AgregadoId == compromiso && tipo is not ("CompromisoCargado" or "CompromisoAprobado" or "CompromisoRechazado")) continue;
            var archivos = new List<Referencia>();
            var periodo = Texto(datos,"periodo") ?? Texto(datos,"periodoVigente");
            if (Identificador(datos,"periodoAcademicoId") is Guid periodoId)
            {
                if (periodo != null) periodos.TryAdd(periodoId, periodo);
                else periodo = periodos.GetValueOrDefault(periodoId);
            }
            if (Identificador(datos,"renovacionId") is Guid ren && renovaciones.TryGetValue(ren, out var renovacion))
                periodo ??= renovacion.Periodo;
            if (seguimientos.TryGetValue(f.AgregadoId, out var s))
            {
                periodo = s.Periodo;
                if (tipo is "ReporteAcademicoRecibido" or "ReporteAcademicoTardio" &&
                    Identificador(datos,"reporteId") is Guid reporte && reportes.TryGetValue(reporte, out var r) &&
                    r.SeguimientoId == s.Id && r.Version == Numero(datos,"version"))
                {
                    using var contenido = JsonDocument.Parse(r.Datos);
                    if (contenido.RootElement.TryGetProperty("Constancias", out var rutas) && rutas.ValueKind == JsonValueKind.Object)
                    {
                        var prefijo = $"becas/{b.Id}/periodos/{s.PeriodoAcademicoId}/";
                        foreach (var item in rutas.EnumerateObject())
                        {
                            var ruta = item.Value.ValueKind == JsonValueKind.String ? item.Value.GetString() : null;
                            if (ruta?.StartsWith(prefijo, StringComparison.Ordinal) == true &&
                                Path.GetFileName(ruta) == ruta[prefijo.Length..] && !archivos.Any(a => a.Ruta == ruta))
                                archivos.Add(Documento(f.EventoId,"constancia",ruta));
                        }
                    }
                }
            }
            if (f.AgregadoId == b.Id && tipo is "PausaSolicitada" or "PausaAprobada" or "PausaRechazada" or
                "PausaNoAplicada" or "SolicitudDePausaRetirada" &&
                Identificador(datos,"solicitudId") is Guid solicitud && pausas.TryGetValue(solicitud, out var p))
            {
                periodo ??= periodos.GetValueOrDefault(p.PeriodoAcademicoId);
                var prefijo = $"becas/{b.Id}/periodos/{p.PeriodoAcademicoId}/pausas/{p.Id}/justificante.";
                if (p.Justificante.StartsWith(prefijo,StringComparison.Ordinal))
                    archivos.Add(Documento(f.EventoId,"justificante",p.Justificante));
            }
            if (tipo == "CompromisoCargado" && f.AgregadoId == compromiso &&
                versiones.SingleOrDefault(v => v.Numero == Numero(datos,"numeroDeVersion")) is { } version &&
                version.ArchivoRuta.StartsWith($"compromisos/gestion/{b.Id}/",StringComparison.Ordinal) &&
                !version.ArchivoRuta.Contains(".."))
                archivos.Add(Documento(f.EventoId,"compromiso",version.ArchivoRuta,version.ArchivoTipo));
            if (tipo == "BecaOtorgada" && oferta != null &&
                (oferta.Carta == $"cartas/{b.ProgramaId}/{b.OfertaId}.pdf" || oferta.Carta == $"cartas/ensayo/{b.ProgramaId}/{b.OfertaId}.pdf"
                 || oferta.Carta == EmisionDeEnsayo.ReferenciaDeGestion(b.ProgramaId, b.OfertaId)))
                archivos.Add(Documento(f.EventoId,"carta",oferta.Carta));
            resultado.Add(new(f.EventoId,b.Id,tipo,f.OcurridoEn,periodo,f.ActorId,f.ActorRol,f.Justificacion,
                Texto(datos,"motivo"),Texto(datos,"accionEsperada"),archivos.ToArray()));
        }
        return resultado.ToArray();
    }

    public async Task<Result<Constancia>> Descargar(FichaBeca b, Referencia d, CancellationToken ct)
    {
        var fallo = new Error("Seguimiento.Dependencia","Documento temporalmente no disponible.");
        try
        {
            if (d.Clase == "carta")
            {
                var oferta = await consultas.OfertaAsync(b.OfertaId,b.PersonaId,ct);
                if (oferta?.BecaId != b.Id || oferta.Carta != d.Ruta) return Error.AccesoDenegado;
                var bytes = await otorgamiento.LeerCartaAsync(oferta,ct);
                if (bytes == null) return fallo;
                return new Constancia("carta","carta.pdf","application/pdf",bytes);
            }
            if (d.Clase == "compromiso")
            {
                using var respuesta = await otorgamiento.EnviarRutaAsync(HttpMethod.Post,
                    "/internos/otorgamiento/compromisos/archivo",new { ruta = d.Ruta },ct);
                if (!respuesta.IsSuccessStatusCode || d.Mime is not ("application/pdf" or "image/jpeg" or "image/png")) return fallo;
                return new Constancia(d.Clase,"compromiso" + Path.GetExtension(d.Ruta),d.Mime,
                    await respuesta.Content.ReadAsByteArrayAsync(ct));
            }
            var archivo = await almacen.Leer(d.Ruta, ct);
            if (archivo.EsFallo) return archivo.Error;
            return archivo.Valor with { Nombre = d.Clase + Path.GetExtension(d.Ruta) };
        }
        catch (Exception ex) when (!ct.IsCancellationRequested && ex is HttpRequestException or
            OperationCanceledException or IOException or InvalidOperationException or JsonException) { return fallo; }
    }
}
