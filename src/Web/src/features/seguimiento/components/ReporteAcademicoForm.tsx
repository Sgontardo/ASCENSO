"use client";
import { useState } from "react";
import { Alerta, Boton, Campo } from "@/shared/ui";
import { ErrorDeApi } from "@/shared/api";
import { useFuenteDeSeguimiento, useCarga } from "../useSeguimiento";
import { adjuntar, formatos } from "../archivos";
import { mensaje } from "../errores";
import { texto } from "../configuracion";
import type { Acuse, Formulario } from "../tipos";
import { Periodo } from "./Periodo";

function construir(form: HTMLFormElement, b: Formulario) {
  const campos = new FormData(form),
    datos = new FormData();
  datos.set("becaId", b.becaId);
  datos.set("periodo", b.periodo);
  const base = b.certificado
    ? {}
    : {
        promedio: Number(campos.get("promedio")),
        aprobadas: Number(campos.get("aprobadas")),
        reprobadas: Number(campos.get("reprobadas")),
      };
  if (!b.certificado) for (const k of ["notas", "inscripcion"]) adjuntar(form, datos, k, k, true);
  const valores = new Map<string, string>();
  b.condiciones.forEach((c, i) => {
    const k = "condicion" + i;
    if (c.tipoDeDato === 3) adjuntar(form, datos, k, c.nombre, c.obligatoria);
    else if (texto(campos, k)) valores.set(c.nombre, texto(campos, k));
  });
  datos.set(
    "datos",
    JSON.stringify({
      ...base,
      matricula: b.requiereMatricula ? texto(campos, "matricula") : undefined,
      valores: Object.fromEntries(valores),
    }),
  );
  return datos;
}
export function ReporteAcademicoForm() {
  return (
    <>
      <h1 className="text-titulo-1">Reporte académico</h1>
      <Periodo>{(id, p) => <Entrega id={id} periodo={p} />}</Periodo>
    </>
  );
}
function Entrega({ id, periodo }: { id: string; periodo: string }) {
  const f = useFuenteDeSeguimiento();
  const { datos: b, aviso, recargar } = useCarga(() => f.formulario(id, periodo), [f, id, periodo]);
  const [acuse, setAcuse] = useState<Acuse>();
  const [error, setError] = useState("");
  const [ocupado, setOcupado] = useState(false);
  if (!b || aviso) return aviso;
  const bloqueado = !!b.reporteId && !b.puedeCorregir;
  const valores = b.certificado ?? b.vigente;
  return (
    <>
      <p>
        Periodo {periodo} · Fecha límite {b.fechaLimiteDeEntrega}
      </p>
      {acuse && (
        <Alerta tono="exito">
          Reporte {acuse.reporteId} · Versión {acuse.version} · {acuse.estado} ·{" "}
          {acuse.entregaTardia ? "Entrega tardía" : "Entrega a tiempo"}
        </Alerta>
      )}
      {b.certificado && (
        <Alerta tono="info">Datos certificados por la universidad. Completa solo la información pendiente.</Alerta>
      )}
      <form
        className="grid gap-4 rounded-xl bg-neutro-superficie p-5"
        onSubmit={async (e) => {
          e.preventDefault();
          if (ocupado || bloqueado) return;
          setOcupado(true);
          setError("");
          try {
            const d = construir(e.currentTarget, b);
            setAcuse(await f.entregar(d, b.reporteId ?? undefined));
            recargar();
          } catch (e) {
            setError(
              e instanceof ErrorDeApi && e.estado === 409
                ? "La versión cambió. Consulta el reporte actualizado antes de corregir."
                : mensaje(e),
            );
          } finally {
            setOcupado(false);
          }
        }}
      >
        <fieldset className="grid gap-4 md:grid-cols-2" disabled={ocupado || bloqueado}>
          {(["promedio", "aprobadas", "reprobadas"] as const).map((k) => (
            <Campo
              key={k}
              id={k}
              name={k}
              etiqueta={k[0].toUpperCase() + k.slice(1)}
              type="number"
              disabled={!!b.certificado}
              defaultValue={valores?.[k] ?? ""}
              min={k === "promedio" ? b.escalaMinima : 0}
              max={k === "promedio" ? b.escalaMaxima : undefined}
              step={k === "promedio" ? "any" : 1}
              required
            />
          ))}
          <Campo
            id="matricula"
            name="matricula"
            etiqueta="Matrícula"
            elemento="seleccion"
            required
            disabled={!b.requiereMatricula}
            defaultValue={valores?.matricula ?? b.vigente?.matricula ?? ""}
          >
            <option value="">Seleccionar</option>
            {(!b.certificado || !b.requiereMatricula) && <option>Inscrito</option>}
            <option>NoInscrito</option>
            <option>Retirado</option>
          </Campo>
          {!b.certificado && (
            <>
              <Campo id="notas" name="notas" etiqueta="Notas" type="file" accept={formatos} />
              <Campo id="inscripcion" name="inscripcion" etiqueta="Inscripción" type="file" accept={formatos} />
            </>
          )}
          {b.condiciones.map((c, i) => {
            const k = "condicion" + i;
            const props = { id: k, name: k, etiqueta: c.nombre };
            const previo = b.vigente?.valores[c.nombre] ?? "";
            if (c.tipoDeDato === 3)
              return (
                <Campo
                  key={k}
                  {...props}
                  type="file"
                  accept={formatos}
                  ayuda={c.obligatoria ? "Archivo obligatorio" : "Opcional"}
                />
              );
            if (c.tipoDeDato === 2)
              return (
                <Campo key={k} {...props} elemento="seleccion" required={c.obligatoria} defaultValue={previo}>
                  <option value="">Seleccionar</option>
                  <option value="true">Sí</option>
                  <option value="false">No</option>
                </Campo>
              );
            return (
              <Campo
                key={k}
                {...props}
                type={c.tipoDeDato === 1 ? "number" : "text"}
                step={c.tipoDeDato === 1 ? "any" : undefined}
                required={c.obligatoria}
                defaultValue={previo}
                ayuda={[
                  c.minimo != null ? "Mínimo de referencia " + c.minimo : "",
                  c.maximo != null ? "Máximo de referencia " + c.maximo : "",
                ]
                  .filter(Boolean)
                  .join(" · ")}
              />
            );
          })}
        </fieldset>
        {error && (
          <Alerta tono="peligro">
            {error}{" "}
            <Boton variante="secundario" onClick={recargar}>
              Recargar
            </Boton>
          </Alerta>
        )}
        {bloqueado ? (
          <Alerta tono="info">Este reporte ya no admite correcciones.</Alerta>
        ) : (
          <Boton disabled={ocupado} type="submit">
            {b.reporteId ? "Corregir reporte" : "Entregar reporte"}
          </Boton>
        )}
      </form>
    </>
  );
}
