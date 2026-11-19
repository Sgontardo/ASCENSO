# 14 · Eventos de dominio y de integración

Los eventos se nombran **en pasado** y en el lenguaje del negocio (Event Storming, Clase 08). Son los mismos nombres de la línea "Bitácora" de cada HU.

- **Evento de dominio:** ocurre dentro de un agregado; lo maneja el mismo contexto.
- **Evento de integración:** se publica para otros contextos (por *outbox*, después de confirmar la transacción).

El **sobre** de los eventos de integración (`eventoId`, `nombre`, `version`, `ocurridoEn`, `actor`, `programaId`, `personaId`, `datos`) y las **garantías de entrega** son comunes a todas las áreas: ver [`area-6/15-eventos-de-dominio.md`](../area-6/15-eventos-de-dominio.md) §1 y §5. Los datos nunca llevan contraseñas, secretos de 2FA ni códigos OTP.

## 1. Eventos que publica el Área 7

| Evento | BC | Datos principales | Bitácora | Lo consumen |
|---|---|---|---|---|
| `CuentaCreada` | Identidad | usuarioId, correo | Sí | Comunicaciones (enlace de verificación — lo envía el proveedor) |
| `CorreoVerificado` | Identidad | usuarioId | Sí | — |
| `CuentaBloqueada` | Identidad | usuarioId, hasta | Sí | Comunicaciones (aviso al titular) |
| `ContrasenaRestablecida` | Identidad | usuarioId | Sí | Comunicaciones (aviso) |
| `RolBecarioAsignado` | Identidad | usuarioId, personaId | Sí | — |
| `SesionIniciadaConDosPasos` | Identidad | usuarioId | Sí | — |
| `SegundoFactorConfigurado` | Identidad | usuarioId | Sí | — |
| `VerificacionEnDosPasosFallida` | Identidad | usuarioId, intentos, bloqueado | Sí | Comunicaciones (aviso si bloquea) |
| `UsuarioInternoCreado` | Identidad | usuarioId, tipo, alcance, externo | Sí | Comunicaciones (invitación) |
| `PermisosDeUsuarioCambiados` | Identidad | usuarioId, anterior, nuevo | Sí | Comunicaciones (aviso), caché de autorización |
| `UsuarioDesactivado` | Identidad | usuarioId, motivo | Sí | Evaluación (anular evaluaciones), Comunicaciones (anular plazos, aviso) |
| `UsuarioReactivado` | Identidad | usuarioId | Sí | — |
| `SegundoFactorRestablecido` | Identidad | usuarioId | Sí | — |
| `TipoDeUsuarioCreado` | Identidad | tipoId, nombre, permisos | Sí | — |
| `PermisosDeTipoCambiados` | Identidad | tipoId, anterior, nuevo | Sí | Caché de autorización |
| `TipoDeUsuarioEliminado` | Identidad | tipoId | Sí | — |
| `AccesoDenegado` | Identidad | usuarioId, operación, recurso | Sí (solo sensibles) | Detector de accesos repetidos |
| `AccesosDenegadosRepetidos` | Identidad | usuarioId, cantidad, ventana | Sí | Comunicaciones (alerta a Dirección) |
| `ConflictoDeInteresDeclarado` | Identidad | conflictoId, declarante, rol, postulante, causa | Sí | Evaluación (anular evaluación), Programas/Desembolsos/Seguimiento (bandejas), Comunicaciones (aviso a Dirección o Coordinador) |
| `ResponsableReasignado` | Identidad | postulante, programa, original, alterno | Sí | Comunicaciones (aviso al alterno) |
| `PeriodoAcademicoCreado` | Calendario | código, inicio, fin | Sí | — |
| `PeriodoAcademicoModificado` | Calendario | código, antes, después | Sí | — |
| `PeriodoAcademicoEliminado` | Calendario | código | Sí | — |
| `PeriodoActualCambiado` | Calendario | anterior, actual, actor | Sí | Todos (sin interrumpir trabajo en curso), Reportería (programación de reportes) |
| `PeriodoSiguienteFaltante` | Calendario | actual, fin | No | Comunicaciones (aviso a Dirección) |
| `IndicadoresActualizados` | Panel (proyección) | indicadores cambiados | No (técnico) | Tiempo real (panel) |

## 2. Eventos que consume el Área 7

| Evento | Área | Efecto |
|---|---|---|
| `OfertaDeBecaAceptada` | 3 | `AsignarRolBecario` a la misma cuenta |
| Eventos de postulación, beca, presupuesto, desembolsos, permanencia y reportes académicos | 1–5 | Actualizan la `ProyeccionDeIndicadores` (lista en [11](11-modelo-de-lectura-panel-de-indicadores.md) §2) |
| Eventos de Keycloak (inicio de sesión, intento fallido, segundo factor) | Proveedor de identidad | Se traducen en la ACL a `CuentaBloqueada`, `SesionIniciadaConDosPasos`, `VerificacionEnDosPasosFallida` |

## 3. Obligaciones de los consumidores

- **`PeriodoActualCambiado`:** ningún manejador de las Áreas 1–5 puede cancelar ni mover renovaciones pendientes, reportes por evaluar ni desembolsos programados del periodo anterior (RN-24, I-CA5).
- **`PermisosDeUsuarioCambiados` / `PermisosDeTipoCambiados` / `UsuarioDesactivado`:** invalidan la caché de autorización para que el cambio aplique en la siguiente operación (D-A7-06).
