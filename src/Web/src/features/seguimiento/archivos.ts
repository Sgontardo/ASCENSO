export const formatos = ".pdf,.jpg,.jpeg,.png";
export function validarArchivo(archivo: File) {
  const mime: Record<string, string> = {
    pdf: "application/pdf",
    png: "image/png",
    jpg: "image/jpeg",
    jpeg: "image/jpeg",
  };
  const extension = archivo.name.split(".").pop()?.toLowerCase() ?? "";
  if (!archivo.size || archivo.size > 10485760 || !archivo.name.includes(".") || mime[extension] !== archivo.type)
    throw new Error("Adjunta un archivo PDF, JPEG o PNG no vacío de hasta 10 MiB.");
}
export function adjuntar(
  form: HTMLFormElement,
  datos: FormData,
  campo: string,
  clave: string,
  obligatorio: boolean,
) {
  const archivos = (form.elements.namedItem(campo) as HTMLInputElement).files;
  if (!archivos?.length && !obligatorio) return;
  if (archivos?.length !== 1) throw new Error("Adjunta un archivo para " + clave + ".");
  validarArchivo(archivos[0]);
  datos.append(clave, archivos[0]);
}
