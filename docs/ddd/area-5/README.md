# ASCENSO · Área 5 · Gestión de la Beca

[Diagramas de contexto, agregados, estados, conclusión y proveedores](diagramas.md)

`GestionDeBecas` es el microservicio objetivo de otorgamiento y ciclo de vida de las becas. Abarca desde la emisión de la oferta y la revisión del compromiso hasta el seguimiento académico, la renovación, la pausa y el cierre. Es la fuente del estado legal de `Beca`.

El alcance incorpora **HU-34 a HU-39**, los comandos sobre la beca de **HU-45 a HU-48** y **HU-51 a HU-61**. Abarca **RF-15 a RF-18**, **RF-24 a RF-28** y las transiciones de **RF-21 y RF-22**. Programas conserva la configuración, los fondos, los convenios, el presupuesto y el cupo. Desembolsos administra los pagos y reacciona al estado de la beca. Comunicaciones entrega avisos y Reportería consolida las proyecciones y la auditoría.

## Lectura por tema

| Tema | Documentos |
|---|---|
| Alcance y fronteras | [01 · Alcance](01-alcance-y-subdominios.md) · [02 · Lenguaje ubicuo](02-lenguaje-ubicuo.md) · [03 · Contexto y mapa](03-bounded-context-y-context-map.md) |
| Flujos y modelo | [04 · Event storming](04-event-storming.md) · [05 · Agregados](05-agregados-resumen.md) · [06 · Beca](06-agregado-beca.md) · [07 · Seguimiento Académico](07-agregado-seguimiento-academico.md) · [08 · Value Objects](08-value-objects.md) |
| Casos de uso e integraciones | [09 · Puertos y repositorios](09-servicios-fabricas-y-repositorios.md) · [10 · Eventos](10-eventos-de-dominio.md) · [11 · Casos de uso](11-casos-de-uso.md) |
| Consistencia y verificación | [12 · Consistencia](12-consistencia-y-concurrencia.md) · [13 · Trazabilidad](13-trazabilidad-reglas.md) · [14 · Arquitectura hexagonal](14-arquitectura-hexagonal-y-antipatrones.md) · [15 · Decisiones](15-decisiones-y-supuestos.md) |
| Otorgamiento e historial | [16 · Oferta](16-agregado-oferta-de-beca.md) · [17 · Compromiso](17-agregado-compromiso-del-becario.md) · [18 · Becario](18-entidad-becario.md) · [19 · Historial y línea de tiempo](19-historial-y-linea-de-tiempo.md) |

## Arquitectura objetivo y transición

El servicio objetivo vive bajo `src/GestionDeBecas` y usa el puerto `5005`. Esta documentación describe la topología acordada. En el código de partida, Programas todavía ejecuta los flujos que se extraen durante la transición.

Para implementar o revisar una historia, consultar sus criterios en OpenSpec y contrastarlos con la [trazabilidad](13-trazabilidad-reglas.md). Antes de cambiar consumidores o retirar el flujo de Programas, validar la vinculación y liberación de reservas, no doble beneficio, las lecturas para pagos y la continuidad de eventos y enlaces. Los contratos por confirmar están en [Decisiones](15-decisiones-y-supuestos.md).
