# Proposal: HU-72 Exportar información para auditorías externas

## Why

Como organización sin fines de lucro, la Fundación debe atender a entes reguladores y auditorías externas que piden la información de uso de fondos de un programa y periodo con sus documentos de soporte. Hoy eso se arma a mano juntando datos financieros y archivos de Firebase. RF-36 pide generarlo en un solo paquete, en segundo plano y con constancia en la bitácora.

## What Changes

- El Administrador financiero (o la Dirección) entra a **Auditoría › Exportar para auditoría externa** y elige programa (uno o todos) y periodo académico o rango de fechas.
- El sistema muestra qué incluirá y la cantidad estimada de documentos; el usuario confirma.
- Se genera **en segundo plano** un archivo comprimido con: resumen financiero (CSV y PDF), lista de desembolsos con fecha, monto, destinatario enmascarado y referencia, aportes por donante, y desde Firebase los comprobantes de desembolso, cartas de otorgamiento, convenios con universidades y actas de ranking y casos límite del comité (CA-72.1, CA-72.2).
- El archivo se guarda en Firebase, el solicitante recibe un aviso con un enlace de descarga temporal y se registra `ExportacionParaAuditoriaGenerada` con quién, cuándo y filtros (CA-72.5).
- Sin desembolsos ni aportes, no se genera archivo y se informa "No existen registros para los filtros seleccionados" (FA-1, CA-72.3).
- Si un documento no se puede recuperar, el paquete se genera igual con una lista de faltantes y se avisa (FA-2).
- El paquete no incluye datos socioeconómicos y las cuentas aparecen con sus últimos 4 dígitos (FA-3, CA-72.4).
- El enlace vence a los 7 días (configurable) y se puede regenerar la exportación (FA-4).

## Capabilities

### New Capabilities

- `exportacion-para-auditoria`: paquete comprimido de uso de fondos y documentos de soporte por programa y periodo para auditorías externas (Área 6, BC Auditoría y Cumplimiento).

### Modified Capabilities

(ninguna)

## Impact

- **Trazabilidad:**
  - RF-36 (exportación para auditorías externas).
  - HU-72: CA-72.1 a CA-72.5 y FA-1 a FA-4.
  - Reglas RN-03 (bitácora), RN-12 (verificación en dos pasos) y RN-13 (documentos en Firebase); RNF de procesamiento en segundo plano.
  - Bitácora: `ExportacionParaAuditoriaGenerada`.
- **Microservicios:**
  - `Ascenso.Reporteria` (**modificado**; contexto Auditoría). Cambios en el dominio: agregado `ExportacionParaAuditoria` y servicio `GeneradorDePaqueteDeAuditoria`.
  - Desembolsos (Área 4) y Programas y Fondos (Área 3): puertos de consulta financiera (desembolsos, aportes, presupuesto) y de documentos de soporte.
  - Evaluación (Área 2): actas de ranking y casos límite del comité.
  - Comunicaciones (Área 6): aviso de archivo listo y de documentos faltantes.
- **Documentación de referencia:** `docs/ddd/area-6/12-agregado-exportacion-para-auditoria.md`, `14-servicios-fabricas-y-repositorios.md`, `15-eventos-de-dominio.md` y `19-arquitectura-hexagonal-y-antipatrones.md`.
