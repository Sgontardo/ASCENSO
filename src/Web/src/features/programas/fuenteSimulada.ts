import { ErrorDeApi } from "@/shared/api/errores";
import type { UsuarioSesion } from "@/shared/auth/tipos";

import { COORDINADORES, COORDINADOR_DE_LA_SESION_SIMULADA, PERIODOS_ACADEMICOS } from "./catalogos";
import {
  almacenInicial,
  CODIGO_DE_DEMOSTRACION,
  DIRECCION_SIMULADA,
  type AlmacenSimulado,
  type AporteSimulado,
  type ProgramaSimulado,
  type UniversidadSimulada,
} from "./datosSimulados";
import type { FuenteDeProgramas } from "./fuenteDeProgramas";
import {
  enmascararIdentificacion,
  formatearIdentificacion,
  normalizarIdentificacion,
  validarAjuste,
  validarContacto,
  validarDonante,
} from "./modeloDeDonantes";
import { errorDelDocumento, normalizarRif, numeroDeCuentaLimpio, validarDatosBancarios } from "./modeloDeUniversidades";
import {
  EstadoDonante,
  EstadoProgramaNumerico,
  TipoCobertura,
  TipoDeDato,
  TipoDeDecision,
  type AporteConsultado,
  type ConfiguracionDelPrograma,
  type DatosBancarios,
  type Faltante,
  type PresupuestoDePrograma,
  type ReservaDePresupuesto,
  type UniversidadDetalle,
  type UniversidadElegible,
} from "./tipos";

/**
 * Adaptador de datos de demostración para el modo de sesión simulada. Reproduce las reglas
 * visibles del servicio (alcance por rol, estados del programa, completitud, versión revisada,
 * duplicados, disponible y neto de aportes, convenio Vigente, código de un solo uso, costos
 * usados) para recorrer las pantallas sin backend. Los cambios viven en memoria.
 */

let almacen: AlmacenSimulado = almacenInicial();
let latenciaMs = 300;

/** Restablece los datos de demostración (pruebas) y permite fijar la latencia simulada. */
export function reiniciarDatosSimulados(opciones: { latenciaMs?: number } = {}): void {
  almacen = almacenInicial();
  if (opciones.latenciaMs !== undefined) latenciaMs = opciones.latenciaMs;
}

function esperar<T>(valor: () => T): Promise<T> {
  return new Promise((resolver, rechazar) => {
    setTimeout(() => {
      try {
        resolver(structuredClone(valor()));
      } catch (error) {
        rechazar(error);
      }
    }, latenciaMs);
  });
}

const ahora = () => new Date().toISOString();
const hoy = () => ahora().slice(0, 10);
const nuevoId = () => globalThis.crypto.randomUUID();
const fallo = (estado: number, codigo: string, mensaje: string, extensiones: Record<string, unknown> = {}) =>
  new ErrorDeApi(estado, codigo, mensaje, {}, extensiones);
const negado = () => fallo(403, "Programa.AccesoDenegado", "No tienes acceso a esta operación.");

// ── Reglas de presupuesto (espejo del agregado ProgramaDeBeca) ────────────────

const netoDelAporte = (aporte: AporteSimulado) => aporte.monto + aporte.ajustes.reduce((suma, ajuste) => suma + ajuste.monto, 0);

function cifras(programa: ProgramaSimulado): PresupuestoDePrograma {
  const vigentes = programa.reservas.filter((r) => r.estado === "Vigente");
  const pendiente = (origen: ReservaDePresupuesto["origen"]) =>
    vigentes.filter((r) => r.origen === origen).reduce((suma, r) => suma + r.montoReservado - r.montoDesembolsado, 0);
  const presupuestoTotal = programa.aportes.reduce((suma, aporte) => suma + netoDelAporte(aporte), 0);
  const ofertasEmitidas = pendiente("Oferta");
  const becasSinDesembolsar = pendiente("Beca");
  const renovacionesPendientes = pendiente("Renovacion");
  const comprometido = ofertasEmitidas + becasSinDesembolsar + renovacionesPendientes;
  const desembolsado = programa.reservas.reduce((suma, r) => suma + r.montoDesembolsado, 0);
  const disponible = presupuestoTotal - comprometido - desembolsado;

  return {
    programaId: programa.id,
    nombre: programa.nombre,
    coordinadorId: programa.coordinadorId,
    estado: programa.estado,
    presupuestoTotal,
    ofertasEmitidas,
    becasSinDesembolsar,
    renovacionesPendientes,
    comprometido,
    desembolsado,
    disponible,
    cupo: programa.cupo,
    cupoDisponible: programa.cupo - vigentes.filter((r) => r.ocupaCupo).length,
    calculadoEn: programa.calculadoEn,
    sinPresupuestoDisponible: disponible <= 0,
  };
}

