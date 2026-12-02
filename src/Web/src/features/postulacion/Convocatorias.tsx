"use client";

import Link from "next/link";
import { useRouter } from "next/navigation";
import { useState } from "react";
import { ErrorDeApi } from "@/shared/api/errores";
import { useSesion } from "@/shared/auth/AuthContext";
import { Alerta, Boton, EstadoVacio } from "@/shared/ui";
import { formatearFecha } from "@/shared/utils";
import { apiPostulaciones, type Convocatoria, type Convocatorias, type DetalleConvocatoria, type MiPostulacion } from "./api";
import { useConsulta } from "./useConsulta";

function fecha(valor: string) {
  return formatearFecha(valor, { dateStyle: "medium", timeStyle: "short", timeZone: "America/Caracas" });
}

function Cobertura({ ciclo }: { ciclo: Convocatoria }) {
  if (ciclo.porcentajeCobertura !== null) return <>{ciclo.cobertura} · {ciclo.porcentajeCobertura}%</>;
  if (ciclo.montoCobertura !== null) return <>Monto fijo · {new Intl.NumberFormat("es-VE").format(ciclo.montoCobertura)}</>;
  return <>{ciclo.cobertura}</>;
}

function Universidades({ ciclo }: { ciclo: Convocatoria }) {
  return (
    <ul className="space-y-2">
      {ciclo.universidades.map((universidad) => (
        <li key={universidad.universidadId}>
          <p className="font-semibold">{universidad.nombre ?? "Universidad registrada"}</p>
          <p className="text-neutro-texto-2">
            {universidad.carreraIds.map((id) =>
              universidad.carreras?.find((carrera) => carrera.id === id)?.nombre ?? "Carrera registrada",
            ).join(", ")}
          </p>
        </li>
      ))}
    </ul>
  );
}

function ErrorDeCarga({ reintentar }: { reintentar: () => void }) {
  return (
    <Alerta tono="peligro" titulo="No se pudieron cargar las convocatorias">
      <Boton className="mt-2" variante="secundario" tamano="sm" onClick={reintentar}>Reintentar</Boton>
    </Alerta>
  );
}

export function ListadoDeConvocatorias() {
  const { resultado, reintentar } = useConsulta<Convocatorias>("/convocatorias");
  return (
    <main className="space-y-6">
      <h1 className="text-titulo-1">Convocatorias</h1>
      {!resultado ? <p role="status">Cargando convocatorias…</p> : "error" in resultado ? (
        <ErrorDeCarga reintentar={reintentar} />
      ) : (
        <>
          {resultado.datos.abiertas.length === 0 && <EstadoVacio mensaje="No hay convocatorias abiertas." />}
          {resultado.datos.abiertas.length > 0 && (
            <ul className="grid gap-4 md:grid-cols-2">
              {resultado.datos.abiertas.map((ciclo) => (
                <li key={ciclo.id} className="space-y-3 rounded-xl border border-neutro-borde bg-white p-5">
                  <h2 className="text-titulo-2">{ciclo.programa ?? "Convocatoria de beca"}</h2>
                  <p className="text-cuerpo">{ciclo.periodo} · <Cobertura ciclo={ciclo} /> · {ciclo.cupo} cupos</p>
                  <p className="text-cuerpo">Cierra el {fecha(ciclo.cierre)}</p>
                  <Universidades ciclo={ciclo} />
                  {ciclo.mensajeElegibilidad && <p className="text-cuerpo">{ciclo.mensajeElegibilidad}</p>}
                  <Link className="font-semibold text-marca-verde underline" href={`/convocatorias/${ciclo.id}`}>Ver convocatoria</Link>
                </li>
              ))}
            </ul>
          )}
          {resultado.datos.proximas.length > 0 && (
            <section className="space-y-3">
              <h2 className="text-titulo-2">Próximas aperturas</h2>
              <ul className="divide-y divide-neutro-borde rounded-xl border border-neutro-borde bg-white">
                {resultado.datos.proximas.map((ciclo) => (
                  <li key={ciclo.id} className="flex flex-wrap justify-between gap-2 p-4">
                    <span className="font-semibold">{ciclo.programa ?? "Convocatoria de beca"}</span>
                    <time dateTime={ciclo.apertura}>{fecha(ciclo.apertura)}</time>
                  </li>
                ))}
              </ul>
            </section>
          )}
        </>
      )}
    </main>
  );
}

