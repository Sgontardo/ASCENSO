/** Isotipo de 3 barras diagonales institucionales + texto ASCENSO / Becas y ayudas. */
export function LogoMarca({
  compacto = false,
  className = "",
}: {
  compacto?: boolean;
  className?: string;
}) {
  return (
    <span className={["inline-flex items-center gap-2", className].join(" ")}>
      <span aria-hidden="true" className="flex items-end gap-0.5">
        <span data-barra-logo className="h-5 w-1.5 rotate-12 rounded-sm bg-marca-amarillo" />
        <span data-barra-logo className="h-6 w-1.5 rotate-12 rounded-sm bg-marca-celeste" />
        <span data-barra-logo className="h-7 w-1.5 rotate-12 rounded-sm bg-marca-verde" />
      </span>
      {!compacto && (
        <span className="flex flex-col leading-none">
          <span className="text-titulo-3 font-bold tracking-wide text-current">ASCENSO</span>
          <span className="text-pequeno text-current/70">Becas y ayudas</span>
        </span>
      )}
    </span>
  );
}
