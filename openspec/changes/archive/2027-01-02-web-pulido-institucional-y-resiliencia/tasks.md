# Tasks: Pulido institucional y resiliencia UX en el portal web

Todas las pruebas siguen el patrón **AAA (Arrange · Act · Assert)** con nombres de 3 segmentos y se escriben antes de la implementación (**TDD: rojo → verde**). No se modifican microservicios `.NET`, migraciones, `docker-compose.yml` ni `realm-ascenso.json`.

## 1. Pruebas TDD (fase roja)

- [x] 1.1 Ampliar `src/Web/src/shared/ui/__tests__/shellDelPortal.test.tsx` con pruebas de buscador rápido (filtrado, `Enter`, `Escape`, sin coincidencias), sidebar sticky/scrollable y prioridad de distintivo `Becario`.
- [x] 1.2 Ampliar `src/Web/src/shared/ui/__tests__/modal.test.tsx` con pruebas de cierre por clic en el fondo y clases de scroll interno (`max-h-[90vh]`, `overflow-y-auto`).
- [x] 1.3 Crear `src/Web/src/shared/auth/__tests__/rutaDeRetornoYGuardia.test.tsx` para validar `guardarRutaDeRetorno`/`consumirRutaDeRetorno`, `AccesoDenegado` con enlace a `/inicio`, `MENSAJE_SIN_SEGUNDO_FACTOR` general y `PeriodoActualDelPortal`.
- [x] 1.4 Crear `src/Web/src/features/comunicaciones/__tests__/campanaSincronizada.test.tsx` para verificar que `marcarLeida` despacha `EVENTO_NOTIFICACIONES_ACTUALIZADAS` y que `CampanaDeNotificaciones` refresca el contador.
- [x] 1.5 Ampliar `src/Web/src/features/postulacion/__tests__/documentos.test.tsx` para verificar que las descargas usan `window.open(..., "_blank", "noopener,noreferrer")` sin llamar a `window.location.assign`.
- [x] 1.6 Confirmar fase roja ejecutando las pruebas objetivo en `src/Web`.

## 2. Implementación

- [x] 2.1 Crear `src/Web/src/shared/auth/etiquetas.ts` y `src/Web/src/shared/auth/rutaDeRetorno.ts`, exportándolos en `src/Web/src/shared/auth/index.ts`.
- [x] 2.2 Crear `src/Web/src/features/identidad/components/PeriodoActualDelPortal.tsx` y despachar `EVENTO_CALENDARIO_ACTUALIZADO` en `CalendarioAcademico.tsx`.
- [x] 2.3 Actualizar `src/Web/src/shared/ui/ShellDelPortal.tsx` y `src/Web/src/app/(portal)/layout.tsx` (período dinámico, buscador rápido, sidebar sticky/scroll, prioridad `Becario`, correo en pie de sesión).
- [x] 2.4 Sincronizar `CampanaDeNotificaciones.tsx` y `CentroDeNotificaciones.tsx` mediante `EVENTO_NOTIFICACIONES_ACTUALIZADAS`.
- [x] 2.5 Actualizar descargas en `DocumentosDeSoporte.tsx` y `BandejaDeVerificacion.tsx` (`window.open` con `noopener,noreferrer`) y migrar los 5 controles crudos de `BandejaDeVerificacion.tsx` y `RetiroDePostulacion.tsx` a `<Campo>`.
- [x] 2.6 Actualizar `GuardiaDeRuta.tsx` (mensaje 2FA general, enlace *"Volver al inicio"*, guardar ruta de retorno), `app/(publico)/login/page.tsx` (consumir ruta de retorno), `Modal.tsx` (scroll y clic en fondo) e `inicio/page.tsx` (etiquetas humanas).
- [x] 2.7 Crear `src/Web/src/app/not-found.tsx`, `src/Web/src/app/error.tsx` y `src/Web/src/app/(portal)/error.tsx` en español.

## 3. Verificación final y cierre OpenSpec

- [x] 3.1 Ejecutar en `src/Web`: `npm test`, `npm run lint`, `npx tsc --noEmit` y `npm run build` confirmando 0 errores y 0 warnings.
- [x] 3.2 Validar alcance exclusivo en `src/Web/` y `openspec/`, sincronizar delta en `openspec/specs/web-frontend/spec.md`, validar con `openspec validate --strict` y archivar el change.
