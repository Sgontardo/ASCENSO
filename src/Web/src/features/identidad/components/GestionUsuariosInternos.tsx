"use client";

import { useCallback, useState } from "react";

import { ErrorDeApi } from "@/shared/api/errores";
import { Alerta } from "@/shared/ui/Alerta";
import { Boton } from "@/shared/ui/Boton";
import { Campo } from "@/shared/ui/Campo";
import { Insignia } from "@/shared/ui/Insignia";
import { Modal } from "@/shared/ui/Modal";
import { Tabla, type ColumnaTabla } from "@/shared/ui/Tabla";

import { useApiDeIdentidad, type ApiDeIdentidad } from "../api/identidadApi";
import {
  ETIQUETAS_DE_ALCANCE,
  PERMISOS,
  type AltaDeUsuario,
  type EstadoDeUsuario,
  type ProgramaResumido,
  type TipoDeUsuarioDto,
  type UsuarioDto,
} from "../tipos";
import { esSegundoFactorRequerido, mensajeDeError } from "../utils/errores";
import { useCargaInicial } from "../utils/useCargaInicial";
import { usePermisosDeLaSesion } from "../utils/usePermisosDeLaSesion";
import { FormularioDeUsuario } from "./FormularioDeUsuario";
import { VerificacionEnDosPasosRequerida } from "./VerificacionEnDosPasosRequerida";

const TIPO_ELIMINADO = "Usuarios.TipoDelUsuarioEliminado";

type Dialogo =
  | { clase: "alta" }
  | { clase: "cambio"; usuario: UsuarioDto }
  | { clase: "desactivar"; usuario: UsuarioDto }
  | { clase: "restablecer"; usuario: UsuarioDto }
  | { clase: "reactivar"; usuario: UsuarioDto };

