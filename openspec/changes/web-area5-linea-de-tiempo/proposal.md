## Why

Con las pantallas operativas y de autogestión de los changes anteriores del Área 5 listas, solo resta reemplazar definitivamente el placeholder `src/Web/src/app/(portal)/seguimiento/page.tsx` con el hub de seguimiento del becario y la línea de tiempo integral (HU-61), tanto para el `Becario` como para el personal de la Fundación (`Coordinador`, `Direccion`, `AdministradorFinanciero`).

**Trazabilidad:**
- **RF / Reglas:** RF-28 (consulta de línea de tiempo e historial integral de la beca); RN-02 (conflicto de interés), RN-03, RN-12 (2FA personal), protección de datos y filtrado por nivel de detalle (RNF, RD-25).
- **Historias de usuario:** HU-61 (Consultar la línea de tiempo de la beca — vista Becario y vista Fundación).
- **Dependencia:** Construye sobre `src/Web/src/features/seguimiento/` y enlaza las subrutas de autogestión de Área 4 y Área 5.
- **Microservicio(s) afectado(s):** `src/Web` (consume `Ascenso.GestionDeBecas.Api` vía `/api/seguimiento/:ruta*`; sin cambios C# ni migraciones).

## What Changes

- Ampliación de `FuenteDeSeguimiento`, `fuenteHttp.ts` y `fuenteSimulada.ts` con `GET /api/seguimiento/mi-beca`, consultas de línea de tiempo (becario e institucional) con filtros `tipo` y `periodo`, y descarga binaria autenticada de documentos de hitos.
- Componente compartido `components/LineaDeTiempoDeBeca.tsx` con filtros por tipo y periodo, tarjeta de `proximoPaso`, banner de advertencia cuando `vistaParcial: true` y descarga autenticada vía `Blob` únicamente cuando el backend entrega `documentos`.
- Reemplazo del placeholder `src/Web/src/app/(portal)/seguimiento/page.tsx`:
  - Para `Becario`: selector de beca, resumen de estado/periodo, accesos directos a Reportes académicos, Mi permanencia, Renovaciones, Pausas y Mis desembolsos, y su línea de tiempo.
  - Para `Postulante`: `EstadoVacio` informativo explicando que el seguimiento se habilita al tener una beca otorgada, con enlaces a `/postulacion` y `/programas/mi-oferta` (sin lanzar 403 al backend).
- Nueva ruta `/seguimiento/becas/[becaId]/linea-de-tiempo` para `Coordinador`, `Direccion` y `AdministradorFinanciero` con 2FA, mostrando actor y justificación cuando el backend los incluye, y enlace desde `/seguimiento/becas/[becaId]`.

## Capabilities

### New Capabilities

*(Ninguna)*

### Modified Capabilities

- `web-frontend`: Reemplaza el placeholder `/seguimiento` con el hub del becario y añade la línea de tiempo filtrable con vista parcial y descarga autenticada de documentos (HU-61).

## Impact

- Ampliación de `src/Web/src/features/seguimiento/`, reemplazo de `src/Web/src/app/(portal)/seguimiento/page.tsx`, nueva ruta `src/Web/src/app/(portal)/seguimiento/becas/[becaId]/linea-de-tiempo/page.tsx` y enlace en `DetalleDeBecaSeguimiento.tsx`.
- Sin cambios en backend `.NET`, `docker-compose.yml`, `.env.example`, ni secretos.
