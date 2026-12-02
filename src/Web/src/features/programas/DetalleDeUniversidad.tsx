"use client";

import { useCallback, useState, type FormEvent, type ReactNode } from "react";

import { useSesion } from "@/shared/auth/AuthContext";
import { ErrorDeApi } from "@/shared/api/errores";
import { Alerta, Boton, Campo, EstadoVacio, Insignia, Modal, Tabla, type ColumnaTabla } from "@/shared/ui";

import {
  ETIQUETA_FORMATO_DE_NOTAS,
  ETIQUETA_TIPO_DE_CUENTA,
  nombreDePeriodo,
  PERIODOS_ACADEMICOS,
} from "./catalogos";
import { ModalDeArchivo } from "./ModalDeArchivo";
import { CODIGO_DE_DEMOSTRACION } from "./datosSimulados";
import { esError, esNoEncontrado, mensajeDeError } from "./errores";
import { aNumero, hoyIso, type Errores } from "./modeloDeDonantes";
import {
  montoValido,
  numeroDeCuentaLimpio,
  validarConvenio,
  validarCostos,
  validarDatosBancarios,
  type ValoresDelConvenio,
} from "./modeloDeUniversidades";
import {
  AvisoDeSegundoFactor,
  Cargando,
  Dato,
  EncabezadoDePagina,
  EnlaceVolver,
  ErrorDeCarga,
  fechaCorta,
  fechaYHora,
  monto,
  Seccion,
} from "./piezas";
import { TipoDeCuenta, type Convenio, type CostosDeCarrera, type DatosBancarios, type UniversidadDetalle } from "./tipos";
import { CamposDeDatosBancarios, InsigniaDeConvenio } from "./Universidades";
import { useConsultaDeProgramas, useFuenteDeProgramas } from "./useProgramas";

type Carrera = UniversidadDetalle["carreras"][number];

function PieDeModal({ alCerrar, children }: { alCerrar: () => void; children: ReactNode }) {
  return (
    <div className="flex justify-end gap-2">
      <Boton variante="secundario" onClick={alCerrar}>
        Cancelar
      </Boton>
      {children}
    </div>
  );
}

// ── Convenio y carreras (HU-30 FA-3, FA-4) ────────────────────────────────────

function ModalDeRenovacion({
  universidad,
  alCerrar,
  alRenovar,
}: {
  universidad: UniversidadDetalle;
  alCerrar: () => void;
  alRenovar: () => void;
}) {
  const fuente = useFuenteDeProgramas();
  const hoy = hoyIso();
  const [valores, setValores] = useState<ValoresDelConvenio>({ resumen: "", inicio: "", fin: "", documento: null });
  const [errores, setErrores] = useState<Errores>({});
  const [general, setGeneral] = useState<string>();
  const [enviando, setEnviando] = useState(false);
  const vigente = universidad.convenios.find((convenio) => convenio.estado === "Vigente");

  async function renovar(evento: FormEvent<HTMLFormElement>) {
    evento.preventDefault();
    const encontrados = validarConvenio(valores, hoy);
    setErrores(encontrados);
    if (Object.values(encontrados).some(Boolean)) return;
    setEnviando(true);
    try {
      await fuente.renovarConvenio(
        universidad.id,
        { resumen: valores.resumen.trim(), inicio: valores.inicio, fin: valores.fin },
        valores.documento!,
      );
      alRenovar();
    } catch (error) {
      setGeneral(mensajeDeError(error, "No se pudo registrar el convenio."));
    } finally {
      setEnviando(false);
    }
  }

  return (
    <Modal abierto titulo="Renovar convenio" onCerrar={alCerrar}>
      <form className="flex flex-col gap-4" onSubmit={renovar} noValidate>
        {vigente && (
          <Alerta tono="info">
            El convenio Vigente (hasta el {fechaCorta(vigente.fin)}) pasará a Vencido y quedará en el historial.
          </Alerta>
        )}
        <Campo
          id="renovacion-resumen"
          etiqueta="Resumen del convenio"
          elemento="area"
          rows={3}
          value={valores.resumen}
          onChange={(evento) => setValores({ ...valores, resumen: evento.target.value })}
          error={errores.resumen}
        />
        <div className="grid gap-4 sm:grid-cols-2">
          <Campo
            id="renovacion-inicio"
            etiqueta="Inicio"
            type="date"
            value={valores.inicio}
            onChange={(evento) => setValores({ ...valores, inicio: evento.target.value })}
            error={errores.inicio}
          />
          <Campo
            id="renovacion-fin"
            etiqueta="Fin"
            type="date"
            min={hoy}
            value={valores.fin}
            onChange={(evento) => setValores({ ...valores, fin: evento.target.value })}
            error={errores.fin}
          />
        </div>
        <Campo
          id="renovacion-documento"
          etiqueta="Documento del convenio (PDF)"
          type="file"
          accept="application/pdf"
          onChange={(evento) => setValores({ ...valores, documento: evento.target.files?.[0] ?? null })}
          error={errores.documento}
          ayuda="Máximo 10 MB."
        />
        {general && <Alerta tono="peligro">{general}</Alerta>}
        <PieDeModal alCerrar={alCerrar}>
          <Boton type="submit" cargando={enviando}>
            Registrar convenio
          </Boton>
        </PieDeModal>
      </form>
    </Modal>
  );
}

