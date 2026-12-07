# Ascenso.Administracion (Área 7)

Microservicio **Administración**: Identidad y Acceso + Calendario Académico (RF-37 a RF-39, HU-73 a HU-79).
Sigue la plantilla del Área 2 (`src/Evaluacion`): hexagonal en cuatro proyectos, MediatR con behaviors
(registro técnico → validación → transacción), EF Core + PostgreSQL (esquema `administracion`), bitácora local y
outbox despachado por Hangfire con el sobre común de eventos.

| | |
|---|---|
| Puerto local | 5007 (`dotnet run`) · `ADMINISTRACION_PORT` en el compose |
| Base | `ascenso_identidad` |
| Audiencia del JWT | `administracion-api` |
| Salud | `GET /salud` |
| Eventos entrantes | `POST /internos/eventos` (se guardan en `eventos_recibidos`) |

## Hecho

- **HU-78 Calendario académico**: agregado `CalendarioAcademico` (un único Actual, sin solapamiento, Anterior no
  editable, eliminar solo Futuro sin uso), cambio automático diario a las 00:05 de la Fundación, aviso de periodo
  siguiente faltante (08:00) y cambio anticipado con justificación.
  - Servicio abierto (anónimo, lo consumen Postulaciones y Desembolsos): `GET /api/calendario/periodo-actual`,
    `GET /api/calendario/periodos`, `GET /api/calendario/periodos/{id}`, `GET /api/calendario/periodos/por-codigo/{codigo}`
    → `{ id, codigo, fechaInicio, fechaFin, estado }`.
  - Dirección con 2FA: `POST /api/calendario/periodos`, `PUT /api/calendario/periodos/{codigo}`,
    `DELETE /api/calendario/periodos/{codigo}`, `POST /api/calendario/periodos/{codigo}/activacion-anticipada`.

- **HU-79 Conflictos de interés**: registro único `ConflictoDeInteres` (irreversible, uno por declarante y
  postulante, ligado a la persona) y `ResponsableAlterno` (pendiente hasta que la Dirección asigna otro Coordinador
  o, si declaró la Dirección, otro usuario de Dirección, sin conflicto con el postulante).
  - Contrato que ya consume Evaluación (anónimo): `GET /api/conflictos-de-interes?declaranteId=&postulanteId=` →
    `{ "tieneConflicto": true|false }`. En Evaluación, `AREA7_CONFLICTOS_URL=http://administracion:8080/api`.
  - Coordinador o Dirección: `POST /api/conflictos-de-interes` `{ postulanteId, causa, explicacion, confirmado, origenId? }`
    (422 `Conflictos.YaDeclarado` si ya existe) y `GET /api/conflictos-de-interes/mios`.
  - Dirección con 2FA: `GET /api/conflictos-de-interes/reasignaciones?estado=` y
    `PUT /api/conflictos-de-interes/reasignaciones/{id}/alterno` `{ alternoId }`.
  - Evento `ConflictoDeInteresDeclarado` `{ conflictoId, declaranteId, rolDelDeclarante, postulanteId, causa, origenId }`
    (sin la explicación) y `ResponsableReasignado`. Los conflictos del comité que publica Evaluación (HU-17) entran
    por `/internos/eventos` y un trabajo de Hangfire los consolida cada minuto.

- **Código de verificación de operaciones sensibles** (lo pide Desembolsos para HU-41 y HU-43): agregado
  `CodigoDeVerificacion` de 6 dígitos, atado a la persona, la operación y la huella de los datos; vence en 5 minutos,
  admite 3 intentos y sirve una sola vez. Solo se guarda su hash con sal y nunca aparece en eventos ni en la bitácora.
  - Contrato de `ServicioOtpIdentidad` (sin token, solo red interna; en Desembolsos `IDENTIDAD_URL=http://administracion:8080/`):
    `POST /api/identidad/otp/emitir` `{ actorId, operacion, huella }` → `{ venceEn }` y
    `POST /api/identidad/otp/validar` `{ actorId, operacion, huella, codigo }` → `{ validadoEn }`.
  - Errores `{ codigo, mensaje, intentosRestantes }`: 422 `Otp.Incorrecto`, `Otp.Vencido`, `Otp.IntentosAgotados`,
    `Otp.YaUsado`, `Otp.NoSolicitado`; 429 `Otp.DemasiadasSolicitudes` (más de 5 códigos en 15 minutos); 400 datos
    incompletos; 503 si no se puede consultar la cuenta o enviar el correo.
  - El correo sale de la cuenta en Keycloak (`KEYCLOAK_ADMIN_CLIENTE_ID`/`_SECRETO`, cliente con cuenta de servicio y
    rol `view-users`) y se envía por SMTP (`SMTP_*`). En desarrollo: `DirectorioDeCuentas:UsarSimulado` y, sin
    `SMTP_HOST`, el código se escribe en el log.
  - Eventos `CodigoDeVerificacionEmitido`, `CodigoDeVerificacionUsado` y `CodigoDeVerificacionBloqueado`.

