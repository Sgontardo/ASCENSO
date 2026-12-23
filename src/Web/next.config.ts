import type { NextConfig } from "next";
import path from "node:path";
import { fileURLToPath } from "node:url";

const directorioRaiz = path.dirname(fileURLToPath(import.meta.url));
const postulaciones = (process.env.POSTULACIONES_API_URL ?? "http://127.0.0.1:5001").replace(/\/+$/, "");
const desembolsos = (process.env.DESEMBOLSOS_API_URL?.trim() || "http://127.0.0.1:5004").replace(/\/+$/, "");
const gestionDeBecas = (process.env.GESTION_BECAS_API_URL?.trim() || "http://127.0.0.1:5005").replace(/\/+$/, "");
const programas = (process.env.PROGRAMAS_API_URL ?? "http://127.0.0.1:5003").replace(/\/+$/, "");

const nextConfig: NextConfig = {
  cacheComponents: true,
  partialPrefetching: true,
  async rewrites() {
    const rutas = [
      "/programas/:id/nuevo-ciclo", "/programas/:id/nuevo-ciclo/periodos", "/programas/:id/ciclos",
      "/convocatorias", "/convocatorias/:id", "/ciclos/:id/verificacion-doble-beneficio",
      "/ciclos/:id/postulaciones", "/mis-postulaciones", "/mis-postulaciones/:id", "/postulaciones/:id/envio",
      "/mis-postulaciones/:id/retiro",
      "/postulaciones/:id/documentos", "/postulaciones/:id/documentos/:tipo",
      "/postulaciones/:id/documentos/:tipo/subsanacion",
      "/postulaciones/:id/documentos/:tipo/versiones/:numero/enlace", "/descargas-documentales/:token",
      "/verificacion/ciclos", "/ciclos/:id/verificacion", "/postulaciones/:id/verificacion",
      "/postulaciones/:id/anulacion-no-elegible",
      "/postulaciones/:id/documentos/:tipo/versiones/:numero/aprobacion",
      "/postulaciones/:id/documentos/:tipo/versiones/:numero/rechazo",
      "/perfil", "/universidades", "/universidades/:id/carreras",
      // HU-79: búsqueda del postulante para declarar un conflicto (solo nombre, cédula y programa).
      "/internos/postulantes/buscar",
    ];
    return [
      ...rutas.map((ruta) => ({
        source: `/api/postulaciones${ruta}`,
        destination: `${postulaciones}${ruta}`,
      })),
      { source: "/api/desembolsos/:ruta*", destination: `${desembolsos}/api/desembolsos/:ruta*` },
      { source: "/api/seguimiento/:ruta*", destination: `${gestionDeBecas}/api/seguimiento/:ruta*` },
      // Programas (Área 3) ya publica sus rutas bajo /api/programas y no habilita CORS.
      { source: "/api/programas", destination: `${programas}/api/programas` },
      { source: "/api/programas/:ruta*", destination: `${programas}/api/programas/:ruta*` },
    ];
  },
  turbopack: {
    root: directorioRaiz,
  },
};

export default nextConfig;
