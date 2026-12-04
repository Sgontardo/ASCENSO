# Design: HU-41 Modificar los datos de pago con código de un solo uso

## Context

Ver `proposal.md` y `specs/desembolsos/spec.md`. Extiende el microservicio `Ascenso.Desembolsos` creado en la HU-40: reutiliza el esqueleto, la bitácora, el outbox, los behaviors y `DatosDePagoDelBecario`. El modelo está en `docs/ddd/area-4/07-agregado-datos-de-pago.md`; el OTP en `08-value-objects.md` (`ComprobanteOtp`) y `12-consistencia-y-concurrencia.md`.

Restricciones:
- La emisión y la validación del OTP aún no tienen dueño definitivo ni contrato: el Área 7 lo propuso en `docs/ddd/area-7/19-decisiones-y-supuestos.md` (§3), pero no tiene HU ni implementación asignada.
- El aviso al correo del becario lo envía Comunicaciones (Área 6).

## Goals / Non-Goals

**Goals:**
- Método `Modificar` del agregado con historial y exigencia de `ComprobanteOtp`.
- Flujo en dos pasos (solicitar código, confirmar) para el Becario y para el Administrador financiero.
- Registro de los intentos fallidos aunque la operación se rechace.

**Non-Goals:**
- Que los desembolsos Programados se paguen con los datos nuevos (CA-41.6, FA-5): se verifica en la HU-43, donde existe el calendario.
- La verificación en dos pasos del inicio de sesión (Keycloak).
- Definir ni implementar el proveedor definitivo del OTP de operaciones sensibles (pendiente con el Área 7; el adaptador queda detrás de `IServicioOtp`).

## Decisions

### 1. Flujo en dos pasos con el OTP ligado a los datos
- **Paso 1** (`SolicitarModificacionDeDatosDePago`): valida los datos nuevos (FA-1), calcula la huella (hash) de la operación y pide `IServicioOtp.Emitir(actorId, operacion, huella)`. Responde `202` con el vencimiento del código.
- **Paso 2** (`ConfirmarModificacionDeDatosDePago`): recibe los datos y el código, pide `IServicioOtp.Validar(actorId, operacion, huella, codigo)` y, si devuelve un `ComprobanteOtp`, llama al agregado.

La huella impide que alguien cambie los datos entre un paso y otro. No se guarda ningún estado intermedio en el servidor.
**Alternativa:** guardar la solicitud pendiente. Se descarta por la complejidad de proteger datos bancarios en reposo sin necesidad.

### 2. `IServicioOtp` como puerto con adaptador al Área 7
`Emitir(actorId, operacion, huella)` y `Validar(actorId, operacion, huella, codigo)` → `Result<ComprobanteOtp>` con los errores `Otp.Incorrecto` (con intentos restantes), `Otp.Vencido`, `Otp.IntentosAgotados`, `Otp.YaUsado`, `Otp.NoSolicitado` (`422`) y `Otp.ServicioNoDisponible` (`503`). Adaptadores:
- `ServicioOtpIdentidad` (Infrastructure): llama a la API de Identidad (`IDENTIDAD_URL`).
- `ServicioOtpSimulado`: solo en `Development` y pruebas (cuando falta `IDENTIDAD_URL` o `IDENTIDAD_SIMULADO=true`); implementa vigencia 5 min, 3 intentos y uso único, para poder probar los escenarios. En producción, si falta la configuración o se habilita `IDENTIDAD_SIMULADO`, el servicio no arranca (D-A2-08).

`ComprobanteOtp` es un VO de `Domain/Comun` (operación, actor, huella, instante); su constructor es `internal` y solo lo crean los adaptadores del puerto (`InternalsVisibleTo`). `Exigir(operacion, actorId, huella)` falla si no corresponde.
**Patrones:** Adapter / ACL, Value Object.

### 3. `Modificar` en el agregado y el historial
`Result Modificar(DatosBancarios nuevos, bool confirmaTitularTercero, string? identificacionDelBecario, ComprobanteOtp? otp, UsuarioId actorId, string actorRol, DateTimeOffset ahora)`: exige `otp.Exigir(ModificarDatosDePago, actorId, huella)` (si no, `DatosDePago.OtpRequerido`), valida que haya cambios y la regla de titular tercero (fail-closed cuando Finanzas modifica sin conocer la identificación del becario), mueve los datos vigentes al historial y registra `DatosDePagoModificados(becarioId, ultimosCuatroAnterior, ultimosCuatroNuevo, actorId, actorRol, ocurridoEn)`. Tabla `datos_de_pago_historial` (`becario_id`, número cifrado, últimos 4, vigente_desde, vigente_hasta), protegida con triggers SQL contra `UPDATE`, `DELETE` y `TRUNCATE`.
- **`ActorRol` en `DatosDePagoModificados`:** viaja en el evento para que Comunicaciones (Área 6) distinga si modificó el becario o Finanzas sin datos personales extra. **Pendiente:** avisar al Área 6 de este campo nuevo en el payload.
**Invariantes:** INV-PAG-02, 03, 04, 05.

