using System.Globalization;
using System.Text;
using System.Text.Json;
using Ascenso.Reporteria.Application.Bitacora;
using Ascenso.Reporteria.Domain.Bitacora;
using Ascenso.Reporteria.Domain.Comun;
using Ascenso.Reporteria.Infrastructure.Persistencia;
using Microsoft.EntityFrameworkCore;

namespace Ascenso.Reporteria.Infrastructure.Bitacora;

/// <summary>
/// Búsqueda en la tabla consolidada (HU-71) con sus índices por entidad, persona, actor, acción, programa y fecha. Las
/// fechas son días de la Fundación (Venezuela, UTC-4 todo el año).
/// </summary>
internal sealed class LecturaDeBitacora : ILecturaDeBitacora
{
    private static readonly TimeSpan DesfaseDeLaFundacion = TimeSpan.FromHours(-4);

    private readonly ReporteriaDbContext _db;

    public LecturaDeBitacora(ReporteriaDbContext db) => _db = db;

    public async Task<(IReadOnlyList<RegistroDeBitacora> Registros, int Total)> BuscarAsync(
        FiltrosDeBitacora f, AlcanceDeConsulta alcance, int saltar, int tomar, CancellationToken ct = default)
    {
        var consulta = _db.RegistrosDeBitacora.AsNoTracking();
        if (!alcance.Todos)
        {
            var programas = alcance.Programas.Select(p => (Guid?)p).ToList();
            consulta = consulta.Where(r => programas.Contains(r.ProgramaId));
        }
        if (!string.IsNullOrWhiteSpace(f.EntidadId)) consulta = consulta.Where(r => r.EntidadId == f.EntidadId.Trim());
        if (f.PersonaId is { } persona) consulta = consulta.Where(r => r.PersonaAfectadaId == persona);
        if (f.ActorId is { } actor) consulta = consulta.Where(r => r.ActorUsuarioId == actor);
        if (!string.IsNullOrWhiteSpace(f.Accion)) consulta = consulta.Where(r => r.Accion == f.Accion.Trim());
        if (f.ProgramaId is { } programa) consulta = consulta.Where(r => r.ProgramaId == programa);
        if (f.Desde is { } desde)
        {
            var inicio = new DateTimeOffset(desde.ToDateTime(TimeOnly.MinValue), DesfaseDeLaFundacion).ToUniversalTime();
            consulta = consulta.Where(r => r.OcurridoEn >= inicio);
        }
        if (f.Hasta is { } hasta)
        {
            var fin = new DateTimeOffset(hasta.AddDays(1).ToDateTime(TimeOnly.MinValue), DesfaseDeLaFundacion).ToUniversalTime();
            consulta = consulta.Where(r => r.OcurridoEn < fin);
        }

        var total = await consulta.CountAsync(ct);
        var registros = await consulta.OrderBy(r => r.OcurridoEn).ThenBy(r => r.Secuencia).Skip(saltar).Take(tomar).ToListAsync(ct);
        return (registros, total);
    }

    public Task<RegistroDeBitacora?> ObtenerAsync(Guid id, CancellationToken ct = default) =>
        _db.RegistrosDeBitacora.AsNoTracking().SingleOrDefaultAsync(r => r.Id == id, ct);
}

/// <summary>
/// Lectura del contrato D8 (HU-61): registros de bitácora de una beca por entidad o por la propiedad JSON
/// <c>becaId</c>. El filtro SQL es amplio y la validación exacta en memoria evita falsos positivos de ILike.
/// </summary>
internal sealed class LecturaDeLineaDeTiempoDeBeca : ILecturaDeLineaDeTiempoDeBeca
{
    private readonly ReporteriaDbContext _db;

    public LecturaDeLineaDeTiempoDeBeca(ReporteriaDbContext db) => _db = db;

    public async Task<IReadOnlyList<RegistroDeBitacora>> DeBecaAsync(Guid becaId, CancellationToken ct = default)
    {
        var becaIdTexto = becaId.ToString();
        var candidatos = await _db.RegistrosDeBitacora.AsNoTracking()
            .Where(r => r.EntidadId == becaIdTexto || EF.Functions.ILike(r.Datos, $"%{becaIdTexto}%"))
            .OrderBy(r => r.OcurridoEn).ThenBy(r => r.Secuencia)
            .ToListAsync(ct);
        return candidatos
            .Where(r => CoincideConBeca(r, becaId, becaIdTexto))
            .OrderBy(r => r.OcurridoEn).ThenBy(r => r.Secuencia)
            .ToList();
    }

