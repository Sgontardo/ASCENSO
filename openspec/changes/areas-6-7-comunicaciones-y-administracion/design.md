# Design: Áreas 6 y 7

## Context

Ver `proposal.md` (Why). El modelo de dominio completo está en `docs/ddd/areas-6-7/` (lenguaje ubicuo, bounded contexts, agregados, invariantes y eventos); este documento resume las decisiones técnicas que lo implementan.

Restricciones que condicionan el diseño:

- **Del cliente:** archivos en la cuenta existente de Firebase; verificación en dos pasos para coordinadores, finanzas, dirección y comité; OTP para operaciones sensibles (Área 4).
- **Del PRD (RNF):** trazabilidad sin edición retroactiva, tiempo real (mensajería y panel), procesamiento en segundo plano, consultas pesadas sin afectar lo transaccional, consistencia bajo concurrencia, crecimiento de 12 a más de 25 programas.
- **Del curso:** DDD (Clase 08) y arquitectura hexagonal / Clean con regla de dependencia (Clase 09); ejemplos en C#/.NET.
- **Del equipo:** React, PostgreSQL, Keycloak, Hangfire, WebSocket, CQRS para lectura (notas de diseño de HU-62, HU-69, HU-70, HU-73, HU-78, HU-80).

## Goals / Non-Goals

**Goals:**

- Cinco bounded contexts (Comunicaciones, Reportería e Indicadores, Auditoría y Cumplimiento, Identidad y Acceso, Calendario Académico) como módulos independientes con arquitectura hexagonal.
- Un contrato pequeño y estable para que las Áreas 1–5 registren en la bitácora y pidan autorización.
- Reglas del negocio probables sin base de datos, sin correo y sin proveedor de identidad.

**Non-Goals:**

- Microservicios o un bus de mensajes externo en la primera versión.
- Implementar el OTP de operaciones sensibles (es del Área 4; aquí solo se propone dónde ubicarlo).
- Portal de donantes o app móvil (fuera de alcance del PRD).

## Decisions

### 1. Monolito modular con un módulo por bounded context

Cada contexto es un conjunto de proyectos `Dominio`, `Aplicacion`, `Infraestructura` y `Api`; el host compone todo. Una base PostgreSQL con un esquema por contexto; ningún módulo lee tablas de otro.
**Alternativas:** microservicios (operación y consistencia mucho más costosas para un equipo de 5 y la escala de la Fundación); monolito en capas sin módulos (el dominio terminaría dependiendo de la infraestructura, el problema que muestra la Clase 09).

### 2. Bitácora como núcleo compartido escrito en la misma transacción

`IBitacora.Registrar(...)` se llama dentro de la unidad de trabajo del caso de uso que decide (puede aplicarse como decorador/aspecto sobre los casos de uso marcados como decisiones). La tabla solo permite `INSERT`/`SELECT` al usuario de la aplicación y un disparador rechaza `UPDATE`/`DELETE`. Cada registro guarda `SHA-256(registro canónico + hash anterior)`; la secuencia y el hash anterior se obtienen con un candado de base de datos durante la inserción. Un trabajo diario verifica la cadena.
**Alternativas:** bitácora alimentada por eventos asíncronos (no cumple "la decisión no se confirma si el registro falla"); cadena por entidad (más concurrencia, pero innecesaria a esta escala y más difícil de verificar).

### 3. Eventos de integración con outbox

Cada módulo escribe sus eventos de integración en su tabla outbox en la misma transacción; un trabajo de Hangfire los despacha a los manejadores de otros módulos. Entrega al menos una vez; los consumidores deduplican por `eventoId`.
**Alternativas:** publicar directo tras guardar (se pierden eventos si el proceso cae entre ambos pasos); RabbitMQ/Kafka (se puede agregar después cambiando solo el adaptador de despacho).

### 4. Notificaciones y recordatorios en segundo plano

`NotificarHito` crea las notificaciones y encola su envío; los envíos masivos se procesan por lotes con concurrencia limitada para no afectar a otros usuarios. Los recordatorios los calcula un trabajo diario sobre el agregado `Plazo`, que se abre y cumple por eventos (no consulta las bases de otras áreas). La política por programa (antelaciones, canales, tiempo sin respuesta) es de Comunicaciones.
**Alternativas:** enviar el correo dentro de la transacción de origen (una falla de correo revertiría la decisión, contra RD-20); consultar cada día las bases de otras áreas (acoplamiento).

### 5. Tiempo real por WebSocket

Un hub (SignalR) con grupos por usuario (centro de notificaciones), por consulta (mensajes) y por permiso de panel (indicadores). El servidor solo empuja cambios; si la conexión cae, el cliente muestra la hora de la última actualización y recarga el estado al reconectar.
**Alternativas:** sondeo periódico (más carga y no es "al instante").