function AccionDePostular({ ciclo }: { ciclo: DetalleConvocatoria }) {
  const { usuario } = useSesion();
  const router = useRouter();
  const [estado, setEstado] = useState<{ enviando: boolean; mensaje?: string; requierePerfil?: boolean }>({ enviando: false });

  async function iniciar() {
    setEstado({ enviando: true });
    try {
      const postulacion = await apiPostulaciones(usuario?.token)
        .enviarPost<MiPostulacion>(`/ciclos/${ciclo.id}/postulaciones`, null);
      router.push(`/postulacion/${encodeURIComponent(postulacion.id)}`);
    } catch (error) {
      if (error instanceof ErrorDeApi && error.codigo === "Postulacion.YaExisteEnElCiclo") {
        const existente = error.erroresPorCampo.postulacionId?.[0];
        if (existente) {
          router.push(`/postulacion/${encodeURIComponent(existente)}`);
          return;
        }
      }
      setEstado({
        enviando: false,
        mensaje: error instanceof ErrorDeApi ? error.mensaje : "No se pudo iniciar la postulación. Intenta nuevamente.",
        requierePerfil: error instanceof ErrorDeApi && error.codigo === "Postulacion.RequierePerfil",
      });
    }
  }

  if (ciclo.requierePerfil || estado.requierePerfil) {
    return (
      <Alerta titulo="Registra tu perfil para postular">
        <Link className="font-semibold underline" href={`/mi-perfil?convocatoria=${ciclo.id}`}>Ir a Mi perfil</Link>
      </Alerta>
    );
  }
  if (!usuario) return <Link className="font-semibold text-marca-verde underline" href="/login">Iniciar sesión</Link>;
  if (!ciclo.puedePostular) return null;
  return (
    <div className="space-y-3">
      <Boton onClick={iniciar} cargando={estado.enviando}>Postular</Boton>
      {estado.mensaje && <Alerta tono="peligro">{estado.mensaje}</Alerta>}
    </div>
  );
}

export function VistaDeConvocatoria({ id }: { id: string }) {
  const { resultado, reintentar } = useConsulta<DetalleConvocatoria>(`/convocatorias/${encodeURIComponent(id)}`);
  if (!resultado) return <main><p role="status">Cargando convocatoria…</p></main>;
  if ("error" in resultado) {
    const noDisponible = resultado.error instanceof ErrorDeApi && resultado.error.estado === 404;
    return (
      <main className="space-y-4">
        <Link className="font-semibold text-marca-verde underline" href="/convocatorias">Volver a convocatorias</Link>
        {noDisponible ? <EstadoVacio mensaje="Esta convocatoria ya no está disponible." /> : <ErrorDeCarga reintentar={reintentar} />}
      </main>
    );
  }
  const ciclo = resultado.datos;
  return (
    <main className="space-y-5">
      <Link className="font-semibold text-marca-verde underline" href="/convocatorias">Volver a convocatorias</Link>
      <article className="space-y-6 rounded-xl border border-neutro-borde bg-white p-5 md:p-8">
        <header className="space-y-2">
          <h1 className="text-titulo-1">{ciclo.programa ?? "Convocatoria de beca"}</h1>
          <p>{ciclo.periodo} · <Cobertura ciclo={ciclo} /> · {ciclo.cupo} cupos</p>
        </header>
        <dl className="grid gap-3 border-y border-neutro-borde py-4 sm:grid-cols-2">
          <div><dt className="font-semibold">Cierre</dt><dd>{fecha(ciclo.cierre)}</dd></div>
          <div><dt className="font-semibold">Límite de subsanación</dt><dd>{fecha(ciclo.limiteSubsanacion)}</dd></div>
        </dl>
        <section className="space-y-2"><h2 className="text-titulo-2">Universidades y carreras</h2><Universidades ciclo={ciclo} /></section>
        <section className="space-y-2">
          <h2 className="text-titulo-2">Documentos requeridos</h2>
          <ul className="list-disc space-y-1 pl-5">{ciclo.documentos.map((doc) => (
            <li key={doc.tipoDocumento}>{doc.tipoDocumento === "ConstanciaAcademica" ? "Constancia de inscripción o admisión" : doc.tipoDocumento} · {doc.obligatorio ? "Obligatorio" : "Opcional"}</li>
          ))}</ul>
        </section>
        {(ciclo.promedioMinimo !== null || ciclo.umbralIngreso !== null) && (
          <section className="space-y-2">
            <h2 className="text-titulo-2">Criterios adicionales</h2>
            {ciclo.promedioMinimo !== null && <p>Promedio mínimo de {ciclo.promedioMinimo}</p>}
            {ciclo.umbralIngreso !== null && <p>Umbral de ingreso familiar de {ciclo.umbralIngreso}</p>}
          </section>
        )}
        {ciclo.mensajeElegibilidad && <Alerta>{ciclo.mensajeElegibilidad}</Alerta>}
        <AccionDePostular key={ciclo.id} ciclo={ciclo} />
      </article>
    </main>
  );
}
