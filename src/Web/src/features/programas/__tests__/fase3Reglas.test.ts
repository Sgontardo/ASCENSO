import { beforeEach, describe, expect, it } from "vitest";

import type { RolAscenso, UsuarioSesion } from "@/shared/auth/tipos";

import { ID_BECA, ID_OFERTA, ID_PROGRAMA } from "../datosSimulados";
import { fuenteSimuladaDeProgramas, reiniciarDatosSimulados } from "../fuenteSimulada";
import { describirMotivoDeNoEmision, errorDelArchivoFirmado, estadoLegible } from "../modeloDeCompromiso";

function sesion(id: string, roles: RolAscenso[]) {
  const usuario: UsuarioSesion = { id, nombre: id, roles, programas: [], esJefaturaDelComite: false, conSegundoFactor: true };
  return fuenteSimuladaDeProgramas(usuario);
}

const carla = () => sesion("prueba-coordinador", ["Coordinador"]);
const ana = () => sesion("prueba-postulante", ["Postulante"]);
const bruno = () => sesion("prueba-becario", ["Becario"]);
const postulacion = (n: number) => `5e000000-0000-4000-8000-00000000000${n}`;
const pdf = (nombre = "firmado.pdf") => new File(["%PDF-1.7"], nombre, { type: "application/pdf" });

beforeEach(() => reiniciarDatosSimulados({ latenciaMs: 0 }));

describe("Reglas visibles de ofertas, compromisos e historial", () => {
  it("valida el archivo firmado, traduce motivos y estados del documento oficial", () => {
    expect(errorDelArchivoFirmado(new File(["x"], "nota.txt", { type: "text/plain" }))).toMatch(/PDF, JPG o PNG/);
    expect(errorDelArchivoFirmado(pdf())).toBeUndefined();
    expect(describirMotivoDeNoEmision("PresupuestoInsuficiente", 300, (v) => `$${v}`)).toBe("Presupuesto insuficiente: el disponible es $300.");
    expect(estadoLegible("NoElegible")).toBe("No elegible");
    expect(estadoLegible("EnEvaluacion")).toBe("En evaluación");
  });
});

describe("Emisión de ofertas (HU-34)", () => {
  it("procesa cada postulación por separado e informa las que no se emiten (FA-1, FA-3, FA-6)", async () => {
    const fuente = carla();
    const resultado = await fuente.emitirOfertas(ID_PROGRAMA.excelencia, [1, 2, 3, 4].map(postulacion));

    expect(resultado.totalEmitidas).toBe(2);
    expect(resultado.emitidas.map((e) => e.montoPorPeriodo)).toEqual([1350, 1350]);
    expect(resultado.noEmitidas).toEqual([
      expect.objectContaining({ postulacionId: postulacion(3), motivo: "CostoDeMatriculaFaltante" }),
      expect.objectContaining({ postulacionId: postulacion(4), motivo: "NoDobleBeneficio" }),
    ]);
    const { cifras } = await fuente.obtenerPresupuesto(ID_PROGRAMA.excelencia);
    expect(cifras).toMatchObject({ ofertasEmitidas: 4000 + 2700, disponible: 14000 - 2700, cupoDisponible: 4 });
    expect((await fuente.listarPostulacionesSeleccionadas(ID_PROGRAMA.excelencia)).map((s) => s.postulacionId)).not.toContain(postulacion(1));
  });

  it("no emite sin presupuesto e informa el disponible (CA-34.6), ni ofertas de un programa ajeno", async () => {
    const direccion = sesion("prueba-direccion", ["Direccion"]);
    const resultado = await direccion.emitirOfertas(ID_PROGRAMA.deportivo, [postulacion(6)]);

    expect(resultado.noEmitidas[0]).toMatchObject({ motivo: "PresupuestoInsuficiente", disponible: 0 });
    await expect(carla().listarPostulacionesSeleccionadas(ID_PROGRAMA.deportivo)).rejects.toMatchObject({ estado: 403 });
  });
});

