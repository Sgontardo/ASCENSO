"use client";

import Link from "next/link";
import { useState, type FormEvent } from "react";
import { ErrorDeApi } from "@/shared/api/errores";
import { useSesion } from "@/shared/auth/AuthContext";
import { Alerta, Boton } from "@/shared/ui";
import { apiPostulaciones, type OpcionAcademica } from "./api";
import { useConsulta } from "./useConsulta";

const campo = "w-full rounded-lg border border-neutro-borde bg-white px-3 py-2";
const etiqueta = "grid gap-1 text-cuerpo-fuerte";

export function RegistroDePerfil({ volver }: { volver: string }) {
  const { usuario } = useSesion();
  const token = usuario?.roles.includes("Postulante") ? usuario.token : undefined;
  const perfil = useConsulta<{ id: string }>(token ? "/perfil" : null);
  const universidades = useConsulta<OpcionAcademica[]>(token ? "/universidades" : null);
  const [universidadId, setUniversidadId] = useState("");
  const carreras = useConsulta<OpcionAcademica[]>(token && universidadId ? `/universidades/${universidadId}/carreras` : null);
  const [guardando, setGuardando] = useState(false);
  const [guardado, setGuardado] = useState(false);
  const [mensajes, setMensajes] = useState<string[]>([]);

  async function registrar(evento: FormEvent<HTMLFormElement>) {
    evento.preventDefault();
    const datos = new FormData(evento.currentTarget);
    setGuardando(true);
    setMensajes([]);
    try {
      await apiPostulaciones(token).enviarPost("/perfil", {
        tipoIdentificacion: datos.get("tipoIdentificacion"),
        numeroIdentificacion: datos.get("numeroIdentificacion"),
        correo: datos.get("correo"),
        telefono: datos.get("telefono"),
        direccion: datos.get("direccion"),
        universidadId,
        carreraId: datos.get("carreraId"),
        condicionAcademica: datos.get("condicionAcademica"),
        ingresoFamiliar: Number(datos.get("ingresoFamiliar")),
        integrantes: Number(datos.get("integrantes")),
      });
      setGuardado(true);
    } catch (error) {
      const campos = error instanceof ErrorDeApi
        ? Object.values(error.erroresPorCampo).flat().filter((valor) => typeof valor === "string") : [];
      setMensajes(campos.length ? campos : [error instanceof Error ? error.message : "No se pudo guardar el perfil."]);
    } finally {
      setGuardando(false);
    }
  }

  const errorDePerfil = perfil.resultado && "error" in perfil.resultado ? perfil.resultado.error : null;
  const requiereRegistro = errorDePerfil instanceof ErrorDeApi && errorDePerfil.estado === 404;
  const perfilRegistrado = guardado || (perfil.resultado && "datos" in perfil.resultado);
  const catalogoUniversidades = universidades.resultado && "datos" in universidades.resultado ? universidades.resultado.datos : [];
  const catalogoCarreras = carreras.resultado && "datos" in carreras.resultado ? carreras.resultado.datos : [];
  const errorUniversidades = universidades.resultado && "error" in universidades.resultado;
  const errorCarreras = carreras.resultado && "error" in carreras.resultado;

  return (
    <section className="max-w-2xl space-y-4">
      <h1 className="text-titulo-1">Mi perfil</h1>
      <Link href={volver} className="font-semibold text-marca-verde underline">Volver a la convocatoria</Link>
      {!token ? <Alerta>Necesitas una sesión de postulante para registrar el perfil.</Alerta>
        : perfilRegistrado ? <Alerta tono="exito">Tu perfil está registrado.</Alerta>
        : !perfil.resultado ? <p role="status">Consultando perfil…</p>
        : !requiereRegistro ? (
          <Alerta tono="peligro" titulo="No se pudo consultar el perfil">
            <Boton variante="secundario" onClick={perfil.reintentar}>Reintentar</Boton>
          </Alerta>
        ) : (
          <form className="grid gap-4 rounded-xl border border-neutro-borde bg-white p-5 sm:grid-cols-2" onSubmit={registrar}>
            <label className={etiqueta}>Tipo de identificación
              <select name="tipoIdentificacion" className={campo}><option>V</option><option>E</option><option>P</option></select>
            </label>
            <label className={etiqueta}>Número de identificación<input name="numeroIdentificacion" className={campo} required /></label>
            <label className={etiqueta}>Correo<input name="correo" type="email" defaultValue={usuario?.correo} className={campo} required /></label>
            <label className={etiqueta}>Teléfono<input name="telefono" type="tel" className={campo} required /></label>
            <label className={`${etiqueta} sm:col-span-2`}>Dirección<input name="direccion" className={campo} required /></label>
            <label className={etiqueta}>Universidad
              <select className={campo} value={universidadId} onChange={(evento) => setUniversidadId(evento.target.value)} required>
                <option value="">Selecciona una universidad</option>
                {catalogoUniversidades.map((opcion) => <option key={opcion.id} value={opcion.id}>{opcion.nombre}</option>)}
              </select>
            </label>
            <label className={etiqueta}>Carrera
              <select key={universidadId} name="carreraId" className={campo} required disabled={!catalogoCarreras.length}>
                <option value="">Selecciona una carrera</option>
                {catalogoCarreras.map((opcion) => <option key={opcion.id} value={opcion.id}>{opcion.nombre}</option>)}
              </select>
            </label>
            {(errorUniversidades || errorCarreras) && (
              <div className="sm:col-span-2"><Alerta tono="peligro" titulo="No se pudo cargar el catálogo">
                <Boton variante="secundario" onClick={errorUniversidades ? universidades.reintentar : carreras.reintentar}>Reintentar</Boton>
              </Alerta></div>
            )}
            <label className={etiqueta}>Condición académica
              <select name="condicionAcademica" className={campo}><option>Matriculado</option><option>Admitido</option></select>
            </label>
            <label className={etiqueta}>Ingreso familiar<input name="ingresoFamiliar" className={campo} type="number" min={0} step="0.01" required /></label>
            <label className={etiqueta}>Integrantes del hogar<input name="integrantes" className={campo} type="number" min={1} step={1} required /></label>
            {mensajes.length > 0 && (
              <div className="sm:col-span-2"><Alerta tono="peligro" titulo="Revisa los datos del perfil">
                <ul>{mensajes.map((mensaje) => <li key={mensaje}>{mensaje}</li>)}</ul>
              </Alerta></div>
            )}
            <div className="sm:col-span-2">
              <Boton type="submit" cargando={guardando} disabled={!catalogoCarreras.length}>Guardar perfil</Boton>
            </div>
          </form>
        )}
    </section>
  );
}
