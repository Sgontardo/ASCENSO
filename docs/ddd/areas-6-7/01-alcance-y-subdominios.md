# 01 · Alcance y subdominios (Áreas 6 y 7)

Proyecto **ASCENSO — Plataforma de Becas y Ayudas Estudiantiles** (Fundación Ascenso, UCAB, Desarrollo de Software).
Este paquete cubre **solo** las Áreas 6 y 7 del PRD. Las Áreas 1 a 5 aparecen únicamente como contextos vecinos (quién nos manda eventos, a quién le pedimos datos).

## 1. Qué cubre

| Área | RF | Prioridad PRD | HU del equipo | Tema |
|---|---|---|---|---|
| 6 | RF-29 | Debería | HU-62 | Notificaciones automáticas de hitos |
| 6 | RF-30 | Debería | HU-63 | Recordatorios antes de un vencimiento |
| 6 | RF-31 | Podría | HU-64 | Comunicación al comité evaluador |
| 6 | RF-32 | Debería | HU-65, HU-66 | Mensajería (consultas) hacia la Fundación |
| 6 | RF-33 | Debe | HU-67, HU-68 | Consentimiento y reporte de impacto para donantes |
| 6 | RF-34 | Debe | HU-69 | Reporte consolidado institucional |
| 6 | RF-35 | Debe | HU-70, HU-71 | Bitácora de auditoría (registro y consulta) |
| 6 | RF-36 | Podría | HU-72 | Exportación para auditorías externas |
| 7 | RF-37 + restricción 2FA | Debe | HU-73, HU-74, HU-75, HU-76, HU-77 | Cuentas, 2FA, usuarios internos, tipos de usuario, control de acceso |
| 7 | RF-38 | Debe | HU-78 | Calendario académico |
| 7 | RF-39 | Debería | HU-79 | Conflictos de interés (Coordinador / Dirección) |
| 7 | RF-40 | Podría | HU-80 | Panel de indicadores para Dirección |

Total: **12 RF**, **19 HU** (HU-62 a HU-80).

## 2. Fuera de alcance de este paquete

- Las decisiones de negocio de las Áreas 1–5 (postular, evaluar, otorgar, desembolsar, renovar). Aquí solo se **reciben sus eventos** y se **registran en la bitácora**.
- El código de un solo uso (OTP) para desembolsar, revocar y cambiar datos de pago es del Área 4 (HU-41, HU-43, HU-48). En `13-decisiones-y-pendientes.md` se propone que el Área 7 lo ofrezca como servicio, pero no se especifica aquí.
- Declaración de conflicto del **evaluador** (HU-17, Área 2). El Área 7 cubre la del Coordinador y la Dirección (HU-79) y ofrece el registro único de conflictos que la HU-17 reutiliza.
- Portal de donantes, app móvil nativa y pagos en línea (fuera de alcance del PRD).

## 3. Subdominios

La pregunta guía de la clase: *si esta pieza fuera igual a la de la competencia, ¿la Fundación perdería algo?*

| Subdominio | Tipo | Por qué | Qué hacer |
|---|---|---|---|
| Ciclo de becas (postulación, evaluación, otorgamiento, desembolso, renovación) — Áreas 1–5 | **Core** | Es lo que diferencia a la Fundación | Mejor equipo y mejor modelo (no es nuestro) |
| **Reportería de impacto y transparencia** (RF-33, RF-34, RF-40) | **Soporte (estratégico)** | El PRD lo pone como objetivo ("reporte para un donante en minutos, no en días"); el donante financia por lo que ve. No es core porque no decide quién recibe una beca | Modelo propio, simple, con modelos de lectura |
| **Auditoría y cumplimiento** (RF-35, RF-36) | **Soporte** | Trazabilidad completa es objetivo del PRD y obligación de una ONG; las reglas (inmutable, todo o nada) son del negocio | Modelo propio pequeño, muy estricto |
| **Comunicaciones** — consultas (RF-32) | **Soporte** | Seguimiento de casos ligado al expediente; reglas propias de estados | Modelo propio simple |
| **Comunicaciones** — envío de notificaciones y recordatorios (RF-29, RF-30, RF-31) | **Genérico** (envío) + **Soporte** (catálogo y plazos) | Enviar correos lo resuelve cualquiera; qué se avisa, a quién y cuándo sí es del negocio | Proveedor de correo detrás de un adaptador; catálogo y plazos en modelo propio |
| **Identidad y autenticación** (cuentas, contraseña, 2FA) | **Genérico** | Igual en cualquier sistema | Usar un proveedor de identidad (Keycloak) detrás de una capa anticorrupción |
| **Autorización por tipo de usuario, alcance y conflicto** (RF-37, RF-39) | **Soporte** | Las reglas (alcance por programa, permisos incompatibles, conflicto entre personas, datos socioeconómicos) son de la Fundación | Modelo propio |
| **Calendario académico** (RF-38) | **Soporte** | Todos los contextos dependen de él; reglas propias (un solo Actual, no interrumpir lo en curso) | Modelo propio pequeño |

## 4. Actores que intervienen en las Áreas 6 y 7

| Actor | Qué hace aquí |
|---|---|
| Postulante | Crea su cuenta, recibe notificaciones y recordatorios, abre consultas |
| Becario/a | Igual que el Postulante, más consentimiento de presentación al donante |
| Coordinador de programa | Responde consultas, configura antelación de recordatorios de su programa, consulta la bitácora de sus programas, declara conflictos |
| Miembro del comité evaluador (interno o externo) | Recibe avisos de asignación y recordatorios de revisión; inicia sesión con 2FA |
| Administrador financiero | Exporta para auditoría externa; recibe consultas derivadas sobre pagos |
| Dirección de la Fundación | Reporte de impacto, consolidado institucional, panel, bitácora, usuarios, tipos de usuario, calendario |
| Donante / patrocinador | **No entra a la plataforma**; recibe el reporte de impacto por correo |
| Sistema | Procesos programados: envíos, recordatorios, verificación de integridad, cambio de periodo |
