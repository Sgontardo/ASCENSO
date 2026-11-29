import type { NextConfig } from "next";
import path from "node:path";
import { fileURLToPath } from "node:url";

const directorioRaiz = path.dirname(fileURLToPath(import.meta.url));

const nextConfig: NextConfig = {
  cacheComponents: true,
  partialPrefetching: true,
  turbopack: {
    root: directorioRaiz,
  },
};

export default nextConfig;
