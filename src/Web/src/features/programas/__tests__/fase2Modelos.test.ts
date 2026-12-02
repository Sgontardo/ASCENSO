import { beforeEach, describe, expect, it } from "vitest";

import type { RolAscenso, UsuarioSesion } from "@/shared/auth/tipos";

import { P_2026_1, P_2026_2 } from "../datosSimulados";
import { fuenteSimuladaDeProgramas, reiniciarDatosSimulados } from "../fuenteSimulada";
import {
  enmascararIdentificacion,
  identificacionValida,
  validarAjuste,
  validarAporte,
  validarDonante,
} from "../modeloDeDonantes";
import { errorDeLaUrlDeIntegracion, validarCostos, validarUniversidad, type ValoresDeLaUniversidad } from "../modeloDeUniversidades";
import { FormatoDeNotas, TipoDeCuenta, TipoDeDonante } from "../tipos";

function usuario(id: string, roles: RolAscenso[]): UsuarioSesion {
  return { id, nombre: id, roles, programas: [], esJefaturaDelComite: false, conSegundoFactor: true };
}

const financiero = fuenteSimuladaDeProgramas(usuario("prueba-financiero", ["AdministradorFinanciero"]));
const direccion = () => fuenteSimuladaDeProgramas(usuario("prueba-direccion", ["Direccion"]));
const EXCELENCIA = "a0000000-0000-4000-8000-000000000001";
const COMUNITARIA = "a0000000-0000-4000-8000-000000000003";
const DEPORTIVO = "a0000000-0000-4000-8000-000000000004";
const UCAB_CARACAS = "u0000000-0000-4000-8000-000000000001";
const IU_AVILA = "u0000000-0000-4000-8000-000000000004";

beforeEach(() => reiniciarDatosSimulados({ latenciaMs: 0 }));

describe("Donantes y aportes (HU-29)", () => {
  it("valida la identificación según el tipo y la enmascara como el servicio", () => {
    expect(identificacionValida(TipoDeDonante.Empresa, "J-12345678-9")).toBe(true);
    expect(identificacionValida(TipoDeDonante.Empresa, "ABC-123")).toBe(false);
    expect(identificacionValida(TipoDeDonante.Persona, "V-12345678")).toBe(true);
    expect(identificacionValida(TipoDeDonante.Egresado, "j123456789")).toBe(false);
    expect(enmascararIdentificacion("J-30567891-2")).toBe("J-*****891-2");
  });

  it("señala cada campo faltante del donante y del aporte", () => {
    expect(
      validarDonante({ nombre: "", tipo: TipoDeDonante.Empresa, identificacion: "", contacto: { persona: "", correo: "x", telefono: "12" } }),
    ).toMatchObject({ nombre: expect.any(String), identificacion: expect.any(String), persona: expect.any(String), correo: expect.any(String), telefono: expect.any(String) });
    expect(
      validarAporte({ programaId: "p", periodoAcademicoId: "q", monto: "0", fechaDelAporte: "2027-01-01", referenciaDelAcuerdo: "" }, "2026-12-01"),
    ).toMatchObject({ monto: expect.any(String), fechaDelAporte: expect.stringMatching(/futura/), referenciaDelAcuerdo: expect.any(String) });
    expect(validarAjuste({ monto: "-2000", justificacion: "Monto mal cargado" })).toEqual({});
    expect(validarAjuste({ monto: "0", justificacion: "abc" })).toMatchObject({ monto: expect.any(String), justificacion: expect.any(String) });
  });

  it("rechaza un donante duplicado escrito de otra forma e indica el existente (CA-29.1)", async () => {
    await expect(
      financiero.registrarDonante({
        nombre: "Otra fundación",
        tipo: TipoDeDonante.Empresa,
        identificacion: "j305678912",
        contacto: { persona: "Ana Díaz", correo: "ana@correo.example", telefono: "0212-555-1111" },
      }),
    ).rejects.toMatchObject({
      estado: 409,
      codigo: "Donante.IdentificacionDuplicada",
      extensiones: { donanteExistenteId: "d0000000-0000-4000-8000-000000000001" },
    });
  });

  it("el aporte suma al presupuesto y el ajuste no deja negativos el neto ni el disponible (CA-29.2, CA-29.5)", async () => {
    const aporte = await financiero.registrarAporte(EXCELENCIA, {
      donanteId: "d0000000-0000-4000-8000-000000000002",
      periodoAcademicoId: P_2026_1,
      monto: 10000,
      fechaDelAporte: "2026-11-15",
      referenciaDelAcuerdo: "Acuerdo AEU-15",
    });
    expect(aporte.presupuestoTotal).toBe(60000);

    const dePerez = (await financiero.consultarAportes({ programaId: COMUNITARIA, periodoId: P_2026_2 })).find(
      (aporte) => aporte.donanteId === "d0000000-0000-4000-8000-000000000004",
    )!.aporteId;
    await expect(financiero.registrarAjuste(COMUNITARIA, dePerez, { monto: -9000, justificacion: "Corrección de cuota" })).rejects.toMatchObject({
      codigo: "Aporte.NetoNegativo",
    });

    const [{ aporteId: deAvila }] = await financiero.consultarAportes({ programaId: DEPORTIVO });
    await expect(financiero.registrarAjuste(DEPORTIVO, deAvila, { monto: -1, justificacion: "Corrección de cuota" })).rejects.toMatchObject({
      codigo: "Programa.DisponibleInsuficiente",
    });
  });

  it("un donante Inactivo no recibe aportes y el Coordinador no accede (FA-5, CA-29.6)", async () => {
    await financiero.desactivarDonante("d0000000-0000-4000-8000-000000000004");
    await expect(
      financiero.registrarAporte(COMUNITARIA, {
        donanteId: "d0000000-0000-4000-8000-000000000004",
        periodoAcademicoId: P_2026_2,
        monto: 100,
        fechaDelAporte: "2026-11-15",
        referenciaDelAcuerdo: "Carta",
      }),
    ).rejects.toMatchObject({ codigo: "Donante.Inactivo" });
    await expect(fuenteSimuladaDeProgramas(usuario("prueba-coordinador", ["Coordinador"])).listarDonantes()).rejects.toMatchObject({ estado: 403 });
  });
});

