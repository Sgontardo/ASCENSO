import { render, screen, fireEvent } from "@testing-library/react";
import userEvent from "@testing-library/user-event";
import type { ReactNode } from "react";
import { vi } from "vitest";
import { ConSesion, usuarioCon } from "@/features/identidad/testing/apoyo";
import type { RolAscenso } from "@/shared/auth/tipos";
import { ProveedorDeSeguimiento } from "../useSeguimiento";
import type { FuenteDeSeguimiento } from "../fuenteDeSeguimiento";
export const id = "10000000-0000-4000-8000-000000000001";
export const consulta = new URLSearchParams();
vi.mock("next/navigation", () => ({
  useRouter: () => ({ replace: vi.fn() }),
  useParams: () => ({ becaId: id }),
  useSearchParams: () => consulta,
}));
export function montar(
  ui: ReactNode,
  fuente: FuenteDeSeguimiento,
  rol: RolAscenso = "Coordinador",
  conSegundoFactor = true,
) {
  return render(
    <ConSesion usuario={usuarioCon([rol], { conSegundoFactor })}>
      <ProveedorDeSeguimiento fuente={fuente}>{ui}</ProveedorDeSeguimiento>
    </ConSesion>,
  );
}
export async function pulsar(name: string) {
  await userEvent.click(await screen.findByRole("button", { name }));
}
export function cambiar(etiqueta: string, value: string) {
  fireEvent.change(screen.getByLabelText(etiqueta), { target: { value } });
}
