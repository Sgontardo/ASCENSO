# Tasks: Sesión unificada y selector de archivo accesible en el portal web

Todas las pruebas siguen el patrón **AAA (Arrange · Act · Assert)** con nombres de 3 segmentos y se escriben antes de la implementación (**TDD: rojo → verde**). No se modifican microservicios `.NET`, migraciones, `docker-compose.yml` ni `realm-ascenso.json`.

## 1. Pruebas TDD (fase roja)

- [x] 1.1 Añadir pruebas en `src/Web/src/shared/api/__tests__/clienteHttp.test.ts` (o archivo dedicado) para `ClienteHttp.obtenerRespuesta` verificando renovación de token, `X-Correlation-Id`, traducción de errores `ProblemDetails` y propagación del `ErrorDeApi` hacia `sesionHttp.rechazar(token, error)`.
- [x] 1.2 Ampliar `src/Web/src/shared/auth/__tests__/renovacionSesion.test.tsx` para cubrir `identidadDeSesion`, `401` expirado (sin invocar logout de Keycloak) y `401` con `Sesion.SegundoFactorRequerido` (conservando la sesión activa).
- [x] 1.3 Añadir pruebas de estabilidad de hooks ante cambio exclusivo de `usuario.token` (sin recrear la referencia de la fuente) y de descargas/subidas multipart con renovación de token para Programas, Desembolsos, Seguimiento, Comunicaciones, Reportería e Identidad.
- [x] 1.4 Añadir pruebas para `canalSignalR` con `obtenerToken` asíncrono y para `useEventoEnVivo`/`useEventoDeIndicadores` verificando que renovar solo `token` no detiene ni reinicia la conexión.
- [x] 1.5 Crear `src/Web/src/shared/ui/__tests__/SelectorDeArchivo.test.tsx` cubriendo delegación desde `<Campo type="file">`, etiqueta accesible (`getByLabelText`), visualización de nombre/tamaño, acción *"Quitar"*, `error`/`ayuda` con `aria-describedby` y compatibilidad con `new FormData(form)`.
- [x] 1.6 Confirmar fase roja ejecutando las pruebas nuevas en `src/Web` antes de implementar.

## 2. Sesión estable, descargas y SignalR en las 6 áreas

- [x] 2.1 Ampliar `src/Web/src/shared/api/clienteHttp.ts` con `obtenerRespuesta` y `SesionHttp.rechazar(token, error)`.
- [x] 2.2 Exportar `identidadDeSesion` en `src/Web/src/shared/auth/` y actualizar `AuthContext.tsx` para ignorar `Sesion.SegundoFactorRequerido` al rechazar un token `401`.
- [x] 2.3 Actualizar `features/programas/fuenteHttp.ts` y `useProgramas.ts` (proveedor asíncrono, `enviarFormulario` vía `http.enviarPost`, `descargarDocumento` vía `http.obtenerRespuesta`, memoización por `identidadDeSesion`).
- [x] 2.4 Actualizar `features/desembolsos/fuenteHttp.ts` y `useDesembolsos.tsx` (proveedor asíncrono, memoización por `identidadDeSesion`, retirar `onSesionVencida: cerrarSesion`).
- [x] 2.5 Actualizar `features/seguimiento/fuenteHttp.ts` y `useSeguimiento.tsx` (mismo patrón que Desembolsos).
- [x] 2.6 Actualizar `features/comunicaciones/canalSignalR.ts`, `fuenteHttp.ts` y `useComunicaciones.tsx` (`accessTokenFactory` asíncrono, `useEventoEnVivo` estable por identidad, `descargarAdjunto` vía `cliente.obtenerRespuesta`, retirar `onSesionVencida: cerrarSesion`).
- [x] 2.7 Actualizar `features/reporteria/fuenteHttp.ts` y `useReporteria.tsx` (`useEventoDeIndicadores` estable por identidad, `descargar` vía `cliente.obtenerRespuesta`, propagar proveedor a fuentes cruzadas, retirar `onSesionVencida: cerrarSesion`).
- [x] 2.8 Actualizar `features/identidad/api/clienteDeAdministracion.ts`, `identidadApi.ts` y `conflictosApi.ts` (proveedor asíncrono, memoización por `identidadDeSesion`, retirar `onSesionVencida: cerrarSesion` preservando la excepción de 2FA).

## 3. Componente SelectorDeArchivo e integración con Campo

- [x] 3.1 Crear `src/Web/src/shared/ui/SelectorDeArchivo.tsx` siguiendo los tokens de diseño de ASCENSO y exportarlo en `src/Web/src/shared/ui/index.ts`.
- [x] 3.2 Actualizar `src/Web/src/shared/ui/Campo.tsx` para delegar automáticamente en `<SelectorDeArchivo>` cuando `type === "file"` (unificando `FormularioDeConsulta`, `HiloDeConsulta`, `Universidades`, `DetalleDeUniversidad`, `MiCompromiso`, `MisPausas` y `ReporteAcademicoForm`).
- [x] 3.3 Revisar que el resto de pruebas de esas 7 pantallas sigan en verde sin regresiones y verificar visualmente los estados vacío, seleccionado, con error y con `disabled`.

## 4. Verificación final y cierre OpenSpec

- [x] 4.1 Ejecutar en `src/Web`: `npm test`, `npm run lint`, `npx tsc --noEmit` y `npm run build` confirmando 0 errores.
- [x] 4.2 Validar que los cambios de código se limiten exclusivamente a `src/Web/` y `openspec/`, sin secretos ni fallbacks de Compose alterados.
- [x] 4.3 Verificar que `openspec validate web-sesion-y-selector-archivo --strict` y `openspec validate --specs` pasen; sincronizar delta en `openspec/specs/web-frontend/spec.md` y archivar el change al finalizar la implementación.
