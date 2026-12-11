"use client";

import { useCallback, useState } from "react";

import { Alerta } from "@/shared/ui/Alerta";
import { Boton } from "@/shared/ui/Boton";
import { Insignia } from "@/shared/ui/Insignia";
import { Modal } from "@/shared/ui/Modal";
import { Tabla, type ColumnaTabla } from "@/shared/ui/Tabla";

import { useApiDeIdentidad, type ApiDeIdentidad } from "../api/identidadApi";
import {
  PERMISOS,
  type CatalogoDePermisosDto,
  type TipoDeUsuarioDto,
  type VistaPreviaDePermisosDto,
} from "../tipos";
import { esSegundoFactorRequerido, mensajeDeError } from "../utils/errores";
import { etiquetaDePermiso } from "../utils/permisos";
import { useCargaInicial } from "../utils/useCargaInicial";
import { usePermisosDeLaSesion } from "../utils/usePermisosDeLaSesion";
import { EditorDeTipoDeUsuario } from "./EditorDeTipoDeUsuario";
import { VerificacionEnDosPasosRequerida } from "./VerificacionEnDosPasosRequerida";

const CATALOGO_VACIO: CatalogoDePermisosDto = { permisos: [], incompatibles: [] };

type Dialogo =
  | { clase: "alta" }
  | { clase: "edicion"; tipo: TipoDeUsuarioDto; propuesta?: { permisos: string[]; vista: VistaPreviaDePermisosDto } }
  | { clase: "eliminar"; tipo: TipoDeUsuarioDto };