function faltantes(programa: ProgramaSimulado): Faltante[] {
  const c = programa.configuracion;
  const lista: Faltante[] = [];
  if (!c.universidades.length) lista.push({ codigo: "Configuracion.SinUniversidades", elemento: "Universidades" });
  c.universidades
    .filter((u) => !u.carreraIds.length)
    .forEach((u) => lista.push({ codigo: "Configuracion.UniversidadSinCarreras", elemento: u.universidadId }));
  if (!c.condiciones.length) lista.push({ codigo: "Configuracion.SinCondiciones", elemento: "Condiciones" });
  else if (!c.condiciones.some((condicion) => condicion.esPromedioMinimo))
    lista.push({ codigo: "Configuracion.CondicionBaseRequerida", elemento: "PromedioMinimo" });
  c.condiciones.forEach((condicion) => {
    if (condicion.obligatoria && !condicion.consecuencia)
      lista.push({ codigo: "Configuracion.CondicionSinConsecuencia", elemento: condicion.nombre });
    if (condicion.tipoDeDato === TipoDeDato.Numero && condicion.minimo == null && condicion.maximo == null)
      lista.push({ codigo: "Configuracion.CondicionNumericaSinLimite", elemento: condicion.nombre });
  });
  if (!c.renovacion?.promedioMinimo || !c.renovacion.ventanaDeSolicitudEnDias)
    lista.push({ codigo: "Configuracion.RenovacionIncompleta", elemento: "Renovacion" });
  const plazos = c.plazos ?? {};
  (
    [
      ["diasParaResponderOferta", "DiasParaResponderOferta"],
      ["duracionMaximaDePausaEnDias", "DuracionMaximaDePausaEnDias"],
      ["diasParaReporteAcademico", "DiasParaReporteAcademico"],
      ["diasDeAntelacionDeRecordatorios", "DiasDeAntelacionDeRecordatorios"],
    ] as const
  ).forEach(([clave, elemento]) => {
    if (!((plazos[clave] ?? 0) > 0)) lista.push({ codigo: "Configuracion.PlazoInvalido", elemento });
  });
  if (programa.exigeCompromiso) {
    if (!((plazos.diasParaEntregarCompromiso ?? 0) > 0))
      lista.push({ codigo: "Configuracion.CompromisoIncompleto", elemento: "DiasParaEntregarCompromiso" });
    if (!c.textoDelCompromiso?.trim())
      lista.push({ codigo: "Configuracion.CompromisoIncompleto", elemento: "TextoDelCompromiso" });
  }
  return lista;
}

function configuracionDto(programa: ProgramaSimulado): ConfiguracionDelPrograma {
  return {
    programaId: programa.id,
    estado: EstadoProgramaNumerico[programa.estado],
    exigeCompromiso: programa.exigeCompromiso,
    ...programa.configuracion,
    faltantes: faltantes(programa),
    ultimasObservaciones: programa.ultimasObservaciones,
  };
}

// ── Reglas de universidades (espejo del agregado UniversidadAliada) ───────────

function convenioVigente(universidad: UniversidadSimulada) {
  const fecha = hoy();
  return universidad.convenios.find((c) => c.estado === "Vigente" && c.inicio <= fecha && fecha <= c.fin);
}

function universidadDto(universidad: UniversidadSimulada): UniversidadDetalle {
  const { numeroDeCuenta, ...bancarios } = universidad.datosBancarios;
  return {
    id: universidad.id,
    nombre: universidad.nombre,
    identificacion: universidad.identificacion,
    disponible: !!convenioVigente(universidad),
    contacto: universidad.contacto,
    datosBancarios: { ...bancarios, cuentaEnmascarada: `****${numeroDeCuenta.slice(-4)}` },
    integracion: universidad.integracion,
    convenios: universidad.convenios,
    carreras: universidad.carreras,
    costos: universidad.costos.map(({ carreraId, periodoAcademicoId, monto }) => ({ carreraId, periodoAcademicoId, monto })),
  };
}

function elegibles(): UniversidadElegible[] {
  return almacen.universidades
    .filter((u) => convenioVigente(u))
    .map((u) => ({
      universidadId: u.id,
      nombre: u.nombre,
      carreras: u.carreras.filter((c) => c.activa).map((c) => ({ carreraId: c.id, nombre: c.nombre })),
    }));
}

const periodoExiste = (periodoId: string) => PERIODOS_ACADEMICOS.some((periodo) => periodo.id === periodoId);

