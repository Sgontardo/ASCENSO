import Link from "next/link";

export default function PaginaDePostulacion() {
  return (
    <section className="flex flex-col gap-2">
      <p className="text-etiqueta uppercase text-neutro-texto-2">Área 1</p>
      <h1 className="text-titulo-1 text-neutro-tinta">Postulación</h1>
      <Link className="text-cuerpo-fuerte text-marca-verde underline" href="/convocatorias">Ver convocatorias</Link>
    </section>
  );
}
