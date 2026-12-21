using System.Globalization;
using System.Text;
using Ascenso.Evaluacion.Application.Abstracciones;

namespace Ascenso.Evaluacion.Application.Auditoria;

/// <summary>
/// Genera documentos de auditoría en PDF 1.4 puro (Helvetica, WinAnsi/Latin-1), sin paquetes NuGet externos.
/// El contenido es determinista y omite identificación y datos socioeconómicos (RD-25).
/// </summary>
public sealed class GeneradorPdfAuditoria
{
    private const int LineasPorPagina = 52;
    private static readonly Encoding Latin1 = Encoding.Latin1;

    public byte[] GenerarActa(ActaDelComite acta)
    {
        ArgumentNullException.ThrowIfNull(acta);
        var lineas = new List<string>
        {
            "ACTA DEL COMITE - RANKING EMITIDO",
            "",
            $"Ciclo: {acta.CicloId:D}",
            $"Programa: {acta.ProgramaId:D}",
            $"Consolidado en: {Fecha(acta.ConsolidadoEn)}",
            $"Emitido en: {(acta.EmitidoEn is { } emitido ? Fecha(emitido) : "No emitido")}",
            "",
            "Condiciones de otorgamiento:",
            $"Cupo del ciclo: {acta.CupoDelCiclo.ToString(CultureInfo.InvariantCulture)}",
            $"Presupuesto disponible: {Numero(acta.PresupuestoDisponible)}",
            $"Linea de corte: ultima posicion dentro {acta.UltimaPosicionDentro.ToString(CultureInfo.InvariantCulture)}, " +
            $"cupo usado {acta.CupoUsado.ToString(CultureInfo.InvariantCulture)}, " +
            $"presupuesto usado {Numero(acta.PresupuestoUsado)}",
            "",
            "Posiciones:"
        };

        if (acta.Posiciones.Count == 0)
            lineas.Add("- Sin posiciones registradas.");
        else
            lineas.AddRange(acta.Posiciones.OrderBy(p => p.Posicion).Select(p =>
                $"Posicion {p.Posicion.ToString(CultureInfo.InvariantCulture)} | Postulacion {p.PostulacionId:D} | " +
                $"Puntaje {Numero(p.PuntajeConsolidado)} | Ubicacion {p.Ubicacion}"));

        lineas.Add("");
        lineas.Add($"Discrepancias resueltas: {acta.DiscrepanciasResueltas.ToString(CultureInfo.InvariantCulture)}");
        lineas.Add($"Casos limite resueltos: {acta.CasosLimiteResueltos.ToString(CultureInfo.InvariantCulture)}");

        return Pdf(lineas);
    }

    public byte[] GenerarCasoLimite(CasoLimiteDelComite caso)
    {
        ArgumentNullException.ThrowIfNull(caso);
        var lineas = new List<string>
        {
            "CASO LIMITE DEL COMITE - DECISION",
            "",
            $"Caso limite: {caso.CasoLimiteId:D}",
            $"Ciclo: {caso.CicloId:D}",
            $"Programa: {caso.ProgramaId:D}",
            $"Tipo: {caso.Tipo}",
            $"Cupos en disputa: {(caso.CuposEnDisputa is { } cupos ? cupos.ToString(CultureInfo.InvariantCulture) : "No aplica")}",
            $"Presupuesto restante: {(caso.PresupuestoRestante is { } presupuesto ? Numero(presupuesto) : "No aplica")}",
            $"Decisor: {caso.DecisorId:D}",
            $"Rol: {caso.Rol}",
            $"Resuelto en: {Fecha(caso.ResueltoEn)}",
            $"Seleccionadas: {(caso.Seleccionadas.Count == 0 ? "Ninguna" : string.Join(", ", caso.Seleccionadas.Select(id => id.ToString("D"))))}",
            $"Justificacion general: {caso.JustificacionGeneral ?? "Sin justificacion general"}",
            "",
            "Justificaciones por postulacion:"
        };

        if (caso.Justificaciones.Count == 0)
            lineas.Add("- Sin justificaciones por postulacion.");
        else
            lineas.AddRange(caso.Justificaciones.Select(j =>
                $"Postulacion {j.PostulacionId:D}: {j.Justificacion}"));

        return Pdf(lineas);
    }

