# exportacion-para-auditoria Specification

## Purpose

Generar para auditorías externas el paquete con el uso de fondos y los documentos de soporte de un programa y periodo (Área 6, HU-72).

## Requirements

### Requirement: Contenido del paquete de auditoría
Para el programa (uno o todos) y el periodo o rango de fechas elegidos, el sistema MUST generar un archivo comprimido con el resumen financiero (total, comprometido, desembolsado y disponible), la lista de desembolsos, los aportes por donante y los documentos de soporte (comprobantes, cartas de otorgamiento, convenios y actas del comité). (RF-36, HU-72 pasos 1 y 4, CA-72.1)

#### Scenario: CA-72.1 Programa con veinte desembolsos
- **GIVEN** un programa con 20 desembolsos en 2026-2
- **WHEN** el Administrador financiero exporta ese programa y periodo
- **THEN** el archivo contiene el resumen financiero, la lista de 20 desembolsos con sus comprobantes, las cartas de otorgamiento, los convenios con universidades y las actas del comité

#### Scenario: Rango de fechas
- **GIVEN** desembolsos en enero y febrero de 2027
- **WHEN** el Administrador exporta el rango del 2027-01-01 al 2027-01-31
- **THEN** la lista de desembolsos contiene solo los de enero

### Requirement: Vista previa antes de confirmar
Antes de generar, el sistema MUST mostrar qué incluirá el paquete y la cantidad estimada de documentos, y MUST generar solo después de la confirmación. (HU-72 pasos 2 y 3)

#### Scenario: Estimación
- **GIVEN** el Administrador eligió programa y periodo
- **WHEN** revisa la exportación antes de confirmar
- **THEN** ve las secciones que incluirá y la cantidad estimada de documentos
- **AND** el paquete no se genera hasta que confirma

### Requirement: Generación en segundo plano
El sistema MUST generar el paquete en segundo plano sin bloquear la plataforma, guardarlo en el servicio de archivos de la Fundación, avisar al solicitante con un enlace de descarga temporal cuando esté listo y registrar ExportacionParaAuditoriaGenerada. (RNF procesamiento en segundo plano, HU-72 paso 5, CA-72.2)

#### Scenario: CA-72.2 Todos los programas
- **GIVEN** una exportación de todos los programas
- **WHEN** el Administrador la confirma
- **THEN** el paquete se genera sin bloquear la plataforma
- **AND** el Administrador recibe el aviso con el enlace al terminar

### Requirement: Sin datos para los filtros
Si no hay desembolsos ni aportes para los filtros, el sistema MUST NOT generar archivo y MUST informar "No existen registros para los filtros seleccionados". (HU-72 FA-1, CA-72.3)

#### Scenario: CA-72.3 Periodo sin movimientos
- **GIVEN** un periodo sin desembolsos ni aportes
- **WHEN** el Administrador solicita la exportación
- **THEN** no se genera archivo
- **AND** se informa "No existen registros para los filtros seleccionados"

### Requirement: Documento no disponible
Si un documento no se puede recuperar del servicio de archivos, el sistema MUST generar el paquete igual, incluir la lista de documentos faltantes y avisar al solicitante. (HU-72 FA-2)

#### Scenario: FA-2 Comprobante perdido
- **GIVEN** un comprobante de desembolso que no se puede recuperar
- **WHEN** se genera el paquete
- **THEN** el paquete se genera con una lista de documentos faltantes que incluye ese comprobante
- **AND** el Administrador recibe el aviso

### Requirement: Datos protegidos en el paquete
El paquete MUST NOT contener datos socioeconómicos de postulantes ni números de cuenta completos; los destinatarios de desembolsos MUST aparecer enmascarados y las cuentas solo con sus últimos 4 dígitos. (HU-72 FA-3, CA-72.4)

#### Scenario: CA-72.4 Revisión del paquete
- **GIVEN** un paquete de auditoría generado
- **WHEN** se revisa su contenido
- **THEN** no contiene ingresos familiares ni números de cuenta completos
- **AND** las cuentas aparecen solo con sus últimos 4 dígitos

