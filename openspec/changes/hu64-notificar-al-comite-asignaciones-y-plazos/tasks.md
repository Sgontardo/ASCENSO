# Tasks: HU-64 Notificar al comité sus asignaciones y plazos

Referencias:
- `design.md` (decisiones 1 a 4).
- `docs/ddd/area-6/06-agregado-notificacion.md` §3 y `07-agregado-plazo-y-politica-de-comunicacion.md`.

En cada grupo, las pruebas se escriben **antes** que el código (TDD: rojo → verde → refactor). Depende de las HU-62 y HU-63.

## 1. Aviso de asignaciones

- [ ] 1.1 Escribir las pruebas de `AvisarAsignacionesAlComite` y verificar que fallan:
  - CA-64.1: 8 asignaciones a Marta en un lote → un solo aviso con cantidad 8 y la fecha límite;
  - lote con dos evaluadores → un aviso por evaluador;
  - FA-2: evaluador sustituto → su propio aviso;
  - el aviso no contiene nombres de postulantes ni datos socioeconómicos;
  - el mismo lote procesado dos veces → un solo aviso.
- [ ] 1.2 Implementar el caso de uso, la agrupación por lote y la plantilla. Verificar que pasan.

## 2. Plazo `RevisionDelComite`

- [ ] 2.1 Escribir las pruebas y verificar que fallan: suma con cada asignación, resta con envío o anulación, Cumplido en 0 (FA-1), anulado con `UsuarioDesactivado`, plazo propio para la evaluación adicional (FA-3).
- [ ] 2.2 Implementar `AjustarPendientes` y los manejadores. Verificar que pasan.

## 3. Recordatorios al comité

- [ ] 3.1 Escribir las pruebas y verificar que fallan: CA-64.2 (cantidad 3 a 72 horas), CA-64.3 (sin pendientes), CA-64.4 (urgencia y copia al Coordinador), FA-4 (48 y 12 horas).
- [ ] 3.2 Implementar `AntelacionesDelComite`, el proceso horario y el registro `RecordatorioAlComiteEnviado`. Verificar que pasan.

## 4. API

- [ ] 4.1 Endpoint de antelación del comité con autorización; prueba con un Coordinador de otro programa.

## 5. Cierre

- [ ] 5.1 Verificar que cada escenario de los specs tiene al menos una prueba.
- [ ] 5.2 Ejecutar `openspec validate hu64-notificar-al-comite-asignaciones-y-plazos --strict`.
- [ ] 5.3 Acordar con el Área 2 el identificador del lote en `EvaluadorAsignado`.
