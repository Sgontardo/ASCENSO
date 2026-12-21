# reporte-institucional Specification

## Purpose

Dar a la Dirección el consolidado institucional de postulaciones, becas y fondos, con filtros y exportación (Área 6, HU-69).

## Requirements

### Requirement: Totales consolidados
El sistema MUST mostrar, para todos los programas, el total de postulaciones por estado, los becarios con beca Activa o Renovada, el presupuesto gestionado (suma de aportes) y el presupuesto desembolsado, para el periodo actual por defecto. (RF-34, HU-69 paso 2, CA-69.1)

#### Scenario: CA-69.1 Doce programas
- **GIVEN** 12 programas con actividad en 2026-2, que es el periodo actual
- **WHEN** la Dirección abre el consolidado institucional
- **THEN** ve las postulaciones por estado, los becarios activos, el presupuesto gestionado y el desembolsado de los 12 programas

### Requirement: Filtros y agrupaciones
El sistema MUST permitir filtrar y agrupar el consolidado por periodo académico, universidad, carrera y programa, y recalcular los totales con esos criterios. (RF-34, HU-69 pasos 3 y 4, CA-69.2)

#### Scenario: CA-69.2 Filtro por carrera
- **GIVEN** becarios de Ingeniería Informática en tres universidades
- **WHEN** la Dirección filtra por carrera Ingeniería Informática
- **THEN** los totales corresponden solo a esa carrera en todas las universidades

#### Scenario: Periodo anterior
- **GIVEN** el periodo 2025-2 en estado Anterior
- **WHEN** la Dirección filtra por 2025-2
- **THEN** obtiene los totales de ese periodo

#### Scenario: Agrupar por universidad
- **GIVEN** becarios activos en tres universidades
- **WHEN** la Dirección agrupa por universidad
- **THEN** ve una fila de totales por cada universidad

### Requirement: Sin afectar las operaciones diarias
El sistema MUST resolver el consolidado sobre datos de consulta separados de las operaciones, sin degradar el tiempo de respuesta de postulaciones, evaluaciones ni desembolsos, aun cuando la consulta abarque todos los periodos y programas. (RN-23, HU-69 FA-1, CA-69.3)

#### Scenario: CA-69.3 Consulta grande en horario pico
- **GIVEN** una ventana de postulación abierta con postulantes enviando postulaciones
- **WHEN** la Dirección consulta el consolidado de todos los periodos y programas
- **THEN** el tiempo de respuesta del envío de postulaciones no se degrada

### Requirement: Fecha de actualización visible
El consolidado MUST indicar la fecha y hora de los datos que muestra. (HU-69 paso 2, CA-69.4)

#### Scenario: CA-69.4 Vista abierta
- **GIVEN** la Dirección en el consolidado institucional
- **WHEN** se muestran los totales
- **THEN** la vista indica la fecha y hora de actualización de los datos

### Requirement: Sin datos para los filtros
Si los filtros no tienen datos, el sistema MUST mostrar los totales en cero y conservar los filtros. (HU-69 FA-2)

#### Scenario: FA-2 Universidad sin becarios en el periodo
- **GIVEN** una universidad sin postulantes ni becarios en 2026-2
- **WHEN** la Dirección filtra por esa universidad y 2026-2
- **THEN** los totales aparecen en cero y los filtros se conservan

### Requirement: Exportación del consolidado
El sistema MUST permitir exportar la vista en CSV o PDF; si la exportación tarda, MUST generarla en segundo plano y notificar al usuario cuando esté lista. Cada exportación MUST registrarse como ReporteInstitucionalExportado con quién, cuándo y con qué filtros. (HU-69 paso 4, FA-1)

#### Scenario: Exportación en CSV
- **GIVEN** la Dirección con el consolidado de 2026-2 filtrado por programa
- **WHEN** lo exporta en CSV
- **THEN** recibe el archivo con los totales mostrados
- **AND** se registra ReporteInstitucionalExportado con sus filtros

#### Scenario: FA-1 Exportación grande
- **GIVEN** una exportación de todos los periodos y programas
- **WHEN** la Dirección la solicita en PDF
- **THEN** el archivo se genera en segundo plano
- **AND** la Dirección recibe un aviso al terminar

### Requirement: Acceso solo para Dirección
Solo la Dirección, con sesión verificada en dos pasos, MUST acceder al consolidado institucional; un Coordinador o un Administrador financiero MUST recibir acceso denegado. (RN-12, HU-69 FA-3, CA-69.5)

#### Scenario: CA-69.5 Coordinador intenta abrirlo
- **GIVEN** un Coordinador de programa
- **WHEN** intenta abrir el consolidado institucional
- **THEN** el sistema le niega el acceso

#### Scenario: FA-3 Administrador financiero
- **GIVEN** un Administrador financiero
- **WHEN** llama directamente al servicio del consolidado institucional
- **THEN** el servidor le niega el acceso

### Requirement: Exportaciones institucionales en Firebase Storage sin tabla bytea

The system MUST store and retrieve institutional CSV/PDF export files through `IAlmacenDeArchivos` using sanitized keys without the `reporteria.archivo_de_reporte_institucional` `bytea` table, failing closed with HTTP 503 on synchronous errors and marking background exports as failed if saving fails.

#### Scenario: Exportación CSV y PDF guardada y descargada vía IAlmacenDeArchivos
- **WHEN** se genera y descarga una exportación institucional en CSV o PDF
- **THEN** se persiste y recupera bajo la clave `reporteria/institucional/{exportacionId}` y la migración elimina la tabla `reporteria.archivo_de_reporte_institucional`

#### Scenario: Fallo del almacén devuelve 503 en exportación síncrona o marca fallida la exportación en segundo plano
- **WHEN** `IAlmacenDeArchivos.GuardarAsync` falla al armar una exportación o `LeerAsync` falla al descargar
- **THEN** no se marca la exportación como `Lista`, el flujo síncrono responde HTTP `503` (el trabajo en segundo plano la marca fallida), y si el archivo no existe al descargar responde `404`
