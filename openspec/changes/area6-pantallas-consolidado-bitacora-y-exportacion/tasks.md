## 1. Pruebas primero

- [x] 1.1 Adaptador HTTP: rutas y parámetros de consolidado, bitácora y auditoría; descargas como Blob.
- [x] 1.2 Consolidado: totales y filas, aviso sin datos, exportar inmediato y en segundo plano.
- [x] 1.3 Bitácora: búsqueda con filtros, sin resultados, detalle, exportar, sin acciones de alteración.
- [x] 1.4 Auditoría: vista previa, sin datos, confirmar, descargar y regenerar.

## 2. Implementación

- [x] 2.1 Tipos, puerto, adaptadores HTTP y simulado.
- [x] 2.2 Componentes `ConsolidadoInstitucional`, `BitacoraDeAuditoria` y `ExportacionParaAuditoria`.
- [x] 2.3 Páginas con su guardia por rol y entradas de navegación.

## 3. Verificación

- [x] 3.1 `vitest run`, `eslint`, `tsc` y `next build` del portal.
- [x] 3.2 `openspec validate area6-pantallas-consolidado-bitacora-y-exportacion`.
