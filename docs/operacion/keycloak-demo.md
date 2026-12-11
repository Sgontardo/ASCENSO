# Keycloak de la demo

Runbook del realm `ascenso` para reproducir la demo desde cero y verificar los claims y clientes de
servicio que consumen el portal y `Ascenso.Evaluacion.Api`.

## Qué está versionado y qué se crea en tiempo de ejecución

| Elemento | Dónde vive |
|---|---|
| Realm, roles, clientes, client scopes y protocol mappers | `deploy/keycloak/realm-ascenso.json` |
| Usuarios demo, contraseñas, estados OTP y secretos de clientes | Keycloak, creados por `deploy/keycloak/aprovisionar-demo.ps1` |
| Secretos de los clientes de servicio usados por los microservicios | `.env` (ignorado por git) |

El realm se importa con `--import-realm` **solo la primera vez**, cuando el realm `ascenso` todavía no
existe. Los cambios posteriores se aplican con el script idempotente.

## Variables de entorno

Complete estas variables en `.env` (nunca las versione):

| Variable | Uso |
|---|---|
| `KEYCLOAK_ADMIN_USER`, `KEYCLOAK_ADMIN_PASSWORD` | Administrador de Keycloak; los usan los dos scripts |
| `KEYCLOAK_PORT` o `KEYCLOAK_URL` | Dirección del Keycloak local (`http://localhost:8080` por defecto) |
| `KEYCLOAK_REALM` | `ascenso` |
| `KEYCLOAK_DEMO_CONTRASENA` | Contraseña de los usuarios demo; solo se usa al crearlos |
| `KEYCLOAK_DEMO_PROGRAMAS` | UUID(s) del programa a cargo de `coordinador.demo`, separados por coma o punto y coma |
| `EVALUACION_PROGRAMAS_CLIENT_ID` / `_CLIENT_SECRET` | Cliente `evaluacion-programas` (rol `Integracion`, audiencia `programas-api`) |
| `EVALUACION_POSTULACIONES_CLIENT_ID` / `_CLIENT_SECRET` | Cliente `evaluacion-postulaciones` (rol `ServicioInterno`, audiencia `postulaciones-api`) |
| `PROGRAMAS_EVALUACION_CLIENT_ID` / `_CLIENT_SECRET` | Cliente `programas-evaluacion` (rol `Integracion`, audiencia `evaluacion-api`) |
| `GESTION_BECAS_PROGRAMAS_CLIENT_ID` / `_CLIENT_SECRET` | Cliente `gestion-becas-programas` (rol `Integracion`, audiencia `programas-api`) |

El script de aprovisionamiento escribe en `.env` **solo los secretos que faltan**; nunca sobrescribe
un secreto existente. Los identificadores de cliente son fijos y ya están documentados en
`.env.example`.

## Ciclo de vida del realm

```powershell
# Primera importación (solo si el realm no existe)
docker compose up -d postgres keycloak

# Aplicar cambios sobre un Keycloak ya existente
powershell -ExecutionPolicy Bypass -File deploy/keycloak/aprovisionar-demo.ps1 `
    -ContrasenaDemo '<contraseña de demostración>' `
    -Programas '<uuid-del-programa>'

# Reiniciar el realm desde cero: borra también los datos de PostgreSQL
docker compose down -v
docker compose up -d postgres keycloak
```

`docker compose down -v` es destructivo: elimina el volumen `ascenso_postgres-datos` con las bases de
todos los microservicios y el realm. Úselo solo en un entorno de demo.

### Exportar sin secretos

```powershell
# --http-management-port evita chocar con el puerto 9000 de la instancia en ejecución.
docker compose exec -T keycloak /opt/keycloak/bin/kc.sh export `
    --realm ascenso --dir /tmp/export --users skip --http-management-port=19000
