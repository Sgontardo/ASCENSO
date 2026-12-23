"use client";
import Link from "next/link";
import { useState } from "react";
import { Alerta, Boton, Campo, Tabla } from "@/shared/ui";
import { dinero, pagoFinanciero } from "../configuracion";
import { useCarga, useFuenteDeDesembolsos } from "../useDesembolsos";
import { mensaje } from "../errores";
import type { BecaPorProgramar, Calendario, Destinatario, Modalidad, Plan } from "../tipos";
import { InsigniaDeEstado } from "./InsigniaDeEstado";

export function Ampliacion({ id, actualizar }: { id: string; actualizar: (c: Calendario) => void }) {
  const f = useFuenteDeDesembolsos();
  const [error, setError] = useState("");
  const [ocupado, setOcupado] = useState(false);
  const [abierto, setAbierto] = useState(false);
  if (!abierto)
    return (
      <Boton variante="secundario" onClick={() => setAbierto(true)}>
        Agregar desembolso
      </Boton>
    );
  return (
    <form
      className="grid gap-3"
      onSubmit={async (e) => {
        e.preventDefault();
        if (ocupado) return;
        const d = new FormData(e.currentTarget);
        setOcupado(true);
        setError("");
        try {
          actualizar(
            await f.agregar(id, {
              fecha: String(d.get("fecha")),
              monto: Number(d.get("monto")),
              destinatario: d.get("destino") as Destinatario,
            }),
          );
          setAbierto(false);
        } catch (e) {
          setError(mensaje(e));
        } finally {
          setOcupado(false);
        }
      }}
    >
      <Campo
        id={"extra-" + id}
        name="monto"
        etiqueta="Monto adicional"
        type="number"
        min="0.01"
        step="0.01"
        required
      />
      <Campo id={"fecha-" + id} name="fecha" etiqueta="Fecha adicional" type="date" required />
      <Campo id={"destino-" + id} name="destino" etiqueta="Destinatario" elemento="seleccion">
        <option>Becario</option>
        <option>UniversidadAliada</option>
      </Campo>
      {error && <Alerta tono="peligro">{error}</Alerta>}
      <Boton disabled={ocupado} type="submit">
        Guardar desembolso
      </Boton>
      <Boton variante="secundario" disabled={ocupado} onClick={() => setAbierto(false)}>
        Cancelar
      </Boton>
    </form>
  );
}
export function BecasPorProgramar() {
  const f = useFuenteDeDesembolsos();
  const [periodo, setPeriodo] = useState("");
  const { datos, aviso, recargar } = useCarga(() => f.becasPorProgramar(periodo), [f, periodo]);
  const [modalidad, setModalidad] = useState<Modalidad>("Mensual");
  const [plan, setPlan] = useState<Plan & { beca: BecaPorProgramar }>();
  const [creado, setCreado] = useState<Calendario>();
  const [error, setError] = useState("");
  const [ocupado, setOcupado] = useState(false);
  async function proponer(beca: BecaPorProgramar) {
    setOcupado(true);
    setError("");
    setCreado(undefined);
    setPlan(undefined);
    try {
      const r = await f.proponer(beca.becaId, modalidad);
      setPlan({
        beca,
        modalidad: r.modalidad,
        desembolsos: r.desembolsos.map(({ fecha, monto, destinatarioTipo }) => ({
          fecha,
          monto,
          destinatario: destinatarioTipo,
        })),
      });
    } catch (e) {
      setError(mensaje(e));
    } finally {
      setOcupado(false);
    }
  }
  const total = plan?.desembolsos.reduce((s, c) => s + Math.round(c.monto * 100), 0) ?? 0;
  const excede = plan && total > Math.round(plan.beca.montoAprobadoDelPeriodo * 100);
  return (
    <section className="grid min-w-0 gap-4">
      <form
        className="flex flex-wrap items-end gap-3"
        onSubmit={(e) => {
          e.preventDefault();
          setPeriodo(String(new FormData(e.currentTarget).get("periodo")));
          setPlan(undefined);
          setCreado(undefined);
          setError("");
        }}
      >
        <Campo id="periodo" name="periodo" etiqueta="Periodo" placeholder="2026-1" />
        <Boton variante="secundario" type="submit" disabled={ocupado}>
          Filtrar
        </Boton>
        <Campo
          elemento="seleccion"
          id="modalidad"
          etiqueta="Modalidad"
          value={modalidad}
          disabled={ocupado}
          onChange={(e) => {
            setModalidad(e.target.value as Modalidad);
            setPlan(undefined);
          }}
        >
          <option>Mensual</option>
          <option value="PorSemestre">Por semestre</option>
          <option value="PagoDirectoALaUniversidad">Pago directo a la universidad</option>
        </Campo>
      </form>
      {aviso ?? (
        <Tabla
          filas={datos ?? []}
          mensajeVacio="Sin becas por programar"
          columnas={[
            {
              clave: "beca",
              encabezado: "Beca",
              render: (b) => (
                <>
                  <p>{b.becaId}</p>
                  <Link className="underline" href={pagoFinanciero(b.becarioId)}>
                    Modificar datos de pago
                  </Link>
                </>
              ),
            },
            { clave: "periodo", encabezado: "Periodo", render: (b) => b.periodo },
            { clave: "monto", encabezado: "Aprobado", render: (b) => dinero(b.montoAprobadoDelPeriodo, b.moneda) },
            {
              clave: "accion",
              encabezado: "Programación",
              render: (b) => (
                <>
                  {!b.tieneDatosDePago && <Alerta tono="alerta">Sin datos de pago del becario</Alerta>}
                  <Boton
                    disabled={ocupado || (!b.tieneDatosDePago && modalidad !== "PagoDirectoALaUniversidad")}
                    onClick={() => proponer(b)}
                  >
                    Generar propuesta
                  </Boton>
                </>
              ),
            },
          ]}
        />
      )}
      {plan && (
        <form
          className="grid gap-4 rounded-xl bg-neutro-superficie p-5"
          onSubmit={async (e) => {
            e.preventDefault();
            if (ocupado || excede) return;
            setOcupado(true);
            setError("");
            try {
              setCreado(
                await f.programar(plan.beca.becaId, { modalidad: plan.modalidad, desembolsos: plan.desembolsos }),
              );
              setPlan(undefined);
              recargar();
            } catch (e) {
              setError(mensaje(e));
            } finally {
              setOcupado(false);
            }
          }}
        >
          <h2 className="text-titulo-2">Propuesta · {plan.beca.periodo}</h2>
          {plan.desembolsos.map((d, i) => {
            const editar = (cambio: Partial<typeof d>) =>
              setPlan({
                ...plan,
                desembolsos: plan.desembolsos.map((c, j) => (i === j ? { ...c, ...cambio } : c)),
              });
            return (
              <div key={i} className="grid items-end gap-3 md:grid-cols-3">
                <Campo
                  id={"m" + i}
                  etiqueta={"Monto " + (i + 1)}
                  type="number"
                  min="0.01"
                  step="0.01"
                  required
                  value={d.monto || ""}
                  onChange={(e) => editar({ monto: Number(e.target.value) })}
                />
                <Campo
                  id={"f" + i}
                  etiqueta={"Fecha " + (i + 1)}
                  type="date"
                  required
                  value={d.fecha}
                  onChange={(e) => editar({ fecha: e.target.value })}
                />
                <p>{d.destinatario}</p>
              </div>
            );
          })}
          <p>
            Total {dinero(total / 100, plan.beca.moneda)} · Tope{" "}
            {dinero(plan.beca.montoAprobadoDelPeriodo, plan.beca.moneda)}
          </p>
          {excede && <Alerta tono="peligro">El total excede el máximo disponible.</Alerta>}
          <Boton type="submit" disabled={ocupado || excede || !plan.desembolsos.length}>
            Confirmar calendario
          </Boton>
        </form>
      )}
      {error && <Alerta tono="peligro">{error}</Alerta>}
      {creado && (
        <>
          <h2 className="text-titulo-2">Calendario creado</h2>
          {creado.desembolsos.map((d) => (
            <p key={d.id}>
              {d.fecha} · {dinero(d.monto, d.moneda)} · {d.destinatarioTipo} <InsigniaDeEstado estado={d.estado} />
            </p>
          ))}
          <Ampliacion id={creado.becaId} actualizar={setCreado} />
        </>
      )}
    </section>
  );
}
