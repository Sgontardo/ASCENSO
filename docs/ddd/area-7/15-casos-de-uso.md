# 15 · Casos de uso y trazabilidad

Cadena completa: **RF del PRD → HU del equipo → caso de uso (comando) → agregado / bounded context → capability de OpenSpec → requisitos**. Si una fila no tiene requisito, falta algo; si un requisito no tiene fila, sobra algo.

Los casos de uso viven en la capa de aplicación de cada módulo; solo orquestan: autorizan, cargan agregados, llaman a sus métodos, registran en la bitácora y guardan. Ninguna regla de negocio vive aquí.

Ruta de los specs: los specs de OpenSpec se suben con un change por historia de usuario (HU-73 a HU-80), cada uno en su rama `feature/huNN-...` (como en el Área 2), en `openspec/changes/<change-de-la-HU>/specs/<capability>/spec.md`.

## 1. RF → HU → caso de uso → capability

| RF | HU | Casos de uso (comandos / consultas) | Agregado · BC | Capability | Requisitos |
|---|---|---|---|---|---|
| RF-37 (+RF-01) | HU-73 | `CrearCuentaDePostulante`, `VerificarCorreo`, `RestablecerContrasena`, `AsignarRolBecario` | `Usuario` · Identidad y Acceso | `cuentas-y-autenticacion` | Crear cuenta de postulante; Correo ya registrado; Verificación del correo; Bloqueo por intentos fallidos; Recuperar la contraseña; Una sola cuenta para postulante y becario |
| Restricción 2FA, RF-37 | HU-74 | `CompletarSegundoFactor`, `ConfigurarSegundoFactor` | `Usuario` · Identidad y Acceso (+ proveedor) | `cuentas-y-autenticacion` | Segundo factor obligatorio para el personal; Sesión sin segundo factor no opera; Configuración del segundo factor en el primer ingreso; Bloqueo por códigos inválidos |
| RF-37 | HU-75 | `CrearUsuarioInterno`, `CambiarTipoYAlcance`, `DesactivarUsuario`, `ReactivarUsuario`, `RestablecerSegundoFactor` | `Usuario` · Identidad y Acceso | `usuarios-internos` | Alta de usuario interno; Correo de postulante o becario; Evaluador externo con alcance limitado; Sin permisos incompatibles al asignar tipo; Cambio de tipo o alcance inmediato; Desactivar sin borrar; Desactivar a un evaluador con pendientes; Siempre una Dirección activa; Restablecer el segundo factor; Reactivar un usuario |
| RF-37 | HU-76 | `CrearTipoDeUsuario`, `CambiarPermisosDeTipo`, `EliminarTipoDeUsuario` | `TipoDeUsuario`, `CatalogoDeIncompatibilidades` · Identidad y Acceso | `tipos-de-usuario` | Catálogo de tipos de usuario; Permisos incompatibles; Cambio de permisos con confirmación; Aplicación inmediata a los usuarios del tipo; Tipo en uso; Permisos protegidos de la Dirección; Segundo factor en todo tipo interno; Roles externos fijos |
| RF-37 | HU-77 | `Autorizar` (servicio abierto usado por todos) | `ServicioDeAutorizacion` · Identidad y Acceso | `control-de-acceso` | Verificación en el servidor en cada operación; Solo datos propios para postulantes y becarios; Respuesta uniforme al denegar; Datos socioeconómicos protegidos; Puntuaciones de otros evaluadores; Finanzas no modifica rúbricas; Conflicto de interés como fuera de alcance; Alerta por intentos repetidos |
| RF-38 | HU-78 | `CrearPeriodoAcademico`, `EditarPeriodoAcademico`, `EliminarPeriodoAcademico`, `ActivarPeriodoAnticipadamente`, `CambiarPeriodoSegunFecha`, `VerificarPeriodoSiguiente` | `CalendarioAcademico` · Calendario | `calendario-academico` | Crear un periodo académico; Un único periodo actual; Cambio anticipado; Sin interrumpir el trabajo en curso; Periodos anteriores consultables; Editar fechas; Eliminar un periodo; Aviso de periodo siguiente faltante; Primer periodo del calendario |
| RF-39 | HU-79 (+HU-17) | `DeclararConflictoDeInteres`, `AsignarResponsableAlterno` | `ConflictoDeInteres`, `ResponsableAlterno` · Identidad y Acceso | `conflictos-de-interes` | Declarar un conflicto; Exclusión de decisiones; Reasignación del responsable; Declaración de la Dirección; Decisiones en curso al declarar; Declaración irreversible y permanente; Sin declaraciones duplicadas; Registro único compartido con el comité |
| RF-40 | HU-80 | `ConsultarPanelDeIndicadores`, `VerDetalleDeIndicador` | `ProyeccionDeIndicadores` · Panel (en Reportería, Área 6) | `panel-de-indicadores` | Cuatro indicadores clave; Postulantes activos por ciclo; Tasa de aprobación; Presupuesto ejecutado versus disponible; Becarios en riesgo; Actualización en tiempo real; Aislamiento de las operaciones; Reconexión; Filtros y detalle; Acceso al panel |