    private static bool CoincideConBeca(RegistroDeBitacora registro, Guid becaId, string becaIdTexto)
    {
        if (string.Equals(registro.EntidadId, becaIdTexto, StringComparison.OrdinalIgnoreCase))
            return true;
        try
        {
            using var documento = JsonDocument.Parse(registro.Datos);
            if (documento.RootElement.ValueKind != JsonValueKind.Object) return false;
            foreach (var propiedad in documento.RootElement.EnumerateObject())
                if (string.Equals(propiedad.Name, "becaId", StringComparison.OrdinalIgnoreCase))
                    return Identificador(propiedad.Value) == becaId;
            return false;
        }
        catch (JsonException)
        {
            return false;
        }
    }

    private static Guid? Identificador(JsonElement valor)
    {
        if (valor.ValueKind == JsonValueKind.Object)
        {
            if (valor.TryGetProperty("valor", out var porValor)) valor = porValor;
            else if (valor.TryGetProperty("value", out var porValue)) valor = porValue;
            else return null;
        }
        return valor.ValueKind == JsonValueKind.String && valor.TryGetGuid(out var id) && id != Guid.Empty ? id : null;
    }
}

/// <summary>CSV y PDF de texto sin dependencias.</summary>
internal sealed class ExportadorDeBitacora : IExportadorDeBitacora
{
    private static readonly string[] Columnas =
    {
        "Fecha y hora", "Actor", "Rol", "Acción", "Entidad", "Id de la entidad", "Programa", "Persona", "Estado anterior",
        "Estado nuevo", "Justificación", "Origen", "Secuencia"
    };

    public byte[] Csv(IReadOnlyList<RegistroDeBitacora> registros) => ArchivoCsv.Crear(Columnas, registros.Select(Valores));

    public byte[] Pdf(IReadOnlyList<RegistroDeBitacora> registros, string titulo)
    {
        var lineas = new List<string> { titulo, $"Generado: {DateTimeOffset.UtcNow.ToOffset(TimeSpan.FromHours(-4)):dd/MM/yyyy HH:mm} · {registros.Count} registro(s)", "" };
        foreach (var r in registros)
        {
            lineas.Add($"{Fecha(r.OcurridoEn)}  {r.Accion}  {r.EntidadTipo} {r.EntidadId}");
            lineas.Add($"    Actor: {r.ActorNombre ?? r.ActorUsuarioId?.ToString() ?? r.ActorTipo.ToString()} ({r.ActorRol})" +
                       (r.EstadoAnterior is null && r.EstadoNuevo is null ? "" : $"  Estado: {r.EstadoAnterior ?? "-"} -> {r.EstadoNuevo ?? "-"}"));
            if (!string.IsNullOrWhiteSpace(r.Justificacion))
                lineas.Add($"    Justificación: {r.Justificacion}");
        }
        return PdfDeTexto.Crear(lineas);
    }

    private static IEnumerable<string?> Valores(RegistroDeBitacora r) => new[]
    {
        Fecha(r.OcurridoEn), r.ActorNombre ?? r.ActorUsuarioId?.ToString() ?? r.ActorTipo.ToString(), r.ActorRol, r.Accion,
        r.EntidadTipo, r.EntidadId, r.ProgramaId?.ToString(), r.PersonaAfectadaId?.ToString(), r.EstadoAnterior, r.EstadoNuevo,
        r.Justificacion, r.Origen, r.Secuencia.ToString(CultureInfo.InvariantCulture)
    };

    private static string Fecha(DateTimeOffset fecha) =>
        fecha.ToOffset(TimeSpan.FromHours(-4)).ToString("yyyy-MM-dd HH:mm:ss", CultureInfo.InvariantCulture);

}

/// <summary>CSV en UTF-8 con BOM y ";" para que Excel en español lo abra bien.</summary>
internal static class ArchivoCsv
{
    public static byte[] Crear(IEnumerable<string> columnas, IEnumerable<IEnumerable<string?>> filas)
    {
        var texto = new StringBuilder();
        texto.Append(string.Join(';', columnas.Select(Celda))).Append("\r\n");
        foreach (var fila in filas)
            texto.Append(string.Join(';', fila.Select(Celda))).Append("\r\n");
        return Encoding.UTF8.GetPreamble().Concat(Encoding.UTF8.GetBytes(texto.ToString())).ToArray();
    }

