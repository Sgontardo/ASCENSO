/** Mensaje de estado vacío para tablas y listados sin resultados. */
export function EstadoVacio({
  mensaje,
  detalle,
}: {
  mensaje: string;
  detalle?: string;
}) {
  return (
    <div className="flex flex-col items-center gap-1 px-4 py-8 text-center">
      <p className="text-cuerpo-fuerte text-neutro-tinta">{mensaje}</p>
      {detalle && <p className="text-pequeno text-neutro-texto-3">{detalle}</p>}
    </div>
  );
}
