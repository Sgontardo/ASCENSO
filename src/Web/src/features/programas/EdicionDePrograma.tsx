"use client";

import Link from "next/link";
import { useState } from "react";

import { Alerta, EstadoVacio } from "@/shared/ui";

import { esNoEncontrado } from "./errores";
import { FormularioDePrograma } from "./FormularioDePrograma";
import { aSolicitudDeModificacion, valoresDesdeResumen } from "./modeloDelFormularioDePrograma";
import {
  AvisoDeSegundoFactor,
  Cargando,
  EncabezadoDePagina,
  EnlaceVolver,
  ErrorDeCarga,
  InsigniaDeEstadoDelPrograma,
} from "./piezas";
import { estadoDelPrograma } from "./tipos";
import { useConsultaDeProgramas, useFuenteDeProgramas } from "./useProgramas";

/**
 * HU-26 FA-5: la Dirección modifica un programa En configuración; en uno Vigente solo aumenta
 * el cupo (FA-5b); uno Pendiente de aprobación no se modifica.
 */
export function EdicionDePrograma({ programaId }: { programaId: string }) {
  const fuente = useFuenteDeProgramas();
  const resumen = useConsultaDeProgramas(`resumen:${programaId}`, (f) => f.obtenerResumenDeRevision(programaId));
  const [guardado, setGuardado] = useState(false);
  const volver = `/programas/${programaId}`;

  if (!resumen.resultado) return <Cargando mensaje="Cargando programa…" />;
  if (resumen.error !== undefined) {
    return (
      <section className="flex flex-col gap-4">
        <EnlaceVolver href="/programas">Volver a programas</EnlaceVolver>
        {esNoEncontrado(resumen.error) ? (
          <EstadoVacio mensaje="El programa no existe." />
        ) : (
          <ErrorDeCarga
            titulo="No se pudo cargar el programa"
            error={resumen.error}
            alReintentar={resumen.recargar}
            reintentando={resumen.actualizando}
          />
        )}
      </section>
    );
  }

  const programa = resumen.datos!;
  const estado = estadoDelPrograma(programa.estado);
  const esVigente = estado === "Vigente";

  return (
    <section className="flex max-w-4xl flex-col gap-6">
      <EnlaceVolver href={volver}>Volver al programa</EnlaceVolver>
      <EncabezadoDePagina titulo={esVigente ? "Aumentar cupo" : "Modificar programa"} descripcion={programa.nombre}>
        <div>
          <InsigniaDeEstadoDelPrograma estado={estado} />
        </div>
      </EncabezadoDePagina>
      <AvisoDeSegundoFactor />

      {guardado ? (
        <Alerta tono="exito" titulo={esVigente ? "Cupo actualizado" : "Programa actualizado"}>
          Los cambios quedaron registrados en la bitácora.{" "}
          <Link className="font-semibold underline" href={volver}>
            Volver al programa
          </Link>
        </Alerta>
      ) : estado === "PendienteDeAprobacion" ? (
        <Alerta tono="alerta" titulo="El programa está Pendiente de aprobación">
          No se puede modificar mientras la Dirección revisa su configuración. Si necesitas cambios, devuélvelo con
          observaciones desde la bandeja de aprobación.
        </Alerta>
      ) : (
        <FormularioDePrograma
          modo={esVigente ? "aumentoDeCupo" : "edicion"}
          valoresIniciales={valoresDesdeResumen(programa)}
          cupoActual={programa.cupo}
          textoEnviar={esVigente ? "Aumentar cupo" : "Guardar cambios"}
          cancelarHref={volver}
          alEnviar={async (valores) => {
            await fuente.modificarPrograma(programaId, aSolicitudDeModificacion(valores));
            setGuardado(true);
          }}
        />
      )}
    </section>
  );
}
