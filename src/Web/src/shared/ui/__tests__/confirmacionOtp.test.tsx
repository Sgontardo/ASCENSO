import { it, expect, vi } from "vitest";
import { render, screen, fireEvent } from "@testing-library/react";
import { ConSesion } from "@/features/identidad/testing/apoyo";
import { ConfirmacionOtp } from "../ConfirmacionOtp";
import { ConfirmacionOtp as Anterior } from "@/features/desembolsos/components/ConfirmacionOtp";
it("ConfirmacionOtp_Cancelacion_ComparteContratoSinPersistir", async () => {
  const cancelar = vi.fn(),
    confirmar = vi.fn(),
    guardar = vi.spyOn(Storage.prototype, "setItem");
  const solicitar = async () => ({ venceEn: new Date(Date.now() + 60000).toISOString() });
  render(
    <ConSesion>
      <ConfirmacionOtp {...{ cancelar, confirmar, solicitar, fallo: vi.fn() }} />
    </ConSesion>,
  );

  fireEvent.click(screen.getByText("Solicitar código"));
  fireEvent.change(await screen.findByLabelText("Código de verificación"), { target: { value: "012345" } });
  fireEvent.click(screen.getByText("Cancelar"));

  expect(Anterior).toBe(ConfirmacionOtp);
  expect(cancelar).toHaveBeenCalledOnce();
  expect(confirmar).not.toHaveBeenCalled();
  expect(JSON.stringify(guardar.mock.calls)).not.toContain("012345");
  guardar.mockRestore();
});
