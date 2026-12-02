"use client";

import Link from "next/link";
import { useState } from "react";

import { Alerta } from "@/shared/ui";

import { mensajeDeError } from "./errores";
import { FormularioDePrograma } from "./FormularioDePrograma";
import { aSolicitudDeRegistro, valoresVacios } from "./modeloDelFormularioDePrograma";
import { AvisoDeSegundoFactor, Cargando, EncabezadoDePagina, EnlaceVolver, monto } from "./piezas";
import type { ProgramaRegistrado } from "./tipos";
import { useConsultaDeProgramas, useFuenteDeProgramas } from "./useProgramas";

/** HU-26: la Dirección registra un programa; nace En configuración con su presupuesto derivado. */
export function RegistroDePrograma() {
  const fuente = useFuenteDeProgramas();
  const donantes = useConsultaDeProgramas("donantes", (f) => f.listarDonantes());
  const [registrado, setRegistrado] = useState<ProgramaRegistrado>();
  const [intento, setIntento] = useState(0);

  return (
    <section className="flex max-w-4xl flex-col gap-6">
      <EnlaceVolver href="/programas">Volver a programas</EnlaceVolver>
      <EncabezadoDePagina
        titulo="Registrar programa de beca"
        descripcion="El programa queda En configuración y el Coordinador responsable recibe el aviso para configurarlo."
      />
      <AvisoDeSegundoFactor />

      {registrado ? (
        <Alerta tono="exito" titulo={`«${registrado.nombre}» quedó En configuración`}>
          <p>Presupuesto total registrado: {monto(registrado.presupuestoTotal)}. Se notificó al Coordinador responsable.</p>
          <div className="mt-2 flex flex-wrap gap-4">
            <Link className="font-semibold underline" href={`/programas/${registrado.id}`}>
              Ver el programa
            </Link>
            <button
              type="button"
              className="font-semibold underline"
              onClick={() => {
                setRegistrado(undefined);
                setIntento((anterior) => anterior + 1);
              }}
            >
              Registrar otro programa
            </button>
          </div>
        </Alerta>
      ) : !donantes.resultado ? (
        <Cargando mensaje="Cargando donantes…" />
      ) : (
        <FormularioDePrograma
          key={intento}
          modo="registro"
          valoresIniciales={valoresVacios()}
          donantes={donantes.datos ?? []}
          donantesNoDisponibles={
            donantes.error !== undefined
              ? `No se pudo cargar la lista de donantes: ${mensajeDeError(donantes.error, "intenta nuevamente.")}`
              : donantes.datos?.length === 0
                ? "No hay donantes registrados. Registra al menos un donante antes de crear el programa."
                : undefined
          }
          textoEnviar="Registrar programa"
          cancelarHref="/programas"
          alEnviar={async (valores) => {
            setRegistrado(await fuente.registrarPrograma(aSolicitudDeRegistro(valores)));
          }}
        />
      )}
    </section>
  );
}
