// @vitest-environment node

import { getRewrittenUrl, unstable_getResponseFromNextConfig } from "next/experimental/testing/server";
import { expect, it } from "vitest";
import nextConfig from "../../../../next.config";

it.each([
  "/postulaciones/67516306-58d5-49e5-afad-bd668e6b3ff0/anulacion-no-elegible",
  "/programas/67516306-58d5-49e5-afad-bd668e6b3ff0/nuevo-ciclo",
  "/programas/67516306-58d5-49e5-afad-bd668e6b3ff0/nuevo-ciclo/periodos",
  "/programas/67516306-58d5-49e5-afad-bd668e6b3ff0/ciclos",
  "/postulantes/buscar",
])("reenvía %s al servicio de Postulaciones", async (ruta) => {
  const servicio = new URL(process.env.POSTULACIONES_API_URL ?? "http://127.0.0.1:5001");
  const respuesta = await unstable_getResponseFromNextConfig({
    url: `http://localhost:3000/api/postulaciones${ruta}`,
    nextConfig,
  });

  const destino = getRewrittenUrl(respuesta);
  expect(destino).not.toBeNull();
  expect(new URL(destino!).hostname).toBe(servicio.hostname);
  expect(new URL(destino!).pathname).toBe(`${servicio.pathname.replace(/\/+$/, "")}${ruta}`);
});
