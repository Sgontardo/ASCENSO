## Context

Reportería expone `api/reporteria/mis-becas/privacidad`, `becas/{id}/consentimiento[/otorgamiento|/retiro]` (política `Becario`) y `api/reporteria/reportes-de-impacto` con sus rutas de PDF, envío y programaciones (política `Personal` más el permiso `GenerarReporteDeImpacto` del Área 7). El portal ya tiene el patrón puerto + adaptador HTTP/simulado en Programas e Identidad.

## Goals / Non-Goals

**Goals:** que el becario decida su consentimiento con la información previa que exige HU-67 y que la Dirección haga el flujo completo de HU-68 sin salir del portal.

**Non-Goals:** cambiar reglas del backend; consolidado, bitácora y exportación (siguiente change).

## Decisions

- **Un módulo `features/reporteria` con un solo puerto.** `FuenteDeReporteria` agrupa consentimiento e impacto; los siguientes changes del Área 6 (consolidado, bitácora, exportación, panel) lo extienden. Alternativa descartada: un puerto por HU, que multiplica proveedores sin ganar aislamiento.
- **Datos que se pueden autorizar vienen del servidor.** La pantalla pinta `datosQueSePuedenCompartir` y `datosQueNuncaSeComparten` tal como los devuelve la API; los prohibidos se muestran solo como texto informativo, nunca como casilla, así que no hay forma de autorizarlos desde la interfaz (CA-67.4).
- **El testimonio va ligado a su casilla.** El campo de texto aparece solo si se marca «Testimonio» y es obligatorio en ese caso (igual que `Validacion.TestimonioInconsistente`).
- **Vista previa = la respuesta de generar.** El POST devuelve el reporte con `fechaDeCorte` y su contenido; la pantalla lo muestra sin otra llamada. Los reportes previos se abren con `GET {id}`.
- **Descarga del PDF con `fetch` y `Blob`.** La ruta exige el JWT, así que no se usa un enlace directo.
- **Periodos y donantes de solo lectura.** Periodos de `GET /api/calendario/periodos` (anónimo) y donantes de la fuente de Programas existente, sin modificarla.

## Risks / Trade-offs

- [El permiso `GenerarReporteDeImpacto` se decide en el servidor] → la ruta se guarda por rol Dirección y un 403 se muestra como «No tiene permiso».
- [Sin `NEXT_PUBLIC_REPORTERIA_API_URL` en el build] → se usa `http://localhost:5008`, que coincide con `docker-compose.yml`.
