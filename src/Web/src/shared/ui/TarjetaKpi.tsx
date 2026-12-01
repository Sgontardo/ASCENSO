export type AcentoKpi = "verde" | "amarillo" | "celeste" | "peligro";

const CLASES_ACENTO: Record<AcentoKpi, string> = {
  verde: "bg-marca-verde",
  amarillo: "bg-marca-amarillo",
  celeste: "bg-marca-celeste",
  peligro: "bg-estado-peligro",
};

/** Tarjeta de indicador con barra superior de acento, etiqueta, valor grande y detalle. */
export function TarjetaKpi({
  etiqueta,
  valor,
  detalle,
  acento = "verde",
}: {
  etiqueta: string;
  valor: string;
  detalle?: string;
  acento?: AcentoKpi;
}) {
  return (
    <article className="overflow-hidden rounded-xl border border-neutro-borde bg-neutro-superficie">
      <div
        data-barra-acento
        data-acento={acento}
        className={`h-[3px] ${CLASES_ACENTO[acento]}`}
        aria-hidden="true"
      />
      <div className="p-5">
        <p className="text-etiqueta uppercase text-neutro-texto-2">{etiqueta}</p>
        <p className="mt-1 text-titulo-1 text-neutro-tinta">{valor}</p>
        {detalle && <p className="mt-1 text-pequeno text-neutro-texto-3">{detalle}</p>}
      </div>
    </article>
  );
}