function ModalDeCarrera({
  universidadId,
  alCerrar,
  alAgregar,
}: {
  universidadId: string;
  alCerrar: () => void;
  alAgregar: (nombre: string) => void;
}) {
  const fuente = useFuenteDeProgramas();
  const [valores, setValores] = useState({ nombre: "", periodoAcademicoId: "", costo: "" });
  const [errores, setErrores] = useState<Errores>({});
  const [general, setGeneral] = useState<string>();
  const [enviando, setEnviando] = useState(false);

  async function agregar(evento: FormEvent<HTMLFormElement>) {
    evento.preventDefault();
    const encontrados: Errores = {};
    const nombre = valores.nombre.trim();
    if (nombre.length < 2 || nombre.length > 150) encontrados.nombre = "Escribe el nombre de la carrera (2 a 150 caracteres).";
    if (!valores.periodoAcademicoId) encontrados.periodo = "Selecciona el periodo del costo.";
    if (!montoValido(valores.costo)) encontrados.costo = "El costo de referencia debe ser mayor que cero.";
    setErrores(encontrados);
    if (Object.values(encontrados).some(Boolean)) return;
    setEnviando(true);
    try {
      await fuente.agregarCarrera(universidadId, { nombre, periodoAcademicoId: valores.periodoAcademicoId, costo: aNumero(valores.costo) });
      alAgregar(nombre);
    } catch (error) {
      setGeneral(mensajeDeError(error, "No se pudo agregar la carrera."));
    } finally {
      setEnviando(false);
    }
  }

  return (
    <Modal abierto titulo="Agregar carrera al convenio" onCerrar={alCerrar}>
      <form className="flex flex-col gap-4" onSubmit={agregar} noValidate>
        <Campo
          id="nueva-carrera-nombre"
          etiqueta="Carrera"
          value={valores.nombre}
          onChange={(evento) => setValores({ ...valores, nombre: evento.target.value })}
          error={errores.nombre}
        />
        <div className="grid gap-4 sm:grid-cols-2">
          <Campo
            id="nueva-carrera-periodo"
            etiqueta="Periodo del costo"
            elemento="seleccion"
            value={valores.periodoAcademicoId}
            onChange={(evento) => setValores({ ...valores, periodoAcademicoId: evento.target.value })}
            error={errores.periodo}
          >
            <option value="">Selecciona un periodo</option>
            {PERIODOS_ACADEMICOS.map((periodo) => (
              <option key={periodo.id} value={periodo.id}>
                {periodo.nombre}
              </option>
            ))}
          </Campo>
          <Campo
            id="nueva-carrera-costo"
            etiqueta="Costo de matrícula (USD)"
            inputMode="decimal"
            value={valores.costo}
            onChange={(evento) => setValores({ ...valores, costo: evento.target.value })}
            error={errores.costo}
          />
        </div>
        {general && <Alerta tono="peligro">{general}</Alerta>}
        <PieDeModal alCerrar={alCerrar}>
          <Boton type="submit" cargando={enviando}>
            Agregar carrera
          </Boton>
        </PieDeModal>
      </form>
    </Modal>
  );
}

function ModalDeRetiro({
  universidadId,
  carrera,
  alCerrar,
  alRetirar,
}: {
  universidadId: string;
  carrera: Carrera;
  alCerrar: () => void;
  alRetirar: () => void;
}) {
  const fuente = useFuenteDeProgramas();
  const [error, setError] = useState<string>();
  const [enviando, setEnviando] = useState(false);

  async function retirar() {
    setEnviando(true);
    setError(undefined);
    try {
      await fuente.retirarCarrera(universidadId, carrera.id);
      alRetirar();
    } catch (fallo) {
      setError(mensajeDeError(fallo, "No se pudo retirar la carrera."));
    } finally {
      setEnviando(false);
    }
  }

  return (
    <Modal abierto titulo="Retirar carrera" onCerrar={alCerrar}>
      <div className="flex flex-col gap-4">
        <p>
          {carrera.nombre} dejará de ofrecerse a postulantes y programas. Las becas vigentes en esa carrera no cambian.
        </p>
        {error && <Alerta tono="peligro">{error}</Alerta>}
        <PieDeModal alCerrar={alCerrar}>
          <Boton variante="peligro" cargando={enviando} onClick={() => void retirar()}>
            Retirar carrera
          </Boton>
        </PieDeModal>
      </div>
    </Modal>
  );
}

