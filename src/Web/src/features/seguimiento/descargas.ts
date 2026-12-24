export function descargar(archivo: Blob, nombre: string) {
  const url = URL.createObjectURL(archivo);
  try {
    const enlace = document.createElement("a");
    enlace.href = url;
    enlace.download = nombre;
    enlace.click();
  } finally {
    setTimeout(() => URL.revokeObjectURL(url), 0);
  }
}
