const CLAVE_RUTA_RETORNO = "ascenso.retorno";

/** Valida que una ruta sea interna, relativa y distinta de `/login` (evita open redirects). */
export function esRutaInternaSegura(ruta: string | null | undefined): ruta is string {
  if (!ruta || !ruta.startsWith("/") || ruta.startsWith("//")) return false;
  if (ruta.includes("\\") || /^\/login(?:$|[/?#])/.test(ruta)) return false;
  return true;
}

/** Guarda temporalmente en `sessionStorage` la pantalla protegida para volver tras iniciar sesión. */
export function guardarRutaDeRetorno(ruta: string | null | undefined): void {
  if (typeof window === "undefined") return;
  try {
    if (esRutaInternaSegura(ruta)) window.sessionStorage.setItem(CLAVE_RUTA_RETORNO, ruta);
    else window.sessionStorage.removeItem(CLAVE_RUTA_RETORNO);
  } catch {
    // Entornos sin sessionStorage disponible continúan hacia /inicio.
  }
}

/** Lee y borra la ruta de retorno guardada para que solo se aplique una vez tras el login. */
export function consumirRutaDeRetorno(): string | null {
  if (typeof window === "undefined") return null;
  try {
    const ruta = window.sessionStorage.getItem(CLAVE_RUTA_RETORNO);
    window.sessionStorage.removeItem(CLAVE_RUTA_RETORNO);
    return esRutaInternaSegura(ruta) ? ruta : null;
  } catch {
    return null;
  }
}
