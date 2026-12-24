## ADDED Requirements

### Requirement: Arquitectura del módulo web de Desembolsos y componente reutilizable de OTP

El módulo `src/Web/src/features/desembolsos` MUST implementar el patrón puerto/adaptador (`fuenteHttp` vía `/api/desembolsos` con `cache: "no-store"` y `fuenteSimulada`) y exponer `ConfirmacionOtp` reutilizable, usando los tokens de `globals.css` y componentes de `src/shared/ui/`. El OTP MUST NOT persistirse en almacenamiento del navegador.

#### Scenario: Alternancia de fuente y trazabilidad HTTP

- **WHEN** se opera con sesión Keycloak activa y se consulta un recurso de Desembolsos
- **THEN** `fuenteHttp` envía la petición a `/api/desembolsos/...` con `Authorization`, `X-Correlation-Id` y `cache: "no-store"`, y en modo simulado usa `fuenteSimulada`

#### Scenario: Manejo estándar de errores OTP sin persistencia

- **WHEN** el usuario solicita y confirma una operación mediante `ConfirmacionOtp` y el servidor responde `Otp.Incorrecto`, `Otp.Vencido`, `429` o `503`
- **THEN** el componente muestra el mensaje correspondiente e intentos o acción de reinicio, limpia el código al cancelar o agotar intentos y no guarda el código en `localStorage` ni `sessionStorage`

### Requirement: Registro inicial de datos de pago del becario (HU-40)

La pantalla `/desembolsos/mi-beca/datos-de-pago` MUST permitir al `Becario` sin datos previos registrar banco, tipo de cuenta (`Corriente` o `Ahorro`), número de cuenta y titular. Tras guardar, MUST mostrar solo el número enmascarado (`•••• 1234`) y ocultar el alta si ya existen datos registrados.

#### Scenario: Registro válido y enmascaramiento (CA-40.1)

- **WHEN** un `Becario` con beca `Otorgada` o `Activa` sin datos registrados envía datos válidos en `/desembolsos/mi-beca/datos-de-pago`
- **THEN** el sistema invoca `POST /api/desembolsos/mi-beca/datos-de-pago`, muestra la cuenta enmascarada (p. ej. `•••• 1234`) y limpia `numeroDeCuenta` del estado

#### Scenario: Formato inválido y confirmación de titular tercero (CA-40.2, FA-2)

- **WHEN** el backend responde `DatosDePago.FormatoDeCuentaInvalido` o `DatosDePago.TitularTerceroSinConfirmar`
- **THEN** la pantalla señala el error conservando los campos ingresados y, para tercero, muestra un checkbox obligatorio para reenviar con `confirmaTitularTercero: true`

#### Scenario: Datos ya registrados (CA-40.3, FA-3)

- **WHEN** la consulta `GET /api/desembolsos/mi-beca/datos-de-pago` devuelve datos vigentes
- **THEN** no se ofrece el formulario de alta inicial y se habilita la acción `Modificar datos de pago`

### Requirement: Modificación de datos de pago con código de un solo uso por becario (HU-41)

Cuando existen datos vigentes, la pantalla MUST exigir modificación en dos pasos mediante `ConfirmacionOtp` (`solicitud` 202 → `confirmacion` 200) y mostrar el historial enmascarado. Solo usuarios con rol `Becario` MUST acceder a `/desembolsos/mi-beca/datos-de-pago`.

#### Scenario: Cambio válido con OTP y actualización de historial (CA-41.1)

- **WHEN** el `Becario` solicita modificar su cuenta, ingresa el código OTP válido y confirma
- **THEN** la pantalla actualiza la cuenta vigente enmascarada y refleja la cuenta anterior en el historial

#### Scenario: Código incorrecto o vencido conserva datos anteriores (CA-41.2, CA-41.3)

- **WHEN** el `Becario` ingresa un código incorrecto o vencido en `ConfirmacionOtp`
- **THEN** los datos vigentes mostrados permanecen sin cambios y se muestra el aviso de intentos restantes o de reinicio de operación

#### Scenario: Acceso restringido al rol Becario (CA-40.4)

- **WHEN** un usuario con rol `Coordinador` o `MiembroDelComite` intenta abrir `/desembolsos/mi-beca/datos-de-pago`
- **THEN** `GuardiaDeRuta` muestra acceso denegado (403) sin exponer datos de pago

### Requirement: Modificación e historial de datos de pago por Administrador financiero (HU-41 FA-4)

La pantalla `/desembolsos/becarios/[becarioId]/datos-de-pago` MUST permitir al `AdministradorFinanciero` con 2FA consultar el historial enmascarado y modificar los datos de pago de un becario usando `ConfirmacionOtp` contra `/api/desembolsos/becarios/{becarioId}/datos-de-pago/*`.

#### Scenario: Cambio por finanzas con 2FA y OTP (CA-41.5)

- **WHEN** un `AdministradorFinanciero` con segundo factor activo confirma la modificación con un código OTP válido
- **THEN** se invocan los endpoints de `becarios/{becarioId}/datos-de-pago/modificacion/*`, se actualiza la vista enmascarada y se recarga el historial

#### Scenario: Denegación sin rol financiero o sin 2FA

- **WHEN** un usuario sin rol `AdministradorFinanciero` o sin segundo factor intenta abrir `/desembolsos/becarios/[becarioId]/datos-de-pago`
- **THEN** `GuardiaDeRuta` muestra acceso denegado (403) usando el mensaje específico de 2FA de Desembolsos

### Requirement: Consulta de calendario y estado de mis desembolsos del becario (HU-49)

La pantalla `/desembolsos/mi-beca` MUST mostrar al `Becario` el resumen KPI del periodo (`montoAprobado`, `totalPagado`, `pendiente`), selector de periodos disponibles y tabla de desembolsos con sus estados oficiales, alertas de suspensión y acciones pendientes.

#### Scenario: Calendario y selector de periodos (CA-49.1)

- **WHEN** el `Becario` consulta `/desembolsos/mi-beca` con desembolsos `Pagado` y `Programado` y selecciona otro periodo
- **THEN** se muestran las tarjetas KPI, la tabla con insignias de estado oficial (`Programado`, `Pagado`, `Fallido`, `Devuelto`, `Detenido`, `Cancelado`) y se recargan los datos con `?periodo=...`

#### Scenario: Pago fallido o devuelto con acción esperada (CA-49.2, FA-2)

- **WHEN** un desembolso está `Fallido` o `Devuelto` con `requiereAtencion: true`
- **THEN** la fila se resalta mostrando `motivo`, `accionEsperada` y un enlace directo a `/desembolsos/mi-beca/datos-de-pago`

#### Scenario: Beca suspendida o sin calendario (CA-49.3, FA-1, FA-3)

- **WHEN** la respuesta incluye `suspension` o `tieneCalendario: false`
- **THEN** se muestra una `Alerta` con motivo, acción esperada y fecha de revisión (si aplica), o un `EstadoVacio` con `mensajeSinCalendario` y la lista de `accionesPendientes`