    private static byte[] Pdf(IReadOnlyList<string> lineas)
    {
        var partidas = lineas.SelectMany(Partir).ToList();
        var paginas = partidas.Chunk(LineasPorPagina).Select(p => p.ToList()).ToList();
        if (paginas.Count == 0)
            paginas.Add(new List<string>());

        var objetos = new List<byte[]>();
        var hijos = string.Join(" ", Enumerable.Range(0, paginas.Count).Select(i => $"{4 + i * 2} 0 R"));
        objetos.Add(Ascii("<< /Type /Catalog /Pages 2 0 R >>"));
        objetos.Add(Ascii($"<< /Type /Pages /Kids [{hijos}] /Count {paginas.Count} >>"));
        objetos.Add(Ascii("<< /Type /Font /Subtype /Type1 /BaseFont /Helvetica /Encoding /WinAnsiEncoding >>"));

        for (var i = 0; i < paginas.Count; i++)
        {
            var contenido = new StringBuilder("BT /F1 9 Tf 40 790 Td 13 TL\n");
            foreach (var linea in paginas[i])
                contenido.Append('(').Append(Escapar(linea)).Append(") Tj T*\n");
            contenido.Append("ET");
            var bytes = Latin1.GetBytes(contenido.ToString());
            objetos.Add(Ascii(
                $"<< /Type /Page /Parent 2 0 R /MediaBox [0 0 595 842] " +
                $"/Resources << /Font << /F1 3 0 R >> >> /Contents {5 + i * 2} 0 R >>"));
            objetos.Add([.. Ascii($"<< /Length {bytes.Length} >>\nstream\n"), .. bytes, .. Ascii("\nendstream")]);
        }

        using var salida = new MemoryStream();
        Escribir(salida, Ascii("%PDF-1.4\n"));
        var posiciones = new List<long>();
        for (var i = 0; i < objetos.Count; i++)
        {
            posiciones.Add(salida.Position);
            Escribir(salida, Ascii($"{i + 1} 0 obj\n"));
            Escribir(salida, objetos[i]);
            Escribir(salida, Ascii("\nendobj\n"));
        }

        var xref = salida.Position;
        var tabla = new StringBuilder($"xref\n0 {objetos.Count + 1}\n0000000000 65535 f \n");
        foreach (var posicion in posiciones)
            tabla.Append(posicion.ToString("D10", CultureInfo.InvariantCulture)).Append(" 00000 n \n");
        tabla.Append($"trailer\n<< /Size {objetos.Count + 1} /Root 1 0 R >>\nstartxref\n{xref}\n%%EOF\n");
        Escribir(salida, Ascii(tabla.ToString()));
        return salida.ToArray();
    }

    private static IEnumerable<string> Partir(string linea)
    {
        const int ancho = 95;
        var pendiente = linea ?? string.Empty;
        while (pendiente.Length > ancho)
        {
            var corte = pendiente.LastIndexOf(' ', ancho);
            if (corte <= 0) corte = ancho;
            yield return pendiente[..corte];
            pendiente = "  " + pendiente[corte..].TrimStart();
        }

        yield return pendiente;
    }

    private static string Escapar(string texto)
    {
        var limpio = new StringBuilder(texto.Length);
        foreach (var caracter in texto)
            limpio.Append(caracter is >= ' ' and <= 'ÿ' ? caracter : '?');
        return limpio.ToString().Replace("\\", "\\\\").Replace("(", "\\(").Replace(")", "\\)");
    }

    private static string Fecha(DateTimeOffset momento) =>
        momento.ToString("O", CultureInfo.InvariantCulture);

    private static string Numero(decimal valor) =>
        valor.ToString("0.00", CultureInfo.InvariantCulture);

    private static byte[] Ascii(string texto) => Latin1.GetBytes(texto);

    private static void Escribir(Stream salida, byte[] bytes) => salida.Write(bytes, 0, bytes.Length);
}
