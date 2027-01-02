# Design: Sesión unificada y selector de archivo accesible en el portal web

## Arquitectura y decisiones técnicas

El cambio afecta únicamente `src/Web` y respeta la separación de capas existente (`shared/api`, `shared/auth`, `shared/ui` y `features/*`), aplicando el stack obligatorio (React + Next.js + TypeScript) y pruebas con Vitest + Testing Library en patrón AAA.

### 1. Interceptor centralizado de sesión y descargas (`shared/api/clienteHttp.ts` + `shared/auth/AuthContext.tsx`)

- **Patrón Interceptor:** ampliar `ClienteHttp` con `obtenerRespuesta(ruta: string, opciones?: OpcionesSolicitud): Promise<Response>` reutilizando la misma tubería interna de `solicitar` (renovación de JWT mediante `sesionHttp.renovar`, cabecera `X-Correlation-Id`, traducción de `ProblemDetails` a `ErrorDeApi` y notificación de `401`).
- **Excepción de segundo factor (HU-74 FA-3):** cambiar la firma de `SesionHttp.rechazar` a `(token: string, error: ErrorDeApi) => void`. En `AuthContext`, `rechazar` ignora los `401` cuyo `error.codigo === "Sesion.SegundoFactorRequerido"` y en cualquier otro `401` llama a `expirarSesion()` (limpia la sesión local y activa `sesionExpirada = true` para mostrar la alerta en `/login` sin disparar el logout de Keycloak).
- **Helper puro de identidad:** exportar `identidadDeSesion(usuario: UsuarioSesion | null): string | null` desde `src/Web/src/shared/auth/` (y reexportarlo en `index.ts`). La clave serializa `id`, `roles` ordenados, `programas` ordenados, `conSegundoFactor` y `esJefaturaDelComite` — nunca el string `token`.

### 2. Hooks de las 6 áreas, descargas binarias y subidas multipart

Cada fábrica HTTP de área admite un proveedor asíncrono `obtenerToken` (preservando compatibilidad hacia atrás con `token?: string | null` para pruebas existentes), y cada hook memoiza la fuente por `[modo, identidad, obtenerTokenVigente]` en lugar de `token`:

- **`features/programas/fuenteHttp.ts` y `useProgramas.ts`:**
  - Aceptar `token?: string | null | (() => Promise<string | null>)`.
  - Migrar `enviarFormulario` a `http.enviarPost` (que ya soporta `FormData` sin forzar `Content-Type: application/json`) y `descargarDocumento` a `http.obtenerRespuesta`.
  - Pasar `fetch: enviar` al `ClienteHttp` interno para preservar la inyección de `fetch` en pruebas unitarias.
  - Memoizar `useFuenteDeProgramas` con `identidadDeSesion(usuario)` y `obtenerTokenVigente`.
- **`features/desembolsos/fuenteHttp.ts` y `useDesembolsos.tsx`:**
  - Soportar proveedor `obtenerToken` (respaldo a `token`) y memoizar por `identidadDeSesion(usuario)`.
  - Dejar de pasar `onSesionVencida: cerrarSesion`; la expiración se gestiona desde `AuthContext` vía `conectarSesionHttp`.
- **`features/seguimiento/fuenteHttp.ts` y `useSeguimiento.tsx`:**
  - Mismo patrón que Desembolsos.
- **`features/comunicaciones/fuenteHttp.ts` y `useComunicaciones.tsx`:**
  - Soportar `obtenerToken` y memoizar por `identidadDeSesion(usuario)`.
  - Migrar `descargarAdjunto` a `cliente.obtenerRespuesta` (manteniendo `urlDelAdjunto`).
  - Eliminar `onSesionVencida: cerrarSesion`.
- **`features/reporteria/fuenteHttp.ts` y `useReporteria.tsx`:**
  - Soportar `obtenerToken` y memoizar por `identidadDeSesion(usuario)`.
  - Migrar `descargar` a `cliente.obtenerRespuesta` conservando `nombreDelArchivo`.
  - Eliminar `onSesionVencida: cerrarSesion`.
  - Propagar el mismo `obtenerToken` a las llamadas cruzadas internas (`fuenteHttpDeProgramas` y `crearClienteDeAdministracion`).
- **`features/identidad/api/clienteDeAdministracion.ts`, `identidadApi.ts` y `conflictosApi.ts`:**
  - Permitir `obtenerToken: () => string | null | Promise<string | null>`.
  - Memoizar `useClienteDeAdministracion`, `useApiDeIdentidad` y `useApiDeConflictos` por `identidadDeSesion(usuario)` y `obtenerTokenVigente`.
  - Dejar de pasar `onSesionVencida: cerrarSesion` (conservando la guarda `esSegundoFactorRequerido` para que no expire sesiones pendientes de 2FA).

### 3. SignalR resiliente a renovación de token

- **`features/comunicaciones/canalSignalR.ts`:** cambiar `obtenerToken` a `() => string | null | Promise<string | null>` y configurar `accessTokenFactory: async () => (await obtenerToken()) ?? ""`.
- **`useEventoEnVivo` (`useComunicaciones.tsx`) y `useEventoDeIndicadores` (`useReporteria.tsx`):**
  - Dependencias del `useEffect` basadas en `identidadDeSesion(usuario)` (no en `token`).
  - Pasar `obtenerTokenVigente ?? (() => token)` para evitar desconexiones en cada renovación silenciosa y entregar siempre un JWT vigente al reconectar.

### 4. Componente reutilizable `<SelectorDeArchivo>` e integración con `<Campo>`

- **`src/Web/src/shared/ui/SelectorDeArchivo.tsx` (exportado en `shared/ui/index.ts`):**
  - Renderiza el `<input type="file" id={id} name={name} className="sr-only" ... />` real asociado a `<label htmlFor={id}>` para mantener accesibilidad WCAG, foco de teclado, compatibilidad nativa con `new FormData(form)` (`MisPausas.tsx`, `ReporteAcademicoForm.tsx`) y compatibilidad con pruebas (`getByLabelText` + `fireEvent.change` / `userEvent.upload`).
  - Muestra un control estilizado con los tokens de diseño de ASCENSO (`<Boton>` secundario/neutro, borde `neutro-borde` / `estado-peligro`), estado *"Ningún archivo seleccionado"* o el **nombre y tamaño legible** (B / KB / MB) del archivo elegido, y un botón *"Quitar"* para limpiar la selección (disparando el cambio controlado/no controlado).
  - Enlaza `ayuda` y `error` con `aria-describedby`, `aria-invalid` y `role="alert"`.
- **`src/Web/src/shared/ui/Campo.tsx`:**
  - Cuando `elemento === "input"` y `props.type === "file"`, delega automáticamente a `<SelectorDeArchivo>` pasando `id`, `etiqueta`, `ayuda`, `error` y los atributos del `<input>`.
  - Con esto quedan unificados los 8 controles existentes en `FormularioDeConsulta.tsx`, `HiloDeConsulta.tsx`, `Universidades.tsx`, `DetalleDeUniversidad.tsx`, `MiCompromiso.tsx`, `MisPausas.tsx` y `ReporteAcademicoForm.tsx` sin duplicar JSX.

### 5. Seguridad, autorización y trazabilidad

- No se modifica ninguna política de autorización, rol ni guardia de ruta en el portal o en los backends.
- El `refreshToken` permanece exclusivamente en memoria en `AuthContext`.
- Todas las descargas y subidas multipart preservan `X-Correlation-Id` para trazabilidad con los logs y bitácoras de los microservicios.
- No se introducen dependencias externas nuevas ni secretos.