### 6. Reportería sobre modelos de lectura (CQRS)

Proyecciones en el esquema `reporteria_lectura`, alimentadas por eventos, con su fecha de actualización. El consolidado, el panel y el reporte de impacto leen solo de ahí; las exportaciones pesadas van a segundo plano. Las proyecciones nunca se usan para decidir operaciones (lección de la revisión de HU-22).
**Alternativas:** consultas directas sobre las tablas transaccionales (compiten con postulaciones y desembolsos en los picos).

### 7. Identidad delegada a Keycloak detrás de una capa anticorrupción

Keycloak maneja contraseñas, verificación de correo, bloqueo por fuerza bruta, TOTP obligatorio para los grupos internos y sesiones. El puerto `IProveedorDeIdentidad` traduce sus usuarios y eventos a nuestro modelo (`Usuario`, `CuentaBloqueada`, `SesionIniciadaConDosPasos`). El token solo lleva identidad, clase y la marca de segundo factor (`acr`/`amr`).
**Alternativas:** autenticación propia (subdominio genérico: no aporta y aumenta el riesgo).

### 8. Autorización propia y fresca en cada operación

`ServicioDeAutorizacion.Autorizar(contexto, permiso, recurso)` es llamado por cada caso de uso de cada módulo. Tipo, permisos, alcance, responsables alternos y conflictos se leen del modelo con una caché de pocos segundos invalidada por eventos (`PermisosDeUsuarioCambiados`, `PermisosDeTipoCambiados`, `UsuarioDesactivado`, `ConflictoDeInteresDeclarado`), de modo que los cambios aplican "desde la siguiente operación". Toda denegación responde igual, exista o no el recurso.
**Alternativas:** roles y permisos dentro del JWT (un cambio tarda hasta que expira el token); autorización solo en la interfaz (contra RD-23).

### 9. Calendario como agregado único con concurrencia optimista

`CalendarioAcademico` contiene los periodos para proteger "un solo Actual" y "sin solapamiento". El cambio automático de periodo es un trabajo diario de Hangfire. `PeriodoActualCambiado` se publica y los consumidores tienen prohibido cerrar trabajo en curso por ese evento.

### 10. Archivos en Firebase detrás de un puerto

`IAlmacenDeArchivos` (guardar, obtener, enlace temporal) se usa para adjuntos de consultas, PDF de impacto y ZIP de auditoría. El dominio solo conoce `ReferenciaDeArchivo`.

## Risks / Trade-offs

- [El candado de la cadena de la bitácora serializa los registros] → a la escala de la Fundación el costo es de milisegundos por decisión; si crece, se cambia a cadenas por partición sin cambiar el contrato `IBitacora`.
- [Las proyecciones tienen retraso de segundos] → se muestra la fecha de actualización; nunca se decide con ellas.
- [Eventos que otras áreas aún no publican (`PostulacionIniciada`, `PeriodoDeReporteAbierto`, `VentanaDeRenovacionAbierta`)] → acordarlos con sus dueños; mientras tanto, esos tres recordatorios quedan desactivados o se derivan como indica `docs/ddd/areas-6-7/09` §4.
- [Picos de miles de notificaciones al cerrar un ciclo] → lotes con concurrencia limitada y cola separada de los trabajos críticos.
- [Pérdida del dispositivo del segundo factor de la única Dirección] → procedimiento de recuperación administrativo en Keycloak documentado fuera de la plataforma; se recomienda mantener al menos dos usuarios de Dirección.
- [La incompatibilidad "registrar + confirmar desembolsos" de HU-76 choca con el tipo financiero base] → no se incluye en el catálogo inicial (decisión D67-6, a validar).

## Migration Plan

1. Crear esquemas y la tabla de bitácora con sus permisos y disparador antes que cualquier módulo que decida.
2. Desplegar Identidad y Acceso y Calendario (los demás módulos dependen de ellos); sembrar tipos base, permisos e incompatibilidades, el primer usuario de Dirección y el periodo actual.
3. Desplegar Auditoría (núcleo compartido) y conectar las Áreas 1–5.
4. Desplegar Comunicaciones y Reportería; reconstruir las proyecciones reproduciendo los eventos guardados.
5. Reversión: los módulos de las Áreas 6 y 7 pueden apagarse sin perder datos de decisión (la bitácora y los agregados quedan en la base); las proyecciones se reconstruyen.

## Open Questions

- Proveedor de correo y dominio remitente.
- Si SMS se activa en la primera versión.
- Calendario de feriados para contar días hábiles.
- Tiempo de retención visible de notificaciones leídas (propuesta: 12 meses).