// ── Datos bancarios con código de un solo uso ─────────────────────────────────

function ModalDeDatosBancarios({
  universidadId,
  alCerrar,
  alCambiar,
}: {
  universidadId: string;
  alCerrar: () => void;
  alCambiar: (cuentaEnmascarada: string) => void;
}) {
  const fuente = useFuenteDeProgramas();
  const { modo } = useSesion();
  const [datos, setDatos] = useState<DatosBancarios>({ banco: "", tipoDeCuenta: TipoDeCuenta.Corriente, numeroDeCuenta: "", titular: "" });
  const [errores, setErrores] = useState<Errores>({});
  const [solicitud, setSolicitud] = useState<{ venceEn: string; datos: DatosBancarios }>();
  const [codigo, setCodigo] = useState("");
  const [general, setGeneral] = useState<string>();
  const [enviando, setEnviando] = useState(false);

  async function pedirCodigo(evento: FormEvent<HTMLFormElement>) {
    evento.preventDefault();
    const encontrados = validarDatosBancarios(datos);
    setErrores(encontrados);
    setGeneral(undefined);
    if (Object.values(encontrados).some(Boolean)) return;
    const limpios = { ...datos, banco: datos.banco.trim(), titular: datos.titular.trim(), numeroDeCuenta: numeroDeCuentaLimpio(datos.numeroDeCuenta) };
    setEnviando(true);
    try {
      const { venceEn } = await fuente.solicitarCodigoDeDatosBancarios(universidadId, limpios);
      setSolicitud({ venceEn, datos: limpios });
    } catch (error) {
      setGeneral(mensajeDeError(error, "No se pudo enviar el código de confirmación."));
    } finally {
      setEnviando(false);
    }
  }

  async function confirmar(evento: FormEvent<HTMLFormElement>) {
    evento.preventDefault();
    if (!solicitud) return;
    if (!/^\d{4,8}$/.test(codigo.trim())) {
      setErrores({ codigo: "Escribe el código que recibiste." });
      return;
    }
    setEnviando(true);
    setGeneral(undefined);
    try {
      await fuente.cambiarDatosBancarios(universidadId, solicitud.datos, codigo.trim());
      alCambiar(`****${solicitud.datos.numeroDeCuenta.slice(-4)}`);
    } catch (error) {
      setGeneral(
        error instanceof ErrorDeApi && error.codigo.startsWith("Otp.")
          ? `${mensajeDeError(error, "El código no es válido.")} Los datos bancarios no cambiaron.`
          : mensajeDeError(error, "No se pudieron cambiar los datos bancarios."),
      );
    } finally {
      setEnviando(false);
    }
  }

  return (
    <Modal abierto titulo="Cambiar datos bancarios" onCerrar={alCerrar}>
      {!solicitud ? (
        <form className="flex flex-col gap-4" onSubmit={pedirCodigo} noValidate>
          <p className="text-cuerpo text-neutro-texto-2">
            Para confirmar el cambio se enviará un código de un solo uso, válido solo para estos datos exactos.
          </p>
          <CamposDeDatosBancarios datos={datos} errores={errores} alCambiar={setDatos} />
          {general && <Alerta tono="peligro">{general}</Alerta>}
          <PieDeModal alCerrar={alCerrar}>
            <Boton type="submit" cargando={enviando}>
              Enviar código
            </Boton>
          </PieDeModal>
        </form>
      ) : (
        <form className="flex flex-col gap-4" onSubmit={confirmar} noValidate>
          <Alerta tono="info" titulo="Código enviado">
            Vence el {fechaYHora(solicitud.venceEn)}. Cuenta nueva: {solicitud.datos.banco} ****{solicitud.datos.numeroDeCuenta.slice(-4)}.
            {modo === "simulado" && <> En modo de demostración el código es {CODIGO_DE_DEMOSTRACION}.</>}
          </Alerta>
          <Campo
            id="codigo-bancario"
            etiqueta="Código de confirmación"
            inputMode="numeric"
            autoComplete="one-time-code"
            maxLength={8}
            value={codigo}
            onChange={(evento) => setCodigo(evento.target.value)}
            error={errores.codigo}
          />
          {general && <Alerta tono="peligro">{general}</Alerta>}
          <PieDeModal alCerrar={alCerrar}>
            <Boton
              variante="fantasma"
              onClick={() => {
                setSolicitud(undefined);
                setCodigo("");
              }}
            >
              Corregir datos
            </Boton>
            <Boton type="submit" cargando={enviando}>
              Confirmar cambio
            </Boton>
          </PieDeModal>
        </form>
      )}
    </Modal>
  );
}

