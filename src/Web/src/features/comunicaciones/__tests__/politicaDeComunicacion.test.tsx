import { render, screen, waitFor } from "@testing-library/react";
import userEvent from "@testing-library/user-event";
import { describe, expect, it, vi } from "vitest";

import { ConSesion, usuarioCon } from "@/features/identidad/testing/apoyo";
import { ErrorDeApi } from "@/shared/api/errores";

import { PoliticaDeComunicacion } from "../components/PoliticaDeComunicacion";
import type { FuenteDeComunicaciones } from "../fuenteDeComunicaciones";
import { fuenteHttpDeComunicaciones } from "../fuenteHttp";
import { fuenteSimuladaDeComunicaciones } from "../fuenteSimulada";
import { errorDeLaLista, leerLista } from "../reglas";
import { ProveedorDeComunicaciones } from "../useComunicaciones";

function montar(fuente: FuenteDeComunicaciones) {
  return render(
    <ConSesion usuario={usuarioCon(["Coordinador"])}>
      <ProveedorDeComunicaciones fuente={fuente}>
        <PoliticaDeComunicacion />
      </ProveedorDeComunicaciones>
    </ConSesion>,
  );
}

const PROGRAMA = "a0000000-0000-4000-8000-0000000000a1";

describe("Política de comunicación (HU-63, HU-64, HU-66)", () => {
  it("leerLista_TextoConComasYEspacios_DevuelveLosEnteros", () => {
    expect(leerLista("7, 3 1")).toEqual([7, 3, 1]);
    expect(leerLista("7, tres")).toBeNull();
  });

  it("errorDeLaLista_ValoresInvalidos_ExplicaLaRegla", () => {
    expect(errorDeLaLista([], 90, "días")).toBe("Indique entre 1 y 5 valores.");
    expect(errorDeLaLista([1, 2, 3, 4, 5, 6], 90, "días")).toBe(
      "Indique entre 1 y 5 valores.",
    );
    expect(errorDeLaLista([91], 90, "días")).toBe(
      "Cada valor debe estar entre 1 y 90 días.",
    );
    expect(errorDeLaLista([3, 3], 90, "días")).toBe("No repita valores.");
    expect(errorDeLaLista([7, 3, 1], 90, "días")).toBeUndefined();
  });

  it("cambiarAntelaciones_Dias_UsaPutSobreLaPoliticaDelPrograma", async () => {
    const envio = vi.fn(
      async () =>
        new Response("{}", {
          status: 200,
          headers: { "Content-Type": "application/json" },
        }),
    );
    const fuente = fuenteHttpDeComunicaciones({
      token: "jwt",
      baseUrl: "http://com",
      fetch: envio as unknown as typeof fetch,
    });

    await fuente.cambiarAntelaciones(PROGRAMA, [10, 2]);

    const [url, init] = envio.mock.calls[0] as unknown as [string, RequestInit];
    expect(url).toBe(
      `http://com/api/comunicaciones/programas/${PROGRAMA}/politica-de-comunicacion/antelaciones`,
    );
    expect(init.method).toBe("PUT");
    expect(JSON.parse(init.body as string)).toEqual({ dias: [10, 2] });
  });

  it("Politica_PrimerPrograma_MuestraLosValoresVigentes", async () => {
    montar(fuenteSimuladaDeComunicaciones(null));

    expect(
      await screen.findByText(
        "Hoy se recuerda 7, 3, 1 días antes del vencimiento.",
      ),
    ).toBeInTheDocument();
    expect(screen.getByLabelText("Horas de antelación")).toHaveValue("72, 24");
    expect(screen.getByLabelText("Días hábiles")).toHaveValue("2");
  });

  it("Politica_AntelacionesValidas_RigenDesdeManana", async () => {
    const fuente = fuenteSimuladaDeComunicaciones(null);
    const cambiar = vi.spyOn(fuente, "cambiarAntelaciones");
    montar(fuente);
    const campo = await screen.findByLabelText("Días de antelación");

    await userEvent.clear(campo);
    await userEvent.type(campo, "10, 2");
    await userEvent.click(
      screen.getByRole("button", { name: "Guardar antelación" }),
    );

    expect(cambiar).toHaveBeenCalledWith(PROGRAMA, [10, 2]);
    expect(await screen.findByText(/Rigen desde mañana/)).toBeInTheDocument();
    expect(screen.getByText(/: 10, 2 días\./)).toBeInTheDocument();
  });

  it("Politica_HorasFueraDeRango_NoEnvia", async () => {
    const fuente = fuenteSimuladaDeComunicaciones(null);
    const cambiar = vi.spyOn(fuente, "cambiarHorasDelComite");
    montar(fuente);
    const campo = await screen.findByLabelText("Horas de antelación");

    await userEvent.clear(campo);
    await userEvent.type(campo, "800");
    await userEvent.click(
      screen.getByRole("button", { name: "Guardar horas" }),
    );

    expect(cambiar).not.toHaveBeenCalled();
    expect(
      screen.getByText("Cada valor debe estar entre 1 y 720 horas."),
    ).toBeInTheDocument();
  });

  it("Politica_DiasSinRespuesta_SeGuardan", async () => {
    const fuente = fuenteSimuladaDeComunicaciones(null);
    const cambiar = vi.spyOn(fuente, "cambiarDiasSinRespuesta");
    montar(fuente);
    const campo = await screen.findByLabelText("Días hábiles");

    await userEvent.clear(campo);
    await userEvent.type(campo, "5");
    await userEvent.click(screen.getByRole("button", { name: "Guardar días" }));

    await waitFor(() => expect(cambiar).toHaveBeenCalledWith(PROGRAMA, 5));
    expect(
      await screen.findByText(
        "Guardamos los días hábiles sin respuesta de las consultas.",
      ),
    ).toBeInTheDocument();
  });

  it("Politica_ProgramaQueNoCubre_InformaQueNoTienePermiso", async () => {
    const fuente = fuenteSimuladaDeComunicaciones(null);
    vi.spyOn(fuente, "politica").mockRejectedValue(
      new ErrorDeApi(403, "Autorizacion.AccesoDenegado", "Prohibido"),
    );
    montar(fuente);

    expect(await screen.findByRole("alert")).toBeInTheDocument();
    expect(
      screen.queryByRole("button", { name: "Guardar antelación" }),
    ).not.toBeInTheDocument();
  });

  it("Politica_SinProgramas_InformaQueNoHayNadaQueConfigurar", async () => {
    const fuente = fuenteSimuladaDeComunicaciones(null);
    vi.spyOn(fuente, "programas").mockResolvedValue([]);
    const politica = vi.spyOn(fuente, "politica");
    montar(fuente);

    expect(
      await screen.findByText(
        "Todavía no hay programas registrados para configurar.",
      ),
    ).toBeInTheDocument();
    expect(screen.queryByLabelText("Programa")).not.toBeInTheDocument();
    expect(politica).not.toHaveBeenCalled();
  });
});
