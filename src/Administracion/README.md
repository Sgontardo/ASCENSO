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
- **HU-76 Gestionar tipos de usuario y permisos**: los tipos viven en la tabla `tipo_de_usuario` (sembrada con los
  cuatro base) y cada uno toma sus permisos de la lista fija de operaciones.
  - Dirección con 2FA: `GET api/identidad/permisos` (lista fija y pares incompatibles), `GET api/identidad/tipos-de-usuario`
    (con usuarios activos de cada uno), `GET .../{codigo}`, `POST` `{ nombre, permisos }`,
    `POST .../{codigo}/permisos/vista-previa` `{ permisos }` → `{ usuariosAfectados, agregados, quitados }` para confirmar,
    `PUT .../{codigo}/permisos` `{ permisos }` y `DELETE .../{codigo}`.
  - El código del tipo sale del nombre ("Asistente de programa" → `AsistenteDePrograma`) y es el que se usa al asignarlo.
  - 422 si combina permisos incompatibles, indicando todos los choques (`TiposDeUsuario.PermisosIncompatibles`), si el
    nombre ya existe, si se quitan a la Dirección gestionar usuarios o gestionar tipos, si se intenta editar Postulante
    o Becario, si se elimina un tipo base o uno con usuarios activos (`TiposDeUsuario.TipoEnUso`, con candado contra
    una asignación simultánea).
  - Un tipo eliminado queda archivado para el historial; para reactivar a un usuario desactivado de ese tipo,
    `POST api/identidad/usuarios/{id}/reactivar` lleva `{ tipo }`.
  - Todo tipo exige segundo factor y no hay forma de desactivarlo (RN-12).
  - El cambio rige desde la siguiente operación: `/internos/usuarios/{id}/permisos` lee los permisos del tipo en cada
    consulta (CA-76.1).
  - Rol de Keycloak: los base conservan el suyo; los creados por la Dirección comparten `PersonalInterno` (debe existir
    en el realm), porque crear roles exigiría también `manage-realm`. Los demás servicios deben autorizar por permiso
    (HU-77), no por el nombre del rol.
  - Eventos: `TipoDeUsuarioCreado`, `PermisosDeTipoCambiados` (lista anterior y nueva) y `TipoDeUsuarioEliminado`;
    quién lo hizo queda en la bitácora.
- **HU-77 Controlar el acceso a cada operación y dato**: servicio de autorización con el algoritmo del modelo
  (docs/ddd/area-7/09): segundo factor, usuario activo, permiso del tipo (o dato propio para Postulantes y Becarios),
  alcance sobre el programa (o responsable alterno del postulante) y conflicto de interés declarado.
  - Este servicio ya lo aplica: usuarios, tipos de usuario y calendario piden personal con 2FA (`PoliticaPersonal`) y
    el permiso de la operación (`GestionarUsuarios`, `GestionarTiposDeUsuario`, `GestionarCalendario`) con el tipo
    vigente, no el rol del token. Un cambio de tipo, de permisos o una desactivación rige desde la siguiente operación.
  - Toda denegación responde igual: 403 "No tiene permiso para esta operación." (CA-77.4).
  - Servicio abierto para las demás áreas (anónimo, fuera de `/api`): `GET /internos/autorizacion/contexto/{usuarioId}?roles=Becario`
    (permisos, alcance, conflictos y alternos para decidir en su lado con una caché de segundos),
    `POST /internos/autorizacion/decidir` `{ usuarioId, roles, segundoFactor, permiso, programaId, personaId, propietarioId, sensible, servicio }`
    → `{ permitido, mensaje, verDatosSensibles }` y `POST /internos/autorizacion/accesos-denegados`
    `{ usuarioId, operacion, motivo, servicio, programaId, recursoId }`.
  - `verDatosSensibles` dice si se entregan los datos socioeconómicos y los documentos (permiso `VerDatosSocioeconomicos`, RD-25).
  - Cada denegación sensible queda en `acceso_denegado` y en la bitácora (`AccesoDenegado`, con el motivo); a los 10 de
    un usuario en 10 minutos se publica `AccesosDenegadosRepetidos` una vez por ventana y Comunicaciones avisa a la Dirección.
  - Transición: quien no está dado de alta en Administración pero trae el rol de un tipo base recibe los permisos de
    ese tipo con alcance a todos (`Autorizacion:PermitirPersonalSinAlta`, activo por defecto; sin esto nadie podría
    dar de alta a la primera Dirección).

