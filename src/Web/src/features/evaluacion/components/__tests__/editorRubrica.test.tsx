import { fireEvent, render, screen, waitFor } from "@testing-library/react";
import userEvent from "@testing-library/user-event";
import { describe, expect, it, vi } from "vitest";

import { EditorRubrica } from "@/features/evaluacion/components/EditorRubrica";
import {
  CICLO,
  ConSesion,
  PROGRAMA,
  RUBRICA_BORRADOR,
  apiFalsa,
} from "@/features/evaluacion/testing/apoyo";
import type { RubricaDto } from "@/features/evaluacion/tipos";
import { ErrorDeApi } from "@/shared/api/errores";

const { empujar } = vi.hoisted(() => ({ empujar: vi.fn() }));

vi.mock("next/navigation", () => ({
  useRouter: () => ({ replace: empujar, push: empujar, refresh: vi.fn() }),
  usePathname: () => "/evaluacion/rubrica",
  useSearchParams: () =>
    new URLSearchParams(
      "programaId=8a2c5d10-3b4e-4f61-8c70-00000000c0a1&cicloId=8a2c5d10-3b4e-4f61-8c70-0000000026a1",
    ),
}));

const RUBRICA_VIGENTE: RubricaDto = {
  ...RUBRICA_BORRADOR,
  estado: "Vigente",
  criterios: [
    {
      criterioId: "criterio-1",
      nombre: "Ensayo",
      descripcion: "Ensayo del postulante",
      peso: 100,
      minimo: 0,
      maximo: 20,
    },
  ],
  umbralDeDiscrepancia: 10,
};

function renderizar(api = apiFalsa()) {
  return render(
    <ConSesion>
      <EditorRubrica api={api} programaId={PROGRAMA} cicloId={CICLO} />
    </ConSesion>,
  );
}

async function agregarCriterio(indice: number, valores: {
  nombre: string;
  descripcion: string;
  peso: string;
  minimo: string;
  maximo: string;
}) {
  await userEvent.click(await screen.findByRole("button", { name: "Agregar criterio" }));
  fireEvent.change(screen.getByLabelText(`Nombre del criterio ${indice}`), {
    target: { value: valores.nombre },
  });
  fireEvent.change(screen.getByLabelText(`Descripción del criterio ${indice}`), {
    target: { value: valores.descripcion },
  });
  fireEvent.change(screen.getByLabelText(`Peso del criterio ${indice}`), {
    target: { value: valores.peso },
  });
  fireEvent.change(screen.getByLabelText(`Mínimo del criterio ${indice}`), {
    target: { value: valores.minimo },
  });
  fireEvent.change(screen.getByLabelText(`Máximo del criterio ${indice}`), {
    target: { value: valores.maximo },
  });
}

