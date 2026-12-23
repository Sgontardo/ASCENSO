import { render, screen, waitFor, within } from "@testing-library/react";
import userEvent from "@testing-library/user-event";
import { describe, expect, it, vi } from "vitest";

import type { ApiDelCalendario, PeriodoDto } from "@/features/identidad/api/calendarioApi";
import type { ApiDeConflictos, ResponsableAlternoDto } from "@/features/identidad/api/conflictosApi";
import { CalendarioAcademico, faltaPeriodoSiguiente } from "@/features/identidad/components/CalendarioAcademico";
import { ConflictosDeInteres } from "@/features/identidad/components/ConflictosDeInteres";
import { ReasignacionesDeConflictos, alternosElegibles } from "@/features/identidad/components/ReasignacionesDeConflictos";
import { COORDINADOR_ACTIVO, ConSesion, USUARIO_UNO } from "@/features/identidad/testing/apoyo";
import type { UsuarioDto } from "@/features/identidad/tipos";
import { ErrorDeApi } from "@/shared/api/errores";

vi.mock("next/navigation", () => ({ useRouter: () => ({ replace: vi.fn(), push: vi.fn(), refresh: vi.fn() }) }));

const ANTERIOR: PeriodoDto = { id: "p0", codigo: "2026-1", fechaInicio: "2026-03-01", fechaFin: "2026-07-31", estado: "Anterior" };
const ACTUAL: PeriodoDto = { id: "p1", codigo: "2026-2", fechaInicio: "2026-09-15", fechaFin: "2027-01-31", estado: "Actual" };
const FUTURO: PeriodoDto = { id: "p2", codigo: "2027-1", fechaInicio: "2027-03-01", fechaFin: "2027-07-31", estado: "Futuro" };

function calendarioFalso(periodos: PeriodoDto[] = [ANTERIOR, ACTUAL, FUTURO]): ApiDelCalendario {
  const lista = [...periodos];
  return {
    listarPeriodos: vi.fn(async () => [...lista]),
    crearPeriodo: vi.fn(async (codigo, fechaInicio, fechaFin) => {
      const nuevo: PeriodoDto = { id: codigo, codigo, fechaInicio, fechaFin, estado: "Futuro" };
      lista.push(nuevo);
      return nuevo;
    }),
    editarFechas: vi.fn(async (codigo, fechaInicio, fechaFin) => ({ ...lista.find((p) => p.codigo === codigo)!, fechaInicio, fechaFin })),
    eliminarPeriodo: vi.fn(async () => undefined),
    adelantarPeriodo: vi.fn(async (codigo) => ({ ...lista.find((p) => p.codigo === codigo)!, estado: "Actual" as const })),
  };
}

function montarCalendario(api: ApiDelCalendario, hoy = new Date(2026, 11, 22)) {
  render(
    <ConSesion>
      <CalendarioAcademico api={api} hoy={hoy} />
    </ConSesion>,
  );
}

