# Proposal: HU-41 Modificar los datos de pago con código de un solo uso

## Why

Cambiar la cuenta donde se reciben los desembolsos es la operación más fácil de abusar para desviar pagos. Por política del cliente (RN-11), modificar los datos de pago de un becario exige un código de verificación de un solo uso (OTP) y un aviso al becario, para que detecte un cambio que no hizo.

## What Changes

- El Becario puede cambiar sus datos de pago en dos pasos: envía los datos nuevos (el sistema los valida y le envía un código) y confirma con el código.
- El código es de un solo uso, vence a los 5 minutos y se invalida tras 3 intentos incorrectos (parámetros de las convenciones); un código solo sirve para esa operación y ese actor.
- Si el código no se valida, los datos anteriores quedan intactos.
- Al modificar, los datos anteriores pasan al historial y el becario recibe un aviso en su correo registrado.
- El Administrador financiero también puede modificar los datos de un becario, con su propio código; el becario igualmente recibe el aviso.
- Se registran en la bitácora `CodigoDeVerificacionEnviado`, `VerificacionFallida` y `DatosDePagoModificados` (solo los últimos 4 dígitos de la cuenta anterior y de la nueva).

## Capabilities

### New Capabilities

(ninguna)

### Modified Capabilities

- `desembolsos`: se agregan los requisitos de modificación de datos de pago con código de un solo uso.

## Impact

- **Trazabilidad:** restricción técnica del cliente (RN-11) · HU-41 (CA-41.1 a CA-41.5, FA-1 a FA-5) · reglas RN-11, RN-03 · invariantes INV-PAG-02, 04 y 05. El criterio CA-41.6 (pagos posteriores) se verifica en la HU-43.
- **Microservicios:**
  - `Ascenso.Desembolsos`: método `Modificar` del agregado `DatosDePagoDelBecario`, historial, API y puerto `IServicioOtp`.
  - Identidad y Acceso (Área 7) o implementación propia por definir: **emisión y validación del OTP** (Área 7 lo dejó como propuesta abierta en `docs/ddd/area-7/19-decisiones-y-supuestos.md`, §3). Contrato y dueño por acordar (ver Open Questions); mientras tanto, adaptador simulado.
  - Comunicaciones y Auditoría (Área 6): consumen `DatosDePagoModificados` por outbox para el aviso al correo del becario y la consolidación.
- **Documentación de referencia:** `docs/ddd/area-4/07-agregado-datos-de-pago.md`, `08-value-objects.md`, `09-servicios-fabricas-y-repositorios.md`, `10-eventos-de-dominio.md`, `12-consistencia-y-concurrencia.md`, `13-trazabilidad-reglas.md`.