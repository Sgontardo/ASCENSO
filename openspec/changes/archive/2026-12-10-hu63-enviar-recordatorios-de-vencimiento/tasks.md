# Tasks: HU-63 Enviar recordatorios antes de un vencimiento

Referencias:
- `design.md` (decisiones 1 a 6).
- `docs/ddd/area-6/07-agregado-plazo-y-politica-de-comunicacion.md` y `14-servicios-fabricas-y-repositorios.md`.
- Regla RD-21 en `18-trazabilidad-reglas.md`.

En cada grupo, las pruebas se escriben **antes** que el código (TDD: rojo → verde → refactor). Depende del esqueleto de `Ascenso.Comunicaciones` de la HU-62.

## 1. Dominio: `PoliticaDeComunicacion`

- [x] 1.1 Escribir las pruebas y verificar que fallan: valores por defecto 7 y 2; lista con repetidos, ceros o más de 5 valores → error; cambio el 2026-11-12 vigente desde el 2026-11-13 (FA-2).
- [x] 1.2 Implementar el agregado y el value object `Antelacion`. Verificar que pasan.

## 2. Dominio: `Plazo`

- [x] 2.1 Escribir las pruebas y verificar que fallan: CA-63.1, CA-63.2, FA-3, FA-4 y reprogramación de la fecha.
- [x] 2.2 Implementar `Plazo`, `TipoDePlazo` y `EstadoDePlazo`. Verificar que pasan.

## 3. Aplicación

- [x] 3.1 Escribir las pruebas de los manejadores de eventos (apertura, cumplimiento y anulación según la tabla de `07-agregado-plazo-y-politica-de-comunicacion.md` §3) y verificar que fallan.
- [x] 3.2 Escribir las pruebas de `EnviarRecordatoriosDelDia`: CA-63.3 (antelaciones del programa) y FA-4 (reanudación sin duplicados), y verificar que fallan.
- [x] 3.3 Implementar los manejadores, `ProgramadorDeRecordatorios`, `EnviarRecordatoriosDelDia` y `CambiarAntelaciones`. Verificar que pasan.

## 4. Infraestructura y API

- [x] 4.1 Repositorios EF Core, índice único plazo + antelación y migración `Hu63Recordatorios`.
- [x] 4.2 Trabajo recurrente de Hangfire e integración con el envío de la HU-62.
- [x] 4.3 Endpoint de antelaciones con autorización (Coordinador responsable o Dirección); prueba de acceso con un Coordinador de otro programa.
- [x] 4.4 Registro técnico `RecordatorioEnviado` en la bitácora local.

## 5. Cierre

- [x] 5.1 Verificar que cada escenario de `specs/recordatorios/spec.md` tiene al menos una prueba.
- [x] 5.2 Ejecutar `openspec validate hu63-enviar-recordatorios-de-vencimiento --strict`.
- [x] 5.3 Acordar con el Área 1 el evento de apertura `PostulacionIniciada`.