describe("CalendarioAcademico — HU-78", () => {
  it("Calendario_TresEstados_OfreceAccionesSegunElEstado", async () => {
    montarCalendario(calendarioFalso());

    const anterior = (await screen.findByText("2026-1")).closest("tr") as HTMLElement;
    expect(within(anterior).getByText("Solo consulta")).toBeInTheDocument();
    expect(screen.getByRole("button", { name: "Extender 2026-2" })).toBeInTheDocument();
    expect(screen.queryByRole("button", { name: "Eliminar 2026-2" })).not.toBeInTheDocument();
    expect(screen.getByRole("button", { name: "Editar 2027-1" })).toBeInTheDocument();
    expect(screen.getByRole("button", { name: "Eliminar 2027-1" })).toBeInTheDocument();
    expect(screen.getByRole("button", { name: "Adelantar 2027-1" })).toBeInTheDocument();
  });

  it("Calendario_CodigoInvalido_NoCrea", async () => {
    const api = calendarioFalso();
    montarCalendario(api);
    await screen.findByText("2026-1");

    await userEvent.type(screen.getByLabelText("Código"), "2027-A");
    await userEvent.click(screen.getByRole("button", { name: "Crear periodo" }));

    expect(api.crearPeriodo).not.toHaveBeenCalled();
    expect(screen.getByText("Use el formato AAAA-N (por ejemplo, 2027-1).")).toBeInTheDocument();
  });

  it("Calendario_DatosValidos_CreaYMuestraElPeriodo", async () => {
    const api = calendarioFalso();
    montarCalendario(api);
    await screen.findByText("2026-1");

    await userEvent.type(screen.getByLabelText("Código"), "2027-2");
    await userEvent.type(screen.getByLabelText("Inicio"), "2027-09-15");
    await userEvent.type(screen.getByLabelText("Fin"), "2028-01-31");
    await userEvent.click(screen.getByRole("button", { name: "Crear periodo" }));

    expect(api.crearPeriodo).toHaveBeenCalledWith("2027-2", "2027-09-15", "2028-01-31");
    expect(await screen.findByText("Se creó el periodo 2027-2.")).toBeInTheDocument();
    expect(screen.getByRole("button", { name: "Editar 2027-2" })).toBeInTheDocument();
  });

  it("Calendario_FinAntesDelInicio_NoCrea", async () => {
    const api = calendarioFalso();
    montarCalendario(api);
    await screen.findByText("2026-1");

    await userEvent.type(screen.getByLabelText("Código"), "2027-2");
    await userEvent.type(screen.getByLabelText("Inicio"), "2027-09-15");
    await userEvent.type(screen.getByLabelText("Fin"), "2027-09-01");
    await userEvent.click(screen.getByRole("button", { name: "Crear periodo" }));

    expect(api.crearPeriodo).not.toHaveBeenCalled();
    expect(screen.getByText("El fin debe ser posterior al inicio.")).toBeInTheDocument();
  });

  it("Calendario_Adelantar_ExigeJustificacionYConfirmacion", async () => {
    const api = calendarioFalso();
    montarCalendario(api);

    await userEvent.click(await screen.findByRole("button", { name: "Adelantar 2027-1" }));
    const marcar = screen.getByRole("button", { name: "Marcar como actual" });
    expect(marcar).toBeDisabled();

    await userEvent.type(screen.getByLabelText("Justificación"), "inicio adelantado por la universidad");
    expect(marcar).toBeDisabled();
    await userEvent.click(screen.getByRole("checkbox", { name: "Confirmo el cambio de periodo actual" }));
    await userEvent.click(marcar);

    expect(api.adelantarPeriodo).toHaveBeenCalledWith("2027-1", "inicio adelantado por la universidad");
    expect(await screen.findByText("2027-1 es ahora el periodo actual.")).toBeInTheDocument();
  });

  it("Calendario_ErrorDelServidor_MuestraElMensaje", async () => {
    const api = calendarioFalso();
    vi.mocked(api.eliminarPeriodo).mockRejectedValueOnce(
      new ErrorDeApi(422, "Calendario.PeriodoEnUso", "El periodo tiene ciclos ligados y no se puede eliminar."),
    );
    montarCalendario(api);

    await userEvent.click(await screen.findByRole("button", { name: "Eliminar 2027-1" }));
    await userEvent.click(screen.getByRole("button", { name: "Eliminar periodo" }));

    expect(await screen.findByText("El periodo tiene ciclos ligados y no se puede eliminar.")).toBeInTheDocument();
  });

  it("faltaPeriodoSiguiente_ActualPorTerminarSinFuturo_Avisa", () => {
    const hoy = new Date(2027, 0, 10);
    expect(faltaPeriodoSiguiente([ACTUAL], hoy)).toBe(true);
    expect(faltaPeriodoSiguiente([ACTUAL, FUTURO], hoy)).toBe(false);
    expect(faltaPeriodoSiguiente([ACTUAL], new Date(2026, 9, 1))).toBe(false);
  });

  it("Calendario_SinPeriodoSiguiente_MuestraElAviso", async () => {
    montarCalendario(calendarioFalso([ANTERIOR, ACTUAL]), new Date(2027, 0, 10));

    expect(await screen.findByText("Falta el periodo siguiente")).toBeInTheDocument();
  });
});

const POSTULANTE = {
  personaId: "per-1",
  postulacionId: "pos-1",
  nombre: "Pedro Pérez",
  identificacion: "V-12345678",
  programaId: "prog-1",
  nombrePrograma: "Becas de Medicina",
};