- **HU-75 Usuarios internos y evaluadores externos**: agregado `Usuario` con el mismo id que la cuenta de Keycloak,
  tipo de usuario (los cuatro base: `Coordinador`, `MiembroDelComite`, `AdministradorFinanciero`, `Direccion`, con los
  permisos de la lista fija y sin pares incompatibles, RD-24) y alcance (`Todos`, `Programas` o, solo para evaluadores
  externos, `ComitesDe`). Nunca se borra; solo se desactiva.
  - Dirección con 2FA, en `api/identidad/usuarios`: `GET` (filtros `estado`, `tipo`), `GET {id}`,
    `POST` `{ nombre, correo, tipo, alcance, programas, externo, institucion }`, `PUT {id}/tipo-y-alcance`
    `{ tipo, alcance, programas }`, `POST {id}/desactivar` `{ motivo }`, `POST {id}/reactivar` y
    `POST {id}/restablecer-segundo-factor`. `DELETE {id}` responde 405 `Usuarios.SoloDesactivar`.
  - En Keycloak: el alta crea la cuenta con el rol del realm igual al tipo (es lo que hoy leen los demás servicios en el
    JWT) y envía la invitación para fijar la contraseña y configurar el autenticador; cambiar el tipo cambia el rol;
    desactivar deshabilita la cuenta y cierra sus sesiones; restablecer borra el autenticador y exige configurarlo.
    Si Keycloak no responde, 503 y no se guarda nada.
  - 422 si el correo ya es de otro usuario (`Usuarios.CorreoEnUso`) o de un postulante o becario
    (`Usuarios.CorreoDePostulanteOBecario`), si un evaluador externo no es solo del comité y si se intenta desactivar o
    cambiar de tipo a la única Dirección activa (`Usuarios.UltimaDireccion`, con candado contra solicitudes simultáneas).
  - Servicio interno (anónimo, fuera de `/api`): `GET /internos/usuarios/{id}/permisos` →
    `{ usuarioId, activo, clase, tipo, permisos, alcance, programas }`, que leerá la autorización de la HU-77 en cada
    operación para que un cambio rija desde la siguiente (CA-75.4); y `GET /internos/usuarios/{id}/contacto` →
    `{ usuarioId, nombre, correo, activo, tipo }` para Comunicaciones.
  - Eventos sin correo ni nombre: `UsuarioInternoCreado`, `PermisosDeUsuarioCambiados` (anterior y nuevo),
    `UsuarioDesactivado` `{ usuarioId, tipo, clase, motivo }` (Evaluación anula sus evaluaciones pendientes y
    Comunicaciones sus plazos del comité), `UsuarioReactivado` y `SegundoFactorRestablecido`.
  - El directorio del personal de la HU-79 ya lee estos usuarios: fuera de desarrollo, la asignación del alterno
    funciona con los Coordinadores y Direcciones dados de alta aquí.
  - En desarrollo, `ProveedorDeIdentidad:UsarSimulado` guarda las cuentas en memoria.

## Pendiente

- Personal que ya existe en Keycloak antes de la HU-75: hay que darlo de alta aquí para que cuente (por ejemplo, para
  la regla de la última Dirección o como alterno).
- Un token ya emitido sigue valiendo hasta que vence (minutos) aunque el usuario se desactive o cambie de tipo; el
  rechazo inmediato llega con la autorización por operación de la HU-77.
- Búsqueda del postulante (nombre, cédula, programa) para la pantalla de declaración: la da el Área 1.
- HU-73, HU-74, HU-76 y HU-77: cuentas de postulantes, 2FA, tipos de usuario editables y control de acceso.
- Autenticar a Desembolsos al pedir códigos de verificación (hoy la ruta es anónima y debe quedar en la red interna).
- Consulta de uso de un periodo en las Áreas 1, 3 y 5 (CA-78.6): mientras no exista, fuera de desarrollo no se
  elimina ningún periodo.

## Correr

```powershell
dotnet test
dotnet run --project Ascenso.Administracion.Api   # con POSTGRES_* y KEYCLOAK_* del .env
```
