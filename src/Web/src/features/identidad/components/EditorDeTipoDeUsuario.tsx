"use client";

import { useState, type FormEvent } from "react";

import { Alerta } from "@/shared/ui/Alerta";
import { Boton } from "@/shared/ui/Boton";
import { Campo } from "@/shared/ui/Campo";

import type { CatalogoDePermisosDto, TipoDeUsuarioDto } from "../tipos";
import { choquesEn, etiquetaDePermiso } from "../utils/permisos";

/**
 * Nombre (solo al crear) y permisos de un tipo de usuario (HU-76). Avisa en vivo de los pares
 * incompatibles y no deja continuar con un choque (FA-1); el servidor vuelve a validarlo.
 */
export function EditorDeTipoDeUsuario({
  tipo,
  catalogo,
  enviando,
  onEnviar,
  onCancelar,
}: {
  /** Tipo a editar; sin él, el editor es de alta. */
  tipo?: TipoDeUsuarioDto;
  catalogo: CatalogoDePermisosDto;
  enviando: boolean;
  onEnviar: (nombre: string, permisos: string[]) => void;
  onCancelar: () => void;
}) {
  const esAlta = !tipo;
  const [nombre, setNombre] = useState("");
  const [permisos, setPermisos] = useState<string[]>(tipo?.permisos ?? []);
  const [errorDeNombre, setErrorDeNombre] = useState<string | null>(null);
  const [errorDePermisos, setErrorDePermisos] = useState<string | null>(null);

  const choques = choquesEn(permisos, catalogo.incompatibles);

  function alternar(permiso: string) {
    setPermisos((actuales) =>
      actuales.includes(permiso) ? actuales.filter((p) => p !== permiso) : [...actuales, permiso],
    );
  }

  function enviar(evento: FormEvent) {
    evento.preventDefault();
    const sinNombre = esAlta && !nombre.trim();
    const sinPermisos = permisos.length === 0;
    setErrorDeNombre(sinNombre ? "Ingresa el nombre del tipo." : null);
    setErrorDePermisos(sinPermisos ? "Elige al menos un permiso." : null);
    if (sinNombre || sinPermisos || choques.length > 0) return;
    onEnviar(nombre.trim(), permisos);
  }

  return (
    <form noValidate onSubmit={enviar} className="flex flex-col gap-4">
      {esAlta && (
        <Campo
          id="tipo-nombre"
          etiqueta="Nombre del tipo"
          value={nombre}
          onChange={(e) => setNombre(e.target.value)}
          placeholder="Asistente de programa"
          error={errorDeNombre ?? undefined}
        />
      )}

      <fieldset className="flex flex-col gap-2">
        <legend className="text-cuerpo-fuerte text-neutro-tinta">Permisos</legend>
        <div className="grid max-h-72 gap-2 overflow-y-auto pr-1 sm:grid-cols-2">
          {catalogo.permisos.map((permiso) => (
            <label key={permiso} className="flex items-center gap-2 text-pequeno text-neutro-tinta">
              <input
                type="checkbox"
                checked={permisos.includes(permiso)}
                onChange={() => alternar(permiso)}
                className="h-4 w-4 accent-marca-verde"
              />
              {etiquetaDePermiso(permiso)}
            </label>
          ))}
        </div>
        {errorDePermisos && (
          <p role="alert" className="text-pequeno text-estado-peligro">
            {errorDePermisos}
          </p>
        )}
      </fieldset>

      {choques.length > 0 && (
        <Alerta tono="peligro" titulo="Estos permisos no pueden ir juntos">
          {choques
            .map(({ a, b }) => `${etiquetaDePermiso(a)} con ${etiquetaDePermiso(b)}`)
            .join("; ")}
          .
        </Alerta>
      )}

      <p className="text-pequeno text-neutro-texto-3">
        Todo tipo interno exige verificación en dos pasos; no se puede desactivar.
      </p>

      <div className="flex justify-end gap-2">
        <Boton type="button" variante="secundario" onClick={onCancelar}>
          Cancelar
        </Boton>
        <Boton type="submit" cargando={enviando} disabled={choques.length > 0}>
          {esAlta ? "Crear tipo" : "Revisar cambios"}
        </Boton>
      </div>
    </form>
  );
}
