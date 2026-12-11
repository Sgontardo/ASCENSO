"use client";

import Link from "next/link";
import { useState, type FormEvent } from "react";

import { ErrorDeApi } from "@/shared/api/errores";
import { Alerta } from "@/shared/ui/Alerta";
import { Boton } from "@/shared/ui/Boton";
import { Campo } from "@/shared/ui/Campo";

import { useApiDeCuentas, type ApiDeCuentas } from "../api/cuentasApi";
import { mensajeDeError } from "../utils/errores";
import {
  DESCRIPCION_DE_LA_POLITICA,
  cumplePoliticaDeContrasena,
  requisitosDeContrasena,
} from "../utils/politicaDeContrasena";
import { MarcoDeCuenta } from "./MarcoDeCuenta";

type CampoDelFormulario = "nombre" | "correo" | "contrasena" | "aceptacion";
type Errores = Partial<Record<CampoDelFormulario, string>>;

const CORREO_NO_DISPONIBLE = "Cuentas.CorreoNoDisponible";
const MENSAJE_DE_ACEPTACION = "Para crear la cuenta debe aceptar el tratamiento de sus datos personales.";

/** Rechazos de validación del servicio (400 `Validacion.*`) y el campo donde se muestran. */
const CAMPO_POR_CODIGO: Record<string, CampoDelFormulario> = {
  "Validacion.NombreRequerido": "nombre",
  "Validacion.CorreoInvalido": "correo",
  "Validacion.ContrasenaDebil": "contrasena",
  "Validacion.TratamientoDeDatosNoAceptado": "aceptacion",
};

function validar(nombre: string, correo: string, contrasena: string, acepta: boolean): Errores {
  const errores: Errores = {};
  if (!nombre.trim()) errores.nombre = "Ingrese su nombre.";
  if (!correo.trim()) errores.correo = "Ingrese su correo electrónico.";
  if (!cumplePoliticaDeContrasena(contrasena)) errores.contrasena = DESCRIPCION_DE_LA_POLITICA;
  if (!acepta) errores.aceptacion = MENSAJE_DE_ACEPTACION;
  return errores;
}

/**
 * HU-73: el postulante crea su cuenta con nombre, correo y una contraseña que cumpla la política, acepta el tratamiento
 * de sus datos y verifica el correo con el enlace que recibe (vence en 24 horas, se puede reenviar).
 */
