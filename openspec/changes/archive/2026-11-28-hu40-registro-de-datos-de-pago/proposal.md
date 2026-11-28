# Proposal: HU-40 Registrar los datos de pago del becario

## Why

Para pagar los desembolsos de una beca (RF-19, RF-20), la Fundación necesita que el becario registre la cuenta donde los recibirá: banco, tipo de cuenta, número y titular. Sin datos de pago no se puede programar un desembolso al becario (HU-42), y como son datos sensibles deben guardarse protegidos y mostrarse enmascarados. Es la primera historia del Área 4 y la base de las siguientes (HU-41 a HU-50).

## What Changes

- El Becario con una beca Otorgada o Activa registra una sola vez sus datos de pago: banco, tipo de cuenta (corriente o ahorro), número de cuenta, y nombre e identificación del titular.
- El número de cuenta se valida con la longitud y el formato del banco, se guarda cifrado y se muestra solo con sus últimos 4 dígitos.
- Si el titular no es el becario, el sistema pide confirmar expresamente que la cuenta pertenece a un tercero y guarda esa confirmación.
- Un segundo intento de registro por esta vía no se permite y el sistema ofrece la modificación con código de un solo uso (HU-41).
- Coordinadores y miembros del comité nunca ven el número de cuenta.
- Se registra `DatosDePagoRegistrados` en la bitácora del servicio (sin el número completo), en la misma transacción que el cambio, y se notifica al Administrador financiero.
- Se crea el microservicio `Ascenso.Desembolsos` (primera HU del área), con su estructura hexagonal, su bitácora de solo inserción y su outbox, que reutilizan las HU-41 a HU-50.

## Capabilities

### New Capabilities

- `desembolsos`: programación, confirmación y seguimiento de los desembolsos de las becas y de los datos de pago del becario (Área 4). Esta HU agrega los requisitos del registro de datos de pago; las HU-41 a HU-50 agregarán los suyos a esta misma capability.

### Modified Capabilities

(ninguna)

## Impact

- **Trazabilidad:** RF-19, RF-20 (precondición de los desembolsos) · HU-40 (CA-40.1 a CA-40.4, FA-1 a FA-3) · regla RN-03 · invariantes INV-PAG-01, 02, 03 y 06 · RNF de protección de datos personales.
- **Microservicios:**
  - `Ascenso.Desembolsos` (**nuevo**): agregado `DatosDePagoDelBecario`, API, esquema `desembolsos` en PostgreSQL con su bitácora de solo inserción y su outbox.
  - Seguimiento (Área 5): se **consulta** el estado de la beca (Otorgada o Activa) por el puerto `IConsultaEstadoBeca`. Sin cambios en ese servicio.
  - Identidad y Acceso (Área 7 / Keycloak): el JWT identifica al becario y al Administrador financiero. Sin cambios.
  - Comunicaciones y Auditoría (Área 6): **consumen** por outbox `DatosDePagoRegistrados`, para notificar y consolidar la bitácora.
- **Documentación de referencia:** `docs/ddd/area-4/07-agregado-datos-de-pago.md`, `02-lenguaje-ubicuo.md`, `08-value-objects.md`, `10-eventos-de-dominio.md`, `11-casos-de-uso.md`, `13-trazabilidad-reglas.md`, `14-arquitectura-hexagonal-y-antipatrones.md`, `15-decisiones-y-supuestos.md`.