describe("Respuesta del postulante (HU-35, HU-36)", () => {
  it("acepta dentro del plazo, deja el compromiso Pendiente y no admite una segunda respuesta (CA-35.2, FA-5)", async () => {
    const fuente = ana();
    const aceptada = await fuente.aceptarOferta(ID_OFERTA.emitidaDeAna);

    expect(aceptada).toMatchObject({ compromisoPendiente: true });
    expect((await fuente.obtenerCompromiso(aceptada.becaId)).estado).toBe("Pendiente");
    await expect(fuente.rechazarOferta(ID_OFERTA.emitidaDeAna)).rejects.toMatchObject({ estado: 409, codigo: "Oferta.YaRespondida" });
  });

  it("una oferta expirada no se responde y la de otro postulante no existe para ella (CA-35.4)", async () => {
    const fuente = ana();
    await expect(fuente.aceptarOferta(ID_OFERTA.expiradaDeAna)).rejects.toMatchObject({ codigo: "Oferta.Vencida" });
    await expect(fuente.obtenerMiOferta(ID_OFERTA.deOtroPostulante)).rejects.toMatchObject({ estado: 404 });
  });

  it("al rechazar libera el monto de la oferta (CA-35.3)", async () => {
    expect(await ana().rechazarOferta(ID_OFERTA.emitidaDeAna, "Obtuve otra ayuda")).toMatchObject({ montoLiberado: 1350 });
  });
});

describe("Compromiso del becario (HU-37, HU-38)", () => {
  it("carga una versión nueva tras el rechazo y bloquea otra carga mientras está En revisión (CA-37.2, FA-4)", async () => {
    const fuente = bruno();
    await expect(fuente.cargarCompromisoFirmado(ID_BECA.brunoConCompromisoRechazado, new File(["x"], "a.txt", { type: "text/plain" }))).rejects.toMatchObject({
      codigo: "Compromiso.ArchivoInvalido",
    });
    expect(await fuente.cargarCompromisoFirmado(ID_BECA.brunoConCompromisoRechazado, pdf())).toMatchObject({ numeroDeVersion: 2, estado: "EnRevision" });
    await expect(fuente.cargarCompromisoFirmado(ID_BECA.brunoConCompromisoRechazado, pdf())).rejects.toMatchObject({ codigo: "Compromiso.EnRevision" });
    await expect(fuente.obtenerCompromiso(ID_BECA.brunoSinCompromiso)).rejects.toMatchObject({ estado: 404 });
  });

  it("el Coordinador solo ve los de sus programas, exige motivo para rechazar y al aprobar habilita desembolsos", async () => {
    const fuente = carla();
    const bandeja = await fuente.listarCompromisosPorRevisar();
    expect(bandeja.map((c) => c.identificacion)).toEqual(["V-25444555", "V-26777888"]);

    await expect(fuente.rechazarCompromiso(bandeja[0].compromisoId, "  ")).rejects.toMatchObject({ codigo: "Compromiso.MotivoObligatorio" });
    await fuente.aprobarCompromiso(bandeja[0].compromisoId);
    await expect(fuente.aprobarCompromiso(bandeja[0].compromisoId)).rejects.toMatchObject({ codigo: "Compromiso.NoEstaEnRevision" });
  });
});

describe("Historial (HU-39)", () => {
  it("señala la beca vigente de cobertura completa y limita el detalle de programas ajenos (CA-39.3, CA-39.4)", async () => {
    const fuente = carla();
    const porPersona = await fuente.consultarHistorial({ identificacion: "v27888999" });
    expect(porPersona.becaVigente).toMatchObject({ tieneBecaVigente: true, deCoberturaCompleta: true });

    const ajeno = await fuente.consultarHistorial({ programaId: ID_PROGRAMA.deportivo });
    expect(ajeno.elementos.every((e) => e.detalleLimitado && e.montoPorPeriodo === null)).toBe(true);

    const finanzas = await sesion("prueba-financiero", ["AdministradorFinanciero"]).consultarHistorial({ programaId: ID_PROGRAMA.deportivo });
    expect(finanzas.elementos.some((e) => e.montoPorPeriodo === 525)).toBe(true);
  });

  it("exige un criterio y niega el acceso al comité evaluador (CA-39.5)", async () => {
    await expect(carla().consultarHistorial({})).rejects.toMatchObject({ estado: 400 });
    await expect(sesion("prueba-miembro", ["MiembroDelComite"]).consultarHistorial({ identificacion: "V-1" })).rejects.toMatchObject({ estado: 403 });
  });
});
