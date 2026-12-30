"use client";

import Link from "next/link";
import { useRef, useState, type FormEvent } from "react";
import { URL_DE_ADMINISTRACION } from "@/features/identidad/api/clienteDeAdministracion";
import { ErrorDeApi } from "@/shared/api/errores";
import { useSesion } from "@/shared/auth/AuthContext";
import { Alerta, Boton, Campo } from "@/shared/ui";
import { apiPostulaciones, type OpcionAcademica, type PerfilPostulante } from "./api";
import { useConsulta } from "./useConsulta";

const avisoElegibilidad = "Solo pueden postular estudiantes de universidades aliadas con convenio vigente en carreras de su convenio.";
const campos = ["tipoIdentificacion", "numeroIdentificacion", "correo", "telefono", "direccion",
  "universidadId", "carreraId", "condicionAcademica", "ingresoFamiliar", "integrantes"] as const;
type CampoPerfil = typeof campos[number];
type Errores = Partial<Record<CampoPerfil, string>>;
const mensajesObligatorios: Record<CampoPerfil, string> = {
  tipoIdentificacion: "El tipo de identificación es obligatorio.",
  numeroIdentificacion: "El número de identificación es obligatorio.",
  correo: "El correo electrónico es obligatorio.",
  telefono: "El teléfono es obligatorio.",
  direccion: "La dirección es obligatoria.",
  universidadId: "La universidad es obligatoria.",
  carreraId: "La carrera es obligatoria.",
  condicionAcademica: "La condición académica es obligatoria.",
  ingresoFamiliar: "El ingreso familiar es obligatorio.",
  integrantes: "La composición familiar es obligatoria.",
};

