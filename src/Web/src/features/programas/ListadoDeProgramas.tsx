"use client";

import Link from "next/link";
import { useState } from "react";

import { useSesion } from "@/shared/auth/AuthContext";
import { Alerta, Campo, Insignia, Tabla, TarjetaKpi, type ColumnaTabla } from "@/shared/ui";

import { ETIQUETA_ESTADO_PROGRAMA, nombreDeCoordinador } from "./catalogos";
import {
  AvisoDeSegundoFactor,
  Cargando,
  EncabezadoDePagina,
  EnlaceBoton,
  ErrorDeCarga,
  fechaYHora,
  InsigniaDeEstadoDelPrograma,
  monto,
} from "./piezas";
import type { EstadoPrograma, PresupuestoDePrograma } from "./tipos";
import { REFRESCO_DEL_PRESUPUESTO_MS, useConsultaDeProgramas } from "./useProgramas";

const COLUMNAS: ColumnaTabla<PresupuestoDePrograma>[] = [
  {
    clave: "programa",
    encabezado: "Programa",
    render: (fila) => (
      <div className="flex flex-col">
        <Link href={`/programas/${fila.programaId}`} className="text-cuerpo-fuerte text-marca-verde hover:underline">
          {fila.nombre}
        </Link>
        <span className="text-pequeno text-neutro-texto-3">{nombreDeCoordinador(fila.coordinadorId)}</span>
      </div>
    ),
  },
  { clave: "estado", encabezado: "Estado", render: (fila) => <InsigniaDeEstadoDelPrograma estado={fila.estado} /> },
  { clave: "total", encabezado: "Presupuesto total", alineacion: "derecha", render: (fila) => monto(fila.presupuestoTotal) },
  { clave: "comprometido", encabezado: "Comprometido", alineacion: "derecha", render: (fila) => monto(fila.comprometido) },
  { clave: "desembolsado", encabezado: "Desembolsado", alineacion: "derecha", render: (fila) => monto(fila.desembolsado) },
  {
    clave: "disponible",
    encabezado: "Disponible",
    alineacion: "derecha",
    render: (fila) =>
      fila.sinPresupuestoDisponible ? (
        <Insignia tono="peligro">Sin presupuesto disponible</Insignia>
      ) : (
        <span className="text-cuerpo-fuerte">{monto(fila.disponible)}</span>
      ),
  },
  {
    clave: "cupo",
    encabezado: "Cupo disponible",
    alineacion: "derecha",
    render: (fila) => `${fila.cupoDisponible} de ${fila.cupo}`,
  },
];

const FILTROS_DE_ESTADO: { valor: "" | EstadoPrograma; etiqueta: string }[] = [
  { valor: "", etiqueta: "Todos los estados" },
  { valor: "EnConfiguracion", etiqueta: ETIQUETA_ESTADO_PROGRAMA.EnConfiguracion },
  { valor: "PendienteDeAprobacion", etiqueta: ETIQUETA_ESTADO_PROGRAMA.PendienteDeAprobacion },
  { valor: "Vigente", etiqueta: ETIQUETA_ESTADO_PROGRAMA.Vigente },
];

function sumar(programas: PresupuestoDePrograma[], campo: keyof PresupuestoDePrograma): number {
  return programas.reduce((suma, programa) => suma + Number(programa[campo]), 0);
}

