import type { Reporte } from "./tipos";

// Solo datos sintéticos del catálogo de demostración. La fuente HTTP recibe una URL firmada.
export function archivoSimulado(r: Reporte) {
  const filas = [
    ["Programa", "Periodo", "Moneda", "Total", "Comprometido", "Desembolsado", "Disponible"],
    ...(r.filas ?? []).map(({ presupuesto: p, local, disponible }) => [
      p.nombre,
      p.periodo,
      p.moneda,
      p.total,
      p.comprometido,
      local.desembolsado,
      disponible,
    ]),
  ];
  if (r.criterios.formato === "CSV")
    return "data:text/csv;charset=utf-8," + encodeURIComponent(filas.map((f) => f.join(",")).join("\r\n"));
  const texto =
    "BT /F1 10 Tf 36 760 Td 16 TL " + filas.map((f) => "(" + f.join("  ") + ") Tj T*").join(" ") + " ET";
  const objetos = [
    "<< /Type /Catalog /Pages 2 0 R >>",
    "<< /Type /Pages /Kids [3 0 R] /Count 1 >>",
    "<< /Type /Page /Parent 2 0 R /MediaBox [0 0 612 792] /Resources << /Font << /F1 4 0 R >> >> /Contents 5 0 R >>",
    "<< /Type /Font /Subtype /Type1 /BaseFont /Helvetica >>",
    "<< /Length " + texto.length + " >>\nstream\n" + texto + "\nendstream",
  ];
  let pdf = "%PDF-1.4\n";
  const posiciones = objetos.map((objeto, i) => {
    const inicio = pdf.length;
    pdf += i + 1 + " 0 obj\n" + objeto + "\nendobj\n";
    return String(inicio).padStart(10, "0") + " 00000 n \n";
  });
  const inicio = pdf.length;
  pdf +=
    "xref\n0 6\n0000000000 65535 f \n" +
    posiciones.join("") +
    "trailer\n<< /Size 6 /Root 1 0 R >>\nstartxref\n" +
    inicio +
    "\n%%EOF";
  return "data:application/pdf;base64," + btoa(pdf);
}
