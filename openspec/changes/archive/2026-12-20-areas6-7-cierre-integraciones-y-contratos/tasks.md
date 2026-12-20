# Tasks — Cierre de integraciones y contratos de las Áreas 6 y 7

En cada grupo, escribir primero las pruebas que fallan (TDD: rojo → verde → refactor).

## 1. Desactivación de usuarios (HU-64, HU-75)

- [x] 1.1 Comunicaciones: pruebas y manejador de `UsuarioDesactivado` que anula los plazos `RevisionDelComite` del usuario (escenario "Evaluador desactivado").
  - [x] 1.1.1 Escribir pruebas que fallan: anula todos los plazos `RevisionDelComite` `Pendiente` del usuario, no toca plazos de otros responsables ni otros tipos, no falla sin plazos, es idempotente con evento duplicado y descarta payload sin `usuarioId`.
  - [x] 1.1.2 Extender la capa anticorrupción/repositorio de plazos para reconocer `UsuarioDesactivado` y localizar los plazos del comité pendientes del responsable.
  - [x] 1.1.3 Implementar la anulación mediante `Plazo.Anular` en la misma transacción, conservando bitácora y outbox (`PlazoAnulado`).
  - [x] 1.1.4 Verificar que los plazos anulados no generan avisos ni recordatorios posteriores y que un evento repetido no vuelve a escribir.
  - [x] 1.1.5 Ejecutar `dotnet test src/Comunicaciones/Ascenso.Comunicaciones.sln` y actualizar el checkbox `1.1` al terminar.
- [ ] 1.2 Acordar con el Área 2 que Evaluación consuma `UsuarioDesactivado` y anule las evaluaciones pendientes con aviso al Coordinador; prueba de CA-75.5 de punta a punta.

## 2. Contactos y lote de asignación (HU-62, HU-64 a HU-66)

- [ ] 2.1 Adaptador HTTP de contactos hacia `/internos/usuarios/{id}/contacto` de Administración, con JWT de servicio; directorio simulado solo en `Development`.
- [ ] 2.2 Acordar con las Áreas 1 y 3 la consulta de contacto de postulantes, becarios y coordinadores.
- [ ] 2.3 Agrupar el aviso al comité por `loteId` cuando venga en `EvaluadorAsignado`; mantener la ventana de 1 minuto para eventos sin lote.

## 3. Eventos del Área 5 (HU-63, HU-68)

- [ ] 3.1 Acordar con el Área 5 `PeriodoDeReporteAbierto`, `ReporteAcademicoEntregado`, `VentanaDeRenovacionAbierta`, `RenovacionSolicitada` y `RendimientoAcademicoRegistrado`.
- [ ] 3.2 Comunicaciones: abrir, cumplir y anular los plazos del reporte académico y de la renovación; pruebas de CA-63.4, CA-63.5 y "Renovación ya solicitada".
- [ ] 3.3 Comunicaciones: anular los plazos del becario con `BecaRevocada`.
- [ ] 3.4 Reportería: proyectar el promedio académico para el reporte de impacto.

## 4. Segundo factor, permisos y bitácora en todas las áreas (HU-70, HU-74, HU-77)

- [ ] 4.1 Entregar a las Áreas 1 a 5 el middleware de dos pasos y el cliente de `/internos/autorizacion/decidir`; prueba de CA-74.1 y CA-74.4 en Desembolsos y Gestión de Becas.
- [ ] 4.2 Acordar con las Áreas 1 y 2 la proyección por permiso de CA-77.3, CA-77.7 y CA-77.8.
- [ ] 4.3 Pedir a Programas, Desembolsos y Gestión de Becas que publiquen `RegistroDeBitacora`; prueba de consolidación con un evento de cada uno.
- [ ] 4.4 Lista definitiva de permisos de las Áreas 1 a 5 (D-A7-08).

## 5. Almacenamiento de archivos (HU-65, HU-68, HU-72)

- [ ] 5.1 Adaptador `IAlmacenDeArchivos` con Firebase Storage y doble en memoria para `Development`.
- [ ] 5.2 Mover adjuntos de consultas, PDF de impacto y paquetes de auditoría al adaptador; migraciones que quitan las columnas `bytea`.
- [ ] 5.3 Acordar con las Áreas 2, 3 y 4 el contrato de documentos de soporte del paquete de auditoría.

## 6. Pendientes propios (HU-62, HU-66, HU-78, HU-79)

- [ ] 6.1 Adaptador `ICanalSms` y prueba de FA-3 de la HU-62.
- [ ] 6.2 Feriados en `CalendarioDeDiasHabiles`.
- [ ] 6.3 Consulta de uso de un periodo en las Áreas 1, 3 y 5 (CA-78.6) y prueba de CA-78.4 con el Área 5.
- [ ] 6.4 Prueba de concurrencia de dos activaciones simultáneas del calendario.
- [ ] 6.5 Búsqueda del postulante para declarar un conflicto (nombre, cédula y programa), con el Área 1.
- [ ] 6.6 Prueba propia de FA-3 de la HU-73 (enlace de verificación vencido).

## 7. Pruebas de carga

- [ ] 7.1 CA-62.2: 5.000 notificaciones de un cierre de ciclo sin degradar la API.
- [ ] 7.2 CA-69.3: consulta grande del consolidado mientras se envían postulaciones.
- [ ] 7.3 CA-80.5: panel abierto en alta carga; CA-80.6 (reconexión) con el portal.

## 8. Cierre

- [ ] 8.1 Ejecutar `openspec validate areas6-7-cierre-integraciones-y-contratos --strict`.
- [ ] 8.2 Actualizar la sección "Pendiente" del README de cada servicio y archivar el change.
