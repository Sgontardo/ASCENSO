"use client";

import Link from "next/link";

import { useSesion } from "@/shared/auth/AuthContext";
import { ETIQUETAS_AREA, ETIQUETAS_ROL } from "@/shared/auth/etiquetas";
import { navegacionPorRol } from "@/shared/auth/navegacionPorRol";
import { USUARIOS_DE_PRUEBA } from "@/shared/auth/usuariosDePrueba";
import { Campo } from "@/shared/ui/Campo";
import { Insignia } from "@/shared/ui/Insignia";

/** Vista de bienvenida por rol con acceso rápido a las secciones disponibles. */
export default function PaginaDeInicio() {
  const { usuario, modo, iniciarSesionSimulada } = useSesion();
  if (!usuario) return null;

  const items = navegacionPorRol(usuario);

  return (
    <section className="flex flex-col gap-6">
      <header className="flex flex-col gap-1">
        <p className="text-etiqueta uppercase text-neutro-texto-2">Portal ASCENSO</p>
        <h1 className="text-titulo-1 text-neutro-tinta">
          Hola, {usuario.nombre.split(" ")[0]}
        </h1>
        <p className="text-cuerpo text-neutro-texto-2">
          Estas son las secciones disponibles para tu rol.
        </p>
      </header>

      <div className="flex flex-wrap gap-2">
        {usuario.roles.map((rol) => (
          <Insignia key={rol} tono="exito">
            {ETIQUETAS_ROL[rol]}
          </Insignia>
        ))}
        {usuario.esJefaturaDelComite && <Insignia tono="alerta">Jefatura del comité</Insignia>}
        {usuario.conSegundoFactor && <Insignia tono="info">Verificación en dos pasos</Insignia>}
      </div>

      <div className="grid gap-4 sm:grid-cols-2 lg:grid-cols-3">
        {items.map((item) => (
          <Link
            key={item.clave}
            href={item.ruta}
            className="flex min-h-24 flex-col justify-between rounded-xl border border-neutro-borde bg-neutro-superficie p-5 transition-colors hover:border-marca-verde"
          >
            <p className="text-cuerpo-fuerte text-neutro-tinta">{item.etiqueta}</p>
            <p className="text-pequeno text-neutro-texto-3">{ETIQUETAS_AREA[item.area]}</p>
          </Link>
        ))}
      </div>

      {modo === "simulado" && (
        <div className="max-w-sm">
          <Campo
            id="cambio-de-usuario-simulado"
            etiqueta="Cambiar usuario (modo simulado)"
            elemento="seleccion"
            value={usuario.id}
            onChange={(evento) => {
              const elegido = USUARIOS_DE_PRUEBA.find((candidato) => candidato.id === evento.target.value);
              if (elegido) iniciarSesionSimulada(elegido);
            }}
          >
            {USUARIOS_DE_PRUEBA.map((candidato) => (
              <option key={candidato.id} value={candidato.id}>
                {candidato.nombre} · {candidato.roles.join(", ")}
              </option>
            ))}
          </Campo>
        </div>
      )}
    </section>
  );
}
