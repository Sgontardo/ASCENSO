# demo-seed-negocio Specification

## Purpose

Proveer datos de negocio coherentes, idempotentes y verificables para la demostración y certificación en vivo de las Áreas 1 (Postulaciones), 2 (Evaluación) y 3 (Programas, Fondos y Otorgamiento), mediante la herramienta `Ascenso.Demo.Areas123` y sus lanzadores PowerShell, sin modificar código de producción ni exponer secretos.

## Requirements

### Requirement: Semilla idempotente de negocio para Área 3 (Programas, Fondos y Otorgamiento)

La herramienta `Ascenso.Demo.Areas123` MUST sembrar en `ascenso_programas` un programa `Vigente` alineado con `KEYCLOAK_DEMO_PROGRAMAS`, donante con aporte, universidad aliada con convenio y matrícula, oferta `Emitida`, compromiso por revisar y beca activa cancelable, sin duplicar registros al ejecutarse dos veces.

#### Scenario: Siembra completa e idempotente de Área 3

- **WHEN** se ejecuta la siembra de Área 3 dos veces consecutivas sobre una base migrada
- **THEN** existen exactamente el programa `Vigente`, el donante y aporte, la universidad con convenio, la oferta `Emitida`, el compromiso pendiente y la beca cancelable sin filas duplicadas

### Requirement: Semilla idempotente de negocio para Área 1 (Postulaciones y Documentación)

La herramienta `Ascenso.Demo.Areas123` MUST sembrar en `ascenso_postulacion` el perfil de `postulante.demo` cifrado con `CifradorAesGcm`, un ciclo abierto y postulaciones en `EnPreparacion`, `Recibida`, `EnVerificacion`, `EnEvaluacion` y `NoElegible` con documentos aprobados y rechazados.

#### Scenario: Descifrado y estados oficiales de Área 1

- **WHEN** se ejecuta la siembra y posterior verificación de Área 1
- **THEN** `IngresoFamiliarCifrado` e `IntegrantesCifrado` se descifran correctamente con `CifradorAesGcm` y existen las postulaciones y documentos en los estados oficiales requeridos

### Requirement: Semilla idempotente de negocio para Área 2 (Evaluación, Comité, Ranking y Lista de espera)

La herramienta `Ascenso.Demo.Areas123` MUST sembrar en `ascenso_evaluacion` el comité evaluador con `evaluador1.demo` (Jefatura) y `evaluador2.demo`, una rúbrica cuyos pesos suman 100 %, evaluaciones con discrepancia y un ciclo consolidado con `Ranking` emitido y `ListaDeEspera` `Vigente`.

#### Scenario: Consistencia del comité, rúbrica y ranking de Área 2

- **WHEN** se ejecuta la siembra dos veces y se corre la verificación de Área 2
- **THEN** los pesos de la rúbrica suman exactamente `100`, existen evaluaciones con discrepancia y el ranking y la lista de espera `Vigente` quedan sin duplicados

### Requirement: Modos aislado, local y verificador sin exposición de secretos

`sembrar-areas1-2-3-demo.ps1` y `verificar-areas1-2-3-demo.ps1` MUST soportar `-Aislado` (PostgreSQL 16 desechable con doble carga y verificación), `-DemoLocal` (con `-WhatIf` y lectura tolerante a claves duplicadas en `.env`) y `-Verificar` (solo lectura), sin imprimir credenciales ni claves.

#### Scenario: Ejecución aislada y lectura segura de entorno

- **WHEN** se ejecuta `sembrar-areas1-2-3-demo.ps1 -Aislado` o se lee un `.env` con claves duplicadas
- **THEN** el entorno desechable migra las 3 bases (incluyendo `__historial_migraciones` en Evaluación), siembra dos veces, verifica todo con código de salida `0` y no imprime secretos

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