- **HU-73 Cuentas de postulantes y becarios**: agregado `Cuenta` (mismo id que en Keycloak) que nace
  `PendienteDeVerificacion` con rol `Postulante` y pasa a `Activa` al verificar el correo. Keycloak guarda la
  contraseña, exige la verificación, bloquea tras 5 intentos y envía los enlaces (ver `deploy/keycloak/README.md`).
  - Anónimo, en `api/identidad/cuentas`: `POST` `{ nombre, correo, contrasena, aceptaTratamientoDeDatos }` → 201
    `{ id, estado, roles, correoDeVerificacionEnviado, mensaje }`; 400 `Validacion.ContrasenaDebil`,
    `Validacion.NombreRequerido`, `Validacion.TratamientoDeDatosNoAceptado`; 422 `Cuentas.CorreoNoDisponible` (sin
    decir de quién es, con `recuperarContrasena`). `POST verificacion/reenvio` y `POST recuperacion` `{ correo }`
    responden siempre 202 con el mismo mensaje, exista o no la cuenta.
  - Si el correo de verificación no sale, la cuenta se crea igual (`correoDeVerificacionEnviado: false`).
  - Un trabajo de Hangfire lee cada minuto los eventos de Keycloak y los traduce una sola vez a la bitácora:
    `CorreoVerificado`, `CuentaBloqueada` (solo el bloqueo de 15 minutos, no el de un minuto por intentos seguidos;
    Comunicaciones avisa al titular) y `ContrasenaRestablecida`. `CuentaCreada` se registra al crearla. Restablecer la
    contraseña no termina un bloqueo en curso: Keycloak lo mantiene hasta que vence.
  - `BecarioHabilitado`, `OfertaAceptada` u `OfertaDeBecaAceptada` (por `/internos/eventos`) agregan el rol `Becario` a
    la misma cuenta (CA-73.5).
  - Configuración: `Cuentas__ClienteDelPortal`, `Cuentas__UrlDelPortal`, `Cuentas__IntentosAntesDelBloqueo` y
    `KC_SMTP_*` para Keycloak. En desarrollo, `ProveedorDeIdentidad:UsarSimulado` usa cuentas en memoria.

- **HU-74 Inicio de sesión con dos pasos**: el realm exige el código de la aplicación autenticadora a todo rol del
  personal (marca compuesta `RequiereSegundoFactor`; postulantes y becarios no lo ven), pide vincularla en el primer
  ingreso o tras un restablecimiento (HU-75) y bloquea 15 minutos tras 5 intentos. El token lleva `amr` con `otp`.
  - En Administración, Comunicaciones y Reportería toda ruta protegida responde 401 con
    `WWW-Authenticate: Bearer error="insufficient_user_authentication"` (`Sesion.SegundoFactorRequerido`) si el token
    es del personal y no trae `otp`; el portal debe llevar a la persona a la verificación.
  - El traductor de eventos de Keycloak registra `SesionIniciadaConDosPasos` (cada `LOGIN` del personal dado de alta),
    `SegundoFactorConfigurado` (`UPDATE_CREDENTIAL` de tipo `otp`) y `VerificacionEnDosPasosFallida` (bloqueo cuyo
    último error fue en el formulario del código); Comunicaciones avisa al usuario.

## Pendiente

- Personal que ya existe en Keycloak antes de la HU-75: hay que darlo de alta aquí para que cuente (por ejemplo, para
  la regla de la última Dirección o como alterno).
- Los demás servicios aún autorizan por rol: deben consultar el servicio de autorización (o el paquete compartido que
  se acuerde) para que un cambio de permisos rija también allá (HU-77 tarea 5.3, con el Área 2). Un paquete en
  `src/Compartido` exige cambiar el contexto de construcción de cada Dockerfile, por eso no se creó todavía.
- Proyección de campos sensibles en Postulaciones (CA-77.3), solo la propia evaluación en Evaluación (CA-77.7) y
  rúbricas en Evaluación (CA-77.8): las aplican esas áreas con `verDatosSensibles` y el permiso de la operación.
- Búsqueda del postulante (nombre, cédula, programa) para la pantalla de declaración: la da el Área 1.
- HU-74 en las demás áreas: Postulaciones, Evaluación, Programas, Desembolsos y Seguimiento deben responder igual
  (401 con `insufficient_user_authentication`) a un token del personal sin `otp`; el middleware de este servicio se
  puede copiar tal cual.
- Personal que no está dado de alta en Administración (transición de la HU-77): sus inicios de sesión no quedan en la
  bitácora.
- Pantallas del portal para crear la cuenta y recuperar la contraseña (Área de frontend), con los textos de la HU-73.
- Lista definitiva de permisos de las Áreas 1 a 5 (hoy es la propuesta del modelo, D-A7-08).
- Autenticar a Desembolsos al pedir códigos de verificación (hoy la ruta es anónima y debe quedar en la red interna).
- Consulta de uso de un periodo en las Áreas 1, 3 y 5 (CA-78.6): mientras no exista, fuera de desarrollo no se
  elimina ningún periodo.

## Correr

```powershell
dotnet test   # las pruebas de cuentas levantan Keycloak 26 y Mailpit con Docker
dotnet run --project Ascenso.Administracion.Api   # con POSTGRES_* y KEYCLOAK_* del .env
```
