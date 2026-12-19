# Tasks: HU-49 Consultar mi calendario y el estado de mis desembolsos

Referencias: `design.md` (decisiones 1 a 3), `docs/ddd/area-4/11-casos-de-uso.md`. Pruebas **antes** que el código (TDD).

## 1. Aplicación

- [x] 1.1 Escribir las pruebas de `ObtenerMisDesembolsosHandler` con NSubstitute: CA-49.1 (pagado 300, pendiente 900), CA-49.2 (Devuelto con motivo y acción), CA-49.3 (suspendida con motivo y acción esperada), FA-1 (sin calendario con la acción de registrar datos), periodo anterior; definir el DTO e implementar el handler; verificar que pasan
- [x] 1.2 Escribir las pruebas de que la consulta usa el `becarioId` del token y nunca un parámetro (CA-49.4); verificar que pasan

## 2. Infraestructura

- [x] 2.1 Implementar la consulta de lectura (`AsNoTracking`) sobre `desembolsos`, `calendarios_de_desembolsos` y `becas_para_pagos`; verificar con pruebas de integración (Testcontainers) los totales y que ningún campo contiene el número de cuenta

## 3. API y autorización

- [x] 3.1 Implementar el endpoint `GET /api/desembolsos/mi-beca/desembolsos` con la política `Becario`; verificar `401` sin token y `403` para otros roles
- [x] 3.2 Verificar con pruebas de API (Testcontainers) CA-49.1 a CA-49.4 de punta a punta, y documentar el endpoint con Swagger

## 4. Verificación de la HU

- [x] 4.1 Recorrer los escenarios de `specs/desembolsos/spec.md` y comprobar que cada uno está cubierto por al menos una prueba; verificar con `dotnet test` en verde
- [x] 4.2 Ejecutar `openspec validate 2026-11-24-hu49-consulta-de-desembolsos-del-becario --strict` y verificar que pasa

## Workflow follow-up

- Revisar el código y hacer el merge de `feature/hu49-consulta-de-desembolsos-del-becario`.
- `openspec archive 2026-11-24-hu49-consulta-de-desembolsos-del-becario`.