function universidadValida(): ValoresDeLaUniversidad {
  return {
    nombre: "Universidad Metropolitana del Este",
    identificacion: "J-41234567-0",
    convenio: { resumen: "Convenio de becas de pregrado.", inicio: "2026-01-01", fin: "2028-12-31", documento: new File(["%PDF"], "convenio.pdf", { type: "application/pdf" }) },
    periodoDeCostos: P_2026_2,
    carreras: [{ clave: "a", nombre: "Arquitectura", costo: "1200" }],
    contacto: { nombre: "Luisa Pérez", cargo: "Directora", correo: "luisa@ume.example", telefono: "0212-555-2222" },
    datosBancarios: { banco: "Banco Nacional", tipoDeCuenta: TipoDeCuenta.Corriente, numeroDeCuenta: "0102-0123-4500-0000-1234", titular: "UME" },
    conIntegracion: false,
    integracion: { urlDeLaApi: "", formato: FormatoDeNotas.Numerica, escalaMinima: "", escalaMaxima: "" },
  };
}

describe("Universidades aliadas y costos (HU-30, HU-31)", () => {
  it("valida fechas, carreras, cuenta de 20 dígitos y la URL sin credenciales (CA-30.3, FA-2)", () => {
    expect(validarUniversidad(universidadValida(), "2026-12-01")).toEqual({});
    const invalida = validarUniversidad(
      {
        ...universidadValida(),
        convenio: { ...universidadValida().convenio, fin: "2025-12-31", documento: null },
        carreras: [],
        datosBancarios: { ...universidadValida().datosBancarios, numeroDeCuenta: "123" },
      },
      "2026-12-01",
    );
    expect(invalida).toMatchObject({ fin: expect.any(String), documento: expect.any(String), carreras: expect.any(String), "banco-numero": expect.any(String) });
    expect(errorDeLaUrlDeIntegracion("https://usuario:clave@notas.example/api")).toMatch(/usuario/);
    expect(errorDeLaUrlDeIntegracion("https://notas.example/api?token=abc")).toMatch(/claves/);
  });

  it("los costos de un periodo son todo o nada y señalan la carrera inválida (FA-2)", () => {
    expect(validarCostos({ c1: "1200", c2: "0", c3: "" })).toMatchObject({ errores: { c2: expect.any(String) } });
    expect(validarCostos({ c1: "", c2: "" }).errores.general).toBeDefined();
    expect(validarCostos({ c1: "1350,50" }).costos).toEqual([{ carreraId: "c1", monto: 1350.5 }]);
  });

  it("no corrige un costo usado, no retira la última carrera y solo ofrece convenios Vigentes", async () => {
    const fuente = direccion();
    await expect(
      fuente.corregirCosto(UCAB_CARACAS, "c1000000-0000-4000-8000-000000000001", P_2026_1, { monto: 1300, justificacion: "Ajuste" }),
    ).rejects.toMatchObject({ estado: 409, codigo: "Costo.YaUsadoEnCalculos" });
    await expect(fuente.retirarCarrera(IU_AVILA, "c4000000-0000-4000-8000-000000000001")).rejects.toMatchObject({ codigo: "Convenio.SinCarreras" });
    expect((await fuente.listarUniversidades()).find((u) => u.id === IU_AVILA)).toMatchObject({ estadoConvenio: "Vencido", disponible: false });
    await expect(fuente.registrarCostos(IU_AVILA, P_2026_2, [{ carreraId: "c4000000-0000-4000-8000-000000000001", monto: 650 }])).rejects.toMatchObject({
      codigo: "Universidad.SinConvenioVigente",
    });
  });

  it("cambia los datos bancarios solo con el código emitido para esos datos exactos", async () => {
    const fuente = direccion();
    const datos = { banco: "Banco Nacional", tipoDeCuenta: TipoDeCuenta.Ahorro, numeroDeCuenta: "01050000000000009999", titular: "UCAB" };
    await fuente.solicitarCodigoDeDatosBancarios(UCAB_CARACAS, datos);

    await expect(fuente.cambiarDatosBancarios(UCAB_CARACAS, { ...datos, numeroDeCuenta: "01050000000000008888" }, "123456")).rejects.toMatchObject({
      codigo: "Otp.Incorrecto",
    });
    await fuente.cambiarDatosBancarios(UCAB_CARACAS, datos, "123456");

    expect((await fuente.obtenerUniversidad(UCAB_CARACAS)).datosBancarios.cuentaEnmascarada).toBe("****9999");
    await expect(fuente.cambiarDatosBancarios(UCAB_CARACAS, datos, "123456")).rejects.toMatchObject({ codigo: "Otp.YaUsado" });
  });
});