// ── Costos de matrícula (HU-31) ───────────────────────────────────────────────

function carrerasConError(error: unknown): string[] {
  const carreras = error instanceof ErrorDeApi ? error.extensiones.carreras : undefined;
  return Array.isArray(carreras) ? carreras.filter((id): id is string => typeof id === "string") : [];
}

function ModalDeCostosDelPeriodo({
  universidadId,
  carreras,
  alCerrar,
  alRegistrar,
}: {
  universidadId: string;
  carreras: CostosDeCarrera[];
  alCerrar: () => void;
  alRegistrar: (periodo: string) => void;
}) {
  const fuente = useFuenteDeProgramas();
  const activas = carreras.filter((carrera) => carrera.activa);
  const [periodo, setPeriodo] = useState("");
  const [montos, setMontos] = useState<Record<string, string>>(() => Object.fromEntries(activas.map((carrera) => [carrera.carreraId, ""])));
  const [errores, setErrores] = useState<Errores>({});
  const [general, setGeneral] = useState<string>();
  const [enviando, setEnviando] = useState(false);
  const yaRegistrado = (carrera: CostosDeCarrera) => carrera.costos.some((costo) => costo.periodoAcademicoId === periodo);

  async function registrar(evento: FormEvent<HTMLFormElement>) {
    evento.preventDefault();
    const { errores: encontrados, costos } = validarCostos(montos);
    if (!periodo) encontrados.periodo = "Selecciona el periodo académico.";
    activas.forEach((carrera) => {
      if (periodo && montos[carrera.carreraId]?.trim() && yaRegistrado(carrera))
        encontrados[carrera.carreraId] = "Ya tiene costo en este periodo; corrígelo desde la tabla.";
    });
    setErrores(encontrados);
    setGeneral(encontrados.general);
    if (Object.values(encontrados).some(Boolean)) return;
    setEnviando(true);
    try {
      await fuente.registrarCostos(universidadId, periodo, costos);
      alRegistrar(nombreDePeriodo(periodo));
    } catch (error) {
      const señaladas = carrerasConError(error);
      setErrores(Object.fromEntries(señaladas.map((id) => [id, "Revisa este costo."])));
      setGeneral(`${mensajeDeError(error, "No se pudieron registrar los costos.")} No se registró ningún costo.`);
    } finally {
      setEnviando(false);
    }
  }

  return (
    <Modal abierto titulo="Registrar costos de un periodo" onCerrar={alCerrar}>
      <form className="flex flex-col gap-4" onSubmit={registrar} noValidate>
        <p className="text-cuerpo text-neutro-texto-2">
          Se registran todos o ninguno. Deja vacía una carrera para no registrarle costo en este periodo.
        </p>
        <Campo
          id="costos-del-periodo"
          etiqueta="Periodo académico"
          elemento="seleccion"
          value={periodo}
          onChange={(evento) => setPeriodo(evento.target.value)}
          error={errores.periodo}
        >
          <option value="">Selecciona un periodo</option>
          {PERIODOS_ACADEMICOS.map((opcion) => (
            <option key={opcion.id} value={opcion.id}>
              {opcion.nombre}
            </option>
          ))}
        </Campo>
        <ul className="flex max-h-72 flex-col gap-3 overflow-y-auto pr-1">
          {activas.map((carrera) => (
            <li key={carrera.carreraId}>
              <Campo
                id={`costo-${carrera.carreraId}`}
                etiqueta={carrera.nombre}
                inputMode="decimal"
                placeholder={periodo && yaRegistrado(carrera) ? "Ya registrado" : "USD"}
                value={montos[carrera.carreraId] ?? ""}
                onChange={(evento) => setMontos({ ...montos, [carrera.carreraId]: evento.target.value })}
                error={errores[carrera.carreraId]}
              />
            </li>
          ))}
        </ul>
        {general && <Alerta tono="peligro">{general}</Alerta>}
        <PieDeModal alCerrar={alCerrar}>
          <Boton type="submit" cargando={enviando}>
            Registrar costos
          </Boton>
        </PieDeModal>
      </form>
    </Modal>
  );
}

interface CostoSeleccionado {
  carrera: CostosDeCarrera;
  periodoAcademicoId: string;
  monto: number;
}

