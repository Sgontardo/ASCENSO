# Tasks: HU-77 Controlar el acceso a cada operación y dato

Referencias:
- `design.md` (decisiones 1 a 4).
- `docs/ddd/area-7/09-servicio-de-autorizacion.md`.

En cada grupo, las pruebas se escriben **antes** que el código (TDD: rojo → verde → refactor). Depende de las HU-73, HU-75 y HU-76.

## 1. Servicio de autorización

- [ ] 1.1 Escribir las pruebas del contexto de autorización y verificar que fallan: permisos por tipo, alcance, conflictos, invalidación por eventos.
- [ ] 1.2 Implementar el endpoint y la caché. Verificar que pasan.

## 2. Paquete `Ascenso.Seguridad`

- [ ] 2.1 Escribir las pruebas de las políticas y del `AlcanceBehavior` y verificar que fallan:
  - FA-1: sesión vencida;
  - CA-77.2: sin permiso aunque la interfaz no muestre el botón;
  - CA-77.1: becario con beca ajena;
  - CA-77.4: inexistente y fuera de alcance con la misma respuesta;
  - CA-77.6: conflicto como fuera de alcance;
  - registro de `AccesoDenegado`.
- [ ] 2.2 Implementar el paquete. Verificar que pasan.

## 3. Campos sensibles y reglas de RN-25

- [ ] 3.1 Pruebas de CA-77.3 (sin datos socioeconómicos), CA-77.7 (solo la propia evaluación) y CA-77.8 (finanzas y rúbricas), con el Área 2.
- [ ] 3.2 Implementar las proyecciones por permiso.

## 4. Alerta

- [ ] 4.1 Prueba de CA-77.5 con 10 denegaciones en 10 minutos; implementar el contador y `AccesosDenegadosRepetidos`.

## 5. Cierre

- [ ] 5.1 Verificar que cada escenario del spec tiene al menos una prueba.
- [ ] 5.2 Ejecutar `openspec validate hu77-controlar-acceso-a-operaciones-y-datos --strict`.
- [ ] 5.3 Alinear el behavior `AlcanceDelPrograma` del Área 2 con el paquete compartido.
