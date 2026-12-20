# Proposal — Cierre de integraciones y contratos de las Áreas 6 y 7

## Why

Las historias HU-62 a HU-80 están implementadas y archivadas en los tres microservicios de las Áreas 6 y 7 (`Ascenso.Comunicaciones`, `Ascenso.Reporteria` y `Ascenso.Administracion`, decisión del equipo del 2026-12-06). Al revisar cada escenario contra el código quedaron brechas que dependen de otras áreas o que se postergaron, y que impiden cumplir algunos escenarios de punta a punta:

1. **Eventos que el Área 5 todavía no publica (HU-63, HU-68):** recordatorios del reporte académico y de la ventana de renovación (CA-63.4, CA-63.5, "Renovación ya solicitada") y promedio académico para el reporte de impacto (`RendimientoAcademicoRegistrado`).
2. **Desactivación de usuarios (HU-64, HU-75):** Comunicaciones no anula los plazos del comité con `UsuarioDesactivado` ("Evaluador desactivado") y Evaluación no anula las evaluaciones en borrador (CA-75.5).
3. **Contactos reales de los destinatarios (HU-62, HU-64 a HU-66):** Comunicaciones usa un directorio simulado en desarrollo en lugar de `/internos/usuarios/{id}/contacto` de Administración y de los contactos de las Áreas 1 y 3.
4. **Segundo factor y permisos en las demás áreas (HU-74, HU-77):** CA-74.1, CA-74.4, CA-77.3, CA-77.7 y CA-77.8 solo se cumplen en los tres servicios de las Áreas 6 y 7; Postulaciones, Evaluación, Programas, Desembolsos y Gestión de Becas autorizan por rol y no exigen el segundo factor.
5. **Bitácora consolidada incompleta (HU-70):** Programas, Desembolsos y Gestión de Becas no publican `RegistroDeBitacora`.
6. **Almacenamiento de archivos (HU-65, HU-68, HU-72, RN-13):** adjuntos de consultas, PDF de reportes de impacto y paquetes de auditoría se guardan en la base de cada servicio; los documentos de soporte del paquete de auditoría no tienen contrato con las Áreas 2, 3 y 4 y quedan siempre como faltantes.
7. **Pendientes propios:** envío por SMS (HU-62 FA-3), feriados en los días hábiles (HU-66), búsqueda del postulante para declarar un conflicto (HU-79, con el Área 1), consulta de uso de un periodo (HU-78 CA-78.6, con las Áreas 1, 3 y 5), identificador de lote en `EvaluadorAsignado` (HU-64, ya agregado por el Área 2) y pruebas de carga (CA-62.2, CA-69.3, CA-80.5).

### Trazabilidad RF / RNF

- **RF-29 a RF-32 (HU-62 a HU-66):** recordatorios del Área 5, desactivación de evaluadores, contactos reales, SMS, feriados y lote de asignación.
- **RF-33 a RF-36 (HU-67 a HU-72):** promedio académico, bitácora de todas las áreas, almacenamiento de archivos y documentos de soporte.
- **RF-37 a RF-40 (HU-73 a HU-80):** segundo factor y permisos en todos los servicios, desactivación en Evaluación, uso de periodos, búsqueda del postulante y carga del panel.
- **RNF:** rendimiento (pruebas de carga), seguridad (RN-12) e interoperabilidad entre microservicios.

## What Changes

- Comunicaciones consume `UsuarioDesactivado` y anula todos los plazos `RevisionDelComite` pendientes del usuario (en cualquier programa o ciclo); toma los contactos de Administración y de las Áreas 1 y 3.
- Comunicaciones abre, cumple y anula los plazos del reporte académico y de la renovación con los eventos del Área 5, y anula los plazos del becario cuando se revoca la beca.
- Comunicaciones agrupa los avisos al comité por `loteId` y deja la ventana de 1 minuto solo para eventos históricos sin lote.
- Comunicaciones envía por SMS cuando el programa lo tiene activado; los días hábiles descuentan feriados.
- Todos los servicios publican `RegistroDeBitacora`; los que tienen operaciones del personal exigen el segundo factor y consultan el servicio de autorización de Administración.
- Adjuntos, PDF y paquetes pasan al almacenamiento de archivos de la Fundación; el paquete de auditoría obtiene los documentos de soporte de las Áreas 2, 3 y 4.
- Pruebas de carga de CA-62.2, CA-69.3 y CA-80.5.

## Capabilities

### New Capabilities
- *(Ninguna.)*

### Modified Capabilities
- `notificaciones`: contactos reales de los destinatarios y aviso agrupado por lote.
- `recordatorios`: anulación de plazos del comité al desactivar un usuario.
- `bitacora-de-auditoria`: publicación de la bitácora por todos los servicios.
- `control-de-acceso`: segundo factor y permisos aplicados en todos los servicios.

## Impact

- **Microservicios afectados:** `Ascenso.Comunicaciones`, `Ascenso.Reporteria` y `Ascenso.Administracion` (Áreas 6 y 7); requiere cambios acordados en Postulaciones (Área 1), Evaluación (Área 2), Programas (Área 3), Desembolsos (Área 4) y Gestión de Becas (Área 5).
- **Documentación de referencia:** `docs/ddd/area-6/` y `docs/ddd/area-7/` (D-A6-02, D-A6-10, D-A7-09) y la sección "Pendiente" del README de cada servicio.