## 2. Comandos: actor, agregado y eventos

| Comando | Actor | Agregado | Eventos |
|---|---|---|---|
| `CrearCuentaDePostulante` | Postulante | Usuario | `CuentaCreada` |
| `VerificarCorreo` | Postulante (enlace, vence en 24 h) | Usuario | `CorreoVerificado` |
| `IniciarSesion` / `RegistrarIntentoFallido` | Cualquiera (vía proveedor) | Usuario | `CuentaBloqueada` |
| `RestablecerContrasena` | Titular (enlace al correo) | Usuario (proveedor) | `ContrasenaRestablecida` |
| `CompletarSegundoFactor` / `ConfigurarSegundoFactor` | Interno | Usuario (proveedor) | `SesionIniciadaConDosPasos`, `SegundoFactorConfigurado`, `VerificacionEnDosPasosFallida` |
| `AsignarRolBecario` | Sistema (al `OfertaDeBecaAceptada`) | Usuario | `RolBecarioAsignado` |
| `CrearUsuarioInterno` | Dirección | Usuario | `UsuarioInternoCreado` |
| `CambiarTipoYAlcance` | Dirección | Usuario | `PermisosDeUsuarioCambiados` |
| `DesactivarUsuario` / `ReactivarUsuario` | Dirección | Usuario | `UsuarioDesactivado`, `UsuarioReactivado` |
| `RestablecerSegundoFactor` | Dirección | Usuario | `SegundoFactorRestablecido` |
| `CrearTipoDeUsuario` / `CambiarPermisosDeTipo` / `EliminarTipoDeUsuario` | Dirección | TipoDeUsuario | `TipoDeUsuarioCreado`, `PermisosDeTipoCambiados`, `TipoDeUsuarioEliminado` |
| `DeclararConflictoDeInteres` | Coordinador, Dirección, Comité (HU-17) | ConflictoDeInteres | `ConflictoDeInteresDeclarado` |
| `AsignarResponsableAlterno` | Dirección | ResponsableAlterno | `ResponsableReasignado` |
| `CrearPeriodoAcademico` / `EditarPeriodoAcademico` / `EliminarPeriodoAcademico` | Dirección | CalendarioAcademico | `PeriodoAcademicoCreado`, `PeriodoAcademicoModificado`, `PeriodoAcademicoEliminado` |
| `ActivarPeriodoAnticipadamente` | Dirección | CalendarioAcademico | `PeriodoActualCambiado` |
| `CambiarPeriodoSegunFecha` | Sistema (diario) | CalendarioAcademico | `PeriodoActualCambiado` |
| `VerificarPeriodoSiguiente` | Sistema (diario) | CalendarioAcademico | `PeriodoSiguienteFaltante` |

## 3. Cobertura de criterios de aceptación

Todos los criterios de aceptación de las HU-73 a HU-80 tienen al menos un escenario en los specs. Ejemplos de correspondencia:

| CA | Escenario |
|---|---|
| CA-74.4 | `cuentas-y-autenticacion` › Sesión sin segundo factor no opera › Llamada directa al servidor |
| CA-75.7 | `usuarios-internos` › Siempre una Dirección activa › Último usuario de Dirección |
| CA-76.2 | `tipos-de-usuario` › Permisos incompatibles › Evaluar y emitir ranking |
| CA-77.4 | `control-de-acceso` › Respuesta uniforme al denegar › Inexistente y fuera de alcance |
| CA-78.4 | `calendario-academico` › Sin interrumpir el trabajo en curso › Renovación pendiente |
| CA-79.5 | `conflictos-de-interes` › Declaración irreversible y permanente › Ciclo siguiente |
| CA-80.3 | `panel-de-indicadores` › Tasa de aprobación › Cuatro de diez |

## 4. Totales

| Elemento | Cantidad |
|---|---|
| RF cubiertos | 4 (RF-37 a RF-40) + restricción 2FA |
| HU cubiertas | 8 (HU-73 a HU-80) |
| Bounded contexts | 2 (+ el modelo de lectura del panel) |
| Capabilities de OpenSpec | 7 |
| Requisitos | 63 |
| Escenarios GIVEN/WHEN/THEN | 83 |
