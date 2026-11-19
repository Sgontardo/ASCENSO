# 01 · Alcance y subdominios

Proyecto **ASCENSO — Plataforma de Becas y Ayudas Estudiantiles** (Fundación Ascenso, UCAB, Desarrollo de Software).
Esta carpeta cubre **solo** el Área 6 del PRD. Las Áreas 1 a 5 y 7 aparecen únicamente como contextos vecinos (quién nos manda eventos, a quién le pedimos datos).

## 1. Qué cubre

| RF | Prioridad PRD | HU | Tema | Dónde se resuelve |
|---|---|---|---|---|
| RF-29 | Debería | HU-62 | Notificaciones automáticas de hitos | `Notificacion` ([06](06-agregado-notificacion.md)) |
| RF-30 | Debería | HU-63 | Recordatorios antes de un vencimiento | `Plazo`, `PoliticaDeComunicacion` ([07](07-agregado-plazo-y-politica-de-comunicacion.md)) |
| RF-31 | Podría | HU-64 | Comunicación al comité evaluador | `Notificacion` (aviso agrupado) y `Plazo` (`RevisionDelComite`) |
| RF-32 | Debería | HU-65, HU-66 | Mensajería (consultas) hacia la Fundación | `Consulta` ([08](08-agregado-consulta.md)) |
| RF-33 | Debe | HU-67, HU-68 | Consentimiento y reporte de impacto para donantes | `ConsentimientoDePresentacion` ([09](09-agregado-consentimiento-de-presentacion.md)), `ReporteDeImpacto` ([10](10-agregado-reporte-de-impacto.md)) |
| RF-34 | Debe | HU-69 | Reporte consolidado institucional | `ProyeccionInstitucional`, `ExportacionDeReporte` ([10](10-agregado-reporte-de-impacto.md)) |
| RF-35 | Debe | HU-70, HU-71 | Bitácora de auditoría (registro y consulta) | `RegistroDeBitacora` ([11](11-agregado-registro-de-bitacora.md)) |
| RF-36 | Podría | HU-72 | Exportación para auditorías externas | `ExportacionParaAuditoria` ([12](12-agregado-exportacion-para-auditoria.md)) |

Total: **8 RF**, **11 HU** (HU-62 a HU-72).

## 2. Fuera de alcance

- Las decisiones de negocio de las Áreas 1–5 (postular, evaluar, otorgar, desembolsar, renovar). Aquí solo se **reciben sus eventos**, se **avisa** a las personas y se **registra** en la bitácora.
- Identidad, cuentas, verificación en dos pasos, tipos de usuario, autorización, conflictos de interés y calendario académico: son del **Área 7** ([`docs/ddd/area-7/`](../area-7/README.md)). Aquí se consumen por puertos (`IServicioDeAutorizacion`, periodos).
- Panel de indicadores para Dirección (RF-40, HU-80): es del **Área 7**. Su modelo de lectura se implementa con las proyecciones de Reportería (ver D-A6-01 en [20](20-decisiones-y-supuestos.md)).
- Las alertas **después** de vencer un plazo pertenecen a la HU de origen (HU-36, HU-46, HU-53); aquí solo hay recordatorios **antes** del vencimiento.
- Portal de donantes, app móvil nativa y pagos en línea (fuera de alcance del PRD).

## 3. Subdominios

La pregunta guía de la clase: *si esta pieza fuera igual a la de la competencia, ¿la Fundación perdería algo?*

| Subdominio | Tipo | Por qué | Qué hacer |
|---|---|---|---|
| Ciclo de becas (postulación, evaluación, otorgamiento, desembolso, renovación) — Áreas 1–5 | **Core** | Es lo que diferencia a la Fundación | Mejor equipo y mejor modelo (no es de esta área) |
| **Reportería de impacto y transparencia** (RF-33, RF-34) | **Soporte (estratégico)** | El PRD lo pone como objetivo ("reporte para un donante en minutos, no en días"); el donante financia por lo que ve. No es core porque no decide quién recibe una beca | Modelo propio, simple, con modelos de lectura |
| **Auditoría y cumplimiento** (RF-35, RF-36) | **Soporte** | Trazabilidad completa es objetivo del PRD y obligación de una ONG; las reglas (inmutable, todo o nada) son del negocio | Modelo propio pequeño, muy estricto |
| **Comunicaciones** — consultas (RF-32) | **Soporte** | Seguimiento de casos ligado al expediente; reglas propias de estados | Modelo propio simple |
| **Comunicaciones** — envío de notificaciones y recordatorios (RF-29, RF-30, RF-31) | **Genérico** (envío) + **Soporte** (catálogo y plazos) | Enviar correos lo resuelve cualquiera; qué se avisa, a quién y cuándo sí es del negocio | Proveedor de correo detrás de un adaptador; catálogo y plazos en modelo propio |

## 4. Actores que intervienen en el Área 6

| Actor | Qué hace aquí |
|---|---|
| Postulante | Recibe notificaciones y recordatorios, abre consultas |
| Becario/a | Igual que el Postulante, más el consentimiento de presentación al donante |
| Coordinador de programa | Responde consultas, configura la antelación de recordatorios de su programa, consulta la bitácora de sus programas |
| Miembro del comité evaluador (interno o externo) | Recibe avisos de asignación y recordatorios de revisión |
| Administrador financiero | Exporta para auditoría externa; responde consultas derivadas sobre pagos |
| Dirección de la Fundación | Reporte de impacto, consolidado institucional, bitácora, exportación para auditoría |
| Donante / patrocinador | **No entra a la plataforma**; recibe el reporte de impacto por correo |
| Sistema | Procesos programados: envíos, recordatorios, verificación de integridad de la bitácora, reportes programados |

## 5. Dependencias de otras áreas

| Área | Qué se necesita |
|---|---|
| Áreas 1–5 | Eventos de integración con `eventoId`, `programaId`, `personaId` y fechas límite (catálogo en [15](15-eventos-de-dominio.md)); llamar `IBitacora.Registrar` en la misma transacción de cada decisión. |
| Área 3 | Responsable(s) de cada programa, donantes, aportes y correo del contacto del donante (Cliente/Proveedor). |
| Área 7 | `ServicioDeAutorizacion` (propiedad del expediente, alcance, conflictos, responsable alterno), periodos académicos y eventos de acceso (`UsuarioDesactivado`, `CuentaBloqueada`…). |
