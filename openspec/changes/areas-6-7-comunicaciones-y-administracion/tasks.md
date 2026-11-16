# Tasks

## 1. Base de la solución y núcleo compartido

- [ ] 1.1 Crear la solución con los proyectos `SharedKernel` y, por cada contexto (Comunicaciones, Reporteria, Auditoria, IdentidadYAcceso, CalendarioAcademico), `Dominio`, `Aplicacion`, `Infraestructura` y `Api`, y verificar que compila con `dotnet build`
- [ ] 1.2 Agregar pruebas de arquitectura (NetArchTest) que fallen si un `Dominio` referencia `Infraestructura` u otro módulo, y verificar que pasan
- [ ] 1.3 Implementar en `SharedKernel` los VO comunes (`Actor`, `EntidadAfectada`, `ReferenciaDeExpediente`, `ReferenciaDeArchivo`, `CodigoDePeriodo`, ids) e `IReloj`, con pruebas unitarias de validación
- [ ] 1.4 Implementar el outbox por módulo y su despachador en segundo plano con deduplicación por `eventoId`, y verificar con una prueba de integración que un evento se entrega una sola vez aunque se despache dos veces
- [ ] 1.5 Configurar el adaptador `IAlmacenDeArchivos` sobre la cuenta Firebase existente y verificar con una prueba de integración que guarda, obtiene y genera un enlace temporal

## 2. Bitácora de auditoría (spec `bitacora-de-auditoria`)

- [ ] 2.1 Crear la tabla `auditoria.registro_bitacora` con permisos solo `INSERT`/`SELECT` y disparador que rechaza `UPDATE`/`DELETE`, y verificar con una prueba que un `UPDATE` falla
- [ ] 2.2 Implementar `RegistroDeBitacora`, `PoliticaDeEnmascaramiento` y la lista de acciones que exigen justificación, con pruebas de los escenarios "Justificación obligatoria" y "Datos sensibles en la bitácora"
- [ ] 2.3 Implementar `IBitacora.Registrar` en la unidad de trabajo con `SelladorDeBitacora` (secuencia + hash encadenado) y verificar el escenario "Falla al guardar el registro" (la decisión no se confirma)
- [ ] 2.4 Implementar el registro de `IntentoDeAlteracionDeBitacora` y el trabajo diario `VerificadorDeIntegridad`, y verificar el escenario "Alteración directa en la base de datos"
- [ ] 2.5 Implementar la búsqueda (filtros, orden, alcance por rol) y la exportación CSV/PDF con `BitacoraExportada`, y verificar los escenarios de "Búsqueda en la bitácora" y "Alcance de la consulta de la bitácora"
- [ ] 2.6 Publicar el contrato `IBitacora` para las Áreas 1–5 con un ejemplo de uso en `docs/ddd/areas-6-7/06-bc-auditoria-y-cumplimiento.md` y verificar que el ejemplo compila

## 3. Calendario académico (spec `calendario-academico`)

- [ ] 3.1 Implementar el agregado `CalendarioAcademico` (crear, editar, eliminar, activar, primer periodo) con pruebas unitarias de I-CA1 a I-CA4 y de cada escenario del spec
- [ ] 3.2 Implementar los casos de uso y el puerto `IConsultaDeUsoDePeriodo`, y verificar "Periodo con programa ligado"
- [ ] 3.3 Programar los trabajos diarios de cambio de periodo y de aviso de periodo siguiente faltante, y verificar con reloj fijo "Cambio automático" y "Sin periodo siguiente"
- [ ] 3.4 Publicar el servicio abierto (periodo actual, por código, lista) y `PeriodoActualCambiado`, y verificar con una prueba de contrato que la renovación pendiente de un consumidor de prueba no se cancela

## 4. Cuentas y autenticación (spec `cuentas-y-autenticacion`)

- [ ] 4.1 Configurar Keycloak: política de contraseña (10 caracteres, letras y números), verificación de correo con vencimiento de 24 h, bloqueo a los 5 intentos por 15 minutos, TOTP obligatorio para grupos internos; verificar con pruebas de integración en contenedor
- [ ] 4.2 Implementar el agregado `Usuario` y la ACL `IProveedorDeIdentidad` (traducción de usuarios y eventos de Keycloak), con pruebas unitarias de la máquina de estados
- [ ] 4.3 Implementar crear cuenta, verificar correo, recuperar contraseña y asignación del rol Becario al aceptar una oferta, y verificar los escenarios del spec
- [ ] 4.4 Implementar la exigencia de segundo factor por clase de usuario en el servidor y verificar "Sin segundo factor en finanzas" y "Llamada directa al servidor"

