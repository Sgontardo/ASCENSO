import { render, screen, fireEvent } from "@testing-library/react";
import userEvent from "@testing-library/user-event";
import type { ReactNode } from "react";
import { vi } from "vitest";
import { ConSesion, usuarioCon } from "@/features/identidad/testing/apoyo";
import type { RolAscenso } from "@/shared/auth/tipos";
import { ProveedorDeDesembolsos } from "../useDesembolsos";
import type { FuenteDeDesembolsos } from "../fuenteDeDesembolsos";
vi.mock("next/navigation", () => ({ useRouter: () => ({ replace: vi.fn() }) }));
export function montar(
  ui: ReactNode,
  fuente: FuenteDeDesembolsos,
  rol: RolAscenso = "AdministradorFinanciero",
  conSegundoFactor = true,
) {
  return render(
    <ConSesion usuario={usuarioCon([rol], { conSegundoFactor })}>
      <ProveedorDeDesembolsos fuente={fuente}>{ui}</ProveedorDeDesembolsos>
    </ConSesion>,
  );
}
export async function pulsar(name: string) {
  await userEvent.click(await screen.findByRole("button", { name }));
}
export function cambiar(etiqueta: string, valor: string) {
  fireEvent.change(screen.getByLabelText(etiqueta), { target: { value: valor } });
}
