# 01 · Alcance y subdominios

## Qué cubre

| HU | Título | RF | Prioridad | Dónde se resuelve |
|---|---|---|---|---|
| HU-40 | Registrar los datos de pago | RF-19, RF-20 (precondición) | Debe tener | `DatosDePagoDelBecario.Registrar` |
| HU-41 | Modificar los datos de pago (OTP) | Restricción técnica del cliente | Debe tener | `DatosDePagoDelBecario.Modificar` |
| HU-42 | Programar el calendario de desembolsos | RF-19 | Debe tener | `CalendarioDeDesembolsos.Programar` |
| HU-43 | Confirmar un desembolso pagado (OTP) | RF-20 | Debe tener | `CalendarioDeDesembolsos.ConfirmarPago` |
| HU-44 | Registrar fallido/devuelto y reprogramar | RF-20 | Debe tener | `RegistrarFalla`, `RegistrarDevolucion`, `Reprogramar` |
| HU-45 | Suspender una beca (**lado financiero**) | RF-21 | Debe tener | `DetenerProgramados`. La HU completa está en el Área 5. |
| HU-47 | Reactivar una beca (**lado financiero**) | RF-21 | Debe tener | `ReanudarDetenidos`. Completa en el Área 5. |
| HU-48 | Revocar una beca (**lado financiero**) | RF-22 | Debe tener | `CancelarPendientesPorFinDeBeca`. Completa en el Área 5. |
| HU-49 | Consultar mi calendario y desembolsos | RF-19, RF-20 | Debería tener | Consulta (modelo de lectura) |
| HU-50 | Reporte de estado financiero por programa | RF-23 | Debería tener | Consulta + `IPresupuestoProgramaPort` |

HU-46 (alertar revisión de suspensión) no tiene efecto en este contexto; es un proceso del Área 5.

## Subdominios

| Subdominio | Tipo | Justificación |
|---|---|---|
| Programación y confirmación de desembolsos | **Soporte** | Indispensable y con reglas estrictas (OTP, concurrencia, tope por becario), pero no es la ventaja competitiva de la Fundación. |
| Datos de pago del becario | **Soporte** | Custodia datos sensibles con historial y OTP. |
| Reporte financiero (HU-50) | **Soporte** | Es una consulta sobre datos de este contexto y del Área 3. |
| Presupuesto del programa (Área 3) | Soporte, fuera de este documento | Se consume por `IPresupuestoProgramaPort`. |
| OTP y 2FA, notificaciones, bitácora | **Genérico** | Se consumen por puertos. |

## Fuera de alcance

- Procesamiento de pagos en línea: la transferencia bancaria la ejecutan los canales actuales de la Fundación; aquí solo se **registra**.
- Portal de donantes: el reporte se exporta y lo envía el equipo de la Fundación.
- Cálculo del monto aprobado del periodo y reserva del presupuesto: son del Área 3 (HU-33).

## Dependencias de otras áreas

| Área | Qué se necesita |
|---|---|
| Área 3 | Monto aprobado del periodo, compromiso `Aprobado` si el programa lo exige (RN-17), presupuesto (comprometido/desembolsado/disponible), datos de pago de la universidad aliada (convenio, HU-30). |
| Área 5 | Estado de la beca (`Activa`/`Renovada` habilitan pagos) y sus eventos de suspensión, reactivación, revocación, conclusión y renovación. |