import { describe, expect, it } from "vitest";

import {
  aSolicitudDeConfiguracion,
  nuevaCondicion,
  validarBorrador,
  type BorradorDeConfiguracion,
} from "../modeloDeConfiguracion";
import {
  aSolicitudDeRegistro,
  presupuestoDerivado,
  validarPrograma,
  valoresVacios,
  type ValoresDelPrograma,
} from "../modeloDelFormularioDePrograma";
import { describirFaltante } from "../catalogos";
import { TipoCobertura, TipoDeDato } from "../tipos";

function programaValido(cambios: Partial<ValoresDelPrograma> = {}): ValoresDelPrograma {
  return {
    ...valoresVacios(),
    nombre: "Beca Excelencia",
    periodoInicioId: "periodo",
    coordinadorId: "coordinador",
    cupo: "10",
    duracionPeriodos: "8",
    aportes: [{ clave: "a", donanteId: "donante-1", monto: "1500,50" }],
    ...cambios,
  };
}

describe("Formulario de programa (HU-26)", () => {
  it("acepta un registro completo y deriva el presupuesto total de los aportes (CA-26.4)", () => {
    const valores = programaValido({
      aportes: [
        { clave: "a", donanteId: "d1", monto: "1000" },
        { clave: "b", donanteId: "d2", monto: "250.75" },
      ],
    });

    expect(validarPrograma(valores, "registro")).toEqual({});
    expect(presupuestoDerivado(valores.aportes)).toBe(1250.75);
    expect(aSolicitudDeRegistro(valores)).toMatchObject({
      nombre: "Beca Excelencia",
      cobertura: { tipo: TipoCobertura.Total, porcentaje: null, montoFijo: null },
      cupo: 10,
      aportes: [
        { donanteId: "d1", monto: 1000 },
        { donanteId: "d2", monto: 250.75 },
      ],
    });
  });

  it("exige al menos un aporte y rechaza montos en cero y donantes repetidos (CA-26.2, FA-2)", () => {
    expect(validarPrograma(programaValido({ aportes: [] }), "registro").aportes).toMatch(/al menos un aporte/);

    const errores = validarPrograma(
      programaValido({
        aportes: [
          { clave: "a", donanteId: "d1", monto: "0" },
          { clave: "b", donanteId: "d1", monto: "10" },
        ],
      }),
      "registro",
    );
    expect(errores["aporte-a-monto"]).toMatch(/mayor que cero/);
    expect(errores["aporte-b-donante"]).toMatch(/ya tiene un aporte/);
  });

  it("valida el porcentaje de la cobertura parcial entre 1 y 99 y el monto fijo positivo (FA-4)", () => {
    expect(
      validarPrograma(programaValido({ tipoCobertura: TipoCobertura.Parcial, porcentaje: "100" }), "registro").porcentaje,
    ).toMatch(/entre 1 y 99/);
    expect(
      validarPrograma(programaValido({ tipoCobertura: TipoCobertura.MontoFijo, montoFijo: "-5" }), "registro").montoFijo,
    ).toBeDefined();
    expect(validarPrograma(programaValido({ cupo: "0", duracionPeriodos: "1.5" }), "registro")).toMatchObject({
      cupo: expect.any(String),
      duracionPeriodos: expect.any(String),
    });
  });

  it("en un programa Vigente solo admite aumentar el cupo con justificación (FA-5b)", () => {
    const valores = programaValido({ cupo: "10", justificacion: "" });

    expect(validarPrograma(valores, "aumentoDeCupo", 10)).toMatchObject({
      cupo: expect.stringMatching(/solo puede aumentar/),
      justificacion: expect.any(String),
    });
    expect(validarPrograma({ ...valores, cupo: "12", justificacion: "Nuevo aporte" }, "aumentoDeCupo", 10)).toEqual({});
  });
});

function borrador(cambios: Partial<BorradorDeConfiguracion> = {}): BorradorDeConfiguracion {
  return {
    universidades: [],
    condiciones: [],
    renovacion: { promedioMinimo: "", ventanaDeSolicitudEnDias: "", excepcionAConclusionAutomatica: false },
    plazos: {
      diasParaResponderOferta: "",
      diasParaEntregarCompromiso: "",
      duracionMaximaDePausaEnDias: "",
      diasParaReporteAcademico: "",
      diasDeAntelacionDeRecordatorios: "",
    },
    textoDelCompromiso: "",
    ...cambios,
  };
}

describe("Configuración del programa (HU-27)", () => {
  it("rechaza límites inconsistentes y nombres de condición repetidos", () => {
    const base = { ...nuevaCondicion(true), clave: "base", minimo: "18", maximo: "12" };
    const repetida = { ...nuevaCondicion(), clave: "otra", nombre: "promedio mínimo" };

    const errores = validarBorrador(borrador({ condiciones: [base, repetida] }));

    expect(errores["condicion-base-maximo"]).toMatch(/no puede ser menor/);
    expect(errores["condicion-otra-nombre"]).toMatch(/Ya existe/);
  });

  it("guarda sin exigir completitud: los vacíos viajan como null (FA-1)", () => {
    const solicitud = aSolicitudDeConfiguracion(
      borrador({
        condiciones: [{ ...nuevaCondicion(), clave: "c", nombre: "Entrega de informe", tipoDeDato: TipoDeDato.SiNo, minimo: "3" }],
        plazos: { ...borrador().plazos, diasParaResponderOferta: "10", diasParaEntregarCompromiso: "15" },
        textoDelCompromiso: "No se envía",
      }),
      false,
    );

    expect(solicitud.condiciones[0]).toMatchObject({ minimo: null, maximo: null, consecuencia: null });
    expect(solicitud.plazos).toMatchObject({ diasParaResponderOferta: 10, diasParaEntregarCompromiso: null, diasParaReporteAcademico: null });
    expect(solicitud.renovacion).toMatchObject({ promedioMinimo: null, ventanaDeSolicitudEnDias: null });
    expect(solicitud.textoDelCompromiso).toBeNull();
  });

  it("traduce los faltantes del servicio a mensajes para el Coordinador", () => {
    expect(describirFaltante({ codigo: "Configuracion.PlazoInvalido", elemento: "DiasParaReporteAcademico" })).toBe(
      "Días para el reporte académico debe ser mayor que cero.",
    );
    expect(
      describirFaltante({ codigo: "Configuracion.UniversidadSinCarreras", elemento: "u1" }, () => "UCAB Guayana"),
    ).toBe("UCAB Guayana no tiene carreras seleccionadas.");
  });
});
