"use client";

import { useState, type FormEvent } from "react";

import { Boton } from "@/shared/ui/Boton";
import { Campo } from "@/shared/ui/Campo";

import {
  ETIQUETAS_DE_ALCANCE,
  type AltaDeUsuario,
  type ProgramaResumido,
  type TipoDeAlcance,
  type TipoDeUsuarioDto,
  type UsuarioDto,
} from "../tipos";

const CORREO_VALIDO = /^[^\s@]+@[^\s@]+\.[^\s@]+$/;

type Errores = Partial<Record<"nombre" | "correo" | "institucion" | "tipo" | "alcance" | "programas", string>>;

/**
 * Datos de un usuario interno (HU-75). En alta pide todo; en cambio (FA-3) solo tipo y alcance,
 * porque el correo y la clase (interno o evaluador externo) no cambian.
 */
export function FormularioDeUsuario({
  usuario,
  tipos,
  programas,
  guardando,
  onGuardar,
  onCancelar,
}: {
  /** Usuario a cambiar; sin él, el formulario es de alta. */
  usuario?: UsuarioDto;
  tipos: TipoDeUsuarioDto[];
  programas: ProgramaResumido[];
  guardando: boolean;
  onGuardar: (datos: AltaDeUsuario) => void;
  onCancelar: () => void;
}) {
  const esAlta = !usuario;
  const [nombre, setNombre] = useState(usuario?.nombre ?? "");
  const [correo, setCorreo] = useState(usuario?.correo ?? "");
  const [externo, setExterno] = useState(usuario?.clase === "EvaluadorExterno");
  const [institucion, setInstitucion] = useState(usuario?.institucion ?? "");
  const [tipo, setTipo] = useState(usuario?.tipo ?? "");
  const [alcanceElegido, setAlcance] = useState<TipoDeAlcance | "">(usuario?.alcance ?? "");
  const [elegidos, setElegidos] = useState<string[]>(usuario?.programas ?? []);
  const [errores, setErrores] = useState<Errores>({});

  // Un evaluador externo solo puede tener alcance en comités (HU-75 FA-2).
  const alcance: TipoDeAlcance | "" = externo ? "ComitesDe" : alcanceElegido;
  const pideProgramas = alcance === "Programas" || alcance === "ComitesDe";
  // Programas del usuario que no aparecen en la lista del Área 3 (o si esta no cargó).
  const desconocidos = elegidos.filter((id) => !programas.some((p) => p.programaId === id));

  function alternarPrograma(programaId: string) {
    setElegidos((actuales) =>
      actuales.includes(programaId)
        ? actuales.filter((id) => id !== programaId)
        : [...actuales, programaId],
    );
  }

  function validar(): Errores {
    const nuevos: Errores = {};
    if (esAlta && !nombre.trim()) nuevos.nombre = "Ingresa el nombre.";
    if (esAlta && !CORREO_VALIDO.test(correo.trim())) nuevos.correo = "Ingresa un correo válido.";
    if (esAlta && externo && !institucion.trim()) nuevos.institucion = "Ingresa la institución.";
    if (!tipo) nuevos.tipo = "Elige un tipo de usuario.";
    if (!alcance) nuevos.alcance = "Elige el alcance.";
    if (pideProgramas && elegidos.length === 0) nuevos.programas = "Elige al menos un programa.";
    return nuevos;
  }

  function enviar(evento: FormEvent) {
    evento.preventDefault();
    const encontrados = validar();
    setErrores(encontrados);
    if (Object.keys(encontrados).length > 0 || !alcance) return;

    onGuardar({
      nombre: nombre.trim(),
      correo: correo.trim(),
      tipo,
      alcance,
      programas: pideProgramas ? elegidos : [],
      externo,
      institucion: externo ? institucion.trim() : null,
    });
  }

  return (
    <form noValidate onSubmit={enviar} className="flex flex-col gap-4">
      {esAlta && (
        <>
          <Campo
            id="usuario-nombre"
            etiqueta="Nombre completo"
            value={nombre}
            onChange={(e) => setNombre(e.target.value)}
            error={errores.nombre}
          />
          <Campo
            id="usuario-correo"
            etiqueta="Correo"
            type="email"
            value={correo}
            onChange={(e) => setCorreo(e.target.value)}
            ayuda="Debe ser un correo que no use ningún postulante ni becario."
            error={errores.correo}
          />
          <label className="flex items-center gap-2 text-cuerpo text-neutro-tinta">
            <input
              type="checkbox"
              checked={externo}
              onChange={(e) => setExterno(e.target.checked)}
              className="h-4 w-4 accent-marca-verde"
            />
            Evaluador externo a la Fundación
          </label>
          {externo && (
            <Campo
              id="usuario-institucion"
              etiqueta="Institución"
              value={institucion}
              onChange={(e) => setInstitucion(e.target.value)}
              error={errores.institucion}
            />
          )}
        </>
      )}

      <Campo
        id="usuario-tipo"
        etiqueta="Tipo"
        elemento="seleccion"
        value={tipo}
        onChange={(e) => setTipo(e.target.value)}
        error={errores.tipo}
      >
        <option value="">Elige un tipo…</option>
        {tipos.map((t) => (
          <option key={t.codigo} value={t.codigo}>
            {t.nombre}
          </option>
        ))}
      </Campo>

      <Campo
        id="usuario-alcance"
        etiqueta="Alcance"
        elemento="seleccion"
        value={alcance}
        disabled={externo}
        onChange={(e) => setAlcance(e.target.value as TipoDeAlcance | "")}
        ayuda={externo ? "Un evaluador externo solo ve los comités de los programas que elijas." : undefined}
        error={errores.alcance}
      >
        <option value="">Elige el alcance…</option>
        {externo ? (
          <option value="ComitesDe">{ETIQUETAS_DE_ALCANCE.ComitesDe}</option>
        ) : (
          <>
            <option value="Todos">{ETIQUETAS_DE_ALCANCE.Todos}</option>
            <option value="Programas">{ETIQUETAS_DE_ALCANCE.Programas}</option>
          </>
        )}
      </Campo>

      {pideProgramas && (
        <fieldset className="flex flex-col gap-2">
          <legend className="text-cuerpo-fuerte text-neutro-tinta">Programas</legend>
          {programas.map((programa) => (
            <label key={programa.programaId} className="flex items-center gap-2 text-cuerpo text-neutro-tinta">
              <input
                type="checkbox"
                checked={elegidos.includes(programa.programaId)}
                onChange={() => alternarPrograma(programa.programaId)}
                className="h-4 w-4 accent-marca-verde"
              />
              {programa.nombre}
            </label>
          ))}
          {desconocidos.map((id) => (
            <label key={id} className="flex items-center gap-2 text-pequeno text-neutro-texto-2">
              <input
                type="checkbox"
                checked
                onChange={() => alternarPrograma(id)}
                className="h-4 w-4 accent-marca-verde"
              />
              {id}
            </label>
          ))}
          {errores.programas && (
            <p role="alert" className="text-pequeno text-estado-peligro">
              {errores.programas}
            </p>
          )}
        </fieldset>
      )}

      <div className="flex justify-end gap-2">
        <Boton type="button" variante="secundario" onClick={onCancelar}>
          Cancelar
        </Boton>
        <Boton type="submit" cargando={guardando}>
          {esAlta ? "Crear y enviar invitación" : "Guardar cambios"}
        </Boton>
      </div>
    </form>
  );
}
