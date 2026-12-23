import { render, screen, waitFor, within } from "@testing-library/react";
import userEvent from "@testing-library/user-event";
import type { ReactNode } from "react";
import { describe, expect, it, vi } from "vitest";

import { ConSesion, usuarioCon } from "@/features/identidad/testing/apoyo";

import { PrivacidadDeMiBeca } from "../components/PrivacidadDeMiBeca";
import { ReportesDeImpacto } from "../components/ReportesDeImpacto";
import type { FuenteDeReporteria } from "../fuenteDeReporteria";
import { fuenteSimuladaDeReporteria } from "../fuenteSimulada";
import { ProveedorDeReporteria } from "../useReporteria";

function montar(ui: ReactNode, fuente: FuenteDeReporteria) {
  return render(
    <ConSesion usuario={usuarioCon(["Direccion"])}>
      <ProveedorDeReporteria fuente={fuente}>{ui}</ProveedorDeReporteria>
    </ConSesion>,
  );
}

describe("Mi beca › Privacidad (HU-67)", () => {
  it("PrivacidadDeMiBeca_SinDecision_MuestraDonantesYDatosAntesDeDecidir", async () => {
    montar(<PrivacidadDeMiBeca />, fuenteSimuladaDeReporteria());

    expect(await screen.findByText("Sin decisión")).toBeInTheDocument();
    expect(screen.getByText("Fundación Delta")).toBeInTheDocument();
    expect(screen.getByRole("checkbox", { name: "Carrera" })).toBeInTheDocument();
    expect(screen.getByText("Ingreso familiar")).toBeInTheDocument();
    expect(screen.queryByRole("checkbox", { name: "Ingreso familiar" })).not.toBeInTheDocument();
    expect(screen.queryByRole("checkbox", { name: "Identificación" })).not.toBeInTheDocument();
  });

  it("PrivacidadDeMiBeca_TestimonioSinTexto_NoEnvia", async () => {
    const fuente = fuenteSimuladaDeReporteria();
    const otorgar = vi.spyOn(fuente, "otorgarConsentimiento");
    montar(<PrivacidadDeMiBeca />, fuente);

    await userEvent.click(await screen.findByRole("checkbox", { name: "Testimonio" }));
    await userEvent.click(screen.getByRole("button", { name: "Otorgar consentimiento" }));

    expect(otorgar).not.toHaveBeenCalled();
    expect(screen.getByText("Escriba su testimonio o desmarque la opción Testimonio.")).toBeInTheDocument();
  });

  it("PrivacidadDeMiBeca_OtorgarConTestimonio_QuedaOtorgadoConSusDatos", async () => {
    const fuente = fuenteSimuladaDeReporteria();
    const otorgar = vi.spyOn(fuente, "otorgarConsentimiento");
    montar(<PrivacidadDeMiBeca />, fuente);

    await userEvent.click(await screen.findByRole("checkbox", { name: "Nombre" }));
    await userEvent.click(screen.getByRole("checkbox", { name: "Carrera" }));
    await userEvent.click(screen.getByRole("checkbox", { name: "Testimonio" }));
    await userEvent.type(screen.getByLabelText("Tu testimonio"), "Gracias a la Fundación.");
    await userEvent.click(screen.getByRole("button", { name: "Otorgar consentimiento" }));

    await waitFor(() => expect(otorgar).toHaveBeenCalledTimes(1));
    expect(otorgar.mock.calls[0][1]).toEqual({
      datos: ["Nombre", "Carrera", "Testimonio"],
      testimonio: "Gracias a la Fundación.",
    });
    expect(await screen.findByText("Otorgado")).toBeInTheDocument();
    expect(screen.getByRole("list", { name: "Historial del consentimiento" })).toHaveTextContent(
      "Otorgado (Nombre, Carrera, Testimonio)",
    );
  });

  it("PrivacidadDeMiBeca_Retirar_PasaARetiradoYQuedaEnElHistorial", async () => {
    const fuente = fuenteSimuladaDeReporteria();
    const [beca] = await fuente.misPrivacidades();
    await fuente.otorgarConsentimiento(beca.becaId, { datos: ["Nombre"], testimonio: null });
    montar(<PrivacidadDeMiBeca />, fuente);

    await userEvent.click(await screen.findByRole("button", { name: "Retirar consentimiento" }));

    expect(await screen.findByText("Retirado")).toBeInTheDocument();
    expect(screen.getByRole("list", { name: "Historial del consentimiento" }).children).toHaveLength(2);
    expect(screen.queryByRole("button", { name: "Retirar consentimiento" })).not.toBeInTheDocument();
  });
});