function FormularioDePerfil({ inicial, correo, token, alGuardar, alIntentar }: {
  inicial?: PerfilPostulante; correo?: string; token: string; alGuardar: () => void; alIntentar: () => void;
}) {
  const universidades = useConsulta<OpcionAcademica[]>("/universidades");
  const periodo = useConsulta<{ codigo: string }>(`${URL_DE_ADMINISTRACION}/api/calendario/periodo-actual`);
  const [universidadId, setUniversidadId] = useState(inicial?.universidadId ?? "");
  const [carreraId, setCarreraId] = useState(inicial?.carreraId ?? "");
  const carreras = useConsulta<OpcionAcademica[]>(universidadId ? `/universidades/${universidadId}/carreras` : null);
  const [guardando, setGuardando] = useState(false);
  const enCurso = useRef(false);
  const [errores, setErrores] = useState<Errores>({});
  const [mensaje, setMensaje] = useState("");

  const catalogoUniversidades = universidades.resultado && "datos" in universidades.resultado ? universidades.resultado.datos : [];
  const catalogoCarreras = carreras.resultado && "datos" in carreras.resultado ? carreras.resultado.datos : [];
  const universidadElegible = catalogoUniversidades.some(u => u.id === universidadId);
  const carreraElegible = universidadElegible && catalogoCarreras.some(c => c.id === carreraId);
  const codigoPeriodo = periodo.resultado && "datos" in periodo.resultado ? periodo.resultado.datos.codigo : "";
  const errorUniversidades = universidades.resultado && "error" in universidades.resultado;
  const errorCarreras = carreras.resultado && "error" in carreras.resultado;
  const errorCatalogo = universidades.resultado && "error" in universidades.resultado ? universidades.resultado.error
    : carreras.resultado && "error" in carreras.resultado ? carreras.resultado.error : undefined;
  const errorPeriodo = periodo.resultado && !codigoPeriodo;

  async function guardar(evento: FormEvent<HTMLFormElement>) {
    evento.preventDefault();
    if (enCurso.current) return;
    alIntentar();
    const formulario = evento.currentTarget;
    const datos = new FormData(formulario);
    const texto = (campo: CampoPerfil) => String(datos.get(campo) ?? "").trim();
    const valores = {
      tipoIdentificacion: texto("tipoIdentificacion"),
      numeroIdentificacion: texto("numeroIdentificacion"),
      correo: texto("correo"),
      telefono: texto("telefono"),
      direccion: texto("direccion"),
      universidadId: universidadElegible ? universidadId : "",
      carreraId: carreraElegible ? carreraId : "",
      condicionAcademica: texto("condicionAcademica"),
      ingresoFamiliar: texto("ingresoFamiliar"),
      integrantes: texto("integrantes"),
    };
    const invalidos: Errores = {};
    for (const campo of campos) {
      if (!valores[campo]) invalidos[campo] = mensajesObligatorios[campo];
    }
    const ingreso = Number(valores.ingresoFamiliar);
    const integrantes = Number(valores.integrantes);
    if (valores.ingresoFamiliar && (!Number.isFinite(ingreso) || ingreso < 0))
      invalidos.ingresoFamiliar = "El ingreso familiar debe ser mayor o igual a cero.";
    if (valores.integrantes && (!Number.isInteger(integrantes) || integrantes < 1))
      invalidos.integrantes = "La composición familiar debe tener al menos un integrante entero.";
    const controlCorreo = formulario.elements.namedItem("correo") as HTMLInputElement;
    if (valores.correo && controlCorreo.validity.typeMismatch)
      invalidos.correo = "El correo electrónico no tiene un formato válido.";
    if (valores.numeroIdentificacion && ["V", "E"].includes(valores.tipoIdentificacion)
      && !/^\d+$/.test(valores.numeroIdentificacion.replace(/[.\s-]/g, "")))
      invalidos.numeroIdentificacion = "El número de identificación debe contener solo dígitos para tipos V y E.";
    setErrores(invalidos);
    setMensaje("");
    if (Object.keys(invalidos).length) {
      setMensaje("Revisa los campos señalados antes de guardar.");
      return;
    }
    if (!codigoPeriodo) {
      setMensaje("No se pudo confirmar el periodo académico actual. Reintenta la consulta.");
      return;
    }
    enCurso.current = true;
    setGuardando(true);
    try {
      const cuerpo = { ...valores, ingresoFamiliar: ingreso, integrantes };
      const api = apiPostulaciones(token);
      if (inicial) await api.enviarPut<PerfilPostulante>("/perfil", cuerpo);
      else await api.enviarPost("/perfil", cuerpo);
      alGuardar();
    } catch (error) {
      const erroresServidor: Errores = {};
      const generales: string[] = [];
      if (error instanceof ErrorDeApi) {
        for (const [clave, avisos] of Object.entries(error.erroresPorCampo)) {
          const campo = campos.find(c => c.toLowerCase() === clave.toLowerCase());
          if (campo && avisos.length) erroresServidor[campo] = avisos.join(" ");
          else generales.push(...avisos);
        }
        if (error.codigo === "Perfil.IdentificacionDuplicada") erroresServidor.numeroIdentificacion = error.mensaje;
      }
      setErrores(erroresServidor);
      setMensaje(generales.join(" ") || (error instanceof Error ? error.message : "No se pudo guardar el perfil."));
    } finally {
      enCurso.current = false;
      setGuardando(false);
    }
  }

  const errorDe = (campo: CampoPerfil) => errores[campo];
  return (
    <form noValidate className="space-y-5" onSubmit={guardar}>
      <fieldset disabled={guardando} className="space-y-5">
        <section className="grid gap-4 rounded-xl border border-neutro-borde bg-white p-5 sm:grid-cols-2">
          <h2 className="text-titulo-2 sm:col-span-2">Datos personales y de contacto</h2>
          <Campo id="tipoIdentificacion" name="tipoIdentificacion" etiqueta="Tipo de identificación" elemento="seleccion" required
            defaultValue={inicial?.tipoIdentificacion ?? "V"} error={errorDe("tipoIdentificacion")}>
            <option>V</option><option>E</option><option>P</option>
          </Campo>
          <Campo id="numeroIdentificacion" name="numeroIdentificacion" etiqueta="Número de identificación" required
            defaultValue={inicial?.numeroIdentificacion} error={errorDe("numeroIdentificacion")} />
          <Campo id="correo" name="correo" etiqueta="Correo" type="email" required defaultValue={inicial?.correo ?? correo} error={errorDe("correo")} />
          <Campo id="telefono" name="telefono" etiqueta="Teléfono" type="tel" required defaultValue={inicial?.telefono} error={errorDe("telefono")} />
          <div className="sm:col-span-2">
            <Campo id="direccion" name="direccion" etiqueta="Dirección" required defaultValue={inicial?.direccion} error={errorDe("direccion")} />
          </div>
        </section>
        <section className="grid gap-4 rounded-xl border border-neutro-borde bg-white p-5 sm:grid-cols-2">
          <h2 className="text-titulo-2 sm:col-span-2">Datos académicos</h2>
          <p className="text-pequeno text-neutro-texto-2 sm:col-span-2">{avisoElegibilidad}</p>
          <Campo id="universidadId" etiqueta="Universidad" name="universidadId" elemento="seleccion" required
            value={universidadElegible ? universidadId : ""} onChange={evento => { setUniversidadId(evento.target.value); setCarreraId(""); }}
            disabled={!universidades.resultado || !!errorUniversidades} error={errorDe("universidadId")}>
            <option value="">Selecciona una universidad</option>
            {catalogoUniversidades.map(u => <option key={u.id} value={u.id}>{u.nombre}</option>)}
          </Campo>
          <Campo id="carreraId" etiqueta="Carrera" name="carreraId" elemento="seleccion" required
            value={carreraElegible ? carreraId : ""} onChange={evento => setCarreraId(evento.target.value)}
            disabled={!universidadElegible || !catalogoCarreras.length} error={errorDe("carreraId")}>
            <option value="">Selecciona una carrera</option>
            {catalogoCarreras.map(c => <option key={c.id} value={c.id}>{c.nombre}</option>)}
          </Campo>
          {(!universidades.resultado || (universidadElegible && !carreras.resultado)) &&
            <p className="sm:col-span-2" role="status">Consultando catálogo académico…</p>}
          {(errorUniversidades || errorCarreras) && <div className="sm:col-span-2">
            <Alerta tono="peligro" titulo="No se pudo cargar el catálogo">
              <p>{errorCatalogo instanceof ErrorDeApi ? errorCatalogo.mensaje : "Intenta nuevamente en unos instantes."}</p>
              <Boton variante="secundario" onClick={errorUniversidades ? universidades.reintentar : carreras.reintentar}>Reintentar catálogo</Boton>
            </Alerta>
          </div>}
          {universidades.resultado && !errorUniversidades && (!catalogoUniversidades.length ||
            (!!universidadId && !universidadElegible) || (universidadElegible && carreras.resultado && !errorCarreras &&
              (!catalogoCarreras.length || (!!carreraId && !carreraElegible)))) &&
            <div className="sm:col-span-2"><Alerta tono="alerta">La universidad o carrera no está disponible. {avisoElegibilidad}</Alerta></div>}
          <Campo id="periodoAcademico" etiqueta="Periodo académico actual" readOnly value={codigoPeriodo || ""}
            placeholder={errorPeriodo ? "No disponible" : "Consultando…"} ayuda="Se asigna automáticamente según el calendario académico." />
          <Campo id="condicionAcademica" name="condicionAcademica" etiqueta="Condición académica" elemento="seleccion" required
            defaultValue={inicial?.condicionAcademica ?? "Matriculado"} error={errorDe("condicionAcademica")}>
            <option>Matriculado</option><option>Admitido</option>
          </Campo>
          {errorPeriodo && <div className="sm:col-span-2"><Alerta tono="peligro" titulo="Periodo académico no disponible">
            <Boton variante="secundario" onClick={periodo.reintentar}>Reintentar calendario</Boton>
          </Alerta></div>}
          {inicial && codigoPeriodo && inicial.periodoAcademico !== codigoPeriodo &&
            <p className="sm:col-span-2 text-pequeno">Periodo registrado: {inicial.periodoAcademico}. Al guardar se actualizará al periodo actual.</p>}
        </section>
        <section className="grid gap-4 rounded-xl border border-neutro-borde bg-white p-5 sm:grid-cols-2">
          <h2 className="text-titulo-2 sm:col-span-2">Datos socioeconómicos</h2>
          <Campo id="ingresoFamiliar" name="ingresoFamiliar" etiqueta="Ingreso familiar" type="number" min={0} step="0.01" required
            defaultValue={inicial?.ingresoFamiliar ?? ""} error={errorDe("ingresoFamiliar")} />
          <Campo id="integrantes" name="integrantes" etiqueta="Integrantes del hogar" type="number" min={1} step={1} required
            defaultValue={inicial?.integrantes ?? ""} error={errorDe("integrantes")} />
        </section>
      </fieldset>
      {mensaje && <Alerta tono="peligro" titulo="No se pudo guardar el perfil">{mensaje}</Alerta>}
      <Boton type="submit" cargando={guardando}>{inicial ? "Guardar cambios" : "Guardar perfil"}</Boton>
    </form>
  );
}

