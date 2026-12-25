## ADDED Requirements

### Requirement: Semilla idempotente de calendario académico para Área 7

La herramienta `Ascenso.Demo.Areas67` MUST garantizar en `ascenso_identidad` la existencia de un único periodo `Actual` y un periodo `Futuro` en modo `-SoloCalendario` o completo, reutilizando el periodo `Actual` si ya existe y sin modificar usuarios ni cuentas sembradas por `sembrar-area7-demo.ps1`.

#### Scenario: Creación cuando no existe periodo actual

- **WHEN** `Ascenso.Demo.Areas67` corre en modo `calendario` sobre `ascenso_identidad` sin periodo `Actual`
- **THEN** crea exactamente un periodo `Actual` y un periodo `Futuro` de forma idempotente en ejecuciones sucesivas

#### Scenario: Respeto de periodo actual preexistente

- **WHEN** ya existe un periodo `Actual` en `administracion.periodo_academico`
- **THEN** la semilla lo reutiliza sin crear un segundo periodo `Actual` ni alterar los usuarios existentes

### Requirement: Semilla idempotente de negocio para Área 6 (Comunicaciones y Reportería)

`Ascenso.Demo.Areas67` MUST sembrar en `ascenso_comunicaciones` notificaciones (incluyendo no leídas), política de comunicación del programa y una consulta `Abierta` de `postulante.demo`, y en `ascenso_reporteria` proyecciones del periodo, un consentimiento y una cadena íntegra de `RegistroDeBitacora` (`CA-70.5`).

#### Scenario: Doble siembra e integridad de bitácora

- **WHEN** se ejecuta la siembra de Área 6 dos veces consecutivas y luego se corre la verificación
- **THEN** no existen registros duplicados, se comprueba `__historial_migraciones` en las 3 bases y la cadena de sellos de `reporteria.registro_de_bitacora` resulta válida

### Requirement: Orquestador maestro de preparación y verificación del entorno demo

`deploy/demo/preparar-entorno-demo.ps1` MUST ejecutar en orden estricto Keycloak, Área 7 usuarios, calendario (`-SoloCalendario`), Áreas 1–3, Áreas 4–5, Área 6 y los verificadores globales, soportando `-WhatIf`, `-OmitirKeycloak`, `-OmitirAreas45` y `-SoloVerificar` con corte inmediato ante error y sin imprimir secretos.

#### Scenario: Simulación de flujo ordenado con WhatIf

- **WHEN** se ejecuta `deploy/demo/preparar-entorno-demo.ps1 -WhatIf`
- **THEN** lista los pasos en el orden exacto de dependencias sin modificar bases de datos, Keycloak ni imprimir credenciales
