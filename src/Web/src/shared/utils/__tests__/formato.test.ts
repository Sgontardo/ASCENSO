import { describe, expect, it } from "vitest";

import { formatearFecha, formatearMoneda, formatearPuntaje } from "@/shared/utils/formato";

describe("formato", () => {
  it("formatea puntajes con dos decimales", () => {
    expect(formatearPuntaje(89.5)).toBe("89,50");
    expect(formatearPuntaje(100)).toBe("100,00");
  });

  it("formatea montos en la moneda indicada", () => {
    const dolares = formatearMoneda(1234.5);
    expect(dolares).toContain("1.234,50");
    expect(dolares).toContain("USD");

    const bolivares = formatearMoneda(1234.5, "VES");
    expect(bolivares).toContain("1.234,50");
  });

  it("formatea fechas en español", () => {
    const fecha = formatearFecha(new Date(2026, 10, 28, 10, 30));

    expect(fecha).toContain("28");
    expect(fecha).toContain("2026");
  });
});