export function RegistroDePerfil({ volver }: { volver: string }) {
  const { usuario } = useSesion();
  const token = usuario?.roles.includes("Postulante") ? usuario.token : undefined;
  return token ? <PerfilDeLaCuenta key={usuario?.id} token={token} correo={usuario?.correo} volver={volver} />
    : <Alerta tono="peligro">Necesitas una sesión de postulante para consultar tu perfil.</Alerta>;
}

function PerfilDeLaCuenta({ token, correo, volver }: { token: string; correo?: string; volver: string }) {
  const perfil = useConsulta<PerfilPostulante>("/perfil");
  const [confirmacion, setConfirmacion] = useState("");
  const inicial = perfil.resultado && "datos" in perfil.resultado ? perfil.resultado.datos : undefined;
  const error = perfil.resultado && "error" in perfil.resultado ? perfil.resultado.error : null;
  const requiereRegistro = error instanceof ErrorDeApi && error.estado === 404 && error.codigo === "Perfil.NoEncontrado";
  const retornoConvocatoria = volver !== "/convocatorias";

  return (
    <section className="max-w-3xl space-y-5">
      <div className="space-y-2">
        <h1 className="text-titulo-1">Mi perfil</h1>
        <p className="text-cuerpo text-neutro-texto-2">Completa o actualiza tus datos para postular a las becas de ASCENSO.</p>
        <Link href={volver} className="font-semibold text-marca-verde underline">
          {retornoConvocatoria ? "Volver a la convocatoria" : "Ver convocatorias abiertas"}
        </Link>
      </div>
      {confirmacion && <Alerta tono="exito">{confirmacion}</Alerta>}
      {inicial && !confirmacion && <Alerta tono="exito">Tu perfil está registrado. Puedes actualizar tus datos.</Alerta>}
      {!perfil.resultado ? <p role="status">Consultando perfil…</p>
        : inicial || requiereRegistro ? <FormularioDePerfil inicial={inicial} correo={correo} token={token} alIntentar={() => setConfirmacion("")}
          alGuardar={() => { setConfirmacion(inicial ? "Cambios guardados correctamente." : "Tu perfil está registrado. Ya puedes consultar las convocatorias y postular si cumples sus requisitos."); perfil.reintentar(); }} />
        : <Alerta tono="peligro" titulo="No se pudo consultar el perfil">
          <p>{error instanceof Error ? error.message : "Intenta de nuevo."}</p>
          <Boton variante="secundario" onClick={perfil.reintentar}>Reintentar</Boton>
        </Alerta>}
    </section>
  );
}
