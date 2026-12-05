"use client";

import { usePathname, useRouter } from "next/navigation";
import { useState, type FormEvent } from "react";

import { useSesion } from "@/shared/auth/AuthContext";
import { Boton, Campo } from "@/shared/ui";

import {
  construirRutaConContexto,
  esUuidValido,
  useContextoEvaluacion,
} from "../api/contextoEvaluacion";

/**
 * Contexto de la Jefatura del comité en `/evaluacion/ranking` (HU-23 CA-23.5, RD-99): permite
 * cambiar programa y ciclo sin exponer enlaces exclusivos del Coordinador.
 */
export function BarraContextoJefatura({
  programaId,
  cicloId,
}: {
  programaId?: string | null;
  cicloId?: string | null;
}) {
  const { usuario } = useSesion();
  const contexto = useContextoEvaluacion();
  const programa = programaId ?? contexto.programaId;
  const ciclo = cicloId ?? contexto.cicloId;
  const rutaActual = usePathname();
  const router = useRouter();
  const [cicloTexto, setCicloTexto] = useState(ciclo ?? "");
  const [errorDeCiclo, setErrorDeCiclo] = useState<string | null>(null);
  const programasValidos = (usuario?.programas ?? []).filter(esUuidValido);

  function aplicarCiclo(evento: FormEvent<HTMLFormElement>) {
    evento.preventDefault();
    const valor = cicloTexto.trim();
    if (!esUuidValido(valor)) {
      setErrorDeCiclo("Indique el UUID del ciclo de postulación.");
      return;
    }

    setErrorDeCiclo(null);
    router.push(
      construirRutaConContexto(rutaActual || "/evaluacion/ranking", {
        programaId: programa,
        cicloId: valor,
      }),
    );
  }

  return (
    <section className="flex flex-col gap-3 rounded-xl border border-neutro-borde bg-neutro-superficie p-4">
      <header className="flex flex-col gap-1">
        <p className="text-etiqueta uppercase text-neutro-texto-2">Área 2</p>
        <h2 className="text-titulo-3 text-neutro-tinta">Contexto de Jefatura</h2>
        <p className="text-pequeno text-neutro-texto-2">
          Como Jefatura del comité puedes consultar el ranking y resolver casos límite del ciclo
          seleccionado.
        </p>
      </header>

      {programasValidos.length > 1 && (
        <div className="max-w-md">
          <Campo
            id="programa-de-la-jefatura"
            elemento="seleccion"
            etiqueta="Programa a cargo"
            value={programa ?? ""}
            onChange={(evento) =>
              router.push(
                construirRutaConContexto(rutaActual || "/evaluacion/ranking", {
                  programaId: evento.target.value,
                  cicloId: ciclo,
                }),
              )
            }
          >
            {programasValidos.map((id) => (
              <option key={id} value={id}>
                {id}
              </option>
            ))}
          </Campo>
        </div>
      )}

      <form onSubmit={aplicarCiclo} className="flex flex-col gap-3 sm:flex-row sm:items-end">
        <div className="flex-1">
          <Campo
            id="ciclo-de-la-jefatura"
            etiqueta="Ciclo de postulación"
            ayuda="UUID del ciclo; se conserva al navegar dentro del ranking."
            error={errorDeCiclo ?? undefined}
            value={cicloTexto}
            onChange={(evento) => setCicloTexto(evento.target.value)}
            placeholder="8a2c5d10-...-0000000026a1"
            autoComplete="off"
          />
        </div>
        <Boton type="submit" variante="secundario">
          Aplicar ciclo
        </Boton>
      </form>
    </section>
  );
}