## 5. Tipos de usuario y control de acceso (specs `tipos-de-usuario`, `control-de-acceso`)

- [ ] 5.1 Definir la lista fija de permisos y sembrar los tipos base y el catálogo de incompatibilidades, y verificar con una prueba que ningún tipo base viola RD-24
- [ ] 5.2 Implementar el agregado `TipoDeUsuario` (crear, cambiar permisos con conteo de afectados, eliminar, Dirección protegida, segundo factor obligatorio) con pruebas de cada escenario de `tipos-de-usuario`
- [ ] 5.3 Implementar `ServicioDeAutorizacion` (sesión, segundo factor, permiso, alcance, propiedad, conflicto, responsable alterno, campos visibles) con pruebas unitarias de cada escenario de `control-de-acceso`
- [ ] 5.4 Implementar la caché de autorización invalidada por eventos y verificar "Programa retirado en la misma sesión" y "Permiso agregado"
- [ ] 5.5 Implementar `AccesoDenegado` con respuesta uniforme y `DetectorDeAccesosDenegados`, y verificar "Inexistente y fuera de alcance" y "Diez rechazos"

## 6. Usuarios internos (spec `usuarios-internos`)

- [ ] 6.1 Implementar alta de usuario interno y de evaluador externo con invitación, y verificar "Administrador financiero nuevo", "Correo de un becario" y "Evaluador externo fuera de su alcance"
- [ ] 6.2 Implementar cambio de tipo y alcance, desactivación (cierre de sesiones), reactivación y restablecimiento del segundo factor, y verificar sus escenarios
- [ ] 6.3 Implementar `GuardianDeDireccion` y verificar "Último usuario de Dirección"
- [ ] 6.4 Publicar `UsuarioDesactivado` y verificar con el Área 2 que las evaluaciones Asignadas o En borrador quedan Anuladas ("Evaluación en borrador")

## 7. Conflictos de interés (spec `conflictos-de-interes`)

- [ ] 7.1 Implementar los agregados `ConflictoDeInteres` y `ResponsableAlterno` con pruebas de irreversibilidad, duplicados y vigencia en ciclos siguientes
- [ ] 7.2 Implementar declarar conflicto (búsqueda sin abrir expediente, confirmación, descarte de lo no confirmado) y asignar responsable alterno, y verificar los escenarios del spec
- [ ] 7.3 Exponer el comando al Área 2 para la HU-17 y verificar "Evaluador declara conflicto"

## 8. Notificaciones (spec `notificaciones`)

- [ ] 8.1 Implementar el catálogo de notificaciones y el traductor de eventos (ACL) con una prueba por cada evento del catálogo de `docs/ddd/areas-6-7/09` §3
- [ ] 8.2 Implementar el agregado `Notificacion` (contenido, entregas, estados, idempotencia) con pruebas de I-N1 a I-N5
- [ ] 8.3 Implementar el envío en segundo plano por lotes, reintentos y destinatario sin correo, y verificar "Cierre de ciclo masivo" (5.000 notificaciones) y "Correo que rebota"
- [ ] 8.4 Implementar el centro de notificaciones en tiempo real y marcar como leída, y verificar "Becario conectado" con una prueba de extremo a extremo
- [ ] 8.5 Implementar el aviso agrupado de asignaciones al comité y verificar "Ocho asignaciones en un lote"

## 9. Recordatorios (spec `recordatorios`)

- [ ] 9.1 Implementar el agregado `Plazo` y los manejadores que lo abren, cumplen y anulan según la tabla de `docs/ddd/areas-6-7/04` §4, con una prueba por fila
- [ ] 9.2 Implementar `PoliticaDeComunicacion` (antelaciones, canales, tiempo sin respuesta) y su configuración por el Coordinador responsable, y verificar "Cambio de antelación"
- [ ] 9.3 Implementar el trabajo diario de recordatorios y verificar con reloj fijo "Antelación por defecto", "Oferta respondida antes del segundo recordatorio", "Plazo corto" y "Proceso reanudado"
- [ ] 9.4 Implementar los recordatorios al comité (72 h, 24 h con copia) y verificar sus escenarios

