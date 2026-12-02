## Context

El agregado concentra las reglas de cupo. El proyector necesita recibir las notificaciones de MediatR dentro de la transacción para actualizar cifras y alcance (DDD Área 3, documentos 06, 16, 17 y 18).

## Decisions

- Reusar `ProgramaDeBeca.Modificar` para aceptar un aumento cuando el programa esté Vigente y los demás datos coincidan. Emitir `ProgramaDeBecaModificado` con el cupo anterior y el nuevo para bitácora.
- Publicar los eventos de alta, modificación y reasignación por el mecanismo existente. Los manejadores escriben bitácora, outbox y vista de presupuesto dentro de la unidad de trabajo.
- Aplicar una migración de datos que rellene filas faltantes y corrija filas existentes a partir del estado transaccional.

## Risks / Trade-offs

- La migración reconstruye un modelo derivado. Los datos transaccionales son la fuente de sus cifras.
- La entrega externa de avisos se verifica en el cambio de integración con Comunicaciones.
