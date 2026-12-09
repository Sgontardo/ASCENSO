# 03 · Contexto acotado y mapa de contextos

**Gestión de la Beca** es el contexto acotado que emite ofertas, gestiona compromisos y mantiene el estado legal de cada beca. Sus agregados principales son Oferta de Beca, Compromiso del Becario, Beca y Seguimiento Académico. Becario conserva la identidad del beneficiario e Historial proyecta sus antecedentes y beneficios.

| Contexto | Responsabilidad | Relación con Gestión de la Beca |
|---|---|---|
| Programas · Área 3 | Configuración, fondos, convenios, costos, presupuesto y cupo | Gestión de la Beca consulta condiciones y llama por HTTP a reserva y liberación. Programas recibe los eventos de rechazo, expiración, revocación y conclusión para aplicar sus políticas presupuestarias. La vinculación de la reserva a la beca se debe acordar. |
| Evaluación · Área 2 | Selección y lista de espera | Publica `RankingEmitido`. Recibe `OfertaEmitida`, `OfertaRechazada`, `OfertaExpirada` y `BecaRevocada` para actualizar o avanzar la lista según su vigencia. |
| Postulaciones · Área 1 | Postulación y estado del proceso | Aporta los datos de la postulación seleccionada, recibe los resultados de ofertas y consulta los beneficios vigentes para HU-02. |
| Desembolsos · Área 4 | Calendarios y ejecución de pagos | Consume el ciclo de vida versionado y consulta estado para pagos y detalle de beca. Gestión de la Beca consulta desembolsos programados para HU-58 y HU-60. |
| Comunicaciones · Área 6A | Envío y entrega de avisos | Consume los hechos de negocio para notificar a los destinatarios correspondientes. |
| Reportería · Área 6B | Proyecciones y auditoría consolidada | Consume eventos y registros auditables. Aporta hitos externos a HU-61 cuando esté disponible el contrato de consulta. |
| Identidad · Área 7 | Roles, permisos, conflictos y calendario | Aporta los contratos de rol Becario, autorización, conflicto, OTP y periodo académico. Queda por confirmar el emisor de ventanas. |
| Universidad aliada | Fuente externa de información académica | Un adaptador por universidad traduce la respuesta a `EstatusAcademicoNormalizado`. La escala se normaliza en el modelo de promedio. |

Las llamadas y eventos usan contratos explícitos con autenticación de servicio. Los conceptos de dinero, periodo y OTP deben tener representaciones compatibles al cruzar la frontera. La arquitectura hexagonal evita una referencia directa entre ensamblados de dominio de servicios distintos.

Consultar [contratos de aplicación](09-servicios-fabricas-y-repositorios.md), [eventos](10-eventos-de-dominio.md) y [decisiones de integración](15-decisiones-y-supuestos.md).
