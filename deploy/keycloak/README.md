# Realm de Keycloak

Aquí va el realm `ascenso` del Área 7 (`realm-ascenso.json`). Hoy trae:

- Roles: `Postulante`, `Becario`, `Universidad`, `Integracion`, `ServicioInterno`, `Coordinador`, `MiembroDelComite`,
  `AdministradorFinanciero`, `Direccion` y `PersonalInterno`.
- `ascenso-web`: cliente público del portal (PKCE S256, `http://localhost:3000/*`) con la audiencia de cada `*-api`.
- `administracion-admin`: cliente confidencial con cuenta de servicio (gestión de usuarios y lectura de eventos de
  `realm-management`), el que usa Administración con `KEYCLOAK_ADMIN_CLIENTE_ID`/`_SECRETO`.
- Cuentas (HU-73): el correo es el usuario, verificación del correo obligatoria, sin registro propio de Keycloak (las
  cuentas se crean desde Administración), política de contraseñas (10 caracteres con letras y números), bloqueo de
  15 minutos tras 5 intentos, enlaces de 24 horas, idioma español y eventos guardados para que Administración los
  traduzca a su bitácora.
- Segundo factor (HU-74): los roles del personal incluyen `RequiereSegundoFactor`; los flujos `navegador con dos pasos`
  y `concesion directa con dos pasos` piden el código de la aplicación autenticadora solo con ese rol, y `ascenso-web`
  pone `amr` (`pwd`, `otp`) en el token.
- Correo: `smtpServer` lee `KC_SMTP_*` del entorno (ver `.env.example`); el compose se las pasa al contenedor.

Las pruebas de integración de Administración (`CuentasConKeycloakTests`) levantan Keycloak con este archivo, así que
un cambio que lo rompa se nota en `dotnet test`.

`docker compose up` lo importa al arrancar Keycloak (`--import-realm`). Si la carpeta no tiene realm, Keycloak arranca solo con el realm `master`.

- El realm **no debe traer secretos reales**: los secretos de los clientes se generan en cada entorno y van en `.env`.
- Para exportarlo desde un Keycloak en marcha: `docker compose exec keycloak /opt/keycloak/bin/kc.sh export --dir /tmp/export --realm ascenso` y copiar el archivo a esta carpeta.

## Puesta en marcha local tras actualizar develop

No hace falta instalar nada nuevo: la imagen de Mailpit se descarga sola. Después de `git pull`:

```powershell
docker compose up -d --build
```

Además, según lo que se vaya a probar:

### 1. Si ya tenías Keycloak levantado: volver a importar el realm

`--import-realm` **no sobrescribe** un realm que ya existe, y Keycloak lo guarda en Postgres, así que recrear el
contenedor no basta. Quien ya tenía el realm `ascenso` no recibe los cambios nuevos de `realm-ascenso.json`:

- roles en el id_token (sin esto el menú del portal sale vacío),
- vigencia de 10 h de la verificación en dos pasos,
- token de `ascenso-web` de 30 min,
- configuración de correo (`KC_SMTP_*`).

Para recibirlos:

1. En la consola de Keycloak (http://localhost:8080, usuario `KEYCLOAK_ADMIN_USER`), borrar el realm `ascenso`.
2. `docker compose restart keycloak`: al arrancar lo importa de nuevo desde este archivo.
3. Regenerar el secreto de `administracion-admin` (Clients → administracion-admin → Credentials) y ponerlo en
   `KEYCLOAK_ADMIN_CLIENTE_SECRETO` del `.env`.
4. Vaciar en el `.env` los secretos de los clientes de servicio (`EVALUACION_PROGRAMAS_CLIENT_SECRET`, etc.) y volver a
   correr `aprovisionar-demo.ps1`, que los escribe solo cuando están vacíos y recrea los usuarios demo.
5. `docker compose up -d` para que los servicios tomen los secretos nuevos.

Se pierden los usuarios creados a mano en ese realm. Quien levanta Keycloak por primera vez no tiene que hacer nada
de esto.

### 2. Para ver los correos de crear cuenta y recuperar contraseña (HU-73)

Agregar al `.env`:

```
KC_SMTP_HOST=mailpit
KC_SMTP_PORT=1025
KC_SMTP_REMITENTE=no-responder@ascenso.test
```

Los correos se ven en http://localhost:8025 (`MAILPIT_PORT`). El realm lee estos valores al importarse, así que con un
realm ya existente también aplica el paso 1, o se cargan a mano en Realm settings → Email.

### 3. Para que las cuentas se creen de verdad en Keycloak

En desarrollo Administración usa por defecto un proveedor de identidad simulado (`appsettings.Development.json`):
"Crear cuenta" responde bien, pero el usuario no existe en Keycloak y no puede iniciar sesión. Para probar de punta a
punta, agregar al `.env`:

```
ProveedorDeIdentidad__UsarSimulado=false
```

y luego `docker compose up -d administracion`.

`KC_HOSTNAME` y `ADMINISTRACION_KEYCLOAK_ISSUER` traen valor por defecto en el compose; solo hay que tocarlos si
Keycloak no corre en `http://localhost:8080`.

### 4. Para entrar con los usuarios demo del personal (Áreas 6 y 7)

La autorización la decide Administración con su propia tabla de usuarios: un usuario que existe en Keycloak pero no
en Administración recibe 403 en todas las pantallas del personal. Después de `aprovisionar-demo.ps1`:

```powershell
./deploy/keycloak/sembrar-area7-demo.ps1
```

Registra en `ascenso_identidad` a `direccion.demo`, `coordinador.demo`, `finanzas.demo`, `evaluador1.demo` y
`evaluador2.demo` con el mismo id de Keycloak, su tipo y su alcance (los programas de `KEYCLOAK_DEMO_PROGRAMAS`), y
las cuentas activas de `postulante.demo` y `becario.demo`. Es idempotente y no toca otros usuarios.