### Requirement: Enlace de descarga temporal
El enlace de descarga MUST vencer a los 7 días (configurable); vencido, el solicitante MUST poder regenerar la exportación con los mismos filtros. (HU-72 FA-4)

#### Scenario: FA-4 Enlace vencido
- **GIVEN** un paquete generado hace 8 días
- **WHEN** el Administrador abre el enlace
- **THEN** el enlace no funciona y el sistema ofrece regenerar la exportación

### Requirement: Trazabilidad y acceso de la exportación
Solo el Administrador financiero y la Dirección, con sesión verificada en dos pasos, MUST poder exportar para auditoría, y cada exportación MUST registrarse en la bitácora con quién, cuándo y con qué filtros. (RN-03, RN-12, CA-72.5)

#### Scenario: CA-72.5 Exportación registrada
- **GIVEN** una exportación generada
- **WHEN** se consulta la bitácora
- **THEN** existe ExportacionParaAuditoriaGenerada con el usuario, la fecha y hora y los filtros

#### Scenario: Coordinador sin permiso
- **GIVEN** un Coordinador de programa
- **WHEN** intenta exportar para auditoría externa
- **THEN** el sistema le niega el acceso

### Requirement: Paquetes ZIP de auditoría en Firebase Storage sin tabla bytea y purga remota

The system MUST store, download, and purge expired external audit ZIP packages through `IAlmacenDeArchivos` using sanitized keys without the `reporteria.paquete_de_auditoria` `bytea` table, marking exports as failed if saving fails and responding HTTP 503 on storage errors or 410 when missing.

#### Scenario: Generación, descarga y purga de paquetes ZIP mediante IAlmacenDeArchivos
- **WHEN** se completa una exportación de auditoría, se descarga su paquete ZIP y posteriormente vence su enlace
- **THEN** se guarda y lee bajo `reporteria/auditoria/{exportacionId}.zip`, la migración elimina `reporteria.paquete_de_auditoria`, y `PurgarVencidos` elimina el objeto remoto vía `EliminarAsync`

#### Scenario: Fallo del almacén al guardar marca fallida la exportación y al descargar responde 503
- **WHEN** `IAlmacenDeArchivos.GuardarAsync` falla al completar un paquete o `ObtenerAsync` falla al descargar
- **THEN** la exportación nunca queda `Generada` sin archivo guardado, el fallo de lectura devuelve HTTP `503`, y un objeto ausente devuelve HTTP `410`

### Requirement: Descarga HTTP real de documentos de soporte con política fail-soft
`Ascenso.Reporteria` SHALL replace `RecuperadorDeDocumentosNoDisponible` with an HTTP adapter routing each `TiposDeDocumento` entry to Areas 2, 3, or 4 (`GET /internos/auditoria/documentos/{documentoId}`) using `reporteria-auditoria` M2M tokens. Outside `Development`, `DocumentosDeAuditoria:UsarSimulado` MUST remain prohibited. Failures MUST preserve fail-soft ZIP generation via `faltantes.csv`.

#### Scenario: Descarga exitosa enrutada por tipo de documento con JWT M2M
- **WHEN** se arma un paquete de auditoría con comprobantes (Área 4), cartas o convenios (Área 3) y actas o casos límite (Área 2)
- **THEN** Reportería consulta el servicio dueño correspondiente con `Authorization: Bearer`, sanea el nombre de `Content-Disposition` e incluye cada archivo en el ZIP

#### Scenario: Error HTTP o documento faltante no aborta el paquete ZIP
- **WHEN** un servicio dueño responde `404`, `401`, `403`, `5xx`, timeout o falta la URL configurada para ese tipo de documento
- **THEN** Reportería anota el documento en `faltantes.csv` con un motivo distinguible y completa la exportación en estado `Generada` si existen movimientos