/** HU-76: la Dirección crea tipos de usuario y decide qué operaciones puede hacer cada uno. */
export function GestionTiposDeUsuario({ api: apiInyectada }: { api?: ApiDeIdentidad }) {
  const apiDeSesion = useApiDeIdentidad();
  const api = apiInyectada ?? apiDeSesion;
  // HU-77: los botones de gestión solo aparecen con el permiso; el servidor lo verifica igual en cada operación.
  const puedeGestionar = usePermisosDeLaSesion(api).tiene(PERMISOS.GestionarTiposDeUsuario);

  const [tipos, setTipos] = useState<TipoDeUsuarioDto[]>([]);
  const [catalogo, setCatalogo] = useState<CatalogoDePermisosDto>(CATALOGO_VACIO);
  const [cargando, setCargando] = useState(true);
  const [error, setError] = useState<string | null>(null);
  const [aviso, setAviso] = useState<string | null>(null);
  const [sinSegundoFactor, setSinSegundoFactor] = useState(false);

  const [dialogo, setDialogo] = useState<Dialogo | null>(null);
  const [errorDelDialogo, setErrorDelDialogo] = useState<string | null>(null);
  const [enviando, setEnviando] = useState(false);

  const atenderError = useCallback((causa: unknown, enDialogo = false) => {
    if (esSegundoFactorRequerido(causa)) {
      setSinSegundoFactor(true);
      return;
    }
    if (enDialogo) setErrorDelDialogo(mensajeDeError(causa));
    else setError(mensajeDeError(causa));
  }, []);

  const cargar = useCallback(async () => {
    setCargando(true);
    try {
      const [lista, permisos] = await Promise.all([
        api.listarTiposDeUsuario(),
        api.obtenerCatalogoDePermisos(),
      ]);
      setTipos(lista);
      setCatalogo(permisos);
      setError(null);
    } catch (causa) {
      atenderError(causa);
    } finally {
      setCargando(false);
    }
  }, [api, atenderError]);

  useCargaInicial(cargar);

  function abrir(nuevo: Dialogo) {
    setDialogo(nuevo);
    setErrorDelDialogo(null);
    setEnviando(false);
    setAviso(null);
  }

  function cerrar() {
    setDialogo(null);
    setEnviando(false);
  }

  async function intentar(accion: () => Promise<void>) {
    setEnviando(true);
    setErrorDelDialogo(null);
    try {
      await accion();
    } catch (causa) {
      atenderError(causa, true);
    } finally {
      setEnviando(false);
    }
  }

  function crear(nombre: string, permisos: string[]) {
    void intentar(async () => {
      const creado = await api.crearTipoDeUsuario(nombre, permisos);
      setAviso(`El tipo "${creado.nombre}" ya está disponible para asignar a usuarios.`);
      cerrar();
      await cargar();
    });
  }

  function revisar(tipo: TipoDeUsuarioDto, permisos: string[]) {
    void intentar(async () => {
      const vista = await api.previsualizarPermisos(tipo.codigo, permisos);
      setDialogo({ clase: "edicion", tipo, propuesta: { permisos, vista } });
    });
  }

  function confirmar(tipo: TipoDeUsuarioDto, permisos: string[]) {
    void intentar(async () => {
      await api.cambiarPermisos(tipo.codigo, permisos);
      setAviso(
        `Permisos de "${tipo.nombre}" actualizados; rigen desde la siguiente operación de sus usuarios.`,
      );
      cerrar();
      await cargar();
    });
  }

  function eliminar(tipo: TipoDeUsuarioDto) {
    void intentar(async () => {
      await api.eliminarTipoDeUsuario(tipo.codigo);
      setAviso(`El tipo "${tipo.nombre}" se eliminó.`);
      cerrar();
      await cargar();
    });
  }

  if (sinSegundoFactor) return <VerificacionEnDosPasosRequerida />;

  const columnas: ColumnaTabla<TipoDeUsuarioDto>[] = [
    {
      clave: "tipo",
      encabezado: "Tipo",
      render: (t) => (
        <div className="flex flex-col items-start gap-1">
          <span className="text-cuerpo-fuerte">{t.nombre}</span>
          {t.esBase && <Insignia tono="info">Base</Insignia>}
        </div>
      ),
    },
    {
      clave: "permisos",
      encabezado: "Permisos",
      render: (t) => (
        <ul className="flex flex-wrap gap-1">
          {t.permisos.map((permiso) => (
            <li key={permiso} className="rounded-md bg-neutro-fondo px-2 py-0.5 text-pequeno text-neutro-texto-2">
              {etiquetaDePermiso(permiso)}
            </li>
          ))}
        </ul>
      ),
    },
    {
      clave: "usuarios",
      encabezado: "Usuarios activos",
      alineacion: "centro",
      render: (t) => t.usuariosActivos,
    },
  ];
  if (puedeGestionar)
    columnas.push({
      clave: "acciones",
      encabezado: "Acciones",
      alineacion: "derecha",
      render: (t) => (
        <div className="flex flex-wrap justify-end gap-1">
          <Boton tamano="sm" variante="fantasma" onClick={() => abrir({ clase: "edicion", tipo: t })}>
            Editar permisos
          </Boton>
          {!t.esBase && (
            <Boton tamano="sm" variante="peligro" onClick={() => abrir({ clase: "eliminar", tipo: t })}>
              Eliminar
            </Boton>
          )}
        </div>
      ),
    });

  const propuesta = dialogo?.clase === "edicion" ? dialogo.propuesta : undefined;

  return (
    <section className="flex flex-col gap-6">
      <header className="flex flex-wrap items-end justify-between gap-4">
        <div className="flex flex-col gap-1">
          <p className="text-etiqueta uppercase text-neutro-texto-2">Área 7 · HU-76</p>
          <h1 className="text-titulo-1 text-neutro-tinta">Tipos de usuario y permisos</h1>
          <p className="text-cuerpo text-neutro-texto-2">
            Cada tipo agrupa las operaciones que puede hacer el personal. Los cambios rigen desde la
            siguiente operación de cada usuario.
          </p>
        </div>
        {puedeGestionar && <Boton onClick={() => abrir({ clase: "alta" })}>Nuevo tipo</Boton>}
      </header>

      {aviso && <Alerta tono="exito">{aviso}</Alerta>}
      {error && <Alerta tono="peligro">{error}</Alerta>}
      <Alerta tono="info">
        Postulante y Becario son roles fijos: solo ven sus propios datos y no se configuran aquí.
      </Alerta>

      <Tabla
        columnas={columnas}
        filas={tipos}
        claveDeFila={(t) => t.codigo}
        mensajeVacio={cargando ? "Cargando tipos de usuario…" : "No hay tipos de usuario"}
      />

      {dialogo?.clase === "alta" && (
        <Modal abierto titulo="Nuevo tipo de usuario" onCerrar={cerrar}>
          <div className="flex flex-col gap-4">
            {errorDelDialogo && <Alerta tono="peligro">{errorDelDialogo}</Alerta>}
            <EditorDeTipoDeUsuario
              catalogo={catalogo}
              enviando={enviando}
              onEnviar={crear}
              onCancelar={cerrar}
            />
          </div>
        </Modal>
      )}

      {dialogo?.clase === "edicion" && (
        <Modal abierto titulo={`Permisos de ${dialogo.tipo.nombre}`} onCerrar={cerrar}>
          <div className="flex flex-col gap-4">
            {errorDelDialogo && <Alerta tono="peligro">{errorDelDialogo}</Alerta>}
            {propuesta ? (
              <>
                <Alerta tono="alerta" titulo="Confirma el cambio">
                  Se verán afectados {propuesta.vista.usuariosAfectados} usuarios activos de este tipo.
                </Alerta>
                <ResumenDeCambio titulo="Se agregan" permisos={propuesta.vista.agregados} />
                <ResumenDeCambio titulo="Se quitan" permisos={propuesta.vista.quitados} />
                <div className="flex justify-end gap-2">
                  <Boton
                    variante="secundario"
                    onClick={() => setDialogo({ clase: "edicion", tipo: dialogo.tipo })}
                  >
                    Volver
                  </Boton>
                  <Boton cargando={enviando} onClick={() => confirmar(dialogo.tipo, propuesta.permisos)}>
                    Confirmar cambio
                  </Boton>
                </div>
              </>
            ) : (
              <EditorDeTipoDeUsuario
                tipo={dialogo.tipo}
                catalogo={catalogo}
                enviando={enviando}
                onEnviar={(_, permisos) => revisar(dialogo.tipo, permisos)}
                onCancelar={cerrar}
              />
            )}
          </div>
        </Modal>
      )}

      {dialogo?.clase === "eliminar" && (
        <Modal abierto titulo={`Eliminar el tipo ${dialogo.tipo.nombre}`} onCerrar={cerrar}>
          <div className="flex flex-col gap-4">
            {errorDelDialogo && <Alerta tono="peligro">{errorDelDialogo}</Alerta>}
            <p className="text-cuerpo text-neutro-texto-2">
              Solo se puede eliminar un tipo sin usuarios activos. Si los tiene, reasígnalos antes
              desde Usuarios internos.
            </p>
            <div className="flex justify-end gap-2">
              <Boton variante="secundario" onClick={cerrar}>
                Cancelar
              </Boton>
              <Boton variante="peligro" cargando={enviando} onClick={() => eliminar(dialogo.tipo)}>
                Eliminar tipo
              </Boton>
            </div>
          </div>
        </Modal>
      )}
    </section>
  );
}

function ResumenDeCambio({ titulo, permisos }: { titulo: string; permisos: string[] }) {
  if (permisos.length === 0) return null;
  return (
    <div className="flex flex-col gap-1">
      <p className="text-cuerpo-fuerte text-neutro-tinta">{titulo}</p>
      <ul className="flex flex-wrap gap-1">
        {permisos.map((permiso) => (
          <li key={permiso} className="rounded-md bg-neutro-fondo px-2 py-0.5 text-pequeno text-neutro-texto-2">
            {etiquetaDePermiso(permiso)}
          </li>
        ))}
      </ul>
    </div>
  );
}
