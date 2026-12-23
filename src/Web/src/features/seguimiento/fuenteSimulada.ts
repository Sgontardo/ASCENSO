import { ErrorDeApi } from "@/shared/api";
import { estados, type ResumenBeca, type Hito, type EstadoBeca, type Cronologia } from "./tipos";
import type { FuenteDeSeguimiento } from "./fuenteDeSeguimiento";
const uid = (n: number) => "10000000-0000-4000-8000-" + String(n).padStart(12, "0");
const programaId = uid(99),
  periodoActual = "2026-1";
export function fuenteSimuladaDeSeguimiento(): FuenteDeSeguimiento {
  const lista: ResumenBeca[] = estados.map((estado, i) => ({
    becaId: uid(i + 1),
    estado,
    periodoActual,
    programaId,
  }));
  const eventos = new Map<string, Hito[]>();
  let secuencia = 100;
  const buscar = (id: string) => {
    const b = lista.find((b) => b.becaId === id);
    if (!b) throw new ErrorDeApi(404, "General.NoEncontrado", "Beca no encontrada.");
    return b;
  };
  function registrar(
    id: string,
    estado: EstadoBeca,
    titulo: string,
    motivo: string | null = null,
    accionEsperada: string | null = null,
    justificacion?: string,
  ) {
    buscar(id).estado = estado;
    const h: Hito = {
      tipo: titulo.replaceAll(" ", ""),
      titulo,
      motivo,
      accionEsperada,
      justificacion,
      fechaHora: new Date().toISOString(),
      periodo: periodoActual,
      eventoId: uid(++secuencia),
      actor: { rol: "Coordinador", id: uid(80) },
      documentos: [],
    };
    eventos.set(id, [h, ...(eventos.get(id) ?? [])]);
    return { procesado: true };
  }
  lista.forEach((b) =>
    registrar(
      b.becaId,
      b.estado,
      "Beca " + b.estado.toLowerCase(),
      b.estado === "Suspendida" ? "Revisión académica" : null,
      b.estado === "Suspendida" ? "Presentar constancia" : null,
    ),
  );
  const cronologia = (id: string): Cronologia => ({
    becaId: id,
    estadoBeca: buscar(id).estado,
    periodoActual,
    vistaParcial: false,
    aviso: null,
    proximoPaso: null,
    hitos: eventos.get(id) ?? [],
  });
  const emitir = async () => ({ venceEn: new Date(Date.now() + 300000).toISOString() });
  function verificar(codigo: string) {
    if (!/^\d{6}$/.test(codigo)) throw new ErrorDeApi(422, "Otp.Incorrecto", "Código incorrecto");
  }
  return {
    programas: async () => [{ programaId, nombre: "Becas de excelencia" }],
    becas: async () =>
      lista.map((b) => ({
        id: b.becaId,
        tipo: "Beca",
        programaId,
        estado: b.estado,
        fecha: "2026-01-01",
        cobertura: "Completa",
        periodoAcademicoId: uid(88),
        detalleLimitado: false,
      })),
    institucional: async (id) => cronologia(id),
    obtenerMisBecas: async () => lista.slice(0, 2),
    suspender: async (id, d) => registrar(id, "Suspendida", "Beca suspendida", d.motivo, d.accionEsperada),
    posponer: async (id, d) =>
      registrar(id, "Suspendida", "Revisión pospuesta al " + d.nuevaFecha, null, null, d.justificacion),
    reactivar: async (id, d) => registrar(id, "Activa", "Beca reactivada", null, null, d.justificacion),
    otpRevocacion: emitir,
    revocar: async (id, d) => {
      verificar(d.codigoOtp);
      return registrar(id, "Revocada", "Beca revocada", d.motivo);
    },
  };
}
