## ADDED Requirements

### Requirement: Cálculo del estado financiero por programa
El sistema MUST generar por programa y periodo el presupuesto total, el comprometido, el desembolsado y el disponible, con las fórmulas: desembolsado = pagados menos devueltos; disponible = total − comprometido − desembolsado. MUST desglosar el comprometido por estado de beca y de desembolso, y MUST mostrar la cantidad de becas por estado, los montos liberados por revocación y los desembolsos Fallidos o Devueltos sin resolver, con la fecha y hora de corte. (RF-23, HU-50, RN-04, RN-05)

#### Scenario: CA-50.1 Cálculo
- **GIVEN** un programa con total 50.000, comprometido 20.000 y desembolsado 12.000
- **WHEN** se genera el reporte
- **THEN** muestra disponible 18.000 y el desglose del comprometido

#### Scenario: CA-50.2 Estados considerados
- **GIVEN** una beca Suspendida con 600 sin pagar y una Revocada que liberó 600
- **WHEN** se genera el reporte
- **THEN** el reporte cuenta los 600 de la suspendida como comprometidos y los 600 de la revocada como liberados

#### Scenario: CA-50.3 Devueltos
- **GIVEN** un desembolso Devuelto de 300
- **WHEN** se genera el reporte
- **THEN** no suma en desembolsado y aparece como pendiente de resolver

#### Scenario: Fecha y hora de corte
- **GIVEN** un reporte generado
- **WHEN** se muestra
- **THEN** indica la fecha y la hora de corte de las cifras

### Requirement: Criterios del reporte
El reporte MUST poder generarse para uno o todos los programas, para un periodo y, opcionalmente, filtrado por donante; el filtro por donante MUST mostrar solo los programas que financia ese donante y su aporte frente a lo desembolsado. (HU-50 FA-1, FA-3)

#### Scenario: FA-3 Filtrado por donante
- **GIVEN** un donante que financia dos de cinco programas
- **WHEN** el Administrador financiero filtra por ese donante
- **THEN** el reporte muestra solo esos dos programas y el aporte del donante frente a lo desembolsado

#### Scenario: FA-1 Sin datos
- **GIVEN** unos criterios sin aportes ni becas
- **WHEN** se solicita el reporte
- **THEN** el sistema lo informa y conserva los filtros

### Requirement: Exportación sin datos personales
El sistema MUST permitir exportar el reporte en CSV y PDF, con las mismas cifras en ambos y sin nombres, identificaciones ni datos socioeconómicos de becarios, y MUST pedir elegir el formato si no se eligió. (HU-50 FA-4, RN-22)

#### Scenario: CA-50.4 Exportación
- **GIVEN** un reporte generado
- **WHEN** se exporta en CSV y en PDF
- **THEN** ambos archivos contienen las mismas cifras y ningún nombre ni identificación de becario

#### Scenario: FA-4 Formato no elegido
- **GIVEN** un reporte listo para exportar
- **WHEN** se solicita la exportación sin elegir formato
- **THEN** el sistema pide elegir CSV o PDF

### Requirement: Generación en segundo plano
Si el reporte incluye todos los programas o varios periodos, el sistema MUST generarlo en segundo plano, informar "Generando reporte" y notificar al usuario cuando el archivo esté listo, sin afectar las operaciones de los demás usuarios. (HU-50 FA-2, RNF)

#### Scenario: CA-50.5 Segundo plano
- **GIVEN** un reporte de todos los programas y periodos
- **WHEN** se solicita
- **THEN** se genera en segundo plano y el usuario recibe aviso al terminar

#### Scenario: El reporte no bloquea las operaciones
- **GIVEN** un reporte grande en ejecución
- **WHEN** otro usuario confirma un desembolso
- **THEN** la confirmación responde con normalidad

### Requirement: Acceso por rol
El reporte MUST poder generarlo el Administrador financiero, la Dirección y el Coordinador responsable, todos con verificación en dos pasos; el Coordinador MUST ver solo sus programas. (RN-12, HU-50 FA-5)

#### Scenario: FA-5 Coordinador
- **GIVEN** un Coordinador responsable de un programa
- **WHEN** solicita el reporte de otro programa
- **THEN** se le niega el acceso

#### Scenario: Rol o sesión sin permiso
- **GIVEN** un Becario, un Miembro del comité, o un usuario sin verificación en dos pasos
- **WHEN** solicita el reporte
- **THEN** se le niega el acceso

### Requirement: Bitácora de la exportación
Cada exportación MUST quedar en la bitácora con el usuario, los criterios, el formato y la fecha de corte, mediante ReporteFinancieroExportado. (RN-03, HU-50 Bitácora)

#### Scenario: Registro de la exportación
- **GIVEN** una exportación en CSV
- **WHEN** se genera el archivo
- **THEN** la bitácora contiene ReporteFinancieroExportado con el usuario, los criterios, el formato y la fecha de corte