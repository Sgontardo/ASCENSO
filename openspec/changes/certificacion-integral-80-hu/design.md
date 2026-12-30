## Context

Las herramientas de demo ya usan EF Core, los agregados y repositorios del proyecto. Varias historias dependen de Keycloak, almacenamiento o tareas programadas y solo pueden certificarse al ejecutar la operación real.

## Goals / Non-Goals

- Conservar las semillas base y los datos modificados por la persona que certifica.
- Reservar identificadores estables por caso y lote. Permitir que una repetición complete registros ausentes y verificar los vínculos sin restablecer estados.
- Mantener los estados y contratos de negocio vigentes.

## Decisions

- Cada herramienta escribe únicamente los escenarios de su responsabilidad. Los vínculos entre servicios se verifican por identidad de programa, beca o expediente. El lanzador procesa los servicios en orden de dependencia. Una interrupción se recupera repitiendo el lote.
- Los casos temporizados requieren activación expresa. Las precondiciones precargadas no acreditan entrega de avisos, OTP, documentos, eventos de outbox ni registros de auditoría de una operación real.
- La ejecución manual usa los roles y JWT vigentes. Los conflictos, cambios globales de calendario y pruebas de identidad que afecten cuentas existentes requieren un entorno dedicado.
- La guía refiere los contratos existentes y registra resultado y evidencia por escenario. Las comprobaciones de integración reutilizan los adaptadores y pruebas del proyecto.
