using System.Globalization;
using System.Text;
using Ascenso.Reporteria.Application.Impacto;
using Ascenso.Reporteria.Domain.Impacto;

namespace Ascenso.Reporteria.Infrastructure.Impacto;

/// <summary>
/// PDF 1.4 institucional A4 vertical (595 x 842), sin librerías externas ni compresión: fuentes Helvetica/Helvetica-Bold
/// con WinAnsiEncoding y flujos de texto legibles en Latin1 (HU-68, CA-68.4).
/// </summary>
internal sealed class GeneradorDePdfDeImpacto : IGeneradorDePdfDeImpacto
{
    private const float Ancho = 595f;
    private const float Alto = 842f;
    private const float Margen = 48f;
    private const float AnchoUtil = Ancho - 2 * Margen;
    private const float LimiteInferior = 74f;
    private const string Azul = "0.0588 0.2392 0.4314"; // #0F3D6E
    private const string Dorado = "0.8314 0.6078 0.1647"; // #D49B2A
    private const string Blanco = "1 1 1";
    private const string Tinta = "0.12 0.16 0.22";
    private static readonly CultureInfo Venezuela = CultureInfo.GetCultureInfo("es-VE");

    public byte[] Generar(ReporteDeImpacto r)
    {
        var documento = new Documento();
        var c = r.Contenido;

        documento.Linea("RESUMEN EJECUTIVO", 13, negrita: true, color: Azul, salto: 21);
        documento.Linea($"Donante: {r.NombreDelDonante ?? r.DonanteId.ToString()}");
        documento.Linea($"Periodo académico: {r.Periodo} ({r.Desde:dd/MM/yyyy} al {r.Hasta:dd/MM/yyyy})");
        documento.Linea($"Datos al {r.FechaDeCorte.ToOffset(TimeSpan.FromHours(-4)):dd/MM/yyyy HH:mm} (hora de Venezuela)");
        documento.Linea($"Becarios becados: {c.Becarios}    Aporte total del donante: {Monto(c.AporteTotal)}");
        documento.Linea("Escala académica normalizada: 0-20 (el redondeo a 2 decimales es solo al presentar).");
        documento.Separador();

        foreach (var p in c.Programas)
        {
            documento.EncabezadoDeBloque($"PROGRAMA {p.ProgramaId}");
            documento.Linea($"Becarios: {p.Becarios}    Promedio académico agregado: " +
                            (p.PromedioAgregado is { } prom ? $"{prom.ToString("0.00", Venezuela)} / 20" : "sin datos suficientes"));
            documento.Linea($"Aporte del donante: {Monto(p.AporteDelDonante)}    Comprometido: {Monto(p.Comprometido)}    " +
                            $"Desembolsado: {Monto(p.Desembolsado)}");
            documento.Linea($"Tasas — Renovación: {p.TasaDeRenovacion:0.#}%    Conclusión: {p.TasaDeConclusion:0.#}%    " +
                            $"Revocación: {p.TasaDeRevocacion:0.#}%");
            documento.Linea("Por universidad: " + Grupos(p.PorUniversidad));
            documento.Linea("Por carrera: " + Grupos(p.PorCarrera));
            documento.Espacio(8);
        }

        documento.Linea("PERFILES AUTORIZADOS", 13, negrita: true, color: Azul, salto: 21);
        if (c.Perfiles.Count == 0)
            documento.Linea(ContenidoDelReporte.SinPerfiles);
        else
            foreach (var perfil in c.Perfiles)
            {
                var datos = new[]
                {
                    perfil.Nombre, perfil.Universidad, perfil.Carrera,
                    perfil.Promedio is { } pr ? $"promedio {pr.ToString("0.00", Venezuela)} / 20" : null
                }.Where(d => !string.IsNullOrWhiteSpace(d)).ToList();
                documento.Linea("- " + (datos.Count > 0 ? string.Join(" · ", datos) : "Becario del programa"));
                if (perfil.Testimonio is { } testimonio)
                    documento.Linea($"  \"{testimonio}\"", 9.5f, color: Tinta, x: Margen + 12, salto: 13);
            }

        return Serializar(documento.Paginas, c.Umbral);
    }

