"use client";

import { useCallback, useState } from "react";

import { formatearFechaYHora } from "@/shared/utils/formato";
import { Alerta } from "@/shared/ui/Alerta";
import { Boton } from "@/shared/ui/Boton";
import { Campo } from "@/shared/ui/Campo";
import { Insignia } from "@/shared/ui/Insignia";
import { Tabla, type ColumnaTabla } from "@/shared/ui/Tabla";

import { useApiDeConflictos, type ApiDeConflictos, type ResponsableAlternoDto } from "../api/conflictosApi";
import type { UsuarioDto } from "../tipos";
import { esSegundoFactorRequerido, mensajeDeError } from "../utils/errores";
import { useCargaInicial } from "../utils/useCargaInicial";
import { VerificacionEnDosPasosRequerida } from "./VerificacionEnDosPasosRequerida";

/** Alternos que el servidor aceptaría: activos, de Coordinación o Dirección, distintos del declarante (FA-2). */
export function alternosElegibles(reasignacion: ResponsableAlternoDto, usuarios: UsuarioDto[]): UsuarioDto[] {
  const tipos = reasignacion.rolDelOriginal === "Direccion" ? ["Direccion"] : ["Coordinador", "Direccion"];
  return usuarios.filter(
    (u) => u.estado === "Activo" && tipos.includes(u.tipo) && u.id !== reasignacion.responsableOriginalId,
  );
}

const ROL: Record<string, string> = { Coordinador: "Coordinador", Direccion: "Dirección", MiembroDelComite: "Miembro del comité" };

/** HU-79 paso 6: la Dirección asigna al responsable alterno de cada conflicto declarado. */
export function ReasignacionesDeConflictos({ api: apiInyectada }: { api?: ApiDeConflictos }) {
  const apiDeSesion = useApiDeConflictos();
  const api = apiInyectada ?? apiDeSesion;
  const [reasignaciones, setReasignaciones] = useState<ResponsableAlternoDto[] | null>(null);
  const [usuarios, setUsuarios] = useState<UsuarioDto[]>([]);
  const [errorDeCarga, setErrorDeCarga] = useState<unknown>(null);
  const [elecciones, setElecciones] = useState<Record<string, string>>({});
  const [errorDeAccion, setErrorDeAccion] = useState<string | null>(null);
  const [aviso, setAviso] = useState<string | null>(null);
  const [ocupada, setOcupada] = useState<string | null>(null);

  const cargar = useCallback(async () => {
    try {
      const [lista, activos] = await Promise.all([api.reasignaciones(), api.usuariosActivos()]);
      setReasignaciones(lista);
      setUsuarios(activos);
      setErrorDeCarga(null);
    } catch (error) {
      setErrorDeCarga(error);
    }
  }, [api]);
  useCargaInicial(cargar);

  if (esSegundoFactorRequerido(errorDeCarga)) return <VerificacionEnDosPasosRequerida />;

  const nombre = (id: string | null) => (id ? (usuarios.find((u) => u.id === id)?.nombre ?? "Usuario") : "—");

  async function asignar(r: ResponsableAlternoDto) {
    const alternoId = elecciones[r.id];
    if (!alternoId) return;
    setOcupada(r.id);
    setErrorDeAccion(null);
    setAviso(null);
    try {
      await api.asignarAlterno(r.id, alternoId);
      setAviso(`${nombre(alternoId)} es ahora el responsable alterno.`);
      await cargar();
    } catch (error) {
      setErrorDeAccion(mensajeDeError(error));
    } finally {
      setOcupada(null);
    }
  }

  const columnas: ColumnaTabla<ResponsableAlternoDto>[] = [
    { clave: "declarante", encabezado: "Declaró", render: (r) => `${nombre(r.responsableOriginalId)} (${ROL[r.rolDelOriginal] ?? r.rolDelOriginal})` },
    { clave: "fecha", encabezado: "Desde", render: (r) => formatearFechaYHora(r.creadoEn) },
    {
      clave: "estado",
      encabezado: "Estado",
      render: (r) =>
        r.estado === "Asignado" ? <Insignia tono="exito">Asignado</Insignia> : <Insignia tono="alerta">Pendiente</Insignia>,
    },
    {
      clave: "alterno",
      encabezado: "Responsable alterno",
      render: (r) => {
        if (r.estado === "Asignado") return nombre(r.alternoId);
        const opciones = alternosElegibles(r, usuarios);
        if (opciones.length === 0)
          return <span className="text-pequeno text-estado-peligro">No hay otro usuario elegible: la decisión queda pendiente.</span>;
        return (
          <div className="flex flex-wrap items-end gap-2">
            <Campo
              id={`alterno-${r.id}`}
              etiqueta="Alterno"
              elemento="seleccion"
              value={elecciones[r.id] ?? ""}
              onChange={(e) => setElecciones((actuales) => ({ ...actuales, [r.id]: e.target.value }))}
            >
              <option value="">Elija</option>
              {opciones.map((u) => (
                <option key={u.id} value={u.id}>
                  {u.nombre}
                </option>
              ))}
            </Campo>
            <Boton tamano="sm" disabled={!elecciones[r.id]} cargando={ocupada === r.id} onClick={() => asignar(r)}>
              Asignar
            </Boton>
          </div>
        );
      },
    },
  ];

  return (
    <section className="flex flex-col gap-4">
      <header>
        <p className="text-etiqueta uppercase text-neutro-texto-2">Área 7 · HU-79</p>
        <h1 className="text-titulo-1 text-neutro-tinta">Reasignaciones por conflicto de interés</h1>
        <p className="text-cuerpo text-neutro-texto-2">
          Por privacidad del declarante, aquí no se muestra la explicación del conflicto.
        </p>
      </header>
      {aviso && <Alerta tono="exito">{aviso}</Alerta>}
      {errorDeAccion && <Alerta tono="peligro">{errorDeAccion}</Alerta>}
      {errorDeCarga != null && <Alerta tono="peligro">{mensajeDeError(errorDeCarga)}</Alerta>}
      {reasignaciones === null && errorDeCarga == null && <p className="text-cuerpo text-neutro-texto-2">Cargando…</p>}
      {reasignaciones && (
        <Tabla
          columnas={columnas}
          filas={reasignaciones}
          claveDeFila={(r) => r.id}
          mensajeVacio="No hay reasignaciones"
          detalleVacio="Cuando alguien declare un conflicto, aparecerá aquí."
        />
      )}
    </section>
  );
}
