## Context

Reportería expone `consolidado-institucional` (permiso `VerConsolidadoInstitucional`), `bitacora` (lo que el Área 7 deja ver: la Dirección todo, un Coordinador sus programas) y `auditoria/exportaciones` (Administración financiera y Dirección). Los tres exigen segundo factor.

## Decisions

- **Mismo puerto, más operaciones.** Se extiende `FuenteDeReporteria` en lugar de crear un módulo por HU, para reusar el proveedor, la carga y las descargas.
- **Descargas por `fetch` + `Blob`.** CSV, PDF y ZIP exigen el JWT; un helper común arma la petición y traduce los errores a `ErrorDeApi` (410 del enlace vencido incluido).
- **Exportación del consolidado en dos caminos.** Si el servidor responde que queda en segundo plano, se muestra el aviso y la exportación aparece con su estado; si está `Lista`, se descarga al momento.
- **Filtros del consolidado.** Periodo (de `GET /api/calendario/periodos`, más «Todos») y programa del catálogo existente; universidad y carrera quedan solo como agrupación porque no hay catálogo accesible para el personal en el portal.
- **Bitácora de solo lectura.** La pantalla no ofrece editar ni borrar; el detalle muestra `datos` como JSON formateado.
- **La autorización fina es del servidor.** Las guardias de ruta filtran por rol; un 403 se muestra como «No tiene permiso».
