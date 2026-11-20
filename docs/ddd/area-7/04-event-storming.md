# 04 · Event storming

Los eventos se nombran **en pasado** y en el lenguaje del negocio. Son los mismos nombres de la línea "Bitácora" de cada HU. El detalle de datos y consumidores está en [14](14-eventos-de-dominio.md).

## 1. Identidad y Acceso

| Comando | Actor | Evento | Política (reacción) |
|---|---|---|---|
| `CrearCuentaDePostulante` | Postulante | `CuentaCreada` | El proveedor de identidad envía el enlace de verificación |
| `VerificarCorreo` | Postulante (enlace, vence en 24 h) | `CorreoVerificado` | — |
| `IniciarSesion` / `RegistrarIntentoFallido` | Cualquiera (vía proveedor) | `CuentaBloqueada` | Avisar al titular por correo |
| `RestablecerContrasena` | Titular (enlace al correo) | `ContrasenaRestablecida` | Avisar al titular |
| `CompletarSegundoFactor` / `ConfigurarSegundoFactor` | Interno | `SesionIniciadaConDosPasos`, `SegundoFactorConfigurado`, `VerificacionEnDosPasosFallida` | Si bloquea, avisar al titular |
| `AsignarRolBecario` | Sistema (al `OfertaDeBecaAceptada`, Área 3) | `RolBecarioAsignado` | — |
| `CrearUsuarioInterno` | Dirección | `UsuarioInternoCreado` | Enviar la invitación |
| `CambiarTipoYAlcance` | Dirección | `PermisosDeUsuarioCambiados` | Avisar al usuario; invalidar la caché de autorización |
| `DesactivarUsuario` | Dirección | `UsuarioDesactivado` | Cerrar sus sesiones; Evaluación anula sus evaluaciones Asignadas o En borrador; Comunicaciones anula sus plazos y avisa |
| `ReactivarUsuario` | Dirección | `UsuarioReactivado` | — |
| `RestablecerSegundoFactor` | Dirección | `SegundoFactorRestablecido` | — |
| `CrearTipoDeUsuario` / `CambiarPermisosDeTipo` / `EliminarTipoDeUsuario` | Dirección | `TipoDeUsuarioCreado`, `PermisosDeTipoCambiados`, `TipoDeUsuarioEliminado` | Invalidar la caché de autorización |
| `Autorizar` (en cada operación de cada área) | Sistema | `AccesoDenegado` (solo sensibles) | 10 en 10 minutos → `AccesosDenegadosRepetidos` → avisar a Dirección |
| `DeclararConflictoDeInteres` | Coordinador, Dirección, Comité (HU-17) | `ConflictoDeInteresDeclarado` | Ver §3 |
| `AsignarResponsableAlterno` | Dirección | `ResponsableReasignado` | Avisar al alterno |

## 2. Calendario Académico

| Comando | Actor | Evento | Política (reacción) |
|---|---|---|---|
| `CrearPeriodoAcademico(codigo, inicio, fin)` | Dirección | `PeriodoAcademicoCreado` | — |
| `EditarPeriodoAcademico(codigo, inicio, fin)` | Dirección | `PeriodoAcademicoModificado` | — |
| `EliminarPeriodoAcademico(codigo)` | Dirección | `PeriodoAcademicoEliminado` | — |
| `ActivarPeriodoAnticipadamente(codigo, justificacion)` | Dirección | `PeriodoActualCambiado` | Todos los contextos: sin interrumpir trabajo en curso; Reportería: reportes programados |
| `CambiarPeriodoSegunFecha()` | Sistema (diario, 00:05 hora de la Fundación) | `PeriodoActualCambiado` | Igual que el anterior |
| `VerificarPeriodoSiguiente()` | Sistema (diario) | `PeriodoSiguienteFaltante` | Avisar a Dirección |

## 3. Políticas de conflicto de interés

| Cuando | Entonces |
|---|---|
| `ConflictoDeInteresDeclarado` por Coordinador | Quitar el caso de sus bandejas; crear `ResponsableAlterno` Pendiente; avisar a Dirección; descartar lo no confirmado de ese postulante (HU-79 FA-1) |
| `ConflictoDeInteresDeclarado` por evaluador | Evaluación anula la evaluación y pide reasignar (HU-17) |

## 4. Panel de indicadores

No tiene comandos: es un modelo de lectura que se actualiza con eventos de las Áreas 1–5 y publica `IndicadoresActualizados` (técnico) para empujar el cambio en tiempo real (ver [11](11-modelo-de-lectura-panel-de-indicadores.md)).

## 5. Dudas resueltas

| Duda | Resolución | Fuente |
|---|---|---|
| ¿Un postulante que gana la beca necesita otra cuenta? | No: se agrega el rol Becario a la misma cuenta. | HU-73 FA-6, CA-73.5 |
| ¿Se puede borrar un usuario? | No; solo desactivar, conservando su historial. | CA-75.6 |
| ¿Se puede quedar la Fundación sin Dirección? | No: no se desactiva ni se cambia de tipo al último usuario Activo de Dirección. | HU-75 FA-5, CA-75.7 |
| ¿Un cambio de permisos exige cerrar sesión? | No: aplica desde la siguiente operación. | CA-75.4, CA-76.1, D-A7-06 |
| ¿El conflicto es con la postulación o con la persona? | Con la persona, y vale para los ciclos siguientes. | HU-79 nota, CA-79.5 |
| ¿Se puede retirar un conflicto? | No; es irreversible. | CA-79.3, CA-17.6 |
| ¿Qué pasa con las renovaciones en curso al cambiar de periodo? | No se cancelan ni se mueven: es obligación de los consumidores de `PeriodoActualCambiado`. | RN-24, CA-78.4 |
| ¿Cómo arranca el calendario vacío? | El primer periodo cuya fecha de inicio ya pasó queda Actual. | D-A7-05 |

Las dudas que las HU dejan abiertas están en [19](19-decisiones-y-supuestos.md).