## 10. Consultas (spec `consultas`)

- [ ] 10.1 Implementar el agregado `Consulta` (estados, mensajes, idempotencia por id de cliente, derivación) con pruebas de I-C1 a I-C6
- [ ] 10.2 Implementar los casos de uso con autorización de expediente propio, alcance y conflicto, y verificar "Expediente ajeno" y "Coordinador con conflicto"
- [ ] 10.3 Implementar la bandeja del Coordinador, el canal en tiempo real y los adjuntos en Firebase, y verificar "Dos pantallas abiertas" con una prueba de extremo a extremo
- [ ] 10.4 Implementar el detector de consultas sin respuesta en días hábiles y verificar "Tres días hábiles sin respuesta"

## 11. Consentimiento y reporte de impacto (specs `consentimiento-de-presentacion`, `reporte-de-impacto`)

- [ ] 11.1 Implementar el agregado `ConsentimientoDePresentacion` con pruebas de I-CO1 a I-CO6 y de cada escenario del spec
- [ ] 11.2 Implementar `ProyeccionDeImpactoPorDonante` alimentada por eventos y verificar con eventos de prueba el escenario "Donante con dos programas"
- [ ] 11.3 Implementar `PoliticaDeAnonimizacion` (exclusión de datos sensibles, grupos pequeños con supresión complementaria) con pruebas de "Carrera con dos becarios"
- [ ] 11.4 Implementar `ReporteDeImpacto` (vista previa, PDF, guardado, envío, sin correo, sin datos) y verificar sus escenarios y el tiempo menor a 2 minutos con 3 programas
- [ ] 11.5 Implementar la programación del envío periódico al cierre de periodo y verificar "Cierre de periodo"

## 12. Consolidado institucional y panel (specs `reporte-institucional`, `panel-de-indicadores`)

- [ ] 12.1 Implementar `ProyeccionInstitucional` y verificar "Doce programas", "Filtro por carrera" y "Periodo anterior"
- [ ] 12.2 Implementar la exportación en segundo plano del consolidado y verificar "Exportación grande"
- [ ] 12.3 Implementar `ProyeccionDeIndicadores` con pruebas de los cuatro indicadores ("Conteo de activos", "Cuatro de diez", "Programa con desembolsos", "Becario activo que no cumple", "Beca concluida")
- [ ] 12.4 Implementar el empuje en tiempo real del panel y la reconexión, y verificar "Desembolso pagado" y "Caída de la conexión" con una prueba de extremo a extremo
- [ ] 12.5 Medir con una prueba de carga que consultar el consolidado y el panel no degrada el envío de postulaciones ("Consulta grande en horario pico", "Alta carga")

## 13. Exportación para auditoría externa (spec `exportacion-para-auditoria`)

- [ ] 13.1 Implementar el agregado `ExportacionParaAuditoria` y su generación en segundo plano (resumen, desembolsos, aportes, documentos, faltantes), y verificar "Programa con veinte desembolsos" y "Comprobante perdido"
- [ ] 13.2 Implementar enmascaramiento, enlace temporal de 7 días y regeneración, y verificar "Revisión del paquete" y "Enlace vencido"

## 14. Integración con las Áreas 1 a 5

- [ ] 14.1 Acordar con cada dueño de área los eventos y campos de `docs/ddd/areas-6-7/09` §4 y dejar el acuerdo escrito en `docs/ddd/areas-6-7/13-decisiones-y-pendientes.md`
- [ ] 14.2 Verificar con pruebas de contrato que cada área llama `IBitacora.Registrar` y `ServicioDeAutorizacion.Autorizar` en sus casos de uso de decisión
- [ ] 14.3 Ejecutar `openspec validate areas-6-7-comunicaciones-y-administracion --strict` y una prueba de extremo a extremo del flujo "revocar beca" (autorización → bitácora → notificación → panel) y verificar que ambos pasan

## Workflow follow-up

- Revisar las decisiones marcadas "Validar" en `docs/ddd/areas-6-7/13-decisiones-y-pendientes.md` con el profesor y los dueños de las Áreas 2 y 4.
- Archivar el change con `openspec archive areas-6-7-comunicaciones-y-administracion` cuando esté implementado y revisado.