function ModalDeCorreccion({
  universidadId,
  seleccion,
  alCerrar,
  alCorregir,
}: {
  universidadId: string;
  seleccion: CostoSeleccionado;
  alCerrar: () => void;
  alCorregir: (mensaje: string) => void;
}) {
  const fuente = useFuenteDeProgramas();
  const [valores, setValores] = useState({ monto: "", justificacion: "" });
  const [errores, setErrores] = useState<Errores>({});
  const [general, setGeneral] = useState<{ tono: "peligro" | "alerta"; texto: string }>();
  const [enviando, setEnviando] = useState(false);

  async function corregir(evento: FormEvent<HTMLFormElement>) {
    evento.preventDefault();
    const encontrados: Errores = {};
    if (!montoValido(valores.monto)) encontrados.monto = "El costo debe ser mayor que cero.";
    else if (aNumero(valores.monto) === seleccion.monto) encontrados.monto = "El monto nuevo es igual al actual.";
    if (!valores.justificacion.trim()) encontrados.justificacion = "Indica por qué se corrige el costo.";
    setErrores(encontrados);
    if (Object.values(encontrados).some(Boolean)) return;
    setEnviando(true);
    setGeneral(undefined);
    try {
      await fuente.corregirCosto(universidadId, seleccion.carrera.carreraId, seleccion.periodoAcademicoId, {
        monto: aNumero(valores.monto),
        justificacion: valores.justificacion.trim(),
      });
      alCorregir(
        `Costo de ${seleccion.carrera.nombre} en ${nombreDePeriodo(seleccion.periodoAcademicoId)} corregido a ${monto(aNumero(valores.monto))}.`,
      );
    } catch (error) {
      setGeneral(
        esError(error, "Costo.YaUsadoEnCalculos")
          ? { tono: "alerta", texto: "Ese periodo ya tiene cálculos asociados (ofertas, renovaciones o desembolsos): el costo no se puede corregir." }
          : { tono: "peligro", texto: mensajeDeError(error, "No se pudo corregir el costo.") },
      );
    } finally {
      setEnviando(false);
    }
  }

  return (
    <Modal abierto titulo="Corregir costo de matrícula" onCerrar={alCerrar}>
      <form className="flex flex-col gap-4" onSubmit={corregir} noValidate>
        <dl className="grid gap-3 rounded-lg bg-neutro-fondo p-4 sm:grid-cols-3">
          <Dato etiqueta="Carrera">{seleccion.carrera.nombre}</Dato>
          <Dato etiqueta="Periodo">{nombreDePeriodo(seleccion.periodoAcademicoId)}</Dato>
          <Dato etiqueta="Costo actual">{monto(seleccion.monto)}</Dato>
        </dl>
        <Campo
          id="correccion-monto"
          etiqueta="Costo corregido (USD)"
          inputMode="decimal"
          value={valores.monto}
          onChange={(evento) => setValores({ ...valores, monto: evento.target.value })}
          error={errores.monto}
        />
        <Campo
          id="correccion-justificacion"
          etiqueta="Justificación"
          elemento="area"
          rows={3}
          value={valores.justificacion}
          onChange={(evento) => setValores({ ...valores, justificacion: evento.target.value })}
          error={errores.justificacion}
          ayuda="Queda en el historial del costo junto con el monto anterior."
        />
        {general && <Alerta tono={general.tono}>{general.texto}</Alerta>}
        <PieDeModal alCerrar={alCerrar}>
          <Boton type="submit" cargando={enviando}>
            Corregir costo
          </Boton>
        </PieDeModal>
      </form>
    </Modal>
  );
}

