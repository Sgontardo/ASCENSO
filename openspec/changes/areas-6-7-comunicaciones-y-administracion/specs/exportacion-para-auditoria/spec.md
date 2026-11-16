# Spec Delta: exportacion-para-auditoria

## Purpose

Generar en un solo paquete, en segundo plano, la información de uso de fondos de un programa y periodo para entes reguladores o auditorías externas, sin exponer datos personales sensibles (RF-36; HU-72).

## ADDED Requirements

### Requirement: Contenido del paquete de auditoría
Para el programa (uno o todos) y el periodo o rango de fechas elegidos, el sistema MUST generar un archivo comprimido con el resumen financiero (total, comprometido, desembolsado y disponible), la lista de desembolsos, los aportes por donante y los documentos de soporte. (RF-36, CA-72.1)

#### Scenario: Programa con veinte desembolsos
- **GIVEN** un programa con 20 desembolsos en 2026-2
- **WHEN** el Administrador financiero exporta ese programa y periodo
- **THEN** el archivo contiene el resumen financiero, la lista de 20 desembolsos con sus comprobantes, las cartas de otorgamiento, los convenios con universidades y las actas del comité

### Requirement: Vista previa antes de confirmar
Antes de generar, el sistema MUST mostrar qué incluirá el paquete y la cantidad estimada de documentos. (HU-72 paso 2)

#### Scenario: Estimación
- **GIVEN** el Administrador eligió programa y periodo
- **WHEN** revisa la exportación antes de confirmar
- **THEN** ve las secciones que incluirá y la cantidad estimada de documentos

### Requirement: Generación en segundo plano
El sistema MUST generar el paquete en segundo plano sin bloquear la plataforma y MUST avisar al solicitante con un enlace de descarga temporal cuando esté listo. (RNF procesamiento en segundo plano, CA-72.2)

#### Scenario: Todos los programas
- **GIVEN** una exportación de todos los programas
- **WHEN** el Administrador la confirma
- **THEN** el paquete se genera sin bloquear la plataforma y el Administrador recibe el aviso con el enlace al terminar

### Requirement: Sin datos para los filtros
Si no hay desembolsos ni aportes para los filtros, el sistema MUST NOT generar archivo y MUST informar "No existen registros para los filtros seleccionados". (HU-72 FA-1, CA-72.3)

#### Scenario: Periodo sin movimientos
- **GIVEN** un periodo sin desembolsos ni aportes
- **WHEN** el Administrador solicita la exportación
- **THEN** no se genera archivo y se informa el motivo

### Requirement: Datos protegidos en el paquete
El paquete MUST NOT contener datos socioeconómicos de postulantes ni números de cuenta completos; los destinatarios de desembolsos MUST aparecer enmascarados y las cuentas con sus últimos 4 dígitos. (HU-72 FA-3, CA-72.4)

#### Scenario: Revisión del paquete
- **GIVEN** un paquete de auditoría generado
- **WHEN** se revisa su contenido
- **THEN** no contiene ingresos familiares ni números de cuenta completos

### Requirement: Documento no disponible
Si un documento no se puede recuperar del servicio de archivos, el sistema MUST generar el paquete igual, incluir la lista de documentos faltantes y avisar al solicitante. (HU-72 FA-2)

#### Scenario: Comprobante perdido
- **GIVEN** un comprobante de desembolso que no se puede recuperar
- **WHEN** se genera el paquete
- **THEN** el paquete se genera con una lista de documentos faltantes que incluye ese comprobante
- **AND** el Administrador recibe el aviso

### Requirement: Enlace de descarga temporal
El enlace de descarga MUST vencer a los 7 días (configurable); vencido, el solicitante MUST poder regenerar la exportación. (HU-72 FA-4)

#### Scenario: Enlace vencido
- **GIVEN** un paquete generado hace 8 días
- **WHEN** el Administrador abre el enlace
- **THEN** el enlace no funciona y el sistema ofrece regenerar la exportación

### Requirement: Trazabilidad y acceso de la exportación
Solo el Administrador financiero y la Dirección MUST poder exportar para auditoría, y cada exportación MUST registrarse en la bitácora con quién, cuándo y filtros. (HU-72, CA-72.5)

#### Scenario: Exportación registrada
- **GIVEN** una exportación generada
- **WHEN** se consulta la bitácora
- **THEN** existe ExportacionParaAuditoriaGenerada con el usuario, la fecha y hora y los filtros

#### Scenario: Coordinador sin permiso
- **GIVEN** un Coordinador de programa
- **WHEN** intenta exportar para auditoría externa
- **THEN** el sistema le niega el acceso
