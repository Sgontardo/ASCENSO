import { useState } from "react";
import { Campo } from "@/shared/ui";
export function Revision() {
  const [indefinida, elegir] = useState(false);
  return (
    <>
      <label>
        <input name="indefinida" type="checkbox" checked={indefinida} onChange={(e) => elegir(e.target.checked)} />{" "}
        Revisión indefinida
      </label>
      {!indefinida && <Campo etiqueta="Fecha de revisión" id="fecha" type="date" name="fecha" required />}
    </>
  );
}