function conflictosFalsos(sobrescrituras: Partial<ApiDeConflictos> = {}): ApiDeConflictos {
  const mios: Awaited<ReturnType<ApiDeConflictos["misConflictos"]>> = [];
  return {
    buscarPostulantes: vi.fn(async () => [POSTULANTE]),
    declarar: vi.fn(async (d) => {
      mios.push({ id: "c-1", postulanteId: d.postulanteId, causa: d.causa, explicacion: d.explicacion, rolDelDeclarante: "Coordinador", declaradoEn: "2026-12-22T10:00:00Z", origenId: d.origenId });
      return { conflictoId: "c-1", responsableAlternoId: "r-1" };
    }),
    misConflictos: vi.fn(async () => [...mios]),
    reasignaciones: vi.fn(async () => []),
    asignarAlterno: vi.fn(),
    usuariosActivos: vi.fn(async () => []),
    ...sobrescrituras,
  };
}

describe("ConflictosDeInteres — HU-79", () => {
  async function buscarYElegir() {
    await userEvent.type(screen.getByLabelText("Nombre o cédula del postulante"), "V-1234");
    await userEvent.click(screen.getByRole("button", { name: "Buscar" }));
    const resultados = await screen.findByRole("list", { name: "Resultados de la búsqueda" });
    return resultados;
  }

  it("Busqueda_Resultados_MuestraSoloNombreCedulaYPrograma", async () => {
    render(<ConSesion><ConflictosDeInteres api={conflictosFalsos()} /></ConSesion>);

    const resultados = await buscarYElegir();

    expect(within(resultados).getByText("Pedro Pérez")).toBeInTheDocument();
    expect(within(resultados).getByText("V-12345678")).toBeInTheDocument();
    expect(within(resultados).getByText("Becas de Medicina")).toBeInTheDocument();
    expect(within(resultados).getAllByRole("listitem")[0].textContent).not.toContain("pos-1");
  });

  it("Declaracion_SinExplicacionOSinConfirmar_NoSeEnvia", async () => {
    const api = conflictosFalsos();
    render(<ConSesion><ConflictosDeInteres api={api} /></ConSesion>);
    await buscarYElegir();
    await userEvent.click(screen.getByRole("button", { name: "Elegir a Pedro Pérez" }));

    const declarar = screen.getByRole("button", { name: "Declarar conflicto" });
    expect(declarar).toBeDisabled();
    await userEvent.click(screen.getByRole("checkbox", { name: /no se puede deshacer/ }));
    await userEvent.click(declarar);

    expect(api.declarar).not.toHaveBeenCalled();
    expect(screen.getByText("Elija la causa del conflicto.")).toBeInTheDocument();
    expect(screen.getByText("Explique brevemente el conflicto de interés.")).toBeInTheDocument();
  });

  it("Declaracion_Completa_SeRegistraYApareceEnMisDeclaraciones", async () => {
    const api = conflictosFalsos();
    render(<ConSesion><ConflictosDeInteres api={api} /></ConSesion>);
    await buscarYElegir();
    await userEvent.click(screen.getByRole("button", { name: "Elegir a Pedro Pérez" }));

    await userEvent.selectOptions(screen.getByLabelText("Causa"), "Parentesco");
    await userEvent.type(screen.getByLabelText("Explicación"), "es mi sobrino");
    await userEvent.click(screen.getByRole("checkbox", { name: /no se puede deshacer/ }));
    await userEvent.click(screen.getByRole("button", { name: "Declarar conflicto" }));

    expect(api.declarar).toHaveBeenCalledWith({ postulanteId: "per-1", causa: "Parentesco", explicacion: "es mi sobrino", origenId: "pos-1" });
    const mias = await screen.findByRole("list", { name: "Mis declaraciones" });
    expect(within(mias).getByText("Pedro Pérez · Parentesco")).toBeInTheDocument();
  });

  it("Declaracion_YaDeclarado_MuestraElMensajeDelServidor", async () => {
    const api = conflictosFalsos({
      declarar: vi.fn().mockRejectedValue(new ErrorDeApi(422, "Conflictos.YaDeclarado", "Ya declaró un conflicto de interés con este postulante.")),
    });
    render(<ConSesion><ConflictosDeInteres api={api} /></ConSesion>);
    await buscarYElegir();
    await userEvent.click(screen.getByRole("button", { name: "Elegir a Pedro Pérez" }));
    await userEvent.selectOptions(screen.getByLabelText("Causa"), "Otra");
    await userEvent.type(screen.getByLabelText("Explicación"), "vecino");
    await userEvent.click(screen.getByRole("checkbox", { name: /no se puede deshacer/ }));
    await userEvent.click(screen.getByRole("button", { name: "Declarar conflicto" }));

    expect(await screen.findByText("Ya declaró un conflicto de interés con este postulante.")).toBeInTheDocument();
  });
});

