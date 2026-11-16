# Proposal: Áreas 6 y 7 — Comunicaciones, Reportería, Cumplimiento y Administración General

## Why

Fundación Ascenso coordina hoy 12 programas y más de 800 becarios con hojas de cálculo y correo: los reportes para donantes toman días, las decisiones no siempre quedan documentadas, los plazos dependen de que alguien se acuerde y el acceso a la información sensible no está controlado. Las Áreas 6 y 7 del PRD (RF-29 a RF-40) dan a la plataforma ASCENSO la comunicación, la transparencia, la trazabilidad y la seguridad que el resto de las áreas necesita para operar.

## What Changes

- Notificaciones automáticas de cada hito del proceso (correo + plataforma en tiempo real + canales adicionales por programa), procesadas en segundo plano y sin duplicados (RF-29, RF-31).
- Recordatorios antes de cada vencimiento con antelación configurable por programa y sin recordar tareas cumplidas (RF-30, RF-31).
- Consultas de postulantes y becarios ligadas a su expediente, con estados Abierta/Respondida/Cerrada y mensajes en tiempo real (RF-32).
- Consentimiento revocable de presentación individual al donante (RF-33).
- Reporte de impacto por donante, agregado y anonimizado, exportable en PDF y enviado por correo (RF-33).
- Reporte consolidado institucional y panel de indicadores en tiempo real sobre modelos de lectura separados (RF-34, RF-40).
- Bitácora de auditoría inmutable, encadenada y verificada a diario, escrita en la misma transacción de cada decisión; consulta por rol y exportación (RF-35).
- Paquete de exportación para auditorías externas generado en segundo plano (RF-36).
- Cuentas de postulante con verificación de correo y bloqueo, verificación en dos pasos obligatoria para el personal (restricción del cliente, RF-37).
- Gestión de usuarios internos y evaluadores externos, tipos de usuario con permisos de una lista fija y permisos incompatibles, control de acceso en el servidor (RF-37).
- Conflictos de interés irreversibles entre personas, con reasignación del responsable (RF-39).
- Calendario académico con un único periodo actual que no interrumpe el trabajo en curso (RF-38).

## Capabilities

### New Capabilities

- `notificaciones`: aviso automático de cada hito del catálogo a cada destinatario, con qué ocurrió y acción esperada, por correo, plataforma y canales del programa; avisos de asignación al comité.
- `recordatorios`: recordatorios previos al vencimiento de plazos pendientes con antelación configurable por programa, incluido el comité evaluador.
- `consultas`: consultas de postulantes y becarios sobre su expediente, su atención por el Coordinador y su seguimiento por estado.
- `consentimiento-de-presentacion`: consentimiento explícito y revocable del becario para ser presentado individualmente a su donante.
- `reporte-de-impacto`: reporte por donante y periodo con datos agregados y anonimizados, perfiles con consentimiento, PDF y envío.
- `reporte-institucional`: vista consolidada de todos los programas para la Dirección, con filtros y exportación, sin afectar la operación.
- `panel-de-indicadores`: cuatro indicadores clave para la Dirección actualizados en tiempo real desde un modelo de lectura.
- `bitacora-de-auditoria`: registro inmutable y verificable de cada decisión, y su consulta y exportación según el rol.
- `exportacion-para-auditoria`: paquete comprimido de uso de fondos para entes externos, generado en segundo plano y sin datos sensibles.
- `cuentas-y-autenticacion`: creación de cuentas de postulante, verificación de correo, bloqueo, recuperación y verificación en dos pasos del personal.
- `usuarios-internos`: alta, cambio, desactivación y reactivación del personal y evaluadores externos con tipo y alcance.
- `tipos-de-usuario`: catálogo de tipos con permisos de una lista fija, sin permisos incompatibles.
- `control-de-acceso`: autorización en el servidor por sesión, segundo factor, permiso, alcance, propiedad del dato, conflicto y campos sensibles.
- `conflictos-de-interes`: declaración irreversible de conflicto con un postulante, exclusión y reasignación del responsable.
- `calendario-academico`: secuencia de periodos sin solapamiento, con un único periodo actual y cambio sin interrumpir lo en curso.

### Modified Capabilities

<!-- Ninguna: las capacidades de las Áreas 1 a 5 no cambian sus requisitos con este change. -->

## Impact

- **Áreas 1 a 5:** deben registrar cada decisión en la bitácora en la misma transacción, pedir autorización al control de acceso en cada operación, publicar sus eventos con identificador, programa, persona y fechas límite, y no cancelar trabajo en curso al cambiar el periodo actual. Se piden tres eventos nuevos: `PostulacionIniciada` (Área 1), `PeriodoDeReporteAbierto` y `VentanaDeRenovacionAbierta` (Área 5). Ver `docs/ddd/areas-6-7/09-eventos-de-dominio-e-integracion.md` y `docs/ddd/areas-6-7/13-decisiones-y-pendientes.md`.
- **Área 2:** la declaración de conflicto del evaluador (HU-17) usa el registro único de `conflictos-de-interes`.
- **Sistemas externos:** proveedor de identidad (Keycloak), proveedor de correo, Firebase Storage (cuenta existente de la Fundación).
- **Datos:** esquemas nuevos `comunicaciones`, `reporteria`, `reporteria_lectura`, `auditoria`, `acceso`, `calendario`.
- **Trazabilidad:** RF-29 a RF-40 → HU-62 a HU-80 → requisitos de estos specs (ver `docs/ddd/areas-6-7/11-casos-de-uso-y-trazabilidad.md`).