async function elegir(donante: RegExp, periodo = "2026-2") {
  await userEvent.selectOptions(
    await screen.findByLabelText("Donante"),
    await screen.findByRole("option", { name: donante }),
  );
  await userEvent.selectOptions(screen.getByLabelText("Periodo académico"), screen.getByRole("option", { name: periodo }));
}

describe("Reportes de impacto (HU-68)", () => {
  it("ReportesDeImpacto_SinDonante_NoGeneraYMuestraErrores", async () => {
    const fuente = fuenteSimuladaDeReporteria();
    const generar = vi.spyOn(fuente, "generarReporte");
    montar(<ReportesDeImpacto />, fuente);
    await screen.findByRole("option", { name: "Fundación Delta" });

    await userEvent.click(screen.getByRole("button", { name: "Generar reporte" }));

    expect(generar).not.toHaveBeenCalled();
    expect(screen.getByText("Elija el donante.")).toBeInTheDocument();
    expect(screen.getByText("Elija el periodo académico.")).toBeInTheDocument();
  });

  it("ReportesDeImpacto_Generar_MuestraVistaPreviaConFechaDeCorte", async () => {
    montar(<ReportesDeImpacto />, fuenteSimuladaDeReporteria());
    await elegir(/Fundación Delta/);

    await userEvent.click(screen.getByRole("button", { name: "Generar reporte" }));

    const vista = await screen.findByRole("article", { name: "Vista previa del reporte" });
    expect(within(vista).getByText(/Datos al corte del/)).toBeInTheDocument();
    expect(within(vista).getByText("Beca de Excelencia · 12 becarios")).toBeInTheDocument();
    expect(within(vista).getByText(/María Pérez/)).toBeInTheDocument();
  });

  it("ReportesDeImpacto_PeriodoSinDatos_InformaYConservaLosFiltros", async () => {
    montar(<ReportesDeImpacto />, fuenteSimuladaDeReporteria());
    await elegir(/Donante sin aportes/);

    await userEvent.click(screen.getByRole("button", { name: "Generar reporte" }));

    expect(await screen.findByText("El donante no tiene aportes ni becarios en el periodo elegido.")).toBeInTheDocument();
    expect(screen.getByLabelText("Donante")).toHaveDisplayValue("Donante sin aportes");
    expect(screen.getByLabelText("Periodo académico")).toHaveDisplayValue("2026-2");
    expect(screen.queryByRole("article", { name: "Vista previa del reporte" })).not.toBeInTheDocument();
  });

  it("ReportesDeImpacto_DonanteSinCorreo_AvisaYDejaLaDescarga", async () => {
    montar(<ReportesDeImpacto />, fuenteSimuladaDeReporteria());
    await elegir(/Inversiones Caribe/);
    await userEvent.click(screen.getByRole("button", { name: "Generar reporte" }));

    await userEvent.click(await screen.findByRole("button", { name: "Exportar y enviar" }));

    expect(await screen.findByText(/no tiene un correo válido/)).toBeInTheDocument();
    expect(screen.getByRole("button", { name: "Descargar PDF" })).toBeEnabled();
  });

  it("ReportesDeImpacto_ExportarYEnviar_ConCorreo_QuedaEnviado", async () => {
    montar(<ReportesDeImpacto />, fuenteSimuladaDeReporteria());
    await elegir(/Fundación Delta/);
    await userEvent.click(screen.getByRole("button", { name: "Generar reporte" }));

    await userEvent.click(await screen.findByRole("button", { name: "Exportar y enviar" }));

    expect(await screen.findByText("Reporte enviado a contacto@delta.org.")).toBeInTheDocument();
    expect(screen.queryByRole("button", { name: "Exportar y enviar" })).not.toBeInTheDocument();
  });

  it("ReportesDeImpacto_ProgramarYCancelar_MuestraLaProgramacionActiva", async () => {
    montar(<ReportesDeImpacto />, fuenteSimuladaDeReporteria());
    await elegir(/Fundación Delta/);

    await userEvent.click(screen.getByRole("button", { name: "Programar envío al cierre de cada periodo" }));
    expect(await screen.findByText("Envío programado activo")).toBeInTheDocument();

    await userEvent.click(screen.getByRole("button", { name: "Cancelar envío programado" }));
    await waitFor(() => expect(screen.queryByText("Envío programado activo")).not.toBeInTheDocument());
    expect(screen.getByRole("button", { name: "Programar envío al cierre de cada periodo" })).toBeInTheDocument();
  });
});
