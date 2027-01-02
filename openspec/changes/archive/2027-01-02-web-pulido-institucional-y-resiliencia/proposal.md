# Proposal: Pulido institucional y resiliencia UX en el portal web

## Summary

Corregir los últimos 10 detalles visuales, de navegación y resiliencia de sesión detectados en la auditoría integral de `src/Web` para dejar el portal a nivel de producto institucional antes de la suite E2E final.

## Trazabilidad

- **Requerimientos No Funcionales (PRD):**
  - *Disponibilidad en periodos críticos*: evitar pérdida de sesión en memoria al descargar documentos en Postulaciones y conservar la ruta destino tras volver a iniciar sesión.
  - *Actualizaciones en tiempo real*: mantener sincronizados el período académico del topbar y el contador de la campana de notificaciones.
  - *Accesibilidad*: sidebar fijo/desplazable en pantallas de laptop o proyector, modales con scroll interno, buscador navegable por teclado y controles unificados con `<Campo>`.
- **Historias de usuario cubiertas:** HU-05, HU-07, HU-08 (Postulaciones); HU-62 (Comunicaciones); HU-74 (Acceso y 2FA); HU-78 (Calendario académico).

## Microservicios / módulos afectados

- **Únicamente el portal web (`src/Web`).**
- **Sin cambios** en los 8 microservicios `.NET`, Gateway, migraciones de base de datos, `docker-compose.yml`, `.env.example` ni `deploy/keycloak/realm-ascenso.json`.

## Mejoras incluidas

1. Período académico dinámico en el topbar desde `/api/calendario/periodo-actual`, refrescado al actualizar el calendario (HU-78).
2. Buscador funcional en el topbar que filtra y navega por las secciones permitidas para el rol actual.
3. Descargas de Postulaciones (`DocumentosDeSoporte`, `BandejaDeVerificacion`) en nueva pestaña segura sin destruir la sesión en memoria.
4. Sidebar `sticky` con scroll vertical (`overflow-y-auto`) y prioridad visual de `Becario` sobre `Postulante`.
5. Sincronización inmediata del contador de `CampanaDeNotificaciones` al marcar una notificación como leída.
6. Páginas `not-found.tsx` y `error.tsx` (raíz y `(portal)`) en español con diseño ASCENSO.
7. Etiquetas humanas de roles y áreas en `/inicio` y sidebar, mensaje de 2FA agnóstico de área y enlace *"Volver al inicio"* en `AccesoDenegado`.
8. `Modal` con altura máxima (`max-h-[90vh]`), scroll interno en el cuerpo y cierre al pulsar en el fondo.
9. Ruta de retorno segura en `sessionStorage` para volver a la misma pantalla después de iniciar sesión.
10. Migración de los últimos 5 controles `<select>`/`<textarea>` crudos en `BandejaDeVerificacion` y `RetiroDePostulacion` a `<Campo>`.