### 4. Casos de uso y autorización
| Método y ruta (`/api/desembolsos`) | Caso de uso | Autorización |
|---|---|---|
| `POST /mi-beca/datos-de-pago/modificacion/solicitud` | `SolicitarModificacionDeDatosDePago` | `Becario` |
| `POST /mi-beca/datos-de-pago/modificacion/confirmacion` | `ConfirmarModificacionDeDatosDePago` | `Becario` |
| `GET /mi-beca/datos-de-pago/historial` | `ObtenerHistorialDeDatosDePago` | `Becario` |
| `POST /becarios/{becarioId}/datos-de-pago/modificacion/solicitud` | `SolicitarModificacionDeDatosDePago` | `AdministradorFinanciero` (rol + `amr` con `otp`) |
| `POST /becarios/{becarioId}/datos-de-pago/modificacion/confirmacion` | `ConfirmarModificacionDeDatosDePago` | `AdministradorFinanciero` (rol + `amr` con `otp`) |
| `GET /becarios/{becarioId}/datos-de-pago/historial` | `ObtenerHistorialDeDatosDePago` | `AdministradorFinanciero` (rol + `amr` con `otp`) |

Los DTOs HTTP de entrada (`SolicitudDeModificacionHttp` y `ConfirmacionDeModificacionHttp`) omiten `ComoFinanzas` y `BecarioIdObjetivo`: ambos valores los fija exclusivamente la ruta y el token para evitar IDOR. El actor del OTP es quien hace la llamada (Becario o Administrador financiero), nunca el dueño de los datos si no coincide.

### 5. Intentos fallidos en transacción propia
`VerificacionFallida` y `CodigoDeVerificacionEnviado` se registran **solo en la bitácora (sin outbox)** y **fuera** de la transacción del cambio, mediante un `IRegistroDeSeguridad` que abre su propia conexión/transacción. Así el rechazo de la modificación no borra el rastro del intento (único caso donde la bitácora se escribe sin el cambio de negocio). `DatosDePagoModificados` sigue en la transacción del cambio junto con la bitácora y el outbox (D-A2-03).

### 6. Aviso al becario
El manejador de `DatosDePagoModificados` en el outbox publica el evento hacia Comunicaciones, que envía el aviso al correo registrado del becario. Solo se publica si el cambio se confirmó.

## Risks / Trade-offs

- [El servicio de OTP real depende de Identidad (Área 7)] → el puerto y el adaptador simulado permiten avanzar; cambia solo el adaptador.
- [Si Identidad ya cuenta los intentos, el adaptador simulado duplicaría la regla] → el simulado solo existe en `Development` y pruebas.
- [Un cambio rechazado por formato no consume OTP] → la validación previa (paso 1) evita enviar códigos inútiles.
- [Dos administradores o el becario y finanzas modifican a la vez] → concurrencia optimista (`xmin`): uno gana, el otro recibe `409`.
- [Sin límite de solicitudes de OTP en Desembolsos] → hoy no está en el spec de HU-41; pedir códigos repetidamente reemite e invalida el anterior y podría generar spam de correos. Se deja fuera de la HU porque el emisor real es Identidad (Área 7) y un limitador en memoria interferiría con pruebas paralelas; queda anotado para Área 7 / Gateway.

## Migration Plan

Migración que agrega `datos_de_pago_historial` (y `actualizado_en` / `identificacion_del_becario` en `datos_de_pago`). Rollback: revertir la migración.

## Open Questions

- Quién implementa el servicio de OTP de operaciones sensibles (propuesta abierta en `docs/ddd/area-7/19-decisiones-y-supuestos.md`, §3), su contrato HTTP (`IDENTIDAD_URL`, endpoints, formato de la huella y reintentos) y el límite de frecuencia (rate limiting) al emitir códigos.
- Nombres definitivos de los claims del JWT (`becarioId` vs. `sub`, `amr` con `otp` para 2FA de sesión; pendientes con Área 7).
- Confirmar con el Área 6 el uso del campo `ActorRol` en `DatosDePagoModificados` para indicar en el aviso si el cambio lo hizo Finanzas o el propio becario.