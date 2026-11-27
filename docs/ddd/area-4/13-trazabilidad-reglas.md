# 13 · Trazabilidad de reglas

## Reglas de negocio → dónde se protegen

| Regla | Dónde se protege |
|---|---|
| RN-03 Toda decisión queda en la bitácora | `ContextoDeDecision` en todo comando; cada evento se registra en `IBitacoraDeAuditoria` |
| RN-04 Ningún desembolso supera el presupuesto aprobado | El Área 3 (presupuesto) + INV-CAL-01 e INV-CAL-04 (el monto pagado ≤ programado ≤ aprobado, ya reservado en la oferta) |
| RN-11 OTP para desembolsar y modificar datos de pago | INV-CAL-04 e INV-PAG-04, mediante `ComprobanteOtp` |
| RN-12 Verificación en dos pasos | Autorización en `Application`/API (no es regla del dominio) |
| RN-17 Sin compromiso aprobado no hay desembolsos | INV-CAL-03 |
| RN-18 Lo desembolsado no supera lo aprobado en la oferta | INV-CAL-01, INV-CAL-04 |
| RN-19 / RN-26 Estados de la beca | Área 5 (`Beca`); aquí su efecto: INV-CAL-10, 11, 12 y las alertas de `RevisionDeSuspension` (HU-46) |
| RD-13 Pago solo si la beca está `Activa` en ese instante | INV-CAL-04 + consulta previa del estado de la beca y conciliación de pagos posteriores ([12](12-consistencia-y-concurrencia.md)) |
| RD-14 `Fallido`/`Devuelto` no vuelven a `Programado` | INV-CAL-08 |

## Invariante → criterios de aceptación que la prueban

Cada CA tiene una prueba nombrada con su número (por ejemplo `CA_43_3_Revocacion_concurrente_no_confirma_pago`).

| Invariante | CA |
|---|---|
| INV-PAG-01 | CA-40.3 |
| INV-PAG-02 | CA-40.1, CA-40.2 |
| INV-PAG-03 | Sin CA (HU-40 FA-2): prueba propia |
| INV-PAG-04 | CA-41.1, CA-41.2, CA-41.5 |
| INV-PAG-05 | CA-41.1 |
| INV-PAG-06 | CA-40.4 (prueba de la consulta) |
| INV-CAL-01 | CA-42.3, CA-42.6 |
| INV-CAL-02 | Sin CA (HU-42 FA-5): prueba propia |
| INV-CAL-03 | CA-42.4, CA-42.5 |
| INV-CAL-04 | CA-43.1, CA-43.2 |
| INV-CAL-05 | CA-43.6 |
| INV-CAL-06 | CA-43.5 (prueba de integración con concurrencia) |
| INV-CAL-07 | CA-44.1, CA-44.2 |
| INV-CAL-08 | CA-44.3, CA-44.4 |
| INV-CAL-09 | CA-44.5 |
| INV-CAL-10 | CA-45.1, CA-45.2 (lado financiero) |
| INV-CAL-11 | CA-47.1, CA-47.4 (lado financiero) |
| INV-CAL-12 | CA-48.1, CA-48.7 (lado financiero) |
| INV-CAL-13 | CA-44.6, CA-50.3 |

## CA que no son de una invariante del dominio

| CA | Se prueba en |
|---|---|
| CA-41.3 (código vencido), CA-41.4 (un código, una operación), CA-43.4 (código vencido o agotado) | Servicio de OTP (`IdentityContext`); aquí solo se prueba que el agregado exige el comprobante |
| CA-41.6 (pagos posteriores contra datos nuevos) | Prueba del handler de `ConfirmarDesembolso` |
| CA-42.1, CA-42.2 (calendario mensual y pago directo) | `PlanificadorDeCalendario` |
| CA-43.7 (bitácora inmutable) | Infraestructura (`IBitacoraDeAuditoria`, solo inserción) |
| CA-43.3, CA-45.6, CA-48.5 (concurrencia con revocación o suspensión) | Prueba del handler (estado no habilitado o no verificable) y prueba de integración de la conciliación (`PagoPosteriorAlCambioDeEstado`). Ya no son una garantía absoluta (ver [12](12-consistencia-y-concurrencia.md)) |
| CA-46.1 a CA-46.5 (alerta de revisión de suspensión) | `RevisionDeSuspension` (política de avisos: CA-46.1, CA-46.2, CA-46.4), proceso diario de HU-46 y consumidores de eventos (CA-46.3, CA-46.5) |
| CA-49.1 a CA-49.4 (consulta del becario) | Pruebas de la consulta y del control de acceso |
| CA-50.1, CA-50.2, CA-50.4, CA-50.5 (reporte) | Pruebas del reporte (cálculo, exportación, segundo plano) |