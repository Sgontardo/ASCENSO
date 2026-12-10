# Tasks: HU-79 Declarar un conflicto de interés como Coordinador o Dirección

Referencias:
- `design.md` (decisiones 1 a 6).
- `docs/ddd/area-7/08-agregado-conflicto-de-interes.md`.

En cada grupo, las pruebas se escriben **antes** que el código (TDD: rojo → verde → refactor). Depende de las HU-73 y HU-77.

## 1. Dominio

- [x] 1.1 Escribir las pruebas de `ConflictoDeInteres` y verificar que fallan: CA-79.4 (declaración con sus datos), sin explicación → error, sin métodos de retiro (CA-79.3), ligado a la persona (CA-79.5).
- [x] 1.2 Escribir las pruebas de `ResponsableAlterno` y verificar que fallan: FA-3 (Dirección por defecto), FA-2 (otra Dirección o pendiente).
- [x] 1.3 Implementar los agregados. Verificar que pasan.

## 2. Aplicación

- [x] 2.1 Escribir las pruebas de `DeclararConflictoDeInteres` y `AsignarResponsableAlterno` y verificar que fallan: FA-4 (duplicado), CA-79.2 (aviso a la Dirección).
- [x] 2.2 Implementar los casos de uso. Verificar que pasan.

## 3. Integración

- [x] 3.1 Prueba de CA-79.1: tras declarar, verificar o proponer suspensión se rechaza en el servidor.
- [x] 3.3 Incorporar al contexto de autorización los conflictos del comité publicados por el Área 2 (FA-5).
- [x] 3.4 Endpoints sin `PUT` ni `DELETE` sobre conflictos.

## 4. Cierre

- [x] 4.1 Verificar que cada escenario del spec tiene al menos una prueba.
- [x] 4.2 Ejecutar `openspec validate hu79-declarar-conflicto-de-interes-del-personal --strict`.
