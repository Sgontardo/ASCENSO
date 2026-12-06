# 18 · Entidad Becario

`Becario` conserva la identidad estable de quien aceptó una oferta. La primera aceptación habilita al becario, registra `BecarioHabilitado` y coordina con Identidad la asignación del rol. Las aceptaciones siguientes reutilizan la misma identidad. Becas y compromisos la referencian por `becarioId`. El registro se conserva después de concluir o revocar sus becas.

| Invariante | Protección |
|---|---|
| INV-BCR-01 · Un becario por postulante | Búsqueda por `postulanteId`, unicidad al persistir y reutilización en el reintento |
| INV-BCR-02 · Alta por oferta aceptada | La operación exige la oferta de origen y verifica el resultado de aceptación |
| INV-BCR-03 · Identificación estable | Mantener la identificación usada por las consultas del historial |

La asignación de rol se procesa de forma idempotente. La coordinación con oferta, beca y compromiso se documenta en [D12](15-decisiones-y-supuestos.md).
