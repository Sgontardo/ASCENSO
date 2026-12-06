# 01 · Alcance y subdominios

## Qué cubre

| HU | Título | RF | Prioridad | Dónde se resuelve |
|---|---|---|---|---|
| HU-40 | Registrar los datos de pago | RF-19, RF-20 (precondición) | Debe tener | `DatosDePagoDelBecario.Registrar` |
| HU-41 | Modificar los datos de pago (OTP) | Restricción técnica del cliente | Debe tener | `DatosDePagoDelBecario.Modificar` |
| HU-42 | Programar el calendario de desembolsos | RF-19 | Debe tener | `CalendarioDeDesembolsos.Programar` |
| HU-43 | Confirmar un desembolso pagado (OTP) | RF-20 | Debe tener | `CalendarioDeDesembolsos.ConfirmarPago` |
| HU-44 | Registrar fallido/devuelto y reprogramar | RF-20 | Debe tener | `RegistrarFalla`, `RegistrarDevolucion`, `Reprogramar` |
| HU-45 | Suspender una beca (**lado financiero** + endpoint en Seguimiento) | RF-21 | Debe tener | `DetenerProgramados` en `Desembolsos` y comando directo `SuspenderBeca` (`Beca.Suspender`) sobre `Ascenso.Seguimiento` (acuerdo A2). |
| HU-46 | Alertar la fecha de revisión de una suspensión | RF-21 | Debe tener | `RevisionDeSuspension` + proceso diario en `Desembolsos`, y comando `PosponerRevisionDeSuspension` (`Beca.PosponerRevisionDeSuspension`) sobre `Ascenso.Seguimiento` (acuerdo A2). |
| HU-47 | Reactivar una beca (**lado financiero** + endpoint en Seguimiento) | RF-21 | Debe tener | `ReanudarDetenidos` en `Desembolsos` y comando directo `ReactivarBeca` (`Beca.Reactivar`) sobre `Ascenso.Seguimiento` (acuerdo A2). |
| HU-48 | Revocar una beca (**lado financiero** + endpoint en Seguimiento) | RF-22 | Debe tener | `CancelarPendientesPorFinDeBeca` en `Desembolsos` y comando directo `RevocarBeca` (`Beca.Revocar`) sobre `Ascenso.Seguimiento` (acuerdo A2). |
| HU-49 | Consultar mi calendario y desembolsos | RF-19, RF-20 | Debería tener | Consulta (modelo de lectura) |
| HU-50 | Reporte de estado financiero por programa | RF-23 | Debería tener | Consulta + `IPresupuestoProgramaPort` (solo lectura) |

## Subdominios

| Subdominio | Tipo | Justificación |
|---|---|---|
| Programación y confirmación de desembolsos | **Soporte** | Indispensable y con reglas estrictas (OTP, concurrencia, tope por becario), pero no es la ventaja competitiva de la Fundación. |
| Datos de pago del becario | **Soporte** | Custodia datos sensibles con historial y OTP. |
| Alertas de revisión de suspensión (HU-46) | **Soporte** | Seguimiento periódico y escalamiento de suspensiones vencidas a partir de eventos de la beca. |
| Reporte financiero (HU-50) | **Soporte** | Es una consulta sobre datos de este contexto y lectura del Área 3 (`ObtenerResumen`). |
| Presupuesto del programa (Área 3) | Soporte, fuera de este documento | Lectura por `IPresupuestoProgramaPort.ObtenerResumen`; los movimientos se notifican por eventos. |
| OTP y 2FA, notificaciones, bitácora | **Genérico** | Se consumen por puertos. |

## Fuera de alcance

- Procesamiento de pagos en línea: la transferencia bancaria la ejecutan los canales actuales de la Fundación; aquí solo se **registra**.
- Portal de donantes: el reporte se exporta y lo envía el equipo de la Fundación.
- Cálculo del monto aprobado del periodo y reserva del presupuesto: son del Área 3 (HU-33).

## Dependencias de otras áreas

| Área | Qué se necesita |
|---|---|
| Área 3 | Lectura del presupuesto para HU-50 (`ObtenerResumen`), datos de pago de la universidad aliada (convenio, HU-30) y contexto de beca para alertas (`IContextoDeBecaPort`, HU-46). |
| Área 5 | Eventos de la beca (`BecaOtorgada`, `BecaActivada`, `BecaSuspendida`, `FechaDeRevisionModificada`, `BecaReactivada`, `BecaRevocada`, `BecaConcluida`, `BecaRenovada`), lectura `EstadoParaPagos` (`GET /api/seguimiento/becas/{becaId}/estado-para-pagos`) y respaldo provisional `GET /api/seguimiento/becas/{becaId}` (`IBecaOtorgadaPort`). A su vez, el Área 5 requiere consultar desembolsos programados para el plazo de gracia de HU-58 (**[CONFIRMAR]**). |