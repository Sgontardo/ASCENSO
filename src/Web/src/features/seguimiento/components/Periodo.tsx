import { useState, type ReactNode } from "react";
import { Campo, Boton } from "@/shared/ui";
import { SelectorDeBeca } from "./SelectorDeBeca";
import type { ResumenBeca } from "../tipos";
function Consulta({ b, children }: { b: ResumenBeca; children: (id: string, p: string) => ReactNode }) {
  const [periodo, setPeriodo] = useState(b.periodoActual);
  return (
    <>
      <form
        className="flex flex-wrap items-end gap-3"
        onSubmit={(e) => {
          e.preventDefault();
          setPeriodo(String(new FormData(e.currentTarget).get("periodo")));
        }}
      >
        <Campo
          id="periodo"
          name="periodo"
          etiqueta="Periodo"
          defaultValue={b.periodoActual}
          required
          pattern="[0-9]{4}-([1-9]|I{1,3}|IV)"
          placeholder="2026-1"
        />
        <Boton type="submit" variante="secundario">
          Consultar periodo
        </Boton>
      </form>
      <div key={periodo} className="grid gap-4">
        {children(b.becaId, periodo)}
      </div>
    </>
  );
}
export function Periodo({ children }: { children: (id: string, p: string) => ReactNode }) {
  return <SelectorDeBeca>{(b) => <Consulta b={b}>{children}</Consulta>}</SelectorDeBeca>;
}