/** HU-32: programas visibles para el rol con su presupuesto y cupo (también es el índice del área). */
export function ListadoDeProgramas() {
  const { usuario } = useSesion();
  const esDireccion = !!usuario?.roles.includes("Direccion");
  const soloCoordinador = !!usuario?.roles.includes("Coordinador") && !esDireccion && !usuario.roles.includes("AdministradorFinanciero");
  const consulta = useConsultaDeProgramas("programas", (fuente) => fuente.listarProgramas(), {
    refrescoCadaMs: REFRESCO_DEL_PRESUPUESTO_MS,
  });
  const [busqueda, setBusqueda] = useState("");
  const [estado, setEstado] = useState<"" | EstadoPrograma>("");

  const programas = consulta.datos ?? [];
  const texto = busqueda.trim().toLowerCase();
  const filtrados = programas.filter(
    (programa) => (!estado || programa.estado === estado) && (!texto || programa.nombre.toLowerCase().includes(texto)),
  );
  const sinPresupuesto = programas.filter((programa) => programa.sinPresupuestoDisponible);
  const ultimoCalculo = programas.map((programa) => programa.calculadoEn).sort().at(-1);

  return (
    <section className="flex flex-col gap-6">
      <EncabezadoDePagina
        titulo="Programas de beca"
        descripcion={
          soloCoordinador
            ? "Presupuesto y cupo de los programas de los que eres responsable."
            : "Presupuesto, compromisos y cupo de todos los programas de beca."
        }
        acciones={esDireccion && <EnlaceBoton href="/programas/nuevo">Registrar programa</EnlaceBoton>}
      />

      <AvisoDeSegundoFactor />

      {!consulta.resultado ? (
        <Cargando mensaje="Cargando programas…" />
      ) : consulta.error !== undefined ? (
        <ErrorDeCarga
          titulo="No se pudieron cargar los programas"
          error={consulta.error}
          alReintentar={consulta.recargar}
          reintentando={consulta.actualizando}
        />
      ) : (
        <>
          {programas.length > 0 && (
            <div className="grid gap-4 sm:grid-cols-2 xl:grid-cols-4">
              <TarjetaKpi
                etiqueta="Presupuesto total"
                valor={monto(sumar(programas, "presupuestoTotal"))}
                detalle={`${programas.length} ${programas.length === 1 ? "programa" : "programas"}`}
              />
              <TarjetaKpi
                etiqueta="Comprometido"
                valor={monto(sumar(programas, "comprometido"))}
                detalle="Ofertas emitidas, becas sin desembolsar y renovaciones"
                acento="amarillo"
              />
              <TarjetaKpi
                etiqueta="Disponible"
                valor={monto(sumar(programas, "disponible"))}
                detalle={`Desembolsado: ${monto(sumar(programas, "desembolsado"))}`}
                acento="celeste"
              />
              <TarjetaKpi
                etiqueta="Cupo disponible"
                valor={`${sumar(programas, "cupoDisponible")} de ${sumar(programas, "cupo")}`}
                detalle="Plazas libres para nuevas ofertas"
                acento={sinPresupuesto.length ? "peligro" : "verde"}
              />
            </div>
          )}

          {sinPresupuesto.length > 0 && (
            <Alerta tono="alerta" titulo="Programas sin presupuesto disponible">
              {sinPresupuesto.map((programa) => programa.nombre).join(", ")} no{" "}
              {sinPresupuesto.length === 1 ? "puede" : "pueden"} comprometer nuevas ofertas hasta recibir aportes.
            </Alerta>
          )}

          {programas.length > 0 && (
            <div className="grid gap-4 sm:grid-cols-[minmax(0,1fr)_220px]">
              <Campo
                id="buscar-programa"
                etiqueta="Buscar programa"
                type="search"
                placeholder="Nombre del programa"
                value={busqueda}
                onChange={(evento) => setBusqueda(evento.target.value)}
              />
              <Campo
                id="filtrar-estado"
                etiqueta="Estado"
                elemento="seleccion"
                value={estado}
                onChange={(evento) => setEstado(evento.target.value as "" | EstadoPrograma)}
              >
                {FILTROS_DE_ESTADO.map((opcion) => (
                  <option key={opcion.valor} value={opcion.valor}>
                    {opcion.etiqueta}
                  </option>
                ))}
              </Campo>
            </div>
          )}

          <Tabla
            columnas={COLUMNAS}
            filas={filtrados}
            claveDeFila={(fila) => fila.programaId}
            estadoDeFila={(fila) => (fila.sinPresupuestoDisponible ? "alerta" : "normal")}
            mensajeVacio={
              programas.length === 0
                ? soloCoordinador
                  ? "No eres responsable de ningún programa."
                  : "Aún no hay programas registrados."
                : "Ningún programa coincide con la búsqueda."
            }
            detalleVacio={
              programas.length === 0
                ? soloCoordinador
                  ? "Cuando la Dirección te asigne un programa aparecerá aquí."
                  : esDireccion
                    ? "Registra el primer programa para empezar a configurarlo."
                    : undefined
                : "Prueba con otro nombre o estado."
            }
          />

          {ultimoCalculo && (
            <p className="text-pequeno text-neutro-texto-3" aria-live="polite">
              Cifras calculadas el {fechaYHora(ultimoCalculo)}. Se actualizan automáticamente cada 30 segundos
              {consulta.actualizando ? " · actualizando…" : "."}
            </p>
          )}
        </>
      )}
    </section>
  );
}
