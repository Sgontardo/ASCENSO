/** Iniciales de hasta dos palabras del nombre, en mayúsculas. */
function inicialesDe(nombre: string): string {
  return nombre
    .split(/\s+/)
    .filter(Boolean)
    .slice(0, 2)
    .map((palabra) => palabra.charAt(0).toUpperCase())
    .join("");
}

/** Avatar circular amarillo con las iniciales del usuario (como "MR" en el Figma). */
export function Avatar({
  nombre,
  iniciales,
  className = "",
}: {
  nombre: string;
  iniciales?: string;
  className?: string;
}) {
  return (
    <span
      aria-label={nombre}
      className={[
        "inline-flex h-9 w-9 items-center justify-center rounded-full bg-marca-amarillo",
        "text-pequeno font-bold text-neutro-tinta",
        className,
      ].join(" ")}
    >
      {iniciales ?? inicialesDe(nombre)}
    </span>
  );
}
