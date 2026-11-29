import { render, screen } from "@testing-library/react";
import { describe, expect, it } from "vitest";

import { Avatar } from "@/shared/ui/Avatar";

describe("Avatar", () => {
  it("muestra las iniciales del nombre en el círculo amarillo institucional", () => {
    render(<Avatar nombre="María Rodríguez" />);

    const avatar = screen.getByLabelText("María Rodríguez");
    expect(avatar).toHaveTextContent("MR");
    expect(avatar).toHaveClass("bg-marca-amarillo", "rounded-full");
  });

  it("usa la primera letra cuando el nombre es una sola palabra", () => {
    render(<Avatar nombre="Ana" />);

    expect(screen.getByLabelText("Ana")).toHaveTextContent("A");
  });
});