    private static string Grupos(IReadOnlyList<GrupoDelReporte> grupos) =>
        grupos.Count == 0 ? "sin datos" : string.Join(", ", grupos.Select(g => $"{g.Nombre} ({g.Becarios})"));

    private static string Monto(decimal monto) => monto.ToString("N2", Venezuela);

    private static byte[] Serializar(IReadOnlyList<StringBuilder> paginas, int umbral)
    {
        var total = paginas.Count;
        var objetos = new List<string>();
        var hijos = string.Join(' ', Enumerable.Range(0, total).Select(i => $"{5 + i * 2} 0 R"));
        objetos.Add("<< /Type /Catalog /Pages 2 0 R >>");
        objetos.Add($"<< /Type /Pages /Kids [{hijos}] /Count {total} >>");
        objetos.Add("<< /Type /Font /Subtype /Type1 /BaseFont /Helvetica /Encoding /WinAnsiEncoding >>");
        objetos.Add("<< /Type /Font /Subtype /Type1 /BaseFont /Helvetica-Bold /Encoding /WinAnsiEncoding >>");

        for (var i = 0; i < total; i++)
        {
            var contenido = new StringBuilder(paginas[i].ToString());
            contenido.Append(PieDePagina(i + 1, total, umbral));
            var flujo = contenido.ToString();
            var paginaId = 5 + i * 2;
            var contenidoId = paginaId + 1;
            objetos.Add($"<< /Type /Page /Parent 2 0 R /MediaBox [0 0 595 842] /Resources << /Font << /F1 3 0 R /F2 4 0 R >> >> /Contents {contenidoId} 0 R >>");
            objetos.Add($"<< /Length {Encoding.Latin1.GetByteCount(flujo)} >>\nstream\n{flujo}endstream");
        }

        using var salida = new MemoryStream();
        void Escribir(string texto)
        {
            var bytes = Encoding.Latin1.GetBytes(texto);
            salida.Write(bytes, 0, bytes.Length);
        }

        Escribir("%PDF-1.4\n");
        var posiciones = new List<long>();
        for (var i = 0; i < objetos.Count; i++)
        {
            posiciones.Add(salida.Position);
            Escribir($"{i + 1} 0 obj\n{objetos[i]}\nendobj\n");
        }
        var xref = salida.Position;
        Escribir($"xref\n0 {objetos.Count + 1}\n0000000000 65535 f \n");
        foreach (var posicion in posiciones) Escribir($"{posicion:D10} 00000 n \n");
        Escribir($"trailer\n<< /Size {objetos.Count + 1} /Root 1 0 R >>\nstartxref\n{xref}\n%%EOF\n");
        return salida.ToArray();
    }

    private static string PieDePagina(int numero, int total, int umbral)
    {
        var aviso = $"Aviso de anonimización. Los grupos con menos de {umbral} becarios se muestran en \"Otras\". " +
                    "Privacidad (RD-25): Este reporte no contiene datos socioeconómicos ni de identificación de los becarios; " +
                    "los perfiles solo incluyen lo que cada becario autorizó.";
        var lineas = Envolver(aviso, 143);
        var pie = new StringBuilder();
        pie.Append($"{Azul} RG 0.6 w {N(Margen)} 60 m {N(Ancho - Margen)} 60 l S\n");
        var y = 48f;
        foreach (var linea in lineas)
        {
            pie.Append($"{Tinta} rg BT /F1 6.8 Tf 1 0 0 1 {N(Margen)} {N(y)} Tm ({Escapar(linea)}) Tj ET\n");
            y -= 8.6f;
        }
        pie.Append($"{Azul} rg BT /F2 7.5 Tf 1 0 0 1 {N(Ancho - Margen - 70)} 20 Tm ({Escapar($"Página {numero} de {total}")}) Tj ET\n");
        return pie.ToString();
    }

