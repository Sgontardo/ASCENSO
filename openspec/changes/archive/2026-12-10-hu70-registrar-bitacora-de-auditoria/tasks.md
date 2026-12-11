# Tasks: HU-70 Registrar la bitácora de auditoría

Referencias:
- `design.md` (decisiones 1 a 4).
- `docs/ddd/area-6/11-agregado-registro-de-bitacora.md` y `17-consistencia-y-concurrencia.md`.

En cada grupo, las pruebas se escriben **antes** que el código (TDD: rojo → verde → refactor).

## 1. Núcleo compartido

- [x] 1.1 Escribir las pruebas de `RegistroDeBitacora`, `EnmascaradorDeDatosSensibles` y la justificación obligatoria, y verificar que fallan: cuenta enmascarada con los últimos 4 dígitos; campos prohibidos eliminados; acción que exige justificación sin ella → error.
- [x] 1.2 Implementar el agregado, el enmascarador y el contrato de evento `RegistroDeBitacora` (forma completa o fila local de cada servicio). Verificar que pasan.
- [x] 1.3 Prueba de integración de CA-70.4: falla al guardar el registro → la decisión se revierte.

## 2. Contexto Auditoría en `Ascenso.Reporteria`

- [x] 2.1 Agregar el contexto Auditoría al microservicio `Ascenso.Reporteria` y sus pruebas de arquitectura.
- [x] 2.2 Escribir las pruebas de `RegistroDeBitacora` (encadenamiento, secuencia, idempotencia) y verificar que fallan.
- [x] 2.3 Implementar la consolidación de los eventos recibidos. Verificar que pasan.

## 3. Inmutabilidad e integridad

- [x] 3.1 Permisos solo `INSERT` y `SELECT` y *trigger* que rechaza `UPDATE` y `DELETE`.
- [x] 3.2 Pruebas de CA-70.3 y FA-2: intento de edición o borrado → rechazo e `IntentoDeAlteracionDeBitacora`.
- [x] 3.3 Trabajo diario de verificación; prueba de CA-70.5 con un registro alterado y de cadena íntegra sin alerta.

## 4. Cierre

- [x] 4.1 Verificar que cada escenario del spec tiene al menos una prueba.
- [x] 4.2 Ejecutar `openspec validate hu70-registrar-bitacora-de-auditoria --strict`.
- [x] 4.3 Documentar el contrato `RegistroDeBitacora` para las Áreas 1 a 5 y 7 en el README de Reportería.
