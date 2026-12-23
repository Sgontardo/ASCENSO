## 1. Pruebas primero

- [x] 1.1 Adaptador HTTP de Reportería (rutas, cuerpo del otorgamiento, PDF como Blob, errores).
- [x] 1.2 Privacidad: información previa, otorgar con datos y testimonio, testimonio requerido, retirar, prohibidos sin casilla.
- [x] 1.3 Impacto: generar con vista previa y fecha de corte, sin datos conserva filtros, enviar con y sin correo, programar y cancelar.

## 2. Módulo `features/reporteria`

- [x] 2.1 Tipos, puerto `FuenteDeReporteria`, adaptadores HTTP y simulado, hooks.
- [x] 2.2 Componentes `PrivacidadDeMiBeca` y `ReportesDeImpacto`.

## 3. Rutas y navegación

- [x] 3.1 Páginas `/reporteria/privacidad` y `/reporteria/impacto` con su guardia por rol.
- [x] 3.2 Área `reporteria` y entradas en `navegacionPorRol`.

## 4. Verificación

- [x] 4.1 `vitest run`, `eslint`, `tsc` y `next build` del portal.
- [x] 4.2 `openspec validate area6-pantallas-consentimiento-e-impacto`.
