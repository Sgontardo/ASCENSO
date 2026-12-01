"use client";

import { useState, type FormEvent } from "react";

import { Alerta, Boton, Campo, Insignia, Tabla, type ColumnaTabla, type TonoInsignia } from "@/shared/ui";

import { esError, esNoEncontrado, mensajeDeError } from "./errores";
import { errorDelArchivoFirmado, ETIQUETA_ESTADO_COMPROMISO } from "./modeloDeCompromiso";
import { Cargando, Dato, EncabezadoDePagina, ErrorDeCarga, fechaYHora, Seccion } from "./piezas";
import type { EstadoCompromiso, VersionDelCompromiso } from "./tipos";
import { useConsultaDeProgramas, useFuenteDeProgramas } from "./useProgramas";

const TONO_ESTADO: Record<EstadoCompromiso, TonoInsignia> = {
  Pendiente: "alerta",
  EnRevision: "info",
  Aprobado: "exito",
  Rechazado: "peligro",
};

const COLUMNAS_VERSIONES: ColumnaTabla<VersionDelCompromiso>[] = [
  { clave: "numero", encabezado: "Versión", render: (fila) => `Versión ${fila.numero}` },
  { clave: "cargada", encabezado: "Cargada el", render: (fila) => fechaYHora(fila.cargadaEn) },
  {
    clave: "resultado",
    encabezado: "Resultado",
    render: (fila) =>
      fila.resultado === "Aprobada" ? (
        <Insignia tono="exito">Aprobada</Insignia>
      ) : fila.resultado === "Rechazada" ? (
        <Insignia tono="peligro">Rechazada</Insignia>
      ) : (
        <Insignia tono="info">En revisión</Insignia>
      ),
  },
  { clave: "motivo", encabezado: "Motivo", render: (fila) => fila.motivoDeRechazo ?? "—" },
];

function guardarArchivo(contenido: Blob, nombre: string) {
  const url = URL.createObjectURL(contenido);
  const enlace = document.createElement("a");
  enlace.href = url;
  enlace.download = nombre;
  document.body.appendChild(enlace);
  enlace.click();
  enlace.remove();
  setTimeout(() => URL.revokeObjectURL(url), 0);
}

