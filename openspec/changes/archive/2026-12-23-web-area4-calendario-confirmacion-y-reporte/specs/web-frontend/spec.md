## ADDED Requirements

### Requirement: Programación y ampliación de calendario de desembolsos (HU-42)

La sección `Becas por programar` en `/desembolsos` MUST listar las becas pendientes para el `AdministradorFinanciero` con 2FA, permitir solicitar propuesta por modalidad (`Mensual`, `PorSemestre`, `PagoDirectoALaUniversidad`), editar fechas/montos, confirmar el calendario (`201`) y agregar desembolsos a un calendario existente.

#### Scenario: Propuesta mensual o pago directo y confirmación (CA-42.1, CA-42.2)

- **WHEN** el `AdministradorFinanciero` elige una beca, selecciona modalidad y confirma la propuesta ajustada
- **THEN** la UI invoca `POST /api/desembolsos/becas/{becaId}/calendario/propuesta` y luego `POST /api/desembolsos/becas/{becaId}/calendario`, mostrando el calendario creado en estado `Programado`

#### Scenario: Tope excedido, fecha fuera de periodo o sin datos de pago (CA-42.3, FA-3, FA-5)

- **WHEN** la beca indica `tieneDatosDePago: false` o el backend devuelve `Calendario.TopeExcedido` o `Calendario.FechaFueraDelPeriodo`
- **THEN** se muestra una `Alerta` con el error exacto y el máximo disponible sin perder los desembolsos editados

#### Scenario: Ampliación de calendario existente (CA-42.6, FA-6)

- **WHEN** el `AdministradorFinanciero` agrega un desembolso a un calendario existente
- **THEN** la UI invoca `POST /api/desembolsos/becas/{becaId}/calendario/desembolsos` y actualiza la lista o informa el error de tope

### Requirement: Confirmación de desembolso pagado con código de un solo uso (HU-43)

La sección `Desembolsos programados` en `/desembolsos` MUST listar los desembolsos `Programado` filtrables por fecha, programa, beca o periodo y confirmar cada pago en dos pasos con `ConfirmacionOtp` (`solicitud` 202 → `confirmacion` 200), respetando verificación de pago parcial y estado fail-closed de Seguimiento.

#### Scenario: Confirmación exitosa en dos pasos con OTP (CA-43.1)

- **WHEN** el `AdministradorFinanciero` completa fecha de pago, monto, método, referencia y destinatario, solicita el OTP y confirma con código válido
- **THEN** la UI invoca `POST /api/desembolsos/{id}/confirmacion/solicitud` y `POST /api/desembolsos/{id}/confirmacion`, muestra el desembolso `Pagado` y actualiza la bandeja

#### Scenario: Pago parcial requiere confirmación explícita (CA-43.6, FA-3)

- **WHEN** el backend responde `Desembolso.PagoParcialSinConfirmar`
- **THEN** la UI solicita confirmar mediante checkbox que la diferencia quedará como nuevo `Programado` antes de reenviar con `confirmaPagoParcial: true` y muestra ambos registros al confirmar

#### Scenario: Beca no habilitada o Seguimiento no disponible (CA-43.3, FA-4, RD-13)

- **WHEN** el backend responde `Calendario.BecaNoHabilitada`, `Calendario.EstadoDeBecaNoVerificable` (503) o `Desembolso.YaProcesado` (409)
- **THEN** se informa claramente el motivo, no se confirma el pago y no se altera el estado mostrado como `Pagado`

### Requirement: Registro de fallas, devoluciones y bandeja de desembolsos por resolver (HU-44)

La interfaz en `/desembolsos` MUST permitir registrar falla sobre un `Programado`, registrar devolución sobre un `Pagado` y gestionar la bandeja `Por resolver` para reprogramar desembolsos `Fallido` o `Devuelto`, sin ofrecer transiciones inválidas hacia atrás (RD-14).

#### Scenario: Registro de falla y devolución con motivo obligatorio (CA-44.1, CA-44.2, FA-1, FA-2)

- **WHEN** el `AdministradorFinanciero` registra falla (fecha y motivo) o devolución (fecha, monto, moneda, motivo y referencia)
- **THEN** se invoca `POST /api/desembolsos/{id}/falla` o `/devolucion`, se exige el motivo antes de enviar y se actualiza la bandeja `Por resolver`

#### Scenario: Reprogramación y estados resultantes (CA-44.3, CA-44.4, CA-44.5)

- **WHEN** el `AdministradorFinanciero` resuelve un desembolso `Fallido` o `Devuelto` mediante `POST /api/desembolsos/{id}/reprogramacion`
- **THEN** la UI informa si se creó un nuevo desembolso `Programado`, `Detenido` (beca suspendida) o si fue `cancelado: true` (beca concluida o revocada)

### Requirement: Panel de alertas de revisión de suspensión para el Coordinador (HU-46)

La pantalla `/desembolsos/alertas-suspension` MUST mostrar únicamente al `Coordinador` con 2FA las alertas vigentes de `GET /api/desembolsos/alertas/revision-de-suspension` con becario, programa, motivo, días suspendida, número de aviso, fecha de revisión y enlace directo a la beca.

#### Scenario: Visualización de alertas vigentes y acceso directo (CA-46.1)

- **WHEN** un `Coordinador` con 2FA abre `/desembolsos/alertas-suspension` y existen revisiones vencidas
- **THEN** se listan las alertas con todos los datos requeridos y un enlace directo a `alerta.enlace`

#### Scenario: Estado vacío y guardia de acceso

- **WHEN** no existen alertas vigentes o intenta ingresar un usuario sin rol `Coordinador` o sin 2FA
- **THEN** se muestra `EstadoVacio` si está autorizado, o acceso denegado (403) si carece de rol o 2FA

### Requirement: Generación, seguimiento y exportación de reportes financieros (HU-50)

La pantalla `/desembolsos/reportes` MUST permitir a `AdministradorFinanciero`, `Direccion` y `Coordinador` con 2FA generar reportes por programa, periodo y donante, mostrar KPIs agregados sin datos personales, seguir trabajos en segundo plano (`202`) y descargar archivos CSV o PDF.

#### Scenario: Reporte síncrono con cifras agregadas (CA-50.1, CA-50.2, CA-50.4)

- **WHEN** el usuario solicita un reporte de un programa y un periodo y el backend responde `200 Completado`
- **THEN** se muestran la fecha de corte, las tarjetas KPI (`total`, `comprometido`, `desembolsado`, `disponible`) y el desglose por estado sin nombres ni identificaciones de becarios

#### Scenario: Reporte en segundo plano y descarga privada (CA-50.5, FA-2)

- **WHEN** se solicita un reporte grande y el backend responde `202` con `estado: "Generando reporte"`
- **THEN** la UI consulta `GET /api/desembolsos/reportes/financiero/{id}` periódicamente (con limpieza al desmontar) y habilita la descarga CSV/PDF vía `/archivo` al llegar a `Completado`

#### Scenario: Sin datos conservando filtros y vista ejecutiva (FA-1, FA-5)

- **WHEN** el reporte devuelve `estado: "Sin datos"` o un usuario con solo rol `Direccion` abre `/desembolsos`
- **THEN** en reportes se conserva el filtro seleccionado informando la ausencia de datos, y en `/desembolsos` `Direccion` ve acceso directo a `/desembolsos/reportes` sin invocar endpoints exclusivos de finanzas