/** HU-75: la Dirección da de alta, cambia, desactiva y reactiva al personal interno. */
export function GestionUsuariosInternos({ api: apiInyectada }: { api?: ApiDeIdentidad }) {
  const apiDeSesion = useApiDeIdentidad();
  const api = apiInyectada ?? apiDeSesion;
  // HU-77: los botones de gestión solo aparecen con el permiso; el servidor lo verifica igual en cada operación.
  const puedeGestionar = usePermisosDeLaSesion(api).tiene(PERMISOS.GestionarUsuarios);

  const [usuarios, setUsuarios] = useState<UsuarioDto[]>([]);
  const [tipos, setTipos] = useState<TipoDeUsuarioDto[]>([]);
  const [programas, setProgramas] = useState<ProgramaResumido[]>([]);
  const [sinProgramas, setSinProgramas] = useState(false);
  const [estado, setEstado] = useState<EstadoDeUsuario | "">("");
  const [tipo, setTipo] = useState("");
  const [cargando, setCargando] = useState(true);
  const [error, setError] = useState<string | null>(null);
  const [aviso, setAviso] = useState<string | null>(null);
  const [sinSegundoFactor, setSinSegundoFactor] = useState(false);

  const [dialogo, setDialogo] = useState<Dialogo | null>(null);
  const [errorDelDialogo, setErrorDelDialogo] = useState<string | null>(null);
  const [guardando, setGuardando] = useState(false);
  const [motivo, setMotivo] = useState("");
  const [errorDeMotivo, setErrorDeMotivo] = useState<string | null>(null);
  const [nuevoTipo, setNuevoTipo] = useState("");

  const atenderError = useCallback((causa: unknown, enDialogo = false) => {
    if (esSegundoFactorRequerido(causa)) {
      setSinSegundoFactor(true);
      return;
    }
    if (enDialogo) setErrorDelDialogo(mensajeDeError(causa));
    else setError(mensajeDeError(causa));
  }, []);

  const cargarCatalogos = useCallback(async () => {
    try {
      setTipos(await api.listarTiposDeUsuario());
    } catch (causa) {
      atenderError(causa);
    }
    try {
      setProgramas(await api.listarProgramas());
      setSinProgramas(false);
    } catch {
      setSinProgramas(true);
    }
  }, [api, atenderError]);

  const cargarUsuarios = useCallback(async () => {
    setCargando(true);
    try {
      setUsuarios(
        await api.listarUsuarios({ estado: estado || undefined, tipo: tipo || undefined }),
      );
      setError(null);
    } catch (causa) {
      atenderError(causa);
    } finally {
      setCargando(false);
    }
  }, [api, estado, tipo, atenderError]);

  useCargaInicial(cargarCatalogos);
  useCargaInicial(cargarUsuarios);

  function abrir(nuevo: Dialogo) {
    setDialogo(nuevo);
    setErrorDelDialogo(null);
    setMotivo("");
    setErrorDeMotivo(null);
    setNuevoTipo("");
    setAviso(null);
  }

  function cerrar() {
    setDialogo(null);
    setGuardando(false);
  }

  async function ejecutar(accion: () => Promise<void>, exito: string) {
    setGuardando(true);
    setErrorDelDialogo(null);
    try {
      await accion();
      setAviso(exito);
      cerrar();
      await cargarUsuarios();
    } catch (causa) {
      atenderError(causa, true);
      setGuardando(false);
    }
  }

  function guardarFormulario(datos: AltaDeUsuario) {
    if (dialogo?.clase === "alta") {
      void ejecutar(
        async () => void (await api.crearUsuario(datos)),
        `${datos.nombre} recibirá la invitación para fijar su contraseña y su segundo factor.`,
      );
    } else if (dialogo?.clase === "cambio") {
      const { usuario } = dialogo;
      void ejecutar(
        () =>
          api.cambiarTipoYAlcance(usuario.id, {
            tipo: datos.tipo,
            alcance: datos.alcance,
            programas: datos.programas,
          }),
        `Se actualizó a ${usuario.nombre}; el cambio rige desde su siguiente operación.`,
      );
    }
  }

  function desactivar(usuario: UsuarioDto) {
    if (!motivo.trim()) {
      setErrorDeMotivo("Indica el motivo de la desactivación.");
      return;
    }
    void ejecutar(
      () => api.desactivarUsuario(usuario.id, motivo.trim()),
      `${usuario.nombre} quedó desactivado; sus sesiones abiertas se cerraron.`,
    );
  }

  async function reactivar(usuario: UsuarioDto) {
    setAviso(null);
    setError(null);
    try {
      await api.reactivarUsuario(usuario.id);
      setAviso(`${usuario.nombre} quedó activo de nuevo.`);
      await cargarUsuarios();
    } catch (causa) {
      if (causa instanceof ErrorDeApi && causa.codigo === TIPO_ELIMINADO) {
        abrir({ clase: "reactivar", usuario });
        return;
      }
      atenderError(causa);
    }
  }

  if (sinSegundoFactor) return <VerificacionEnDosPasosRequerida />;

  const nombreDeTipo = (codigo: string) => tipos.find((t) => t.codigo === codigo)?.nombre ?? codigo;
  const nombreDePrograma = (id: string) => programas.find((p) => p.programaId === id)?.nombre ?? id;

  const columnas: ColumnaTabla<UsuarioDto>[] = [
    {
      clave: "usuario",
      encabezado: "Usuario",
      render: (u) => (
        <div className="flex flex-col">
          <span className="text-cuerpo-fuerte">{u.nombre}</span>
          <span className="text-pequeno text-neutro-texto-2">{u.correo}</span>
          {u.clase === "EvaluadorExterno" && (
            <span className="text-pequeno text-neutro-texto-3">
              Evaluador externo · {u.institucion ?? "sin institución"}
            </span>
          )}
        </div>
      ),
    },
    { clave: "tipo", encabezado: "Tipo", render: (u) => nombreDeTipo(u.tipo) },
    {
      clave: "alcance",
      encabezado: "Alcance",
      render: (u) => (
        <div className="flex flex-col">
          <span>{ETIQUETAS_DE_ALCANCE[u.alcance]}</span>
          {u.programas.length > 0 && (
            <span className="text-pequeno text-neutro-texto-2">
              {u.programas.map(nombreDePrograma).join(", ")}
            </span>
          )}
        </div>
      ),
    },
    {
      clave: "estado",
      encabezado: "Estado",
      render: (u) => (
        <div className="flex flex-col items-start gap-1">
          <Insignia tono={u.estado === "Activo" ? "exito" : "neutro"}>{u.estado}</Insignia>
          {u.motivoDeDesactivacion && (
            <span className="text-pequeno text-neutro-texto-3">Motivo: {u.motivoDeDesactivacion}</span>
          )}
        </div>
      ),
    },
  ];
  if (puedeGestionar)
    columnas.push({
      clave: "acciones",
      encabezado: "Acciones",
      alineacion: "derecha",
      render: (u) =>
        u.estado === "Activo" ? (
          <div className="flex flex-wrap justify-end gap-1">
            <Boton tamano="sm" variante="fantasma" onClick={() => abrir({ clase: "cambio", usuario: u })}>
              Cambiar tipo o alcance
            </Boton>
            <Boton tamano="sm" variante="fantasma" onClick={() => abrir({ clase: "restablecer", usuario: u })}>
              Restablecer segundo factor
            </Boton>
            <Boton tamano="sm" variante="peligro" onClick={() => abrir({ clase: "desactivar", usuario: u })}>
              Desactivar
            </Boton>
          </div>
        ) : (
          <Boton tamano="sm" variante="secundario" onClick={() => void reactivar(u)}>
            Reactivar
          </Boton>
        ),
    });

  return (
    <section className="flex flex-col gap-6">
      <header className="flex flex-wrap items-end justify-between gap-4">
        <div className="flex flex-col gap-1">
          <p className="text-etiqueta uppercase text-neutro-texto-2">Área 7 · HU-75</p>
          <h1 className="text-titulo-1 text-neutro-tinta">Usuarios internos</h1>
          <p className="text-cuerpo text-neutro-texto-2">
            Personal de la Fundación y evaluadores externos con acceso a la plataforma. Los usuarios
            no se borran: se desactivan para conservar el historial de sus decisiones.
          </p>
        </div>
        {puedeGestionar && <Boton onClick={() => abrir({ clase: "alta" })}>Nuevo usuario</Boton>}
      </header>

      {aviso && <Alerta tono="exito">{aviso}</Alerta>}
      {error && <Alerta tono="peligro">{error}</Alerta>}
      {sinProgramas && (
        <Alerta tono="alerta">
          No se pudo cargar la lista de programas; se muestran sus identificadores.
        </Alerta>
      )}

      <div className="grid max-w-xl gap-4 sm:grid-cols-2">
        <Campo
          id="filtro-estado"
          etiqueta="Estado"
          elemento="seleccion"
          value={estado}
          onChange={(e) => setEstado(e.target.value as EstadoDeUsuario | "")}
        >
          <option value="">Todos</option>
          <option value="Activo">Activo</option>
          <option value="Desactivado">Desactivado</option>
        </Campo>
        <Campo
          id="filtro-tipo"
          etiqueta="Tipo de usuario"
          elemento="seleccion"
          value={tipo}
          onChange={(e) => setTipo(e.target.value)}
        >
          <option value="">Todos</option>
          {tipos.map((t) => (
            <option key={t.codigo} value={t.codigo}>
              {t.nombre}
            </option>
          ))}
        </Campo>
      </div>

      <Tabla
        columnas={columnas}
        filas={usuarios}
        claveDeFila={(u) => u.id}
        mensajeVacio={cargando ? "Cargando usuarios…" : "No hay usuarios con estos filtros"}
      />

      <Modal
        abierto={dialogo?.clase === "alta" || dialogo?.clase === "cambio"}
        titulo={dialogo?.clase === "cambio" ? `Cambiar tipo o alcance de ${dialogo.usuario.nombre}` : "Nuevo usuario interno"}
        onCerrar={cerrar}
      >
        <div className="flex flex-col gap-4">
          {errorDelDialogo && <Alerta tono="peligro">{errorDelDialogo}</Alerta>}
          {(dialogo?.clase === "alta" || dialogo?.clase === "cambio") && (
            <FormularioDeUsuario
              key={dialogo.clase === "cambio" ? dialogo.usuario.id : "alta"}
              usuario={dialogo.clase === "cambio" ? dialogo.usuario : undefined}
              tipos={tipos}
              programas={programas}
              guardando={guardando}
              onGuardar={guardarFormulario}
              onCancelar={cerrar}
            />
          )}
        </div>
      </Modal>

      {dialogo?.clase === "desactivar" && (
        <Modal abierto titulo={`Desactivar a ${dialogo.usuario.nombre}`} onCerrar={cerrar}>
          <div className="flex flex-col gap-4">
            {errorDelDialogo && <Alerta tono="peligro">{errorDelDialogo}</Alerta>}
            <p className="text-cuerpo text-neutro-texto-2">
              Se cerrarán sus sesiones abiertas y no podrá volver a operar hasta que lo reactives.
              Su historial se conserva.
            </p>
            <Campo
              id="desactivacion-motivo"
              etiqueta="Motivo"
              elemento="area"
              rows={3}
              value={motivo}
              onChange={(e) => setMotivo(e.target.value)}
              error={errorDeMotivo ?? undefined}
            />
            <div className="flex justify-end gap-2">
              <Boton variante="secundario" onClick={cerrar}>
                Cancelar
              </Boton>
              <Boton variante="peligro" cargando={guardando} onClick={() => desactivar(dialogo.usuario)}>
                Desactivar usuario
              </Boton>
            </div>
          </div>
        </Modal>
      )}

      {dialogo?.clase === "restablecer" && (
        <Modal abierto titulo={`Restablecer el segundo factor de ${dialogo.usuario.nombre}`} onCerrar={cerrar}>
          <div className="flex flex-col gap-4">
            {errorDelDialogo && <Alerta tono="peligro">{errorDelDialogo}</Alerta>}
            <p className="text-cuerpo text-neutro-texto-2">
              Úsalo si perdió o cambió el dispositivo. En su siguiente inicio de sesión tendrá que
              vincular de nuevo su aplicación autenticadora.
            </p>
            <div className="flex justify-end gap-2">
              <Boton variante="secundario" onClick={cerrar}>
                Cancelar
              </Boton>
              <Boton
                cargando={guardando}
                onClick={() =>
                  void ejecutar(
                    () => api.restablecerSegundoFactor(dialogo.usuario.id),
                    `Segundo factor restablecido: en su siguiente ingreso ${dialogo.usuario.nombre} vinculará de nuevo su aplicación.`,
                  )
                }
              >
                Restablecer
              </Boton>
            </div>
          </div>
        </Modal>
      )}

      {dialogo?.clase === "reactivar" && (
        <Modal abierto titulo={`Reactivar a ${dialogo.usuario.nombre}`} onCerrar={cerrar}>
          <div className="flex flex-col gap-4">
            {errorDelDialogo && <Alerta tono="peligro">{errorDelDialogo}</Alerta>}
            <p className="text-cuerpo text-neutro-texto-2">
              Su tipo de usuario ya no existe; elige otro para reactivarlo.
            </p>
            <Campo
              id="reactivacion-tipo"
              etiqueta="Nuevo tipo"
              elemento="seleccion"
              value={nuevoTipo}
              onChange={(e) => setNuevoTipo(e.target.value)}
            >
              <option value="">Elige un tipo…</option>
              {tipos.map((t) => (
                <option key={t.codigo} value={t.codigo}>
                  {t.nombre}
                </option>
              ))}
            </Campo>
            <div className="flex justify-end gap-2">
              <Boton variante="secundario" onClick={cerrar}>
                Cancelar
              </Boton>
              <Boton
                disabled={!nuevoTipo}
                cargando={guardando}
                onClick={() =>
                  void ejecutar(
                    () => api.reactivarUsuario(dialogo.usuario.id, nuevoTipo),
                    `${dialogo.usuario.nombre} quedó activo de nuevo.`,
                  )
                }
              >
                Reactivar con este tipo
              </Boton>
            </div>
          </div>
        </Modal>
      )}
    </section>
  );
}
