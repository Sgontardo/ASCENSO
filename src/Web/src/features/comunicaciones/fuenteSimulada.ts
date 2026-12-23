import { ErrorDeApi } from "@/shared/api/errores";
import type { UsuarioSesion } from "@/shared/auth/tipos";

import type { FuenteDeComunicaciones } from "./fuenteDeComunicaciones";
import type { Consulta, MensajeDeConsulta, Notificacion, ResumenDeConsulta } from "./tipos";

const PROGRAMA = "4b7e2c10-9d3a-4e51-8f60-00000000a0a1";

function hace(horas: number): string {
  return new Date(Date.now() - horas * 3_600_000).toISOString();
}

function mensaje(texto: string, deLaFundacion: boolean, horas: number): MensajeDeConsulta {
  return {
    id: crypto.randomUUID(),
    autor: deLaFundacion ? "Coordinador" : "Solicitante",
    deLaFundacion,
    texto,
    adjunto: null,
    enviadoEn: hace(horas),
    idCliente: null,
  };
}

function resumen(c: Consulta): ResumenDeConsulta {
  const ultimo = c.mensajes[c.mensajes.length - 1];
  return {
    id: c.id,
    asunto: c.asunto,
    estado: c.estado,
    tipoDeExpediente: c.tipoDeExpediente,
    expedienteId: c.expedienteId,
    programaId: c.programaId,
    derivadaA: c.derivadaA,
    ultimoMensaje: ultimo?.texto ?? "",
    ultimoMensajeEn: ultimo?.enviadoEn ?? c.creadaEn,
    esperandoDesde: c.estado === "Abierta" ? (ultimo?.enviadoEn ?? c.creadaEn) : null,
    diasHabilesSinRespuesta: c.estado === "Abierta" ? 3 : null,
    resaltada: c.estado === "Abierta",
  };
}

/** Datos de demostración en memoria para el modo de sesión simulada (sin JWT válido para la API). */
export function fuenteSimuladaDeComunicaciones(usuario: UsuarioSesion | null): FuenteDeComunicaciones {
  const nombre = usuario?.nombre ?? "Usuario";
  const notificaciones: Notificacion[] = [
    {
      id: crypto.randomUUID(),
      tipo: "PostulacionRecibida",
      titulo: "Recibimos tu postulación",
      queOcurrio: `Hola ${nombre}, tu postulación quedó registrada.`,
      accionEsperada: "Revisa que tus documentos estén completos.",
      fechaLimite: null,
      enlace: "/postulacion",
      estado: "Enviada",
      creadaEn: hace(2),
      leidaEn: null,
    },
    {
      id: crypto.randomUUID(),
      tipo: "RecordatorioDePlazo",
      titulo: "Faltan 3 días para el cierre",
      queOcurrio: "El ciclo de postulación cierra pronto.",
      accionEsperada: "Envía tu postulación antes del cierre.",
      fechaLimite: hace(-72),
      enlace: "/postulacion",
      estado: "Leida",
      creadaEn: hace(30),
      leidaEn: hace(20),
    },
  ];
  const consultas: Consulta[] = [
    {
      id: crypto.randomUUID(),
      asunto: "Documento de identidad rechazado",
      estado: "Abierta",
      tipoDeExpediente: "Postulacion",
      expedienteId: crypto.randomUUID(),
      programaId: PROGRAMA,
      derivadaA: null,
      creadaEn: hace(80),
      cerradaEn: null,
      admiteMensajes: true,
      aviso: null,
      mensajes: [mensaje("¿Qué formato debe tener la cédula escaneada?", false, 80)],
    },
  ];
  const expedientes = [
    { tipo: "Postulacion" as const, id: consultas[0].expedienteId, etiqueta: "Postulación 2026-0001 · Beca de Excelencia" },
  ];

  const buscar = (id: string) => {
    const consulta = consultas.find((c) => c.id === id);
    if (!consulta) throw new ErrorDeApi(404, "Consulta.NoEncontrado", "La consulta no existe o no tiene acceso a ella.");
    return consulta;
  };

  return {
    async misNotificaciones(pagina, tamano) {
      const desde = (pagina - 1) * tamano;
      return {
        notificaciones: notificaciones.slice(desde, desde + tamano),
        total: notificaciones.length,
        noLeidas: notificaciones.filter((n) => !n.leidaEn).length,
        pagina,
        tamano,
      };
    },
    async marcarLeida(id) {
      const n = notificaciones.find((x) => x.id === id);
      if (n) Object.assign(n, { estado: "Leida", leidaEn: new Date().toISOString() });
    },
    misConsultas: async () => consultas.map(resumen),
    misExpedientes: async () => expedientes,
    async abrirConsulta(s) {
      const nueva: Consulta = {
        id: crypto.randomUUID(),
        asunto: s.asunto.trim(),
        estado: "Abierta",
        tipoDeExpediente: s.tipoDeExpediente,
        expedienteId: s.expedienteId,
        programaId: PROGRAMA,
        derivadaA: null,
        creadaEn: new Date().toISOString(),
        cerradaEn: null,
        admiteMensajes: true,
        aviso: null,
        mensajes: [mensaje(s.texto.trim(), false, 0)],
      };
      consultas.unshift(nueva);
      return nueva;
    },
    async escribir(id, s) {
      const consulta = buscar(id);
      const nuevo = mensaje(s.texto.trim(), false, 0);
      consulta.mensajes.push(nuevo);
      consulta.estado = "Abierta";
      return nuevo;
    },
    obtenerConsulta: async (id) => structuredClone(buscar(id)),
    async cerrar(id) {
      const consulta = buscar(id);
      Object.assign(consulta, { estado: "Cerrada", admiteMensajes: false, cerradaEn: new Date().toISOString() });
      return structuredClone(consulta);
    },
    urlDelAdjunto: () => "#",
    descargarAdjunto: async () => new Blob(),
    bandeja: async (estado) => consultas.filter((c) => !estado || c.estado === estado).map(resumen),
    async responder(id, s) {
      const consulta = buscar(id);
      const nuevo = mensaje(s.texto.trim(), true, 0);
      consulta.mensajes.push(nuevo);
      consulta.estado = "Respondida";
      return nuevo;
    },
    async derivarAlFinanciero(id) {
      const consulta = buscar(id);
      consulta.derivadaA = "AdministradorFinanciero";
      return structuredClone(consulta);
    },
  };
}
