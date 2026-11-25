# Tasks: HU-63 Enviar recordatorios antes de un vencimiento

Referencias:
- `design.md` (decisiones 1 a 6).
- `docs/ddd/area-6/07-agregado-plazo-y-politica-de-comunicacion.md` y `14-servicios-fabricas-y-repositorios.md`.
- Regla RD-21 en `18-trazabilidad-reglas.md`.

En cada grupo, las pruebas se escriben **antes** que el código (TDD: rojo → verde → refactor). Depende del esqueleto de `Ascenso.Comunicaciones` de la HU-62.

## 1. Dominio: `PoliticaDeComunicacion`

- [ ] 1.1 Escribir las pruebas y verificar que fallan: valores por defecto 7 y 2; lista con repetidos, ceros o más de 5 valores → error; cambio el 2026-11-12 vigente desde el 2026-11-13 (FA-2).
- [ ] 1.2 Implementar el agregado y el value object `Antelacion`. Verificar que pasan.

## 2. Dominio: `Plazo`

- [ ] 2.1 Escribir las pruebas y verificar que fallan:
  - CA-63.1: oferta que vence el 2026-12-10 → debe recordarse el 2026-12-03 y el 2026-12-08;
  - CA-63.2: plazo Cumplido → no debe recordarse;
  - FA-3: plazo creado el 2026-12-06 → solo el recordatorio del 2026-12-08;
  - FA-4: antelación ya registrada → no debe recordarse;
  - CA-63.5: el reporte de la universidad cumple el plazo del reporte académico;
  - abrir dos veces la misma referencia y tipo → actualiza la fecha.
- [ ] 2.2 Implementar `Plazo`, `TipoDePlazo` y `EstadoDePlazo`. Verificar que pasan.

## 3. Aplicación

- [ ] 3.1 Escribir las pruebas de los manejadores de eventos (apertura, cumplimiento y anulación según la tabla de `07-agregado-plazo-y-politica-de-comunicacion.md` §3) y verificar que fallan.
- [ ] 3.2 Escribir las pruebas de `EnviarRecordatoriosDelDia`: CA-63.3 (10, 5 y 1 días), CA-63.4 (contenido) y FA-4 (reanudación sin duplicados), y verificar que fallan.
- [ ] 3.3 Implementar los manejadores, `ProgramadorDeRecordatorios`, `EnviarRecordatoriosDelDia` y `CambiarAntelaciones`. Verificar que pasan.

## 4. Infraestructura y API

- [ ] 4.1 Repositorios EF Core, índice único plazo + antelación y migración `Hu63Recordatorios`.
- [ ] 4.2 Trabajo recurrente de Hangfire e integración con el envío de la HU-62.
- [ ] 4.3 Endpoint de antelaciones con autorización (Coordinador responsable o Dirección); prueba de acceso con un Coordinador de otro programa.
- [ ] 4.4 Registro técnico `RecordatorioEnviado` en la bitácora local.

## 5. Cierre

- [ ] 5.1 Verificar que cada escenario de `specs/recordatorios/spec.md` tiene al menos una prueba.
- [ ] 5.2 Ejecutar `openspec validate hu63-enviar-recordatorios-de-vencimiento --strict`.
- [ ] 5.3 Acordar con las Áreas 1 y 5 los eventos de apertura que faltan.
