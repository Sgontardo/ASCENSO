"use client";
import Link from "next/link";
import { Tabla, EstadoVacio } from "@/shared/ui";
import { useCarga, useFuenteDeDesembolsos } from "../useDesembolsos";
function enlaceSeguro(valor: string) {
  const ruta = valor.replace(/^\{FRONTEND_URL\}/, "");
  try {
    const url = new URL(ruta, window.location.origin);
    if (url.origin === window.location.origin && url.pathname.startsWith("/seguimiento"))
      return url.pathname + url.search + url.hash;
  } catch {}
  return null;
}
export function AlertasDeSuspension() {
  const f = useFuenteDeDesembolsos();
  const { datos, aviso } = useCarga(() => f.alertas(), [f]);
  return (
    <section className="grid gap-5">
      <h1 className="text-titulo-1">Revisiones de suspensión</h1>
      {aviso ??
        (datos?.length ? (
          <Tabla
            filas={datos}
            claveDeFila={(a) => a.suspensionId}
            columnas={[
              { clave: "becario", encabezado: "Becario", render: (a) => a.nombreDelBecario },
              { clave: "programa", encabezado: "Programa", render: (a) => a.nombreDelPrograma },
              { clave: "motivo", encabezado: "Motivo", render: (a) => a.motivo },
              { clave: "dias", encabezado: "Días suspendida", render: (a) => a.diasSuspendida },
              { clave: "aviso", encabezado: "Aviso", render: (a) => a.numeroDeAviso },
              { clave: "fecha", encabezado: "Revisión", render: (a) => a.fechaDeRevision },
              {
                clave: "accion",
                encabezado: "Acción",
                render: (a) => {
                  const href = enlaceSeguro(a.enlace);
                  return (
                    <>
                      <p>{a.accionEsperada}</p>
                      {href ? (
                        <Link className="underline" href={href}>
                          Ver beca
                        </Link>
                      ) : (
                        "Enlace no disponible"
                      )}
                    </>
                  );
                },
              },
            ]}
          />
        ) : (
          <EstadoVacio mensaje="Sin revisiones pendientes" />
        ))}
    </section>
  );
}
