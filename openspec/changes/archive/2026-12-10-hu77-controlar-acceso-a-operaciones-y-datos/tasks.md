# Tasks: HU-77 Controlar el acceso a cada operación y dato

Referencias:
- `design.md` (decisiones 1 a 4).
- `docs/ddd/area-7/09-servicio-de-autorizacion.md`.

En cada grupo, las pruebas se escriben **antes** que el código (TDD: rojo → verde → refactor). Depende de las HU-73, HU-75 y HU-76.

## 1. Servicio de autorización

- [x] 1.1 Escribir las pruebas del contexto de autorización y verificar que fallan: permisos por tipo, alcance, conflictos, invalidación por eventos.
- [x] 1.2 Implementar el endpoint y la caché. Verificar que pasan.

## 2. Autorización en los servicios

- [x] 2.1 Escribir las pruebas de `AutorizacionBehavior` y de la autorización en Reportería, y verificar que fallan.
- [x] 2.2 Implementar `AutorizacionBehavior` en Administración, el puerto `IAutorizacion` en Reportería y los endpoints `/internos/autorizacion/{contexto,decidir,accesos-denegados}`. Verificar que pasan.

## 3. Campos sensibles y reglas de RN-25

- [x] 3.1 Pruebas de CA-77.3 (sin datos socioeconómicos), CA-77.7 y CA-77.8 en el servicio de autorización.
- [x] 3.2 Exponer `verDatosSensibles` y el permiso de la operación en el contexto de autorización, para que cada área proyecte sus campos.

## 4. Alerta

- [x] 4.1 Prueba de CA-77.5 con 10 denegaciones en 10 minutos; implementar el contador y `AccesosDenegadosRepetidos`.

## 5. Cierre

- [x] 5.1 Verificar que cada escenario del spec tiene al menos una prueba.
- [x] 5.2 Ejecutar `openspec validate hu77-controlar-acceso-a-operaciones-y-datos --strict`.