const OTRO_COORDINADOR: UsuarioDto = { ...COORDINADOR_ACTIVO, id: "u-coord-2", nombre: "Clara Coordinadora" };
const DIRECTORA: UsuarioDto = { ...COORDINADOR_ACTIVO, id: "u-dir-1", nombre: "Diana Directora", tipo: "Direccion", alcance: "Todos" };
const OTRO_DIRECTOR: UsuarioDto = { ...DIRECTORA, id: "u-dir-2", nombre: "Daniel Director" };

function reasignacion(original: string, rol: ResponsableAlternoDto["rolDelOriginal"]): ResponsableAlternoDto {
  return { id: `r-${original}`, conflictoId: "c", postulanteId: "per-1", responsableOriginalId: original, rolDelOriginal: rol, alternoId: null, estado: "PendienteDeAsignacion", creadoEn: "2026-12-22T10:00:00Z", asignadoEn: null };
}

describe("ReasignacionesDeConflictos — HU-79", () => {
  it("alternosElegibles_DeclaroDireccion_SoloOtrosDeDireccion", () => {
    const usuarios = [COORDINADOR_ACTIVO, OTRO_COORDINADOR, DIRECTORA, OTRO_DIRECTOR];

    expect(alternosElegibles(reasignacion("u-dir-1", "Direccion"), usuarios).map((u) => u.nombre)).toEqual(["Daniel Director"]);
    expect(alternosElegibles(reasignacion(USUARIO_UNO, "Coordinador"), usuarios).map((u) => u.nombre)).toEqual([
      "Clara Coordinadora",
      "Diana Directora",
      "Daniel Director",
    ]);
  });

  it("Reasignaciones_AsignarAlterno_QuedaAsignado", async () => {
    let lista = [reasignacion(USUARIO_UNO, "Coordinador")];
    const api = conflictosFalsos({
      reasignaciones: vi.fn(async () => lista),
      usuariosActivos: vi.fn(async () => [COORDINADOR_ACTIVO, OTRO_COORDINADOR]),
      asignarAlterno: vi.fn(async (id, alternoId) => {
        lista = lista.map((r) => (r.id === id ? { ...r, alternoId, estado: "Asignado" as const } : r));
        return lista[0];
      }),
    });
    render(<ConSesion><ReasignacionesDeConflictos api={api} /></ConSesion>);

    expect(await screen.findByText("Carlos Coordinador (Coordinador)")).toBeInTheDocument();
    expect(screen.queryByText(/sobrino/)).not.toBeInTheDocument();
    await userEvent.selectOptions(screen.getByLabelText("Alterno"), "u-coord-2");
    await userEvent.click(screen.getByRole("button", { name: "Asignar" }));

    expect(api.asignarAlterno).toHaveBeenCalledWith(`r-${USUARIO_UNO}`, "u-coord-2");
    await waitFor(() => expect(screen.getByText("Asignado")).toBeInTheDocument());
    expect(screen.getByText("Clara Coordinadora es ahora el responsable alterno.")).toBeInTheDocument();
  });

  it("Reasignaciones_SinAlternoElegible_InformaQueQuedaPendiente", async () => {
    const api = conflictosFalsos({
      reasignaciones: vi.fn(async () => [reasignacion("u-dir-1", "Direccion")]),
      usuariosActivos: vi.fn(async () => [DIRECTORA, COORDINADOR_ACTIVO]),
    });
    render(<ConSesion><ReasignacionesDeConflictos api={api} /></ConSesion>);

    expect(await screen.findByText("No hay otro usuario elegible: la decisión queda pendiente.")).toBeInTheDocument();
  });
});