/** HU-37: el becario descarga el compromiso, lo firma y lo carga; ve el resultado de cada versión. */
export function MiCompromiso({ becaId }: { becaId: string }) {
  const fuente = useFuenteDeProgramas();
  const compromiso = useConsultaDeProgramas(`compromiso:${becaId}`, (f) =>
    f.obtenerCompromiso(becaId).then((datos) => ({
      ...datos,
      plazoVencido: new Date(datos.fechaLimiteDeEntrega).getTime() < Date.now(),
    })),
  );
  const [archivo, setArchivo] = useState<File | null>(null);
  const [errorDeArchivo, setErrorDeArchivo] = useState<string>();
  const [cargando, setCargando] = useState(false);
  const [descargando, setDescargando] = useState(false);
  const [aviso, setAviso] = useState<{ tono: "exito" | "peligro"; texto: string }>();
  const [intentoDeCarga, setIntentoDeCarga] = useState(0);

  if (!compromiso.resultado) return <Cargando mensaje="Cargando tu compromiso…" />;
  if (compromiso.error !== undefined) {
    return (
      <section className="flex max-w-3xl flex-col gap-4">
        <EncabezadoDePagina etiqueta="Mi beca" titulo="Compromiso del becario" />
        {esNoEncontrado(compromiso.error) ? (
          <Alerta tono="info" titulo="Tu programa no exige compromiso firmado">
            Tu beca no requiere este paso y no bloquea tus desembolsos.
          </Alerta>
        ) : esError(compromiso.error, "Compromiso.NoEsDelBecario") ? (
          <Alerta tono="peligro">Este compromiso pertenece a otra beca.</Alerta>
        ) : (
          <ErrorDeCarga
            titulo="No se pudo cargar tu compromiso"
            error={compromiso.error}
            alReintentar={compromiso.recargar}
            reintentando={compromiso.actualizando}
          />
        )}
      </section>
    );
  }

  const datos = compromiso.datos!;
  const admiteCarga = datos.estado === "Pendiente" || datos.estado === "Rechazado";
  const plazoVencido = admiteCarga && datos.plazoVencido;

  async function descargar() {
    setDescargando(true);
    try {
      guardarArchivo(await fuente.descargarCompromiso(becaId), `compromiso-${becaId}.pdf`);
    } catch (error) {
      setAviso({ tono: "peligro", texto: mensajeDeError(error, "No se pudo descargar el compromiso.") });
    } finally {
      setDescargando(false);
    }
  }

  async function cargar(evento: FormEvent<HTMLFormElement>) {
    evento.preventDefault();
    const error = errorDelArchivoFirmado(archivo);
    setErrorDeArchivo(error);
    if (error) return;
    setCargando(true);
    setAviso(undefined);
    try {
      const resultado = await fuente.cargarCompromisoFirmado(becaId, archivo!);
      setAviso({ tono: "exito", texto: `Cargaste la versión ${resultado.numeroDeVersion}. El Coordinador del programa la revisará.` });
      setArchivo(null);
      setIntentoDeCarga((anterior) => anterior + 1);
      compromiso.recargar();
    } catch (fallo) {
      setAviso({ tono: "peligro", texto: mensajeDeError(fallo, "No se pudo cargar el compromiso. Intenta nuevamente.") });
    } finally {
      setCargando(false);
    }
  }

  return (
    <section className="flex max-w-3xl flex-col gap-6">
      <EncabezadoDePagina
        etiqueta="Mi beca"
        titulo="Compromiso del becario"
        descripcion="Tus desembolsos se habilitan cuando el Coordinador aprueba el compromiso firmado."
      >
        <div>
          <Insignia tono={TONO_ESTADO[datos.estado]}>{ETIQUETA_ESTADO_COMPROMISO[datos.estado]}</Insignia>
        </div>
      </EncabezadoDePagina>

      {aviso && <Alerta tono={aviso.tono}>{aviso.texto}</Alerta>}
      {datos.estado === "Rechazado" && datos.motivoDelUltimoRechazo && (
        <Alerta tono="peligro" titulo="El Coordinador rechazó tu compromiso">
          {datos.motivoDelUltimoRechazo} Corrígelo y carga una versión nueva.
        </Alerta>
      )}
      {datos.estado === "EnRevision" && (
        <Alerta tono="info">Tu compromiso está En revisión. No puedes cargar otra versión hasta que el Coordinador decida.</Alerta>
      )}
      {datos.estado === "Aprobado" && <Alerta tono="exito">Tu compromiso fue aprobado y tu beca quedó habilitada para desembolsos.</Alerta>}
      {plazoVencido && (
        <Alerta tono="alerta" titulo="El plazo de entrega venció">
          Todavía puedes cargarlo; el Coordinador del programa ya fue alertado.
        </Alerta>
      )}

      <Seccion titulo="Estado">
        <dl className="grid gap-4 sm:grid-cols-3">
          <Dato etiqueta="Compromiso">{ETIQUETA_ESTADO_COMPROMISO[datos.estado]}</Dato>
          <Dato etiqueta="Fecha límite de entrega">{fechaYHora(datos.fechaLimiteDeEntrega)}</Dato>
          <Dato etiqueta="Desembolsos">{datos.habilitaDesembolsos ? "Habilitados" : "Bloqueados hasta la aprobación"}</Dato>
        </dl>
      </Seccion>

      {admiteCarga && (
        <Seccion titulo="Firma y carga" descripcion="Descarga el compromiso con tus datos, fírmalo y cárgalo en PDF, JPG o PNG (hasta 10 MB).">
          <div>
            <Boton variante="secundario" cargando={descargando} onClick={() => void descargar()}>
              Descargar compromiso (PDF)
            </Boton>
          </div>
          <form className="flex flex-col gap-3 sm:flex-row sm:items-end" onSubmit={cargar} noValidate>
            <div className="flex-1">
              <Campo
                key={intentoDeCarga}
                id="compromiso-firmado"
                etiqueta="Compromiso firmado"
                type="file"
                accept="application/pdf,image/jpeg,image/png"
                onChange={(evento) => {
                  setArchivo(evento.target.files?.[0] ?? null);
                  setErrorDeArchivo(undefined);
                }}
                error={errorDeArchivo}
              />
            </div>
            <Boton type="submit" cargando={cargando}>
              Cargar compromiso firmado
            </Boton>
          </form>
        </Seccion>
      )}

      <Seccion titulo="Versiones cargadas" descripcion="Las versiones anteriores se conservan.">
        <Tabla
          columnas={COLUMNAS_VERSIONES}
          filas={[...datos.versiones].reverse()}
          claveDeFila={(fila) => fila.numero}
          mensajeVacio="Aún no has cargado el compromiso."
        />
      </Seccion>
    </section>
  );
}