docker cp ascenso-keycloak:/tmp/export/ascenso-realm.json .\ascenso-export.json
```

El export no debe copiarse al repositorio tal cual: incluye campos `secret` de los clientes y datos
generados del entorno. Úselo como referencia, quite cualquier `secret` y no versione usuarios ni
credenciales. `--users skip` excluye los usuarios humanos, pero no los secretos de los clientes.

## Runbook de la demo

1. **Configurar el entorno.** Copiar `.env.example` a `.env` y completar las variables de la tabla
   anterior. Si los puertos `5432` u `8080` están ocupados, cambiar `POSTGRES_PORT`/`KEYCLOAK_PORT` y
   ajustar `KEYCLOAK_URL`.

2. **Levantar Keycloak.**

   ```powershell
   docker compose up -d postgres keycloak
   docker compose ps
   ```

   La primera vez importa `deploy/keycloak/realm-ascenso.json`.

3. **Verificar el punto de partida (opcional).** Sobre un realm sin aprovisionar, la verificación
   termina en rojo con código 1:

   ```powershell
   powershell -ExecutionPolicy Bypass -File deploy/keycloak/verificar-aprovisionamiento.ps1
   echo $LASTEXITCODE
   ```

4. **Aprovisionar usuarios, clientes y secretos.**

   ```powershell
   $env:KEYCLOAK_DEMO_CONTRASENA = '<contraseña de demostración>'
   $env:KEYCLOAK_DEMO_PROGRAMAS = '<uuid-del-programa>'
   powershell -ExecutionPolicy Bypass -File deploy/keycloak/aprovisionar-demo.ps1
   echo $LASTEXITCODE   # 0 = aplicado
   ```

   `coordinador.demo` recibe el rol `Coordinador`, el atributo `programas` y
   `es_jefatura_del_comite=true`. Los evaluadores reciben `MiembroDelComite` y `tipoDeMiembro`
   (`Interno` y `Externo`). Los tres usuarios de personal quedan con `CONFIGURE_TOTP`. El postulante
   recibe el rol `Postulante`.

   El realm usa `registrationEmailAsUsername` (HU-73): el **usuario real es el correo**. Las cuentas
   se inician sesión con `coordinador.demo@ascenso.test`, `evaluador1.demo@ascenso.test`,
   `evaluador2.demo@ascenso.test` y `postulante.demo@ascenso.test`.

5. **Verificar el aprovisionamiento.**

   ```powershell
   powershell -ExecutionPolicy Bypass -File deploy/keycloak/verificar-aprovisionamiento.ps1
   echo $LASTEXITCODE   # 0 = completo; 1 = faltantes; 2 = no se pudo verificar
   ```

6. **Iniciar sesión con segundo factor.**

   1. Arrancar el portal (`npm run dev` en `src/Web`) o abrir
      `http://localhost:8080/realms/ascenso/account`.
   2. Entrar con `coordinador.demo@ascenso.test` y la contraseña de demostración.
   3. Keycloak pide configurar la aplicación autenticadora (`CONFIGURE_TOTP`): escanear el código QR
      o escribir el secreto en la app y confirmar con el código de 6 dígitos.
   4. En las herramientas del navegador, abrir la solicitud del token (`.../protocol/openid-connect/token`)
      y copiar el `access_token` de la respuesta.
   5. Decodificarlo (por ejemplo en `https://jwt.io`) y comprobar:
      - `programas` es un arreglo con el UUID configurado;
      - `es_jefatura_del_comite` es `true`;
      - `amr` contiene `otp`;
      - `aud` incluye `evaluacion-api` (los audiences de las `*-api` los agrega `ascenso-web`).

7. **Verificar un cliente de servicio.** Pedir un token `client_credentials` con
   `evaluacion-programas` y comprobar que incluye el rol `Integracion` y la audiencia `programas-api`.
   No imprima el secreto:

   ```powershell
   $token = (Invoke-RestMethod -Method Post `
       -Uri "$env:KEYCLOAK_URL/realms/ascenso/protocol/openid-connect/token" `
       -Body @{ grant_type = 'client_credentials'; client_id = 'evaluacion-programas'; client_secret = $env:EVALUACION_PROGRAMAS_CLIENT_SECRET }).access_token
   $carga = $token.Split('.')[1].Replace('-', '+').Replace('_', '/')
   $carga = $carga.PadRight($carga.Length + (4 - $carga.Length % 4) % 4, '=')
   [Text.Encoding]::UTF8.GetString([Convert]::FromBase64String($carga)) | ConvertFrom-Json |
       Select-Object aud, @{ n = 'roles'; e = { $_.realm_access.roles } }
   ```

## Seguridad

- El realm versionado no contiene usuarios humanos, contraseñas, estados OTP ni campos `secret`.
- `.env` está en `.gitignore`; los scripts no imprimen contraseñas ni secretos.
- Una segunda ejecución conserva contraseñas, estados OTP y secretos existentes.
- Para rotar el secreto de un cliente, borrar su variable de `.env` y volver a ejecutar el script; o
  regenerarlo en la consola de Keycloak y actualizar `.env`.
- El perfil declarativo del realm habilita los atributos administrados (`unmanagedAttributePolicy`
  `ADMIN_EDIT`) para que `programas`, `es_jefatura_del_comite` y `tipoDeMiembro` puedan guardarse.

## Solución de problemas

| Síntoma | Causa y solución |
|---|---|
| La verificación devuelve 2 | Faltan `KEYCLOAK_ADMIN_USER`/`KEYCLOAK_ADMIN_PASSWORD` en `.env` o Keycloak no responde en `KEYCLOAK_URL`. |
| El realm no cambia tras editar el JSON | `--import-realm` no reimporta un realm existente. Ejecutar el script o `docker compose down -v` y volver a levantar. |
| Los atributos no aparecen en el token | Ejecutar el script para aplicar `unmanagedAttributePolicy=ADMIN_EDIT`; luego volver a iniciar sesión para obtener un token nuevo. |
| Login rechazado por segundo factor | La cuenta de personal tiene `CONFIGURE_TOTP`: completar el enrolamiento de la app autenticadora. |
| `403` en `Ascenso.Evaluacion.Api` | El token no trae `programas`, no trae `amr: otp` o no es de un `Coordinador` del programa solicitado. Volver a iniciar sesión con `coordinador.demo@ascenso.test` y revisar los claims. |