    /// <summary>Entre comillas si hace falta; una celda que empieza con = + - @ se antepone con ' (inyección de fórmulas).</summary>
    public static string Celda(string? valor)
    {
        var v = valor ?? string.Empty;
        if (v.Length > 0 && "=+-@".Contains(v[0])) v = "'" + v;
        return v.IndexOfAny(new[] { ';', '"', '\n', '\r' }) >= 0 ? $"\"{v.Replace("\"", "\"\"")}\"" : v;
    }
}

/// <summary>PDF mínimo de texto (A4 apaisado, Helvetica 8, WinAnsi): suficiente para entregar la bitácora sin librerías.</summary>
internal static class PdfDeTexto
{
    private const int LineasPorPagina = 58;
    private const int CaracteresPorLinea = 170;
    private static readonly Encoding Latin1 = Encoding.Latin1;

    public static byte[] Crear(IReadOnlyList<string> lineas)
    {
        var partidas = lineas.SelectMany(Partir).ToList();
        var paginas = partidas.Chunk(LineasPorPagina).ToList();
        if (paginas.Count == 0) paginas.Add(Array.Empty<string>());

        var objetos = new List<string>();
        // 1 catálogo, 2 páginas, 3 fuente; luego por página: página y contenido.
        var hijos = string.Join(' ', Enumerable.Range(0, paginas.Count).Select(i => $"{4 + i * 2} 0 R"));
        objetos.Add("<< /Type /Catalog /Pages 2 0 R >>");
        objetos.Add($"<< /Type /Pages /Kids [{hijos}] /Count {paginas.Count} >>");
        objetos.Add("<< /Type /Font /Subtype /Type1 /BaseFont /Helvetica /Encoding /WinAnsiEncoding >>");
        foreach (var pagina in paginas)
        {
            var contenido = new StringBuilder("BT /F1 8 Tf 30 565 Td 9.5 TL\n");
            foreach (var linea in pagina)
                contenido.Append('(').Append(Escapar(linea)).Append(") Tj T*\n");
            contenido.Append("ET");
            var numeroDeContenido = 4 + objetos.Count - 3 + 1;
            objetos.Add($"<< /Type /Page /Parent 2 0 R /MediaBox [0 0 842 595] /Resources << /Font << /F1 3 0 R >> >> /Contents {numeroDeContenido} 0 R >>");
            var flujo = contenido.ToString();
            objetos.Add($"<< /Length {Latin1.GetByteCount(flujo)} >>\nstream\n{flujo}\nendstream");
        }

        using var salida = new MemoryStream();
        void Escribir(string texto) { var b = Latin1.GetBytes(texto); salida.Write(b, 0, b.Length); }
        Escribir("%PDF-1.4\n");
        var posiciones = new List<long>();
        for (var i = 0; i < objetos.Count; i++)
        {
            posiciones.Add(salida.Position);
            Escribir($"{i + 1} 0 obj\n{objetos[i]}\nendobj\n");
        }
        var xref = salida.Position;
        Escribir($"xref\n0 {objetos.Count + 1}\n0000000000 65535 f \n");
        foreach (var p in posiciones) Escribir($"{p:D10} 00000 n \n");
        Escribir($"trailer\n<< /Size {objetos.Count + 1} /Root 1 0 R >>\nstartxref\n{xref}\n%%EOF\n");
        return salida.ToArray();
    }

    private static IEnumerable<string> Partir(string linea)
    {
        if (linea.Length <= CaracteresPorLinea) { yield return linea; yield break; }
        for (var i = 0; i < linea.Length; i += CaracteresPorLinea)
            yield return (i == 0 ? "" : "    ") + linea.Substring(i, Math.Min(CaracteresPorLinea, linea.Length - i));
    }

    /// <summary>Solo caracteres que WinAnsi puede mostrar; los demás como "?". Escapa ( ) y \.</summary>
    private static string Escapar(string texto)
    {
        var limpio = new StringBuilder(texto.Length);
        foreach (var c in texto)
            limpio.Append(c is >= ' ' and <= 'ÿ' ? c : '?');
        return limpio.ToString().Replace("\\", "\\\\").Replace("(", "\\(").Replace(")", "\\)");
    }
}
