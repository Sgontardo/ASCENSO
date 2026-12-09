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