    private static List<string> Envolver(string texto, int maximo)
    {
        var lineas = new List<string>();
        var actual = new StringBuilder();
        foreach (var palabra in texto.Split(' ', StringSplitOptions.RemoveEmptyEntries))
        {
            if (actual.Length > 0 && actual.Length + 1 + palabra.Length > maximo)
            {
                lineas.Add(actual.ToString());
                actual.Clear();
            }
            if (actual.Length > 0) actual.Append(' ');
            actual.Append(palabra);
        }
        if (actual.Length > 0) lineas.Add(actual.ToString());
        return lineas;
    }

    private static string Escapar(string texto)
    {
        var limpio = new StringBuilder(texto.Length);
        foreach (var original in texto)
        {
            var c = original switch
            {
                '\u2013' => '\u0096',
                '\u2014' => '\u0097',
                '\u2018' => '\u0091',
                '\u2019' => '\u0092',
                '\u201C' => '\u0093',
                '\u201D' => '\u0094',
                '\u2026' => '\u0085',
                '\u20AC' => '\u0080',
                '\n' or '\r' or '\t' => ' ',
                >= ' ' and <= '\u00FF' => original,
                _ => '?'
            };
            limpio.Append(c is '\\' or '(' or ')' ? "\\" + c : c.ToString());
        }
        return limpio.ToString();
    }

    private static string N(float valor) => valor.ToString("0.##", CultureInfo.InvariantCulture);

    private sealed class Documento
    {
        private readonly List<StringBuilder> _paginas = new();
        private StringBuilder _actual = new();
        private float _y = 744f;

        public IReadOnlyList<StringBuilder> Paginas => _paginas;

        public void NuevaPagina()
        {
            _actual = new StringBuilder();
            _paginas.Add(_actual);
            // Banda azul institucional y logotipo vectorial (barras ascendentes + escudo).
            _actual.Append($"{Azul} rg 0 768 595 74 re f\n");
            _actual.Append($"{Dorado} rg 0 764 595 4 re f\n");
            _actual.Append($"{Dorado} rg 44 786 8 24 re f 56 793 8 29 re f 68 800 8 35 re f\n");
            _actual.Append($"{Blanco} RG 1.2 w 42 784 m 82 784 l 63 807 l 42 784 l S\n");
            _actual.Append($"{Blanco} rg BT /F2 17 Tf 1 0 0 1 94 812 Tm ({Escapar("FUNDACIÓN ASCENSO")}) Tj ET\n");
            _actual.Append($"{Blanco} rg BT /F1 9.5 Tf 1 0 0 1 94 797 Tm ({Escapar("REPORTE DE IMPACTO PARA DONANTES")}) Tj ET\n");
            _y = 744f;
        }

        public void Asegurar(float alto)
        {
            if (_paginas.Count == 0) NuevaPagina();
            if (_y - alto < LimiteInferior) NuevaPagina();
        }

        public void Espacio(float alto) => _y -= alto;

        public void Separador()
        {
            Asegurar(12);
            _actual.Append($"{Dorado} RG 1 w {N(Margen)} {N(_y)} m {N(Ancho - Margen)} {N(_y)} l S\n");
            _y -= 12;
        }

        public void EncabezadoDeBloque(string titulo)
        {
            Asegurar(30);
            _actual.Append($"0.93 0.95 0.98 rg {N(Margen)} {N(_y - 5)} {N(AnchoUtil)} 22 re f\n");
            _actual.Append($"{Azul} rg BT /F2 11 Tf 1 0 0 1 {N(Margen + 8)} {N(_y + 2)} Tm ({Escapar(titulo)}) Tj ET\n");
            _y -= 27;
        }

        public void Linea(string texto, float tamano = 10f, bool negrita = false, string color = Tinta,
            float x = Margen, float salto = 14f)
        {
            var maximo = Math.Max(20, (int)(AnchoUtil / (tamano * 0.51f)));
            var lineas = Envolver(texto, maximo);
            var fuente = negrita ? "F2" : "F1";
            foreach (var linea in lineas)
            {
                Asegurar(salto);
                _actual.Append($"{color} rg BT /{fuente} {N(tamano)} Tf 1 0 0 1 {N(x)} {N(_y)} Tm ({Escapar(linea)}) Tj ET\n");
                _y -= salto;
            }
        }
    }
}