export function CrearCuenta({ api: apiInyectada }: { api?: ApiDeCuentas }) {
  const apiPublica = useApiDeCuentas();
  const api = apiInyectada ?? apiPublica;

  const [nombre, setNombre] = useState("");
  const [correo, setCorreo] = useState("");
  const [contrasena, setContrasena] = useState("");
  const [acepta, setAcepta] = useState(false);
  const [errores, setErrores] = useState<Errores>({});
  const [error, setError] = useState<string | null>(null);
  const [correoNoDisponible, setCorreoNoDisponible] = useState(false);
  const [enviando, setEnviando] = useState(false);
  const [creada, setCreada] = useState<{ correo: string; enlaceEnviado: boolean } | null>(null);

  async function crear(evento: FormEvent) {
    evento.preventDefault();
    setError(null);
    setCorreoNoDisponible(false);
    const encontrados = validar(nombre, correo, contrasena, acepta);
    setErrores(encontrados);
    if (Object.keys(encontrados).length > 0) return;

    setEnviando(true);
    try {
      const correoLimpio = correo.trim();
      const cuenta = await api.crearCuenta({
        nombre: nombre.trim(),
        correo: correoLimpio,
        contrasena,
        aceptaTratamientoDeDatos: acepta,
      });
      setCreada({ correo: correoLimpio, enlaceEnviado: cuenta.correoDeVerificacionEnviado });
    } catch (causa) {
      const campo = causa instanceof ErrorDeApi ? CAMPO_POR_CODIGO[causa.codigo] : undefined;
      if (campo) setErrores({ [campo]: mensajeDeError(causa) });
      else {
        setCorreoNoDisponible(causa instanceof ErrorDeApi && causa.codigo === CORREO_NO_DISPONIBLE);
        setError(mensajeDeError(causa));
      }
    } finally {
      setEnviando(false);
    }
  }

  if (creada) return <VerificaTuCorreo correo={creada.correo} enlaceEnviado={creada.enlaceEnviado} api={api} />;

  const requisitos = requisitosDeContrasena(contrasena);

  return (
    <MarcoDeCuenta
      titulo="Crear cuenta"
      descripcion="Crea tu cuenta de postulante para registrar tu perfil y postular a las becas de la Fundación."
    >
      <form className="flex flex-col gap-4" noValidate onSubmit={crear}>
        {error && (
          <Alerta tono="peligro">
            {error}
            {correoNoDisponible && (
              <>
                {" "}
                <Link href="/recuperar-contrasena" className="text-cuerpo-fuerte underline">
                  Recuperar mi contraseña
                </Link>
              </>
            )}
          </Alerta>
        )}
        <Campo
          id="cuenta-nombre"
          etiqueta="Nombre completo"
          autoComplete="name"
          value={nombre}
          error={errores.nombre}
          onChange={(e) => setNombre(e.target.value)}
        />
        <Campo
          id="cuenta-correo"
          etiqueta="Correo electrónico"
          type="email"
          autoComplete="email"
          value={correo}
          error={errores.correo}
          onChange={(e) => setCorreo(e.target.value)}
        />
        <div className="flex flex-col gap-2">
          <Campo
            id="cuenta-contrasena"
            etiqueta="Contraseña"
            type="password"
            autoComplete="new-password"
            value={contrasena}
            error={errores.contrasena}
            onChange={(e) => setContrasena(e.target.value)}
          />
          <ul aria-label="Requisitos de la contraseña" className="flex flex-col gap-0.5 text-pequeno">
            {requisitos.map((requisito) => (
              <li
                key={requisito.texto}
                className={requisito.cumplido ? "text-marca-verde" : "text-neutro-texto-2"}
              >
                <span aria-hidden="true">{requisito.cumplido ? "✓ " : "○ "}</span>
                {requisito.texto}
                <span className="sr-only">{requisito.cumplido ? " (cumplido)" : " (pendiente)"}</span>
              </li>
            ))}
          </ul>
        </div>
        <div className="flex flex-col gap-1">
          <label className="flex items-start gap-2 text-cuerpo text-neutro-tinta">
            <input
              type="checkbox"
              className="mt-1"
              checked={acepta}
              aria-invalid={errores.aceptacion ? true : undefined}
              aria-describedby={errores.aceptacion ? "cuenta-aceptacion-error" : undefined}
              onChange={(e) => setAcepta(e.target.checked)}
            />
            Acepto el tratamiento de mis datos personales por la Fundación para gestionar mis postulaciones.
          </label>
          {errores.aceptacion && (
            <p id="cuenta-aceptacion-error" className="text-pequeno text-estado-peligro">
              {errores.aceptacion}
            </p>
          )}
        </div>
        <Boton type="submit" className="w-full" cargando={enviando}>
          Crear cuenta
        </Boton>
      </form>
    </MarcoDeCuenta>
  );
}

/** Paso 5 y FA-3: la cuenta queda pendiente hasta abrir el enlace; se puede pedir otro. */
function VerificaTuCorreo({
  correo,
  enlaceEnviado,
  api,
}: {
  correo: string;
  enlaceEnviado: boolean;
  api: ApiDeCuentas;
}) {
  const [reenviando, setReenviando] = useState(false);
  const [aviso, setAviso] = useState<string | null>(null);
  const [error, setError] = useState<string | null>(null);

  async function reenviar() {
    setReenviando(true);
    setAviso(null);
    setError(null);
    try {
      await api.reenviarVerificacion(correo);
      setAviso("Si la cuenta sigue sin verificar, te enviamos un enlace nuevo.");
    } catch (causa) {
      setError(mensajeDeError(causa));
    } finally {
      setReenviando(false);
    }
  }

  return (
    <MarcoDeCuenta titulo="Revisa tu correo">
      <div className="flex flex-col gap-4">
        {enlaceEnviado ? (
          <p className="text-cuerpo text-neutro-tinta">
            Te enviamos un enlace de verificación a <strong>{correo}</strong>. Ábrelo para activar tu cuenta; el
            enlace vence en 24 horas. Hasta entonces no podrás iniciar sesión.
          </p>
        ) : (
          <Alerta tono="alerta">
            Tu cuenta quedó creada, pero no pudimos enviar el enlace de verificación a <strong>{correo}</strong>.
            Pide que te lo reenviemos; vence en 24 horas.
          </Alerta>
        )}
        {aviso && <Alerta tono="exito">{aviso}</Alerta>}
        {error && <Alerta tono="peligro">{error}</Alerta>}
        <Boton variante="secundario" cargando={reenviando} onClick={() => void reenviar()}>
          Reenviar el enlace
        </Boton>
        <Link href="/login" className="text-center text-cuerpo-fuerte text-marca-verde underline">
          Ir a iniciar sesión
        </Link>
      </div>
    </MarcoDeCuenta>
  );
}
