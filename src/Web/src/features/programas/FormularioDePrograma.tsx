"use client";

import { useState, type FormEvent } from "react";

import { Alerta, Boton, Campo } from "@/shared/ui";

import { COORDINADORES, ETIQUETA_COBERTURA, PERIODOS_ACADEMICOS } from "./catalogos";
import { esError, mensajeDeError, mensajesDeValidacion } from "./errores";
import {
  nuevaClave,
  presupuestoDerivado,
  validarPrograma,
  type ErroresDelPrograma,
  type ModoDelFormulario,
  type ValoresDelPrograma,
} from "./modeloDelFormularioDePrograma";
import { Casilla, EnlaceBoton, monto, Seccion } from "./piezas";
import { EstadoDonante, TipoCobertura, type DonanteResumido } from "./tipos";

const TIPOS_DE_COBERTURA = [TipoCobertura.Total, TipoCobertura.Parcial, TipoCobertura.MontoFijo];

/**
 * Formulario de programa (HU-26) para registrar, modificar un programa En configuración o
 * aumentar el cupo de un programa Vigente (FA-5b: el resto de datos queda bloqueado).
 */
export function FormularioDePrograma({
  modo,
  valoresIniciales,
  cupoActual,
  donantes = [],
  donantesNoDisponibles,
  textoEnviar,
  cancelarHref,
  alEnviar,
}: {
  modo: ModoDelFormulario;
  valoresIniciales: ValoresDelPrograma;
  cupoActual?: number;
  donantes?: DonanteResumido[];
  donantesNoDisponibles?: string;
  textoEnviar: string;
  cancelarHref: string;
  alEnviar: (valores: ValoresDelPrograma) => Promise<void>;
}) {
  const [valores, setValores] = useState(valoresIniciales);
  const [errores, setErrores] = useState<ErroresDelPrograma>({});
  const [errorGeneral, setErrorGeneral] = useState<{ titulo: string; mensajes: string[] }>();
  const [enviando, setEnviando] = useState(false);

  const soloCupo = modo === "aumentoDeCupo";
  const esRegistro = modo === "registro";
  const total = presupuestoDerivado(valores.aportes);

  function cambiar<K extends keyof ValoresDelPrograma>(campo: K, valor: ValoresDelPrograma[K]) {
    setValores((anteriores) => ({ ...anteriores, [campo]: valor }));
    setErrores((anteriores) => ({ ...anteriores, [campo]: undefined }));
  }

  function cambiarAporte(clave: string, campo: "donanteId" | "monto", valor: string) {
    setValores((anteriores) => ({
      ...anteriores,
      aportes: anteriores.aportes.map((aporte) => (aporte.clave === clave ? { ...aporte, [campo]: valor } : aporte)),
    }));
    setErrores((anteriores) => ({
      ...anteriores,
      aportes: undefined,
      [`aporte-${clave}-${campo === "donanteId" ? "donante" : "monto"}`]: undefined,
    }));
  }

  async function enviar(evento: FormEvent<HTMLFormElement>) {
    evento.preventDefault();
    const encontrados = validarPrograma(valores, modo, cupoActual);
    setErrores(encontrados);
    setErrorGeneral(undefined);
    if (Object.values(encontrados).some(Boolean)) {
      setErrorGeneral({ titulo: "Revisa los campos marcados", mensajes: [] });
      return;
    }
    setEnviando(true);
    try {
      await alEnviar(valores);
    } catch (error) {
      if (esError(error, "Programa.NombreRepetido")) {
        setErrores({ nombre: "Ya existe un programa con ese nombre en el periodo académico." });
        setErrorGeneral({ titulo: "El nombre ya está en uso", mensajes: [] });
      } else if (esError(error, "Programa.CupoNoAumenta")) {
        setErrores({ cupo: "En un programa Vigente el cupo solo puede aumentar." });
        setErrorGeneral({ titulo: "No se pudo guardar el programa", mensajes: [] });
      } else {
        const mensajes = mensajesDeValidacion(error);
        setErrorGeneral({
          titulo: mensajes.length ? "Revisa los datos del programa" : mensajeDeError(error, "No se pudo guardar el programa."),
          mensajes,
        });
      }
    } finally {
      setEnviando(false);
    }
  }

  return (
    <form className="flex flex-col gap-5" onSubmit={enviar} noValidate>
      {soloCupo && (
        <Alerta tono="info" titulo="Programa Vigente">
          Solo se puede aumentar el cupo. El resto de los datos del programa ya no se puede modificar.
        </Alerta>
      )}

      <Seccion titulo="Datos generales">
        <div className="grid gap-4 sm:grid-cols-2">
          <div className="sm:col-span-2">
            <Campo
              id="programa-nombre"
              etiqueta="Nombre del programa"
              value={valores.nombre}
              onChange={(evento) => cambiar("nombre", evento.target.value)}
              error={errores.nombre}
              ayuda="Único dentro del periodo académico. Entre 3 y 120 caracteres."
              maxLength={120}
              disabled={soloCupo}
            />
          </div>
          <div className="sm:col-span-2">
            <Campo
              id="programa-descripcion"
              etiqueta="Descripción (opcional)"
              elemento="area"
              rows={3}
              value={valores.descripcion}
              onChange={(evento) => cambiar("descripcion", evento.target.value)}
              error={errores.descripcion}
              ayuda={`${valores.descripcion.length} / 1.000 caracteres`}
              disabled={soloCupo}
            />
          </div>
          {esRegistro && (
            <>
              <Campo
                id="programa-periodo"
                etiqueta="Periodo académico de inicio"
                elemento="seleccion"
                value={valores.periodoInicioId}
                onChange={(evento) => cambiar("periodoInicioId", evento.target.value)}
                error={errores.periodoInicioId}
              >
                <option value="">Selecciona un periodo</option>
                {PERIODOS_ACADEMICOS.map((periodo) => (
                  <option key={periodo.id} value={periodo.id}>
                    {periodo.nombre}
                  </option>
                ))}
              </Campo>
              <Campo
                id="programa-coordinador"
                etiqueta="Coordinador responsable"
                elemento="seleccion"
                value={valores.coordinadorId}
                onChange={(evento) => cambiar("coordinadorId", evento.target.value)}
                error={errores.coordinadorId}
                ayuda="Configurará el programa y responderá por él."
              >
                <option value="">Selecciona un Coordinador</option>
                {COORDINADORES.map((coordinador) => (
                  <option key={coordinador.id} value={coordinador.id}>
                    {coordinador.nombre}
                  </option>
                ))}
              </Campo>
            </>
          )}
        </div>
      </Seccion>

      <Seccion titulo="Cobertura, cupo y duración">
        <div className="grid gap-4 sm:grid-cols-2">
          <Campo
            id="programa-cobertura"
            etiqueta="Tipo de cobertura"
            elemento="seleccion"
            value={valores.tipoCobertura}
            onChange={(evento) => cambiar("tipoCobertura", Number(evento.target.value) as TipoCobertura)}
            disabled={soloCupo}
          >
            {TIPOS_DE_COBERTURA.map((tipo) => (
              <option key={tipo} value={tipo}>
                {ETIQUETA_COBERTURA[tipo]}
              </option>
            ))}
          </Campo>
          {valores.tipoCobertura === TipoCobertura.Parcial && (
            <Campo
              id="programa-porcentaje"
              etiqueta="Porcentaje de cobertura"
              inputMode="numeric"
              value={valores.porcentaje}
              onChange={(evento) => cambiar("porcentaje", evento.target.value)}
              error={errores.porcentaje}
              ayuda="Entero entre 1 y 99 % de la matrícula."
              disabled={soloCupo}
            />
          )}
          {valores.tipoCobertura === TipoCobertura.MontoFijo && (
            <Campo
              id="programa-monto-fijo"
              etiqueta="Monto fijo por periodo (USD)"
              inputMode="decimal"
              value={valores.montoFijo}
              onChange={(evento) => cambiar("montoFijo", evento.target.value)}
              error={errores.montoFijo}
              disabled={soloCupo}
            />
          )}
          {valores.tipoCobertura === TipoCobertura.Total && (
            <p className="self-end pb-2 text-pequeno text-neutro-texto-3">Cubre el 100 % del costo de matrícula.</p>
          )}
          <Campo
            id="programa-cupo"
            etiqueta="Cupo"
            inputMode="numeric"
            value={valores.cupo}
            onChange={(evento) => cambiar("cupo", evento.target.value)}
            error={errores.cupo}
            ayuda={soloCupo ? `Cupo actual: ${cupoActual}. Indica el nuevo cupo.` : "Cantidad máxima de becarios."}
          />
          <Campo
            id="programa-duracion"
            etiqueta="Duración (periodos académicos)"
            inputMode="numeric"
            value={valores.duracionPeriodos}
            onChange={(evento) => cambiar("duracionPeriodos", evento.target.value)}
            error={errores.duracionPeriodos}
            disabled={soloCupo}
          />
        </div>
        <div className="flex flex-col gap-3">
          <Casilla
            id="programa-acumulacion"
            etiqueta="Permite acumulación con otra beca"
            ayuda="Si no se marca, el becario no puede tener otra beca vigente al mismo tiempo."
            checked={valores.permiteAcumulacion}
            onChange={(marcada) => cambiar("permiteAcumulacion", marcada)}
            disabled={soloCupo}
          />
          <Casilla
            id="programa-compromiso"
            etiqueta="Exige compromiso firmado del becario"
            ayuda="El becario deberá cargar el compromiso firmado antes de recibir desembolsos."
            checked={valores.exigeCompromiso}
            onChange={(marcada) => cambiar("exigeCompromiso", marcada)}
            disabled={soloCupo}
          />
        </div>
      </Seccion>

      {esRegistro && (
        <Seccion
          titulo="Aportes de donantes"
          descripcion="El presupuesto total del programa es la suma de los aportes; no se escribe a mano."
          acciones={
            <Boton
              variante="secundario"
              tamano="sm"
              onClick={() =>
                setValores((anteriores) => ({
                  ...anteriores,
                  aportes: [...anteriores.aportes, { clave: nuevaClave(), donanteId: "", monto: "" }],
                }))
              }
            >
              Agregar aporte
            </Boton>
          }
        >
          {donantesNoDisponibles && <Alerta tono="peligro">{donantesNoDisponibles}</Alerta>}
          {errores.aportes && <Alerta tono="peligro">{errores.aportes}</Alerta>}
          <ul className="flex flex-col gap-3">
            {valores.aportes.map((aporte, indice) => (
              <li
                key={aporte.clave}
                className="grid items-start gap-3 border-b border-neutro-borde pb-3 last:border-b-0 sm:grid-cols-[minmax(0,1fr)_200px_auto]"
              >
                <Campo
                  id={`aporte-${aporte.clave}-donante`}
                  etiqueta={`Donante ${indice + 1}`}
                  elemento="seleccion"
                  value={aporte.donanteId}
                  onChange={(evento) => cambiarAporte(aporte.clave, "donanteId", evento.target.value)}
                  error={errores[`aporte-${aporte.clave}-donante`]}
                >
                  <option value="">Selecciona un donante</option>
                  {donantes.map((donante) => (
                    <option key={donante.id} value={donante.id} disabled={donante.estado === EstadoDonante.Inactivo}>
                      {donante.nombre}
                      {donante.estado === EstadoDonante.Inactivo ? " (Inactivo)" : ""}
                    </option>
                  ))}
                </Campo>
                <Campo
                  id={`aporte-${aporte.clave}-monto`}
                  etiqueta="Monto (USD)"
                  inputMode="decimal"
                  value={aporte.monto}
                  onChange={(evento) => cambiarAporte(aporte.clave, "monto", evento.target.value)}
                  error={errores[`aporte-${aporte.clave}-monto`]}
                />
                <Boton
                  variante="fantasma"
                  tamano="sm"
                  className="sm:mt-7"
                  disabled={valores.aportes.length === 1}
                  aria-label={`Quitar el aporte ${indice + 1}`}
                  onClick={() =>
                    setValores((anteriores) => ({
                      ...anteriores,
                      aportes: anteriores.aportes.filter((fila) => fila.clave !== aporte.clave),
                    }))
                  }
                >
                  Quitar
                </Boton>
              </li>
            ))}
          </ul>
          <div className="flex items-baseline justify-between rounded-lg bg-marca-verde-50 px-4 py-3">
            <span className="text-cuerpo-fuerte text-neutro-tinta">Presupuesto total del programa</span>
            <span className="text-titulo-2 text-marca-verde" data-testid="presupuesto-derivado">
              {monto(total)}
            </span>
          </div>
        </Seccion>
      )}

      {!esRegistro && (
        <Seccion titulo="Justificación" descripcion="Queda registrada en la bitácora junto con los cambios.">
          <Campo
            id="programa-justificacion"
            etiqueta={soloCupo ? "Motivo del aumento de cupo" : "Motivo de la modificación"}
            elemento="area"
            rows={3}
            value={valores.justificacion}
            onChange={(evento) => cambiar("justificacion", evento.target.value)}
            error={errores.justificacion}
          />
        </Seccion>
      )}

      {errorGeneral && (
        <Alerta tono="peligro" titulo={errorGeneral.titulo}>
          {errorGeneral.mensajes.length > 0 && (
            <ul className="list-disc pl-5">
              {errorGeneral.mensajes.map((mensaje) => (
                <li key={mensaje}>{mensaje}</li>
              ))}
            </ul>
          )}
        </Alerta>
      )}

      <div className="flex flex-wrap gap-2">
        <Boton type="submit" cargando={enviando}>
          {textoEnviar}
        </Boton>
        <EnlaceBoton href={cancelarHref} variante="secundario">
          Cancelar
        </EnlaceBoton>
      </div>
    </form>
  );
}
