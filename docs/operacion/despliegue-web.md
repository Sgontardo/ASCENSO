# Despliegue del portal web

Runbook del portal `src/Web` (React + Next.js) dentro de Docker Compose: cómo se construye, cómo se
arranca, por qué un cambio de variables exige reconstruir la imagen y qué debe coincidir con Keycloak y
Evaluación para que el login y las llamadas del navegador no fallen.

## Requisitos

- Docker con Compose.
- `.env` completo en la raíz del repositorio (copiado de `.env.example`). Ningún secreto se versiona.
- Los puertos del portal (`WEB_PORT`, `3000` por defecto), de Keycloak (`KEYCLOAK_PORT`) y de los
  servicios de API libres en la máquina.

## Construcción y arranque

```powershell
# Construir solo la imagen del portal (usa npm ci + npm run build dentro de la imagen)
docker compose build web

# Arrancar el portal (levanta también sus dependencias: postulacion, evaluacion, programas y keycloak)
docker compose up -d web

# Verificar que el portal responde
Invoke-WebRequest -Uri http://localhost:3000 -UseBasicParsing | Select-Object StatusCode
```

El contenedor ejecuta `next start` en el puerto `3000` (variables `PORT=3000` y `HOSTNAME=0.0.0.0`) y
Compose lo publica en `${WEB_PORT:-3000}`. Para ver los registros:

```powershell
docker compose logs -f web
```

Para construir la imagen sin Compose (útil para probar cambios de `src/Web`):

```powershell
docker build -f src/Web/Dockerfile -t ascenso-web src/Web
docker run --rm -p 3000:3000 ascenso-web
```

## Variables de build: cambiar cualquiera exige reconstruir la imagen

Next incrusta las variables `NEXT_PUBLIC_*` en el bundle del navegador y resuelve las rewrites al
construir. Por eso no basta con reiniciar el contenedor: hay que reconstruir la imagen.

| Build arg | Valor en Compose | Uso |
|---|---|---|
| `NEXT_PUBLIC_API_URL` | `http://localhost:${EVALUACION_PORT:-5002}` | Base de Evaluación que llama el navegador |
| `NEXT_PUBLIC_KEYCLOAK_URL` | `http://localhost:${KEYCLOAK_PORT:-8080}` | Keycloak del flujo Authorization Code + PKCE |
| `NEXT_PUBLIC_KEYCLOAK_REALM` | `ascenso` | Realm del proyecto |
| `NEXT_PUBLIC_KEYCLOAK_CLIENT_ID` | `ascenso-web` | Cliente público del portal |
| `NEXT_PUBLIC_AUTH_MODO` | `real` | Fuerza el login real (el modo simulado es solo para desarrollo) |
| `POSTULACIONES_API_URL` | `http://postulacion:8080` | Destino interno de las rewrites `/api/postulaciones/*` |
| `PROGRAMAS_API_URL` | `http://programas:8080` | Destino interno de las rewrites `/api/programas/*` |

Ejemplo de reconstrucción tras cambiar `KEYCLOAK_PORT` o las URLs públicas en `.env`:

```powershell
docker compose build web
docker compose up -d web
```

## Puerto, redirect de Keycloak y CORS de Evaluación

- **Redirect del cliente público.** El cliente `ascenso-web` de `deploy/keycloak/realm-ascenso.json`
  declara el redirect `http://localhost:3000/*` y el `rootUrl` `http://localhost:3000`. El portal debe
  ejecutarse en ese origen para que Keycloak regrese la sesión al portal.
- **Cambio de puerto.** Si se cambia `WEB_PORT` a otro valor, antes de la demo hay que actualizar en
  Keycloak las redirect URIs del cliente `ascenso-web` (`http://localhost:<WEB_PORT>/*` y el `rootUrl`),
  y reconstruir la imagen si además cambia alguna variable `NEXT_PUBLIC_*`.
- **CORS de Evaluación.** En Development, Evaluación permite `http://localhost:3000` por defecto. Si el
  portal usa otro origen, definir `CORS_ORIGENES_PERMITIDOS` con ese origen (lista separada por comas) en
  `.env` y recrear el contenedor `evaluacion`.
- **Postulaciones y Programas** no necesitan CORS en el navegador: el portal los llama a través de sus
  rewrites internas (`/api/postulaciones/*` y `/api/programas/*`).

## Qué revisar si el portal no responde o las pantallas dan 401

1. `docker compose ps` muestra `ascenso-web` en ejecución y el puerto publicado esperado.
2. `docker compose logs web` no muestra errores de arranque de `next start`.
3. El token del navegador y la configuración del servicio comparten emisor: Evaluación y Programas
   aceptan el emisor público (`EVALUACION_KEYCLOAK_ISSUER`, `PROGRAMAS_KEYCLOAK_ISSUER`) además del
   interno del contenedor. Un `401` con token válido suele indicar que el emisor público no está
   configurado en el servicio o que el token se emitió con otro realm.
4. Un `401` solo en llamadas desde el navegador a Evaluación puede ser CORS: revise
   `CORS_ORIGENES_PERMITIDOS` y el origen real del portal.