function CostosDeMatricula({
  universidadId,
  puedeAdministrar,
  convenioVigente,
  alAviso,
}: {
  universidadId: string;
  puedeAdministrar: boolean;
  convenioVigente: boolean;
  alAviso: (mensaje: string) => void;
}) {
  const costos = useConsultaDeProgramas(`costos:${universidadId}`, (f) => f.obtenerCostos(universidadId));
  const [modal, setModal] = useState<"registrar" | CostoSeleccionado>();

  if (!costos.resultado) return <Cargando mensaje="Cargando costos de matrícula…" />;
  if (costos.error !== undefined)
    return (
      <ErrorDeCarga titulo="No se pudieron cargar los costos" error={costos.error} alReintentar={costos.recargar} reintentando={costos.actualizando} />
    );

  const carreras = costos.datos!;
  const periodos = PERIODOS_ACADEMICOS.filter((periodo) =>
    carreras.some((carrera) => carrera.costos.some((costo) => costo.periodoAcademicoId === periodo.id)),
  );
  const correcciones = carreras
    .flatMap((carrera) =>
      carrera.costos.flatMap((costo) => costo.correcciones.map((correccion) => ({ ...correccion, carrera: carrera.nombre, periodo: costo.periodoAcademicoId }))),
    )
    .sort((a, b) => b.registradoEn.localeCompare(a.registradoEn));

  const columnas: ColumnaTabla<CostosDeCarrera>[] = [
    {
      clave: "carrera",
      encabezado: "Carrera",
      render: (fila) => (
        <div className="flex flex-col items-start gap-1">
          <span>{fila.nombre}</span>
          {!fila.activa && <Insignia>Retirada</Insignia>}
        </div>
      ),
    },
    ...periodos.map<ColumnaTabla<CostosDeCarrera>>((periodo) => ({
      clave: periodo.id,
      encabezado: periodo.nombre,
      alineacion: "derecha",
      render: (fila) => {
        const costo = fila.costos.find((c) => c.periodoAcademicoId === periodo.id);
        if (!costo) return <span className="text-neutro-texto-3">—</span>;
        return (
          <div className="flex flex-col items-end gap-0.5">
            <span>{monto(costo.monto)}</span>
            {costo.correcciones.length > 0 && <span className="text-pequeno text-neutro-texto-3">corregido</span>}
            {puedeAdministrar && (
              <Boton
                variante="fantasma"
                tamano="sm"
                aria-label={`Corregir el costo de ${fila.nombre} en ${periodo.nombre}`}
                onClick={() => setModal({ carrera: fila, periodoAcademicoId: periodo.id, monto: costo.monto })}
              >
                Corregir
              </Boton>
            )}
          </div>
        );
      },
    })),
  ];

  return (
    <div className="flex flex-col gap-4">
      {puedeAdministrar && (
        <div>
          <Boton variante="secundario" tamano="sm" disabled={!convenioVigente} onClick={() => setModal("registrar")}>
            Registrar costos de un periodo
          </Boton>
          {!convenioVigente && (
            <p className="mt-1 text-pequeno text-neutro-texto-3">Requiere un convenio Vigente.</p>
          )}
        </div>
      )}
      <Tabla columnas={columnas} filas={carreras} claveDeFila={(fila) => fila.carreraId} mensajeVacio="Sin costos registrados." />
      <div className="flex flex-col gap-2">
        <h3 className="text-titulo-3 text-neutro-tinta">Historial de correcciones</h3>
        {correcciones.length === 0 ? (
          <p className="text-pequeno text-neutro-texto-3">Ningún costo se ha corregido.</p>
        ) : (
          <ul className="flex flex-col divide-y divide-neutro-borde">
            {correcciones.map((correccion) => (
              <li key={`${correccion.carrera}-${correccion.registradoEn}`} className="flex flex-col gap-0.5 py-2">
                <span className="text-cuerpo-fuerte text-neutro-tinta">
                  {correccion.carrera} · {nombreDePeriodo(correccion.periodo)}: {monto(correccion.montoAnterior)} → {monto(correccion.montoNuevo)}
                </span>
                <span className="text-pequeno text-neutro-texto-3">
                  {correccion.justificacion} · {fechaYHora(correccion.registradoEn)}
                </span>
              </li>
            ))}
          </ul>
        )}
      </div>

      {modal === "registrar" && (
        <ModalDeCostosDelPeriodo
          universidadId={universidadId}
          carreras={carreras}
          alCerrar={() => setModal(undefined)}
          alRegistrar={(periodo) => {
            setModal(undefined);
            alAviso(`Costos de ${periodo} registrados. Los periodos anteriores no cambian.`);
            costos.recargar();
          }}
        />
      )}
      {typeof modal === "object" && (
        <ModalDeCorreccion
          universidadId={universidadId}
          seleccion={modal}
          alCerrar={() => setModal(undefined)}
          alCorregir={(mensaje) => {
            setModal(undefined);
            alAviso(mensaje);
            costos.recargar();
          }}
        />
      )}
    </div>
  );
}

// ── Pantalla ──────────────────────────────────────────────────────────────────

const COLUMNAS_CONVENIOS: ColumnaTabla<Convenio>[] = [
  { clave: "resumen", encabezado: "Resumen", render: (fila) => fila.resumen },
  { clave: "vigencia", encabezado: "Vigencia", render: (fila) => `${fechaCorta(fila.inicio)} – ${fechaCorta(fila.fin)}` },
  { clave: "estado", encabezado: "Estado", render: (fila) => <InsigniaDeConvenio estado={fila.estado} /> },
];

