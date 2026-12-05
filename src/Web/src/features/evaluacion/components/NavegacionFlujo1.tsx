"use client";

import Link from "next/link";
import { usePathname, useRouter } from "next/navigation";
import { useState, type FormEvent } from "react";

import { useSesion } from "@/shared/auth/AuthContext";
import { Boton, Campo, PasoAPaso } from "@/shared/ui";

import {
  construirRutaConContexto,
  esUuidValido,
  useContextoEvaluacion,
} from "../api/contextoEvaluacion";

const PASOS = [
  { titulo: "Comité evaluador", descripcion: "Miembros activos y Jefatura" },
  { titulo: "Rúbrica", descripcion: "Criterios y pesos del ciclo" },
  { titulo: "Asignación", descripcion: "Evaluadores por postulación" },
  { titulo: "Revisión", descripcion: "Avance y cierre del período" },
  { titulo: "Ranking", descripcion: "Consolidación y emisión" },
  { titulo: "Lista de espera", descripcion: "Consulta y cierre" },
];

const ENLACES = [
  { etiqueta: "Panel", ruta: "/evaluacion" },
  { etiqueta: "Comité", ruta: "/evaluacion/comite" },
  { etiqueta: "Rúbrica", ruta: "/evaluacion/rubrica" },
  { etiqueta: "Asignación", ruta: "/evaluacion/asignaciones" },
  { etiqueta: "Revisión", ruta: "/evaluacion/revision" },
  { etiqueta: "Ranking", ruta: "/evaluacion/ranking" },
  { etiqueta: "Lista de espera", ruta: "/evaluacion/lista-de-espera" },
];

/**
 * Navegación secuencial del Flujo 1: indicador de pasos, accesos a cada subruta conservando
 * `?programaId=&cicloId=` y selector manual del ciclo mientras Área 1 no publica su catálogo.
 */
export function NavegacionFlujo1({
  pasoActual = 0,
  programaId,
  cicloId,
}: {
  pasoActual?: number;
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
      construirRutaConContexto(rutaActual || "/evaluacion", {
        programaId: programa,
        cicloId: valor,
      }),
    );
  }

  return (
    <section className="flex flex-col gap-4 rounded-xl border border-neutro-borde bg-neutro-superficie p-4">
      <PasoAPaso pasos={PASOS} actual={pasoActual} />

      <nav aria-label="Subrutas del Flujo 1" className="flex flex-wrap gap-2">
        {ENLACES.map((enlace) => {
          const activo = rutaActual === enlace.ruta;
          return (
            <Link
              key={enlace.ruta}
              href={construirRutaConContexto(enlace.ruta, { programaId: programa, cicloId: ciclo })}
              aria-current={activo ? "page" : undefined}
              className={[
                "rounded-lg border px-3 py-1.5 text-pequeno transition-colors",
                activo
                  ? "border-marca-verde bg-marca-verde-50 font-semibold text-marca-verde"
                  : "border-neutro-borde text-neutro-tinta hover:bg-neutro-fondo",
              ].join(" ")}
            >
              {enlace.etiqueta}
            </Link>
          );
        })}
      </nav>

      {programasValidos.length > 1 && (
        <div className="max-w-md">
          <Campo
            id="programa-del-flujo"
            elemento="seleccion"
            etiqueta="Programa a cargo"
            value={programa ?? ""}
            onChange={(evento) =>
              router.push(
                construirRutaConContexto(rutaActual || "/evaluacion", {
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
            id="ciclo-del-flujo"
            etiqueta="Ciclo de postulación"
            ayuda="UUID del ciclo; se conserva al navegar entre las pantallas del Flujo 1."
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

      <p className="text-pequeno text-neutro-texto-3">
        Programa: <span className="font-mono">{programa ?? "sin programa"}</span> · Ciclo:{" "}
        <span className="font-mono">{ciclo ?? "sin ciclo"}</span>
      </p>
    </section>
  );
}
