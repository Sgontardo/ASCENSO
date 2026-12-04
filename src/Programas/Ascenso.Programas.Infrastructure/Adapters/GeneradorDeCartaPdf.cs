using System.Globalization;
using System.Text;
using Ascenso.Programas.Application.Ofertas;

namespace Ascenso.Programas.Infrastructure.Adapters;

/// <summary>
/// HU-34 paso 6 (design decisión 7): carta de otorgamiento en PDF 1.4 con Helvetica y codificación WinAnsi (acentos y
/// eñes del español), sin dependencias externas (ver <see cref="EscritorPdf"/>).
/// </summary>
public sealed class GeneradorDeCartaPdf : IGeneradorDeCartaDeOtorgamiento
{
    private static readonly CultureInfo Venezuela = CultureInfo.GetCultureInfo("es-VE");

    public byte[] Generar(DatosDeLaCarta d)
    {
        ArgumentNullException.ThrowIfNull(d);
        var lineas = new List<string>
        {
            "Fundación ASCENSO - Carta de otorgamiento de beca",
            "",
            $"Postulante: {d.NombreDelPostulante}",
            $"Identificación: {d.Identificacion}",
            $"Programa: {d.Programa}",
            $"Universidad: {d.Universidad}",
            $"Carrera: {d.Carrera}",
            $"Tipo de cobertura: {d.Cobertura}",
            $"Monto por periodo: {d.MontoPorPeriodo.ToString("#,##0.00", Venezuela)}",
            $"Duración: {d.DuracionEnPeriodos} periodos académicos",
            "",
            "Condiciones de permanencia:"
        };
        lineas.AddRange(d.Condiciones.Count == 0 ? ["- Las establecidas por el programa."] : d.Condiciones.Select(c => $"- {c}"));
        lineas.Add("");
        if (d.ExigeCompromiso)
            lineas.Add("Debe firmar y cargar el compromiso del becario en el plazo indicado por el programa.");
        lineas.Add($"Fecha límite para responder: {d.FechaLimiteDeRespuesta.ToString("dd/MM/yyyy HH:mm", Venezuela)} (hora de Caracas)");
        lineas.Add("");
        lineas.Add("Responda la oferta desde la plataforma ASCENSO antes de la fecha límite.");

        return EscritorPdf.Generar(lineas);
    }
}

/// <summary>
/// Escritor PDF mínimo (PDF 1.4, Helvetica, WinAnsi para acentos y eñes), sin dependencias externas. Lo usan la carta de
/// otorgamiento (HU-34) y el documento del compromiso (HU-37). Una página por cada 46 líneas; corta las líneas largas.
/// </summary>
public static class EscritorPdf
{
    private const int LineasPorPagina = 46;
    private static readonly Encoding WinAnsi = CodificacionWinAnsi();

    public static byte[] Generar(IEnumerable<string> lineas) => Pdf(lineas.SelectMany(Partir).ToList());

    /// <summary>Corta las líneas largas a 95 caracteres para que quepan en la página.</summary>
    private static IEnumerable<string> Partir(string linea)
    {
        const int ancho = 95;
        while (linea.Length > ancho)
        {
            var corte = linea.LastIndexOf(' ', ancho);
            if (corte <= 0) corte = ancho;
            yield return linea[..corte];
            linea = "  " + linea[corte..].TrimStart();
        }
        yield return linea;
    }

    private static byte[] Pdf(IReadOnlyList<string> lineas)
    {
        var paginas = lineas.Chunk(LineasPorPagina).ToList();
        var objetos = new List<byte[]>();
        // 1: catálogo, 2: páginas, 3: fuente; luego, por página, su objeto y su contenido.
        var hijos = string.Join(" ", paginas.Select((_, i) => $"{4 + i * 2} 0 R"));
        objetos.Add(Ascii("<< /Type /Catalog /Pages 2 0 R >>"));
        objetos.Add(Ascii($"<< /Type /Pages /Kids [{hijos}] /Count {paginas.Count} >>"));
        objetos.Add(Ascii("<< /Type /Font /Subtype /Type1 /BaseFont /Helvetica /Encoding /WinAnsiEncoding >>"));
        for (var i = 0; i < paginas.Count; i++)
        {
            var contenido = new StringBuilder("BT /F1 11 Tf 56 790 Td 15 TL\n");
            foreach (var linea in paginas[i])
                contenido.Append('(').Append(Escapar(linea)).Append(") '\n");
            contenido.Append("ET");
            var bytes = WinAnsi.GetBytes(contenido.ToString());
            objetos.Add(Ascii($"<< /Type /Page /Parent 2 0 R /MediaBox [0 0 595 842] /Resources << /Font << /F1 3 0 R >> >> /Contents {5 + i * 2} 0 R >>"));
            objetos.Add([.. Ascii($"<< /Length {bytes.Length} >>\nstream\n"), .. bytes, .. Ascii("\nendstream")]);
        }

        using var salida = new MemoryStream();
        Escribir(salida, Ascii("%PDF-1.4\n%âãÏÓ\n"));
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
        foreach (var p in posiciones) tabla.Append(p.ToString("D10", CultureInfo.InvariantCulture)).Append(" 00000 n \n");
        tabla.Append($"trailer\n<< /Size {objetos.Count + 1} /Root 1 0 R >>\nstartxref\n{xref}\n%%EOF\n");
        Escribir(salida, Ascii(tabla.ToString()));
        return salida.ToArray();
    }

    private static string Escapar(string texto) => texto.Replace("\\", "\\\\").Replace("(", "\\(").Replace(")", "\\)");

    private static byte[] Ascii(string texto) => Encoding.Latin1.GetBytes(texto);

    private static void Escribir(Stream s, byte[] bytes) => s.Write(bytes, 0, bytes.Length);

    /// <summary>WinAnsi coincide con Latin-1 en los caracteres del español; lo que no exista se sustituye por "?".</summary>
    private static Encoding CodificacionWinAnsi()
        => Encoding.GetEncoding("ISO-8859-1", EncoderFallback.ReplacementFallback, DecoderFallback.ReplacementFallback);
}
