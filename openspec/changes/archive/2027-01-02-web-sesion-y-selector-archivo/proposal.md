# Proposal: Sesión unificada y selector de archivo accesible en el portal web

## Summary

Extender la renovación silenciosa de JWT y el manejo consistente de sesión expirada (iniciados en PR #278 solo para Postulaciones) a las 6 áreas restantes del portal web, sus descargas/subidas multipart y los 3 hubs SignalR; y unificar visual y funcionalmente los 8 controles `<input type="file">` restantes mediante un componente reutilizable `<SelectorDeArchivo>`.

## Trazabilidad

- **Requerimientos No Funcionales (PRD):**
  - *Disponibilidad en periodos críticos*: evitar recargas, pérdidas de formulario y errores `401` espurios al renovarse el JWT durante ventanas activas.
  - *Actualizaciones en tiempo real*: mantener los 3 hubs SignalR (`notificaciones`, `consultas`, `indicadores`) estables y con token vigente en reconexiones.
  - *Accesibilidad*: selector de archivo unificado, operable por teclado, con etiqueta, nombre/tamaño visible y error enlazado con `aria-describedby`.
  - *Confidencialidad y protección de datos personales*: conservar `refreshToken` únicamente en memoria (sin `localStorage`/`sessionStorage`) y respetar `Sesion.SegundoFactorRequerido` (HU-74 FA-3).
- **Historias de usuario cubiertas:** HU-28, HU-30, HU-37 (Programas); HU-41 a HU-50 (Desembolsos); HU-51 a HU-61 (Seguimiento); HU-62, HU-65, HU-66 (Comunicaciones); HU-68, HU-69, HU-72, HU-80 (Reportería); HU-74 a HU-79 (Administración).

## Microservicios / módulos afectados

- **Únicamente el portal web (`src/Web`).**
- **Sin cambios** en los 8 microservicios `.NET`, Gateway, migraciones de base de datos, `docker-compose.yml`, `.env.example` ni `deploy/keycloak/realm-ascenso.json`.

## Problema que resuelve

1. **Hooks dependientes de `token` en 6 áreas:** PR #278 protegió `postulacion/useConsulta.ts`, pero `programas`, `desembolsos`, `seguimiento`, `comunicaciones`, `reporteria` e `identidad` aún incluyen el string `token` en `useMemo`/`useEffect`, recreando sus fuentes HTTP y recargando pantallas/formularios en cada renovación silenciosa (~29:30 min).
2. **Subidas y descargas por `fetch` directo:** `programas/fuenteHttp.ts` (`enviarFormulario`, `descargarDocumento`), `comunicaciones/fuenteHttp.ts` (`descargarAdjunto`) y `reporteria/fuenteHttp.ts` (`descargar`) omiten `ClienteHttp` y `conectarSesionHttp`, por lo que fallan con `401` si el JWT vence antes de la acción.
3. **SignalR con token estático:** `useEventoEnVivo` y `useEventoDeIndicadores` pasan `() => token` a `canalSignalR` y dependen de `token` en `useEffect`, tumbando y reabriendo el WebSocket en cada refresh y sin renovar el token al reconectar.
4. **Manejo inconsistente de `401`:** 5 áreas (`desembolsos`, `seguimiento`, `comunicaciones`, `reporteria`, `identidad`) pasan `onSesionVencida: cerrarSesion`, enviando al usuario al logout de Keycloak en lugar de expirar la sesión local y mostrar el aviso *"Tu sesión expiró"* en `/login`. Además, `conectarSesionHttp.rechazar` debe ignorar `Sesion.SegundoFactorRequerido` (HU-74 FA-3).
5. **Ocho controles `<input type="file">` crudos:** en `FormularioDeConsulta`, `HiloDeConsulta`, `Universidades`, `DetalleDeUniversidad`, `MiCompromiso`, `MisPausas` y `ReporteAcademicoForm` (3 inputs), todavía se renderiza el selector nativo del navegador sin la consistencia visual de `DocumentosDeSoporte.tsx`.

## Fuera de alcance

- Se conservan los fallbacks locales por microservicio (`:5006`, `:5007`, `:5008`) cuando el portal corre fuera de Docker Compose sin variables de Gateway, ya que `openspec/specs/web-frontend/spec.md` exige explícitamente preservarlos; dentro de Docker Compose todo el tráfico y los hubs ya pasan por el Gateway (`:5000`).
- No se modifica `DocumentosDeSoporte.tsx` (ya fue pulido en PR #279).
- No se agrega persistencia de tokens en `sessionStorage`/`localStorage` (el token permanece solo en memoria por seguridad).
