## ADDED Requirements

### Requirement: Arquitectura del módulo web de Seguimiento y acceso a gestión de becas

El módulo `src/Web/src/features/seguimiento` MUST implementar el patrón puerto/adaptador (`fuenteHttp` vía `/api/seguimiento` con `cache: "no-store"` y `fuenteSimulada`) usando `globals.css` y `src/shared/ui/`. Las rutas `/seguimiento/becas` y `/seguimiento/becas/[becaId]` MUST exigir 2FA a `Coordinador`, `Direccion` y `AdministradorFinanciero`.

#### Scenario: Alternancia de fuente y trazabilidad HTTP

- **WHEN** se consulta o ejecuta una operación con sesión Keycloak activa
- **THEN** `fuenteHttp` envía la solicitud a `/api/seguimiento/...` con `Authorization`, `X-Correlation-Id` y `cache: "no-store"`, y en modo simulado usa `fuenteSimulada`

#### Scenario: Habilitación de acciones según rol y 2FA

- **WHEN** un usuario con rol `Direccion` o `AdministradorFinanciero` abre `/seguimiento/becas/[becaId]` con 2FA, o sin 2FA
- **THEN** con 2FA ve solo consulta sin botones de mutación de `Coordinador`, y sin 2FA `GuardiaDeRuta` muestra acceso denegado (403)

### Requirement: Suspensión de beca y posposición de fecha de revisión (HU-45, HU-46 FA-4)

En `/seguimiento/becas/[becaId]`, el `Coordinador` con 2FA MUST poder suspender becas `Activa` o `Renovada` indicando motivo, acción esperada y fecha de revisión o suspensión indefinida, y posponer la fecha de revisión de una beca `Suspendida` con justificación obligatoria.

#### Scenario: Suspensión válida con fecha o indefinida (HU-45)

- **WHEN** el `Coordinador` envía el formulario de suspensión con motivo, acción esperada y `fechaDeRevision` (o `revisionIndefinida: true`)
- **THEN** la UI invoca `POST /api/seguimiento/becas/{becaId}/suspender` y actualiza la insignia a `Suspendida`

#### Scenario: Posposición de fecha de revisión (HU-46 FA-4)

- **WHEN** la beca está `Suspendida` y el `Coordinador` envía nueva fecha y justificación
- **THEN** la UI invoca `POST /api/seguimiento/becas/{becaId}/suspension/posponer-revision` y exige justificación antes de enviar

### Requirement: Reactivación de beca suspendida con verificación académica (HU-47)

En `/seguimiento/becas/[becaId]`, el `Coordinador` con 2FA MUST poder reactivar una beca `Suspendida` únicamente tras confirmar el origen de verificación académica (`Proveedor` o `Constancia`), la referencia si es constancia y una justificación obligatoria.

#### Scenario: Reactivación exitosa por constancia o proveedor (CA-47.1, CA-47.2)

- **WHEN** el `Coordinador` completa justificación, elige `origenVerificacion` (`Constancia` con `referenciaConstancia` o `Proveedor`) y confirma
- **THEN** la UI invoca `POST /api/seguimiento/becas/{becaId}/reactivar` y muestra la beca en estado `Activa`

#### Scenario: Validación de referencia y estados terminales (CA-47.3)

- **WHEN** falta `referenciaConstancia` para `Constancia`, o la beca está `Revocada` o `Concluida`
- **THEN** se bloquea el envío indicando el campo faltante o se ocultan las acciones de reactivación en estados terminales

### Requirement: Revocación irreversible de beca con código de un solo uso (HU-48)

En `/seguimiento/becas/[becaId]`, el `Coordinador` con 2FA MUST poder revocar una beca `Otorgada`, `Activa`, `Renovada` o `Suspendida` con causa, motivo obligatorio y advertencia de irreversibilidad, validando OTP en dos pasos mediante `codigoOtp`.

#### Scenario: Revocación en dos pasos con OTP (CA-48.1, CA-48.2, CA-48.7)

- **WHEN** el `Coordinador` selecciona causa (`RetiroDeLaUniversidad`, `InformacionFalsa`, `IncumplimientoGrave`, `CompromisoNoEntregado` u `Otra`), escribe motivo y confirma con OTP válido
- **THEN** la UI invoca `POST /api/seguimiento/becas/{becaId}/revocar/otp` y luego `POST /api/seguimiento/becas/{becaId}/revocar` con `codigoOtp`, mostrando la beca en estado terminal `Revocada`

#### Scenario: Motivo obligatorio, conflicto concurrente y error OTP (CA-48.3, CA-48.5, CA-48.6)

- **WHEN** falta el motivo, el OTP es inválido/vencido o el backend devuelve `409` por cambio concurrente
- **THEN** no se solicita el OTP sin motivo, no se altera el estado mostrado ante error y se limpia `codigoOtp` del estado React
