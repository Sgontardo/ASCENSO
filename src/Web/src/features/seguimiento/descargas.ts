const EXTENSIONES: Record<string, string> = {
  "application/pdf": ".pdf",
  "image/jpeg": ".jpg",
  "image/png": ".png",
  "text/csv": ".csv",
};

function nombreDeDescarga(archivo: Blob, nombre: string): string {
  const limpio = nombre.replace(/[\\/]+/g, "-").replace(/^-+|-+$/g, "") || "archivo";
  if (/\.[a-z0-9]{2,5}$/i.test(limpio)) return limpio;
  const extension = EXTENSIONES[archivo.type.split(";")[0].trim().toLowerCase()] ?? "";
  return limpio + extension;
}

export function descargar(archivo: Blob, nombre: string) {
  const url = URL.createObjectURL(archivo);
  try {
    const enlace = document.createElement("a");
    enlace.href = url;
    enlace.download = nombreDeDescarga(archivo, nombre);
    enlace.click();
  } finally {
    setTimeout(() => URL.revokeObjectURL(url), 0);
  }
}