describe("EditorRubrica — HU-15", () => {
  it("inicia en Borrador y muestra el total de pesos en vivo", async () => {
    renderizar();

    expect(await screen.findByText("Borrador")).toBeInTheDocument();
    expect(screen.getByText("Suma de pesos: 0%")).toBeInTheDocument();
    expect(screen.getByRole("button", { name: "Agregar criterio" })).toBeInTheDocument();
  });

  it("copia la rúbrica del ciclo anterior sin guardar automáticamente (RD-45)", async () => {
    const anterior = {
      cicloId: "8a2c5d10-3b4e-4f61-8c70-0000000025a1",
      estado: "Vigente" as const,
      criterios: [
        {
          criterioId: "criterio-anterior",
          nombre: "Ensayo anterior",
          descripcion: "Copia del ciclo previo",
          peso: 100,
          minimo: 0,
          maximo: 20,
        },
      ],
      umbralDeDiscrepancia: 12,
      puntajeMinimoDeAprobacion: 60,
    };
    const api = apiFalsa({
      obtenerRubricaDelCiclo: vi.fn().mockResolvedValue({ ...RUBRICA_BORRADOR, hayRubricaAnterior: true }),
      obtenerRubricaDelCicloAnterior: vi.fn().mockResolvedValue(anterior),
    });
    renderizar(api);

    await userEvent.click(
      await screen.findByRole("button", { name: "Copiar del ciclo anterior" }),
    );

    expect(await screen.findByDisplayValue("Ensayo anterior")).toBeInTheDocument();
    expect(api.obtenerRubricaDelCicloAnterior).toHaveBeenCalledWith(PROGRAMA, CICLO);
    expect(api.guardarRubrica).not.toHaveBeenCalled();
    expect(screen.getByText("Borrador")).toBeInTheDocument();
  });

  it("informa cuando no hay rúbrica anterior que copiar (204)", async () => {
    const api = apiFalsa({
      obtenerRubricaDelCiclo: vi.fn().mockResolvedValue({ ...RUBRICA_BORRADOR, hayRubricaAnterior: true }),
      obtenerRubricaDelCicloAnterior: vi.fn().mockResolvedValue(null),
    });
    renderizar(api);

    await userEvent.click(
      await screen.findByRole("button", { name: "Copiar del ciclo anterior" }),
    );

    expect(
      await screen.findByText("No existe una rúbrica anterior para copiar."),
    ).toBeInTheDocument();
  });

  it("valida la suma exacta de 100% e impide guardar (CA-15.2)", async () => {
    renderizar();

    await agregarCriterio(1, {
      nombre: "Ensayo",
      descripcion: "Ensayo",
      peso: "60",
      minimo: "0",
      maximo: "20",
    });
    await agregarCriterio(2, {
      nombre: "Entrevista",
      descripcion: "Entrevista",
      peso: "35",
      minimo: "0",
      maximo: "20",
    });

    expect(
      screen.getByText("La suma de los pesos debe ser exactamente 100%. Suma actual: 95%"),
    ).toBeInTheDocument();
    expect(screen.getByRole("button", { name: "Guardar rúbrica" })).toBeDisabled();
  });

  it("valida los rangos y pesos de cada criterio (CA-15.3)", async () => {
    renderizar();

    await agregarCriterio(1, {
      nombre: "Ensayo",
      descripcion: "Ensayo",
      peso: "100",
      minimo: "10",
      maximo: "5",
    });

    expect(screen.getByText(/El rango es inválido/)).toBeInTheDocument();
    expect(screen.getByRole("button", { name: "Guardar rúbrica" })).toBeDisabled();
  });

  it("guarda una rúbrica válida y la deja Vigente (CA-15.1)", async () => {
    const guardada: RubricaDto = {
      ...RUBRICA_BORRADOR,
      estado: "Vigente",
      umbralDeDiscrepancia: 10,
      criterios: [
        { criterioId: "c-1", nombre: "Ensayo", descripcion: "Ensayo", peso: 33.33, minimo: 0, maximo: 20 },
        { criterioId: "c-2", nombre: "Entrevista", descripcion: "Entrevista", peso: 33.33, minimo: 0, maximo: 20 },
        { criterioId: "c-3", nombre: "Expediente", descripcion: "Expediente", peso: 33.34, minimo: 0, maximo: 20 },
      ],
    };
    const guardarRubrica = vi.fn().mockResolvedValue(guardada);
    const api = apiFalsa({ guardarRubrica });
    renderizar(api);

    await screen.findByText("Borrador");
    await agregarCriterio(1, { nombre: "Ensayo", descripcion: "Ensayo", peso: "33.33", minimo: "0", maximo: "20" });
    await agregarCriterio(2, { nombre: "Entrevista", descripcion: "Entrevista", peso: "33.33", minimo: "0", maximo: "20" });
    await agregarCriterio(3, { nombre: "Expediente", descripcion: "Expediente", peso: "33.34", minimo: "0", maximo: "20" });

    expect(screen.getByText("Suma de pesos: 100%")).toBeInTheDocument();
    fireEvent.change(screen.getByLabelText("Umbral de discrepancia"), {
      target: { value: "10" },
    });
    await userEvent.click(screen.getByRole("button", { name: "Guardar rúbrica" }));

    await waitFor(() => expect(guardarRubrica).toHaveBeenCalledTimes(1));
    expect(guardarRubrica).toHaveBeenCalledWith(
      PROGRAMA,
      CICLO,
      expect.objectContaining({ umbralDeDiscrepancia: 10, puntajeMinimoDeAprobacion: null }),
    );
    expect(await screen.findByText("Vigente")).toBeInTheDocument();
  });

  it("conserva la versión Vigente ante un rechazo 422 (RD-40)", async () => {
    const api = apiFalsa({
      obtenerRubricaDelCiclo: vi.fn().mockResolvedValue(RUBRICA_VIGENTE),
      guardarRubrica: vi
        .fn()
        .mockRejectedValue(
          new ErrorDeApi(422, "Rubrica.PesosNoSumanCien", "La suma de los pesos debe ser exactamente 100%. Suma actual: 90%"),
        ),
    });
    renderizar(api);

    fireEvent.change(await screen.findByLabelText("Descripción del criterio 1"), {
      target: { value: "Ensayo modificado" },
    });
    await userEvent.click(screen.getByRole("button", { name: "Guardar rúbrica" }));

    expect(
      await screen.findByText("La suma de los pesos debe ser exactamente 100%. Suma actual: 90%"),
    ).toBeInTheDocument();
    expect(screen.getByText("Vigente")).toBeInTheDocument();
    expect(
      screen.getByRole("button", { name: "Restablecer versión vigente" }),
    ).toBeInTheDocument();
  });

  it("muestra la rúbrica Congelada en solo lectura (CA-15.5, RN-06b)", async () => {
    const congelada: RubricaDto = { ...RUBRICA_VIGENTE, estado: "Congelada" };
    const api = apiFalsa({ obtenerRubricaDelCiclo: vi.fn().mockResolvedValue(congelada) });
    renderizar(api);

    expect(
      await screen.findByText("La rúbrica está congelada porque la evaluación del ciclo ya comenzó."),
    ).toBeInTheDocument();
    expect(screen.getByLabelText("Nombre del criterio 1")).toHaveAttribute("readonly");
    expect(screen.queryByRole("button", { name: "Agregar criterio" })).toBeNull();
    expect(screen.queryByRole("button", { name: "Guardar rúbrica" })).toBeNull();
    expect(screen.queryByRole("button", { name: "Copiar del ciclo anterior" })).toBeNull();
  });

  it("muestra el mensaje controlado cuando el ciclo no existe (RD-46)", async () => {
    const api = apiFalsa({
      obtenerRubricaDelCiclo: vi
        .fn()
        .mockRejectedValue(
          new ErrorDeApi(404, "Ciclo.NoEncontrado", "No se encontró el ciclo de postulación en este programa."),
        ),
    });
    renderizar(api);

    expect(
      await screen.findByText("No se encontró el ciclo de postulación en este programa."),
    ).toBeInTheDocument();
  });
});