function ModalDeConvenio({ universidadId, convenio, alCerrar }: { universidadId: string; convenio: Convenio; alCerrar: () => void }) {
  const fuente = useFuenteDeProgramas();
  const convenioId = convenio.id;
  const cargar = useCallback(() => fuente.descargarDocumentoDeConvenio(universidadId, convenioId), [fuente, universidadId, convenioId]);
  return <ModalDeArchivo titulo="Documento del convenio" cargar={cargar} alCerrar={alCerrar} />;
}

type ModalDeUniversidad = "renovar" | "carrera" | "bancarios" | { retirar: Carrera };

/** HU-30 y HU-31: detalle de la universidad aliada, su convenio, carreras, costos y cuenta. */
export function DetalleDeUniversidad({ universidadId }: { universidadId: string }) {
  const { usuario } = useSesion();
  const esDireccion = !!usuario?.roles.includes("Direccion");
  const universidad = useConsultaDeProgramas(`universidad:${universidadId}`, (f) => f.obtenerUniversidad(universidadId));
  const [modal, setModal] = useState<ModalDeUniversidad>();
  const [convenioAbierto, setConvenioAbierto] = useState<Convenio>();
  const [aviso, setAviso] = useState<string>();
  const [versionDeCostos, setVersionDeCostos] = useState(0);

  if (!universidad.resultado) return <Cargando mensaje="Cargando universidad…" />;
  if (universidad.error !== undefined) {
    return (
      <section className="flex flex-col gap-4">
        <EnlaceVolver href="/programas/universidades">Volver a universidades</EnlaceVolver>
        {esNoEncontrado(universidad.error) ? (
          <EstadoVacio mensaje="La universidad no existe." />
        ) : (
          <ErrorDeCarga
            titulo="No se pudo cargar la universidad"
            error={universidad.error}
            alReintentar={universidad.recargar}
            reintentando={universidad.actualizando}
          />
        )}
      </section>
    );
  }

  const datos = universidad.datos!;
  const vigente = datos.convenios.find((convenio) => convenio.estado === "Vigente");
  const terminar = (mensaje: string, recargarCostos = false) => {
    setModal(undefined);
    setAviso(mensaje);
    universidad.recargar();
    if (recargarCostos) setVersionDeCostos((anterior) => anterior + 1);
  };

  const columnasCarreras: ColumnaTabla<Carrera>[] = [
    { clave: "nombre", encabezado: "Carrera", render: (fila) => fila.nombre },
    {
      clave: "estado",
      encabezado: "Estado",
      render: (fila) =>
        fila.activa ? (
          <Insignia tono="exito">Activa</Insignia>
        ) : (
          <Insignia>{fila.retiradaEn ? `Retirada el ${fechaCorta(fila.retiradaEn)}` : "Retirada"}</Insignia>
        ),
    },
    ...(esDireccion
      ? [
          {
            clave: "acciones",
            encabezado: "",
            alineacion: "derecha" as const,
            render: (fila: Carrera) =>
              fila.activa && (
                <Boton variante="fantasma" tamano="sm" onClick={() => setModal({ retirar: fila })}>
                  Retirar
                </Boton>
              ),
          },
        ]
      : []),
  ];

  return (
    <section className="flex flex-col gap-6">
      <EnlaceVolver href="/programas/universidades">Volver a universidades</EnlaceVolver>
      <EncabezadoDePagina
        titulo={datos.nombre}
        descripcion={`RIF ${datos.identificacion}`}
        acciones={
          esDireccion && (
            <>
              <Boton variante="secundario" onClick={() => setModal("carrera")} disabled={!vigente}>
                Agregar carrera
              </Boton>
              <Boton onClick={() => setModal("renovar")}>Renovar convenio</Boton>
            </>
          )
        }
      >
        <div className="flex flex-wrap gap-2">
          <InsigniaDeConvenio estado={vigente ? "Vigente" : datos.convenios.length ? "Vencido" : null} />
          {datos.disponible ? <Insignia tono="exito">Se ofrece</Insignia> : <Insignia>No se ofrece</Insignia>}
        </div>
      </EncabezadoDePagina>
      <AvisoDeSegundoFactor />
      {aviso && <Alerta tono="exito">{aviso}</Alerta>}
      {!datos.disponible && (
        <Alerta tono="alerta" titulo="La universidad no se ofrece">
          Sin un convenio Vigente no aparece para nuevos perfiles, programas ni postulaciones. Las becas vigentes no cambian.
        </Alerta>
      )}

      <Seccion titulo="Convenios" descripcion="Solo hay un convenio Vigente; los anteriores quedan en el historial.">
        <Tabla
          columnas={[
            ...COLUMNAS_CONVENIOS,
            {
              clave: "documento",
              encabezado: "Documento",
              render: (fila) => (
                <Boton variante="fantasma" tamano="sm" onClick={() => setConvenioAbierto(fila)}>
                  Abrir PDF
                </Boton>
              ),
            },
          ]}
          filas={[...datos.convenios].reverse()}
          claveDeFila={(fila) => fila.id}
          mensajeVacio="Sin convenios registrados."
        />
      </Seccion>

      {convenioAbierto && datos.convenios.some((c) => c.id === convenioAbierto.id) && (
        <ModalDeConvenio universidadId={universidadId} convenio={convenioAbierto} alCerrar={() => setConvenioAbierto(undefined)} />
      )}

      <Seccion titulo="Carreras del convenio" descripcion="Una carrera retirada deja de ofrecerse sin afectar becas vigentes.">
        <Tabla columnas={columnasCarreras} filas={datos.carreras} claveDeFila={(fila) => fila.id} mensajeVacio="Sin carreras." />
      </Seccion>

      <Seccion
        titulo="Costos de matrícula de referencia"
        descripcion="Por carrera y periodo. Un costo ya usado en ofertas, renovaciones o desembolsos no se corrige."
      >
        <CostosDeMatricula
          key={versionDeCostos}
          universidadId={universidadId}
          puedeAdministrar={esDireccion}
          convenioVigente={!!vigente}
          alAviso={setAviso}
        />
      </Seccion>

      <div className="grid gap-6 xl:grid-cols-2">
        <Seccion titulo="Contacto designado">
          <dl className="grid gap-4 sm:grid-cols-2">
            <Dato etiqueta="Nombre">{datos.contacto.nombre}</Dato>
            <Dato etiqueta="Cargo">{datos.contacto.cargo}</Dato>
            <Dato etiqueta="Correo">{datos.contacto.correo}</Dato>
            <Dato etiqueta="Teléfono">{datos.contacto.telefono}</Dato>
          </dl>
        </Seccion>
        <Seccion
          titulo="Datos bancarios"
          descripcion="Para el pago directo de matrícula. Solo se muestran los últimos 4 dígitos."
          acciones={
            esDireccion && (
              <Boton variante="secundario" tamano="sm" onClick={() => setModal("bancarios")}>
                Cambiar datos bancarios
              </Boton>
            )
          }
        >
          <dl className="grid gap-4 sm:grid-cols-2">
            <Dato etiqueta="Banco">{datos.datosBancarios.banco}</Dato>
            <Dato etiqueta="Tipo de cuenta">{ETIQUETA_TIPO_DE_CUENTA[datos.datosBancarios.tipoDeCuenta]}</Dato>
            <Dato etiqueta="Cuenta">{datos.datosBancarios.cuentaEnmascarada}</Dato>
            <Dato etiqueta="Titular">{datos.datosBancarios.titular}</Dato>
          </dl>
        </Seccion>
      </div>

      <Seccion titulo="Integración académica">
        {datos.integracion ? (
          <dl className="grid gap-4 sm:grid-cols-3">
            <Dato etiqueta="URL de la API">{datos.integracion.urlDeLaApi}</Dato>
            <Dato etiqueta="Formato de notas">{ETIQUETA_FORMATO_DE_NOTAS[datos.integracion.formato]}</Dato>
            {datos.integracion.escalaMinima != null && (
              <Dato etiqueta="Escala">
                {datos.integracion.escalaMinima} a {datos.integracion.escalaMaxima}
              </Dato>
            )}
          </dl>
        ) : (
          <p className="text-cuerpo text-neutro-texto-2">La universidad no tiene una API de notas registrada.</p>
        )}
      </Seccion>

      {modal === "renovar" && (
        <ModalDeRenovacion
          universidad={datos}
          alCerrar={() => setModal(undefined)}
          alRenovar={() => terminar("Convenio registrado como Vigente. El anterior quedó en el historial.")}
        />
      )}
      {modal === "carrera" && (
        <ModalDeCarrera
          universidadId={universidadId}
          alCerrar={() => setModal(undefined)}
          alAgregar={(nombre) => terminar(`${nombre} quedó activa con su costo de referencia.`, true)}
        />
      )}
      {modal === "bancarios" && (
        <ModalDeDatosBancarios
          universidadId={universidadId}
          alCerrar={() => setModal(undefined)}
          alCambiar={(cuenta) => terminar(`Datos bancarios actualizados. Cuenta nueva: ${cuenta}.`)}
        />
      )}
      {typeof modal === "object" && (
        <ModalDeRetiro
          universidadId={universidadId}
          carrera={modal.retirar}
          alCerrar={() => setModal(undefined)}
          alRetirar={() => terminar(`${modal.retirar.nombre} se retiró del convenio.`, true)}
        />
      )}
    </section>
  );
}
