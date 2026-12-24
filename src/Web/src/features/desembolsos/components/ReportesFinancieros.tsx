"use client";
import { useEffect, useState } from "react";
import { Alerta, Boton, Campo, EstadoVacio, Tabla, TarjetaKpi } from "@/shared/ui";
import { useSesion } from "@/shared/auth";
import { dinero, intervaloReporte, limiteReporte } from "../configuracion";
import { useCarga, useFuenteDeDesembolsos } from "../useDesembolsos";
import type { Reporte, FilaFinanciera, Formato } from "../tipos";
import { mensaje } from "../errores";

function Cifras({ fila }: { fila: FilaFinanciera }) {
  const { presupuesto: p, local: l, disponible } = fila;
  const importe = (m: number) => dinero(m, p.moneda);
  const estados = Object.entries(l.becasPorEstadoActual).map(([estado, n]) => ({
    estado,
    cantidad: String(n),
    tipo: "Becas",
  }));
  const saldos = Object.entries(l.pendientePorEstado).map(([estado, n]) => ({
    estado,
    cantidad: importe(n),
    tipo: "Pendiente",
  }));
  return (
    <section className="grid gap-3">
      <h2 className="text-titulo-2">
        {p.nombre} · {p.periodo}
      </h2>
      <div className="grid gap-3 md:grid-cols-2 xl:grid-cols-4">
        <TarjetaKpi etiqueta="Total" valor={importe(p.total)} acento="celeste" />
        <TarjetaKpi etiqueta="Comprometido" valor={importe(p.comprometido)} acento="amarillo" />
        <TarjetaKpi etiqueta="Desembolsado" valor={importe(l.desembolsado)} />
        <TarjetaKpi
          etiqueta="Disponible"
          valor={importe(disponible)}
          acento={disponible < 0 ? "peligro" : "verde"}
        />
      </div>
      <Tabla
        filas={[...estados, ...saldos]}
        columnas={[
          { clave: "tipo", encabezado: "Concepto", render: (r) => r.tipo },
          { clave: "estado", encabezado: "Estado", render: (r) => r.estado },
          { clave: "cantidad", encabezado: "Valor", render: (r) => r.cantidad },
        ]}
      />
      <p>
        Por resolver · {l.pendientesDeResolver} desembolsos · {importe(l.montoPorResolver)}
      </p>
    </section>
  );
}
function Seguimiento({ inicial }: { inicial: Reporte }) {
  const f = useFuenteDeDesembolsos();
  const { modo } = useSesion();
  const [r, setReporte] = useState(inicial);
  const [intentos, setIntentos] = useState(0);
  const [error, setError] = useState("");
  const [ocupado, setOcupado] = useState(false);
  const [url, setUrl] = useState("");
  const generando = r.estado === "Generando reporte";
  useEffect(() => {
    if (!url) return;
    const expiracion = setTimeout(() => setUrl(""), 15 * 60 * 1000);
    return () => clearTimeout(expiracion);
  }, [url]);
  useEffect(() => {
    if (!generando || intentos >= limiteReporte || error || ocupado) return;
    let vigente = true;
    const reloj = setTimeout(async () => {
      try {
        const respuesta = await f.estadoReporte(r.id);
        if (vigente) {
          setReporte(respuesta);
          setIntentos((n) => n + 1);
        }
      } catch (e) {
        if (vigente) setError(mensaje(e));
      }
    }, intervaloReporte);
    return () => {
      vigente = false;
      clearTimeout(reloj);
    };
  }, [f, r.id, generando, intentos, error, ocupado]);
  async function consultar(archivo: boolean) {
    setOcupado(true);
    setError("");
    try {
      if (archivo) {
        setUrl("");
        const respuesta = await f.archivo(r.id);
        const enlace = respuesta.url;
        if (
          enlace &&
          (/^https:\/\//i.test(enlace) ||
            (process.env.NODE_ENV !== "production" && /^http:\/\/(localhost|127\.0\.0\.1)(:\d+)?\//i.test(enlace)) ||
            (modo === "simulado" && /^data:application\/pdf;base64,|^data:text\/csv;/.test(enlace)))
        )
          setUrl(enlace);
        else setError("El enlace de descarga no está disponible.");
      } else setReporte(await f.estadoReporte(r.id));
    } catch (e) {
      setError(mensaje(e));
    } finally {
      setOcupado(false);
    }
  }
  return (
    <section className="grid gap-5" aria-live="polite">
      {error && <Alerta tono="peligro">{error}</Alerta>}
      {generando ? (
        <>
          <p>Generando reporte</p>
          {intentos >= limiteReporte && <p>Consulta el estado manualmente para continuar.</p>}
          <Boton disabled={ocupado} onClick={() => consultar(false)}>
            Actualizar estado
          </Boton>
        </>
      ) : r.estado === "Sin datos" ? (
        <EstadoVacio mensaje="Sin datos para los filtros seleccionados" />
      ) : r.estado === "Completado" ? (
        <>
          {r.fechaDeCorte && <p>Fecha de corte · {new Date(r.fechaDeCorte).toLocaleString()}</p>}
          {r.filas?.map((fila) => (
            <Cifras key={fila.presupuesto.programaId + fila.presupuesto.periodo} fila={fila} />
          ))}
          {r.criterios.exportar && (
            <>
              <Boton disabled={ocupado} onClick={() => consultar(true)}>
                Obtener enlace
              </Boton>
              {url && (
                <a
                  className="text-marca-verde underline"
                  download={"reporte." + r.criterios.formato?.toLowerCase()}
                  referrerPolicy="no-referrer"
                  href={url}
                >
                  Descargar {r.criterios.formato}
                </a>
              )}
            </>
          )}
        </>
      ) : (
        <Alerta tono="peligro">No se pudo generar el reporte.</Alerta>
      )}
    </section>
  );
}
export function ReportesFinancieros() {
  const f = useFuenteDeDesembolsos();
  const { usuario } = useSesion();
  const permite = !!usuario?.roles.some((r) => r === "AdministradorFinanciero" || r === "Direccion");
  const { datos, aviso } = useCarga(async () => {
    const [programas, periodos, donantes] = await Promise.all([
      f.programas(),
      f.periodos(),
      permite ? f.donantes() : Promise.resolve([]),
    ]);
    const unicos = new Map<string, string>();
    for (const { codigo } of periodos) {
      const m = /^(\d{4})-([1-9]|IV|I{1,3})$/.exec(codigo);
      if (m) unicos.set(m[1] + "-" + (Number(m[2]) || ["", "I", "II", "III", "IV"].indexOf(m[2])), codigo);
    }
    return { programas, periodos: Array.from(unicos.values()), donantes };
  }, [f, permite]);
  const [reporte, setReporte] = useState<Reporte>();
  const [error, setError] = useState("");
  const [ocupado, setOcupado] = useState(false);
  async function generar(form: HTMLFormElement, formato: Formato | null) {
    const campos = new FormData(form);
    const periodos = campos.getAll("periodo").map(String);
    const programas = Array.from(new Set(campos.getAll("programa").map(String)));
    if (!periodos.length) {
      setError("Selecciona al menos un periodo.");
      return;
    }
    setError("");
    setOcupado(true);
    setReporte(undefined);
    try {
      setReporte(
        await f.generar({
          periodos,
          programas: programas.length ? programas : null,
          donante: permite ? String(campos.get("donante") || "") || null : null,
          exportar: !!formato,
          formato,
        }),
      );
    } catch (e) {
      setError(mensaje(e));
    } finally {
      setOcupado(false);
    }
  }
  return (
    <section className="grid min-w-0 gap-5">
      <h1 className="text-titulo-1">Reportes financieros</h1>
      {aviso ??
        (datos && (
          <form
            className="grid gap-4 rounded-xl border border-neutro-borde bg-neutro-superficie p-5"
            onSubmit={(e) => {
              e.preventDefault();
              if (ocupado) return;
              const boton = (e.nativeEvent as SubmitEvent).submitter as HTMLButtonElement | null;
              generar(e.currentTarget, (boton?.value || null) as Formato | null);
            }}
          >
            <fieldset className="grid gap-2">
              <legend className="text-cuerpo-fuerte">Programas · deja vacío para incluir todos</legend>
              {datos.programas.map((p) => (
                <label key={p.programaId}>
                  <input name="programa" type="checkbox" value={p.programaId} /> {p.nombre}
                </label>
              ))}
            </fieldset>
            <fieldset className="flex flex-wrap gap-3">
              <legend className="text-cuerpo-fuerte">Periodos</legend>
              {datos.periodos.map((p) => (
                <label key={p}>
                  <input name="periodo" type="checkbox" value={p} /> {p}
                </label>
              ))}
            </fieldset>
            {permite && (
              <Campo id="donante" name="donante" etiqueta="Donante" elemento="seleccion">
                <option value="">Todos</option>
                {datos.donantes.map((d) => (
                  <option key={d.id} value={d.id}>
                    {d.nombre}
                  </option>
                ))}
              </Campo>
            )}
            <div className="flex flex-wrap gap-2">
              <Boton type="submit" disabled={ocupado}>
                Generar reporte
              </Boton>
              {["CSV", "PDF"].map((tipo) => (
                <Boton type="submit" variante="secundario" key={tipo} value={tipo} disabled={ocupado}>
                  Exportar {tipo}
                </Boton>
              ))}
            </div>
          </form>
        ))}
      {error && <Alerta tono="peligro">{error}</Alerta>}
      {ocupado && <p role="status">Solicitando reporte…</p>}
      {reporte && <Seguimiento key={reporte.id} inicial={reporte} />}
    </section>
  );
}
