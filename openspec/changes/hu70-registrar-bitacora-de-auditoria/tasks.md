# Tasks: HU-70 Registrar la bitácora de auditoría

Referencias:
- `design.md` (decisiones 1 a 4).
- `docs/ddd/area-6/11-agregado-registro-de-bitacora.md` y `17-consistencia-y-concurrencia.md`.

En cada grupo, las pruebas se escriben **antes** que el código (TDD: rojo → verde → refactor).

## 1. Núcleo compartido

- [ ] 1.1 Escribir las pruebas de `IBitacora`, `EnmascaradorDeDatosSensibles` y el validador de justificación, y verificar que fallan: cuenta enmascarada con los últimos 4 dígitos; campos prohibidos eliminados; acción que exige justificación sin ella → error.
- [ ] 1.2 Implementar el contrato, el enmascarador y `BitacoraBehavior`. Verificar que pasan.
- [ ] 1.3 Prueba de integración de CA-70.4: falla al guardar el registro → la decisión se revierte.

## 2. `Ascenso.Auditoria`

- [ ] 2.1 Crear el esqueleto del microservicio, el esquema `auditoria` y las pruebas de arquitectura.
- [ ] 2.2 Escribir las pruebas de `RegistroDeBitacora` (encadenamiento, secuencia, idempotencia) y verificar que fallan.
- [ ] 2.3 Implementar la consolidación por outbox. Verificar que pasan.

## 3. Inmutabilidad e integridad

- [ ] 3.1 Permisos solo `INSERT` y `SELECT` y *trigger* que rechaza `UPDATE` y `DELETE`.
- [ ] 3.2 Pruebas de CA-70.3 y FA-2: intento de edición o borrado → rechazo e `IntentoDeAlteracionDeBitacora`.
- [ ] 3.3 Trabajo diario de verificación; prueba de CA-70.5 con un registro alterado y de cadena íntegra sin alerta.

## 4. Cierre

- [ ] 4.1 Verificar que cada escenario del spec tiene al menos una prueba.
- [ ] 4.2 Ejecutar `openspec validate hu70-registrar-bitacora-de-auditoria --strict`.
- [ ] 4.3 Publicar el contrato `IBitacora` para las Áreas 1 a 5 y 7 con un ejemplo de uso.