/** Crea la fuente simulada con el alcance de la sesión actual. */
export function fuenteSimuladaDeProgramas(usuario: UsuarioSesion | null): FuenteDeProgramas {
  const roles = usuario?.roles ?? [];
  const esDireccion = roles.includes("Direccion");
  const esFinanzas = roles.includes("AdministradorFinanciero");
  const esCoordinador = roles.includes("Coordinador");
  const coordinadorId = usuario ? COORDINADOR_DE_LA_SESION_SIMULADA[usuario.id] ?? usuario.id : "";

  function buscar(programaId: string): ProgramaSimulado {
    const programa = almacen.programas.find((p) => p.id === programaId);
    if (!programa) throw fallo(404, "Programa.NoEncontrado", "El programa no existe.");
    return programa;
  }

  /** Dirección y Finanzas ven todo; el Coordinador solo sus programas (CA-32.5, FA-3). */
  function conAlcance(programaId: string): ProgramaSimulado {
    const programa = buscar(programaId);
    if (esDireccion || esFinanzas) return programa;
    if (esCoordinador && programa.coordinadorId === coordinadorId) return programa;
    throw negado();
  }

  function soloDireccion() {
    if (!esDireccion) throw negado();
  }

  function soloFinanzasODireccion() {
    if (!esDireccion && !esFinanzas) throw negado();
  }

  function soloPersonalInterno() {
    if (!esDireccion && !esCoordinador) throw negado();
  }

  function delCoordinadorResponsable(programaId: string): ProgramaSimulado {
    const programa = buscar(programaId);
    if (!esCoordinador || programa.coordinadorId !== coordinadorId) throw negado();
    return programa;
  }

  function nombreRepetido(nombre: string, periodoId: string, excepto?: string) {
    const repetido = almacen.programas.some(
      (p) => p.id !== excepto && p.periodoInicioId === periodoId && p.nombre.toLowerCase() === nombre.trim().toLowerCase(),
    );
    if (repetido)
      throw fallo(409, "Programa.NombreRepetido", "Ya existe un programa con ese nombre en el periodo académico.");
  }

  function pendienteConVersion(programaId: string, versionRevisada: number): ProgramaSimulado {
    soloDireccion();
    const programa = buscar(programaId);
    if (programa.estado !== "PendienteDeAprobacion")
      throw fallo(409, "Revision.NoEstaPendiente", "El programa ya no está pendiente de aprobación.");
    if (programa.versionDeRevision !== versionRevisada)
      throw fallo(
        409,
        "Revision.VersionDesactualizada",
        "El programa cambió mientras lo revisabas. Vuelve a cargar el resumen antes de decidir.",
      );
    return programa;
  }

  function donante(donanteId: string) {
    const encontrado = almacen.donantes.find((d) => d.id === donanteId);
    if (!encontrado) throw fallo(404, "Donante.NoEncontrado", "El donante no existe.");
    return encontrado;
  }

  function universidad(universidadId: string): UniversidadSimulada {
    const encontrada = almacen.universidades.find((u) => u.id === universidadId);
    if (!encontrada) throw fallo(404, "Universidad.NoEncontrada", "La universidad no existe.");
    return encontrada;
  }

  function primerError(errores: Partial<Record<string, string>>, codigo: string) {
    const mensaje = Object.values(errores).find(Boolean);
    if (mensaje) throw fallo(400, codigo, mensaje);
  }

  function aporteConsultado(programa: ProgramaSimulado, aporte: AporteSimulado): AporteConsultado {
    return {
      aporteId: aporte.aporteId,
      programaId: programa.id,
      nombrePrograma: programa.nombre,
      donanteId: aporte.donanteId,
      nombreDonante: almacen.donantes.find((d) => d.id === aporte.donanteId)?.nombre ?? null,
      periodoAcademicoId: aporte.periodoAcademicoId,
      monto: aporte.monto,
      fechaDelAporte: aporte.fechaDelAporte,
      referenciaDelAcuerdo: aporte.referenciaDelAcuerdo,
      ajustes: aporte.ajustes,
      neto: netoDelAporte(aporte),
    };
  }

  function validarDatosBancariosSimulados(datos: DatosBancarios) {
    if (Object.values(validarDatosBancarios(datos)).some(Boolean))
      throw fallo(400, "Universidad.DatosBancariosInvalidos", "Los datos bancarios no son válidos.");
  }

  return {
    // ── HU-32 / HU-33 ──
    listarProgramas: () =>
      esperar(() =>
        almacen.programas
          .filter((p) => esDireccion || esFinanzas || (esCoordinador && p.coordinadorId === coordinadorId))
          .map(cifras)
          .sort((a, b) => a.nombre.localeCompare(b.nombre, "es")),
      ),

    obtenerPresupuesto: (programaId) =>
      esperar(() => {
        const programa = conAlcance(programaId);
        const netoPorDonante = new Map<string, number>();
        programa.aportes.forEach((a) => netoPorDonante.set(a.donanteId, (netoPorDonante.get(a.donanteId) ?? 0) + netoDelAporte(a)));
        return {
          cifras: cifras(programa),
          aportesPorDonante: [...netoPorDonante].map(([donanteId, neto]) => ({
            donanteId,
            nombre: almacen.donantes.find((d) => d.id === donanteId)?.nombre ?? null,
            neto,
          })),
        };
      }),

    obtenerReservas: (programaId) =>
      esperar(() => {
        const programa = conAlcance(programaId);
        const { presupuestoTotal, comprometido, desembolsado, disponible, cupo, cupoDisponible } = cifras(programa);
        return { programaId, presupuestoTotal, comprometido, desembolsado, disponible, cupo, cupoDisponible, reservas: programa.reservas };
      }),

    // ── HU-26 ──
    registrarPrograma: (solicitud) =>
      esperar(() => {
        soloDireccion();
        nombreRepetido(solicitud.nombre, solicitud.periodoInicioId);
        const inactivo = solicitud.aportes.find(
          (a) => almacen.donantes.find((d) => d.id === a.donanteId)?.estado === EstadoDonante.Inactivo,
        );
        if (inactivo) throw fallo(422, "Programa.DonanteInactivo", "Uno de los donantes está Inactivo y no puede aportar.");
        const registradoEn = ahora();
        const programa: ProgramaSimulado = {
          id: nuevoId(),
          nombre: solicitud.nombre.trim(),
          descripcion: solicitud.descripcion ?? null,
          periodoInicioId: solicitud.periodoInicioId,
          cobertura: solicitud.cobertura,
          cupo: solicitud.cupo,
          duracionPeriodos: solicitud.duracionPeriodos,
          permiteAcumulacion: solicitud.permiteAcumulacion,
          exigeCompromiso: solicitud.exigeCompromiso,
          coordinadorId: solicitud.coordinadorId,
          estado: "EnConfiguracion",
          aportes: solicitud.aportes.map((a) => ({
            aporteId: nuevoId(),
            donanteId: a.donanteId,
            periodoAcademicoId: solicitud.periodoInicioId,
            monto: a.monto,
            fechaDelAporte: registradoEn.slice(0, 10),
            referenciaDelAcuerdo: "Aporte inicial del programa",
            ajustes: [],
          })),
          configuracion: { universidades: [], condiciones: [], renovacion: null, plazos: null, textoDelCompromiso: null },
          versionDeRevision: 0,
          enviadoAAprobacionEn: null,
          ultimasObservaciones: null,
          historial: [],
          reservas: [],
          calculadoEn: registradoEn,
        };
        almacen.programas.push(programa);
        return {
          id: programa.id,
          nombre: programa.nombre,
          estado: EstadoProgramaNumerico.EnConfiguracion,
          presupuestoTotal: cifras(programa).presupuestoTotal,
        };
      }),

    modificarPrograma: (programaId, solicitud) =>
      esperar(() => {
        soloDireccion();
        const programa = buscar(programaId);
        if (programa.estado === "PendienteDeAprobacion")
          throw fallo(422, "Programa.ModificacionNoPermitida", "Un programa Pendiente de aprobación no se puede modificar.");
        if (programa.estado === "Vigente") {
          const otrosCambios =
            solicitud.nombre.trim() !== programa.nombre ||
            (solicitud.descripcion ?? null) !== programa.descripcion ||
            solicitud.cobertura.tipo !== programa.cobertura.tipo ||
            (solicitud.cobertura.porcentaje ?? null) !== (programa.cobertura.porcentaje ?? null) ||
            (solicitud.cobertura.montoFijo ?? null) !== (programa.cobertura.montoFijo ?? null) ||
            solicitud.duracionPeriodos !== programa.duracionPeriodos ||
            solicitud.permiteAcumulacion !== programa.permiteAcumulacion ||
            solicitud.exigeCompromiso !== programa.exigeCompromiso;
          if (otrosCambios)
            throw fallo(422, "Programa.ModificacionNoPermitida", "En un programa Vigente solo se puede aumentar el cupo.");
          if (solicitud.cupo <= programa.cupo)
            throw fallo(422, "Programa.CupoNoAumenta", "En un programa Vigente el cupo solo puede aumentar.");
        }
        nombreRepetido(solicitud.nombre, programa.periodoInicioId, programa.id);
        Object.assign(programa, {
          nombre: solicitud.nombre.trim(),
          descripcion: solicitud.descripcion ?? null,
          cobertura: solicitud.cobertura,
          cupo: solicitud.cupo,
          duracionPeriodos: solicitud.duracionPeriodos,
          permiteAcumulacion: solicitud.permiteAcumulacion,
          exigeCompromiso: solicitud.exigeCompromiso,
          calculadoEn: ahora(),
        });
      }),

    cambiarCoordinador: (programaId, solicitud) =>
      esperar(() => {
        soloDireccion();
        const programa = buscar(programaId);
        if (!COORDINADORES.some((c) => c.id === solicitud.nuevoCoordinadorId))
          throw fallo(422, "Programa.CoordinadorInvalido", "La persona seleccionada no es Coordinador.");
        programa.coordinadorId = solicitud.nuevoCoordinadorId;
      }),

    // ── HU-27 ──
    obtenerUniversidadesElegibles: (programaId) =>
      esperar(() => {
        delCoordinadorResponsable(programaId);
        return elegibles();
      }),

    obtenerConfiguracion: (programaId) => esperar(() => configuracionDto(delCoordinadorResponsable(programaId))),

    guardarConfiguracion: (programaId, solicitud) =>
      esperar(() => {
        const programa = delCoordinadorResponsable(programaId);
        if (programa.estado === "Vigente")
          throw fallo(409, "Configuracion.ProgramaVigente", "La configuración de un programa Vigente no se puede cambiar.");
        if (programa.estado !== "EnConfiguracion")
          throw fallo(409, "Configuracion.ProgramaNoEditable", "El programa está Pendiente de aprobación y no se puede editar.");
        programa.configuracion = structuredClone(solicitud);
      }),

    enviarConfiguracionAAprobacion: (programaId) =>
      esperar(() => {
        const programa = delCoordinadorResponsable(programaId);
        if (programa.estado !== "EnConfiguracion")
          throw fallo(409, "Configuracion.ProgramaNoEditable", "El programa ya no está En configuración.");
        if (faltantes(programa).length) throw fallo(422, "Configuracion.Incompleta", "La configuración está incompleta.");
        programa.estado = "PendienteDeAprobacion";
        programa.versionDeRevision += 1;
        programa.enviadoAAprobacionEn = ahora();
      }),

    // ── HU-28 ──
    listarPendientesDeAprobacion: () =>
      esperar(() => {
        soloDireccion();
        return almacen.programas
          .filter((p) => p.estado === "PendienteDeAprobacion")
          .sort((a, b) => (a.enviadoAAprobacionEn ?? "").localeCompare(b.enviadoAAprobacionEn ?? ""))
          .map((p) => ({
            programaId: p.id,
            nombre: p.nombre,
            coordinadorId: p.coordinadorId,
            enviadoAAprobacionEn: p.enviadoAAprobacionEn,
            presupuestoTotal: cifras(p).presupuestoTotal,
            versionDeRevision: p.versionDeRevision,
          }));
      }),

    obtenerResumenDeRevision: (programaId) =>
      esperar(() => {
        soloDireccion();
        const p = buscar(programaId);
        return {
          programaId: p.id,
          nombre: p.nombre,
          descripcion: p.descripcion,
          estado: EstadoProgramaNumerico[p.estado],
          tipoCobertura: p.cobertura.tipo,
          porcentajeCobertura: p.cobertura.tipo === TipoCobertura.Total ? 100 : p.cobertura.porcentaje ?? null,
          montoFijoPorPeriodo: p.cobertura.montoFijo ?? null,
          cupo: p.cupo,
          duracionPeriodos: p.duracionPeriodos,
          permiteAcumulacion: p.permiteAcumulacion,
          exigeCompromiso: p.exigeCompromiso,
          coordinadorId: p.coordinadorId,
          presupuestoTotal: cifras(p).presupuestoTotal,
          aportes: p.aportes.map((a) => ({ donanteId: a.donanteId, monto: netoDelAporte(a), fechaRegistro: `${a.fechaDelAporte}T12:00:00Z` })),
          configuracion: configuracionDto(p),
          versionDeRevision: p.versionDeRevision,
          enviadoAAprobacionEn: p.enviadoAAprobacionEn,
          ultimasObservaciones: p.ultimasObservaciones,
          historial: p.historial,
        };
      }),

    aprobarPrograma: (programaId, versionRevisada, comentario) =>
      esperar(() => {
        const programa = pendienteConVersion(programaId, versionRevisada);
        programa.estado = "Vigente";
        programa.ultimasObservaciones = null;
        programa.historial.push({
          tipo: TipoDeDecision.Aprobado,
          decisorId: DIRECCION_SIMULADA,
          fecha: ahora(),
          versionRevisada,
          texto: comentario?.trim() || null,
        });
      }),

    devolverPrograma: (programaId, versionRevisada, observaciones) =>
      esperar(() => {
        if (!observaciones.trim())
          throw fallo(400, "Revision.ObservacionesRequeridas", "Las observaciones son obligatorias para devolver el programa.");
        const programa = pendienteConVersion(programaId, versionRevisada);
        programa.estado = "EnConfiguracion";
        programa.ultimasObservaciones = observaciones.trim();
        programa.historial.push({
          tipo: TipoDeDecision.Devuelto,
          decisorId: DIRECCION_SIMULADA,
          fecha: ahora(),
          versionRevisada,
          texto: observaciones.trim(),
        });
      }),

    consultarSiPuedePublicarCiclos: (programaId) =>
      esperar(() => {
        const programa = buscar(programaId);
        if (!esDireccion && !(esCoordinador && programa.coordinadorId === coordinadorId)) throw negado();
        return {
          programaId,
          estado: EstadoProgramaNumerico[programa.estado],
          puedePublicarCiclos: programa.estado === "Vigente",
        };
      }),

    obtenerCatalogoDeUniversidades: (universidadIds) =>
      esperar(() => {
        soloPersonalInterno();
        const disponibles = elegibles();
        return universidadIds.map(
          (universidadId) =>
            disponibles.find((u) => u.universidadId === universidadId) ?? {
              universidadId,
              nombre: "Universidad sin convenio Vigente",
              carreras: [],
            },
        );
      }),

    // ── HU-29 · Donantes ──
    listarDonantes: (texto) =>
      esperar(() => {
        soloFinanzasODireccion();
        const filtro = texto?.trim().toLowerCase();
        const identificacion = texto ? normalizarIdentificacion(texto) : "";
        return almacen.donantes
          .filter(
            (d) =>
              !filtro ||
              d.nombre.toLowerCase().includes(filtro) ||
              (identificacion.length > 3 && normalizarIdentificacion(d.identificacion).includes(identificacion)),
          )
          .sort((a, b) => a.nombre.localeCompare(b.nombre, "es"))
          .map((d) => ({
            id: d.id,
            nombre: d.nombre,
            tipo: d.tipo,
            identificacionEnmascarada: enmascararIdentificacion(d.identificacion),
            estado: d.estado,
          }));
      }),

    obtenerDonante: (donanteId) =>
      esperar(() => {
        soloFinanzasODireccion();
        return donante(donanteId);
      }),

    registrarDonante: (solicitud) =>
      esperar(() => {
        soloFinanzasODireccion();
        primerError(validarDonante(solicitud), "Donante.DatosInvalidos");
        const normalizada = normalizarIdentificacion(solicitud.identificacion);
        const existente = almacen.donantes.find((d) => normalizarIdentificacion(d.identificacion) === normalizada);
        if (existente)
          throw fallo(409, "Donante.IdentificacionDuplicada", "Ya existe un donante con esa identificación fiscal.", {
            donanteExistenteId: existente.id,
          });
        const nuevo = {
          id: nuevoId(),
          nombre: solicitud.nombre.trim(),
          tipo: solicitud.tipo,
          identificacion: formatearIdentificacion(solicitud.identificacion),
          contacto: {
            persona: solicitud.contacto.persona.trim(),
            correo: solicitud.contacto.correo.trim().toLowerCase(),
            telefono: solicitud.contacto.telefono.trim(),
          },
          estado: EstadoDonante.Activo,
          registradoEn: ahora(),
        };
        almacen.donantes.push(nuevo);
        return nuevo;
      }),

    actualizarContactoDelDonante: (donanteId, contacto) =>
      esperar(() => {
        soloFinanzasODireccion();
        const encontrado = donante(donanteId);
        primerError(validarContacto(contacto), "Donante.ContactoInvalido");
        encontrado.contacto = {
          persona: contacto.persona.trim(),
          correo: contacto.correo.trim().toLowerCase(),
          telefono: contacto.telefono.trim(),
        };
      }),

    desactivarDonante: (donanteId) =>
      esperar(() => {
        soloFinanzasODireccion();
        donante(donanteId).estado = EstadoDonante.Inactivo;
      }),

    consultarAportes: (filtro) =>
      esperar(() => {
        soloFinanzasODireccion();
        if (!filtro.donanteId && !filtro.programaId && !filtro.periodoId)
          throw fallo(400, "Validacion.Error", "Indica un donante, un programa o un periodo académico.");
        return almacen.programas
          .filter((p) => !filtro.programaId || p.id === filtro.programaId)
          .flatMap((p) =>
            p.aportes
              .filter((a) => (!filtro.donanteId || a.donanteId === filtro.donanteId) && (!filtro.periodoId || a.periodoAcademicoId === filtro.periodoId))
              .map((a) => aporteConsultado(p, a)),
          )
          .sort((a, b) => b.fechaDelAporte.localeCompare(a.fechaDelAporte));
      }),

    registrarAporte: (programaId, solicitud) =>
      esperar(() => {
        soloFinanzasODireccion();
        const programa = buscar(programaId);
        const quien = almacen.donantes.find((d) => d.id === solicitud.donanteId);
        if (!quien) throw fallo(422, "Programa.DonanteNoRegistrado", "El donante no está registrado.");
        if (quien.estado === EstadoDonante.Inactivo)
          throw fallo(422, "Donante.Inactivo", "El donante está Inactivo y no puede registrar aportes.");
        if (!periodoExiste(solicitud.periodoAcademicoId))
          throw fallo(422, "Programa.PeriodoInexistente", "El periodo académico no existe.");
        if (!(solicitud.monto > 0)) throw fallo(400, "Aporte.MontoInvalido", "El monto del aporte debe ser mayor que cero.");
        if (solicitud.fechaDelAporte > hoy()) throw fallo(400, "Aporte.FechaFutura", "La fecha del aporte no puede ser futura.");
        const aporteId = nuevoId();
        programa.aportes.push({
          aporteId,
          donanteId: solicitud.donanteId,
          periodoAcademicoId: solicitud.periodoAcademicoId,
          monto: solicitud.monto,
          fechaDelAporte: solicitud.fechaDelAporte,
          referenciaDelAcuerdo: solicitud.referenciaDelAcuerdo.trim(),
          ajustes: [],
        });
        programa.calculadoEn = ahora();
        return { aporteId, programaId, presupuestoTotal: cifras(programa).presupuestoTotal };
      }),

    registrarAjuste: (programaId, aporteId, solicitud) =>
      esperar(() => {
        soloFinanzasODireccion();
        const programa = buscar(programaId);
        const original = programa.aportes.find((a) => a.aporteId === aporteId);
        if (!original) throw fallo(422, "Aporte.Inexistente", "El aporte a corregir no pertenece al programa.");
        primerError(
          validarAjuste({ monto: String(solicitud.monto), justificacion: solicitud.justificacion }),
          "Ajuste.JustificacionInvalida",
        );
        if (netoDelAporte(original) + solicitud.monto < 0)
          throw fallo(422, "Aporte.NetoNegativo", "El ajuste dejaría negativo el neto del aporte.");
        if (cifras(programa).disponible + solicitud.monto < 0)
          throw fallo(422, "Programa.DisponibleInsuficiente", "El ajuste dejaría el disponible del programa por debajo de cero.");
        const ajusteId = nuevoId();
        original.ajustes.push({ ajusteId, monto: solicitud.monto, justificacion: solicitud.justificacion.trim(), registradoEn: ahora() });
        programa.calculadoEn = ahora();
        return { ajusteId, programaId, presupuestoTotal: cifras(programa).presupuestoTotal };
      }),

    // ── HU-30 · Universidades aliadas ──
    listarUniversidades: (texto) =>
      esperar(() => {
        soloPersonalInterno();
        const filtro = texto?.trim().toLowerCase();
        const rif = texto ? normalizarRif(texto) : "";
        return almacen.universidades
          .filter((u) => !filtro || u.nombre.toLowerCase().includes(filtro) || (rif.length > 3 && normalizarRif(u.identificacion).includes(rif)))
          .sort((a, b) => a.nombre.localeCompare(b.nombre, "es"))
          .map((u) => ({
            id: u.id,
            nombre: u.nombre,
            identificacion: u.identificacion,
            estadoConvenio: u.convenios.find((c) => c.estado === "Vigente") ? ("Vigente" as const) : u.convenios.length ? ("Vencido" as const) : null,
            disponible: !!convenioVigente(u),
          }));
      }),

    obtenerUniversidad: (universidadId) =>
      esperar(() => {
        soloPersonalInterno();
        return universidadDto(universidad(universidadId));
      }),

    registrarUniversidad: (solicitud, documento) =>
      esperar(() => {
        soloDireccion();
        const errorDocumento = errorDelDocumento(documento);
        if (errorDocumento) throw fallo(400, "Convenio.DocumentoInvalido", errorDocumento);
        if (!solicitud.carreras.length)
          throw fallo(400, "Validacion.Error", "Se requiere al menos una carrera con su costo de matrícula.");
        validarDatosBancariosSimulados(solicitud.datosBancarios);
        const normalizado = normalizarRif(solicitud.identificacion);
        const existente = almacen.universidades.find((u) => normalizarRif(u.identificacion) === normalizado);
        if (existente)
          throw fallo(409, "Universidad.IdentificacionDuplicada", "Ya existe una universidad con ese RIF.", {
            universidadExistenteId: existente.id,
          });
        const registradoEn = ahora();
        const carreras = solicitud.carreras.map((c) => ({ id: nuevoId(), nombre: c.nombre.trim(), activa: true, retiradaEn: null }));
        const nueva: UniversidadSimulada = {
          id: nuevoId(),
          nombre: solicitud.nombre.trim(),
          identificacion: `${normalizado[0]}-${normalizado.slice(1, 9)}-${normalizado[9]}`,
          contacto: solicitud.contacto,
          datosBancarios: { ...solicitud.datosBancarios, numeroDeCuenta: numeroDeCuentaLimpio(solicitud.datosBancarios.numeroDeCuenta) },
          integracion: solicitud.integracion,
          convenios: [{ id: nuevoId(), ...solicitud.convenio, estado: "Vigente", documento: `convenios/${documento.name}` }],
          carreras,
          costos: solicitud.carreras.map((c, indice) => ({
            carreraId: carreras[indice].id,
            periodoAcademicoId: c.periodoAcademicoId,
            monto: c.costo,
            registradoEn,
            correcciones: [],
            usado: false,
          })),
        };
        almacen.universidades.push(nueva);
        return universidadDto(nueva);
      }),

    renovarConvenio: (universidadId, convenio, documento) =>
      esperar(() => {
        soloDireccion();
        const encontrada = universidad(universidadId);
        const errorDocumento = errorDelDocumento(documento);
        if (errorDocumento) throw fallo(400, "Convenio.DocumentoInvalido", errorDocumento);
        if (convenio.fin <= convenio.inicio)
          throw fallo(400, "Convenio.FechasInvalidas", "La fecha de fin debe ser posterior a la de inicio.");
        encontrada.convenios.forEach((anterior) => {
          anterior.estado = "Vencido";
        });
        encontrada.convenios.push({ id: nuevoId(), ...convenio, estado: "Vigente", documento: `convenios/${documento.name}` });
        return universidadDto(encontrada);
      }),

    agregarCarrera: (universidadId, carrera) =>
      esperar(() => {
        soloDireccion();
        const encontrada = universidad(universidadId);
        if (!convenioVigente(encontrada))
          throw fallo(422, "Universidad.SinConvenioVigente", "La universidad no tiene un convenio Vigente.");
        if (!(carrera.costo > 0)) throw fallo(400, "Costo.MontoInvalido", "El costo de matrícula debe ser mayor que cero.");
        const id = nuevoId();
        encontrada.carreras.push({ id, nombre: carrera.nombre.trim(), activa: true, retiradaEn: null });
        encontrada.costos.push({ carreraId: id, periodoAcademicoId: carrera.periodoAcademicoId, monto: carrera.costo, registradoEn: ahora(), correcciones: [], usado: false });
        return universidadDto(encontrada);
      }),

    retirarCarrera: (universidadId, carreraId) =>
      esperar(() => {
        soloDireccion();
        const encontrada = universidad(universidadId);
        const activas = encontrada.carreras.filter((c) => c.activa);
        const carrera = activas.find((c) => c.id === carreraId);
        if (!carrera) throw fallo(422, "Carrera.NoActiva", "La carrera no está activa en el convenio.");
        if (activas.length === 1)
          throw fallo(422, "Convenio.SinCarreras", "No se puede retirar la última carrera activa: el convenio quedaría sin carreras.");
        carrera.activa = false;
        carrera.retiradaEn = ahora();
      }),

    solicitarCodigoDeDatosBancarios: (universidadId, datos) =>
      esperar(() => {
        soloDireccion();
        universidad(universidadId);
        validarDatosBancariosSimulados(datos);
        const venceEn = new Date(Date.now() + 10 * 60 * 1000).toISOString();
        almacen.codigosBancarios.set(universidadId, { datos: JSON.stringify(datos), venceEn, usado: false });
        return { venceEn };
      }),

    cambiarDatosBancarios: (universidadId, datos, codigo) =>
      esperar(() => {
        soloDireccion();
        const encontrada = universidad(universidadId);
        const pendiente = almacen.codigosBancarios.get(universidadId);
        if (!pendiente) throw fallo(422, "Otp.NoSolicitado", "Primero solicita el código de confirmación.");
        if (pendiente.usado) throw fallo(422, "Otp.YaUsado", "El código ya se usó. Solicita uno nuevo.");
        if (pendiente.venceEn < ahora()) throw fallo(422, "Otp.Vencido", "El código venció. Solicita uno nuevo.");
        if (pendiente.datos !== JSON.stringify(datos))
          throw fallo(422, "Otp.Incorrecto", "El código se emitió para otros datos bancarios.");
        if (codigo.trim() !== CODIGO_DE_DEMOSTRACION) throw fallo(422, "Otp.Incorrecto", "El código no es correcto.");
        pendiente.usado = true;
        encontrada.datosBancarios = { ...datos, numeroDeCuenta: numeroDeCuentaLimpio(datos.numeroDeCuenta) };
      }),

    // ── HU-31 · Costos de matrícula ──
    obtenerCostos: (universidadId) =>
      esperar(() => {
        soloPersonalInterno();
        const encontrada = universidad(universidadId);
        return encontrada.carreras.map((carrera) => ({
          carreraId: carrera.id,
          nombre: carrera.nombre,
          activa: carrera.activa,
          costos: encontrada.costos
            .filter((c) => c.carreraId === carrera.id)
            .map(({ periodoAcademicoId, monto, registradoEn, correcciones }) => ({ periodoAcademicoId, monto, registradoEn, correcciones })),
        }));
      }),

    registrarCostos: (universidadId, periodoAcademicoId, costos) =>
      esperar(() => {
        soloDireccion();
        const encontrada = universidad(universidadId);
        if (!convenioVigente(encontrada))
          throw fallo(422, "Universidad.SinConvenioVigente", "La universidad no tiene un convenio Vigente.");
        if (!periodoExiste(periodoAcademicoId)) throw fallo(422, "Programa.PeriodoInexistente", "El periodo académico no existe.");
        if (!costos.length) throw fallo(400, "Costo.SinCostos", "Indica al menos un costo.");
        const invalidos = costos.filter((c) => !(c.monto > 0)).map((c) => c.carreraId);
        if (invalidos.length)
          throw fallo(400, "Costo.MontoInvalido", "Los costos deben ser mayores que cero.", { carreras: invalidos });
        const ajenas = costos.filter((c) => !encontrada.carreras.some((carrera) => carrera.id === c.carreraId && carrera.activa));
        if (ajenas.length)
          throw fallo(422, "Costo.CarreraNoActiva", "Hay carreras retiradas o que no son de la universidad.", {
            carreras: ajenas.map((c) => c.carreraId),
          });
        const repetidos = costos.filter((c) => encontrada.costos.some((e) => e.carreraId === c.carreraId && e.periodoAcademicoId === periodoAcademicoId));
        if (repetidos.length)
          throw fallo(422, "Costo.YaRegistrado", "Ya hay un costo registrado para ese periodo.", {
            carreras: repetidos.map((c) => c.carreraId),
          });
        const registradoEn = ahora();
        costos.forEach((c) =>
          encontrada.costos.push({ carreraId: c.carreraId, periodoAcademicoId, monto: c.monto, registradoEn, correcciones: [], usado: false }),
        );
      }),

    corregirCosto: (universidadId, carreraId, periodoAcademicoId, correccion) =>
      esperar(() => {
        soloDireccion();
        const encontrada = universidad(universidadId);
        const costo = encontrada.costos.find((c) => c.carreraId === carreraId && c.periodoAcademicoId === periodoAcademicoId);
        if (!costo) throw fallo(404, "Costo.NoEncontrado", "No hay costo para esa carrera en ese periodo.");
        if (costo.usado)
          throw fallo(409, "Costo.YaUsadoEnCalculos", "Ese periodo ya tiene cálculos asociados: el costo no se puede corregir.");
        if (!correccion.justificacion.trim()) throw fallo(400, "Costo.JustificacionInvalida", "La justificación es obligatoria.");
        if (correccion.monto === costo.monto) throw fallo(422, "Costo.SinCambios", "El monto nuevo es igual al actual.");
        costo.correcciones.push({
          montoAnterior: costo.monto,
          montoNuevo: correccion.monto,
          justificacion: correccion.justificacion.trim(),
          registradoPor: DIRECCION_SIMULADA,
          registradoEn: ahora(),
        });
        costo.monto = correccion.monto;
      }),
  };
}
