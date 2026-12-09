# Tasks: HU-55 Aplicar la consecuencia por incumplimiento

Referencias: `design.md` y `docs/ddd/area-5/05`, `06`, `07`, `10`, `11`, `12`, `13`. Pruebas antes que el código (TDD).

## 1. Dominio: `Beca`

- [ ] 1.1 Escribir las pruebas de `Beca.Suspender`: desde `Activa` y `Renovada`, motivo, acción esperada y fecha de revisión futura o indefinida, una sola suspensión vigente, estados no permitidos, evento con versión; implementar y verificar
- [ ] 1.2 Escribir las pruebas de `Beca.Revocar`: desde cada estado activo, motivo y causa obligatorios, `ComprobanteOtp` inválido, resuelve la suspensión vigente, irreversible; implementar y verificar

## 2. Dominio: `SeguimientoAcademico`

- [ ] 2.1 Escribir las pruebas de `ConfirmarConsecuencia`, `AjustarConsecuencia`, `DescartarConsecuencia` y `CerrarConsecuenciaNoAplicable` (justificación obligatoria, solo consecuencias del programa, original y elegida registradas); implementar y verificar

## 3. Aplicación

- [ ] 3.1 Definir los puertos `IServicioOtp` e `IConflictoDeInteresPort`; verificar con `dotnet build`
- [ ] 3.2 Escribir las pruebas e implementar los handlers `ConfirmarConsecuencia`, `AjustarConsecuencia` y `DescartarConsecuencia` con la orquestación de la decisión 3 (conflicto de interés primero, luego OTP con `huella` si aplica revocación, bloqueo `Beca` → `Seguimiento`, una sola unidad de trabajo; cubrir ajuste a llamado y ajuste a revocación con OTP); verificar con NSubstitute CA-55.1 a CA-55.5 y FA-4
- [ ] 3.3 Escribir las pruebas e implementar la consulta de la bandeja `IncumplimientosPorDecidir` (alcance por programa, sin conflicto de interés)

## 4. Infraestructura

- [ ] 4.1 Crear la migración (`suspensiones`, campos de decisión) y los mapeos; implementar el adaptador de `IServicioOtp` y el de conflictos (Área 7, `AREA7_CONFLICTOS_URL`)
- [ ] 4.2 Verificar con pruebas de integración (Testcontainers): decisiones simultáneas (409), rollback si la beca no cambia, bitácora en la misma transacción, intentos de OTP fallidos registrados, eventos en el outbox

## 5. API y autorización

- [ ] 5.1 Implementar los endpoints de la decisión 5 con la política `Coordinador` (2FA, alcance por programa); verificar 401, 403 y 409
- [ ] 5.2 Verificar de punta a punta CA-55.1 a CA-55.5 y los escenarios de autorización

## 6. Verificación de la HU

- [ ] 6.1 Recorrer los escenarios de `specs/seguimiento/spec.md` y comprobar que cada uno tiene al menos una prueba; `dotnet test` en verde
- [ ] 6.2 Ejecutar `openspec validate hu55-consecuencia-por-incumplimiento --strict` y verificar que pasa

## Verificación de la frontera del servicio

- [ ] Verificar que la revocación por consecuencia publica el mismo contrato versionado que la revocación directa y conserva la conciliación de pagos y la liberación en Programas.

## Workflow follow-up

- Revisar el código y hacer el merge de `feature/hu55-consecuencia-por-incumplimiento`.
- `openspec archive hu55-consecuencia-por-incumplimiento`.
