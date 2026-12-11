# Design

## Context

El portal `src/Web` es una aplicación Next.js 16 que hoy se ejecuta solo con `npm run dev`; no tiene
Dockerfile ni servicio en Compose. Postulaciones ya tiene Dockerfile, migraciones al iniciar y el
override `POSTULACIONES_KEYCLOAK_ISSUER`, que acepta el emisor público del navegador mientras el
contenedor consulta Keycloak por la red interna.

Evaluación y Programas validan con `KEYCLOAK_URL=http://keycloak:8080`, por lo que el emisor esperado
es el interno. Los tokens del navegador llegan con `iss = http://localhost:8080/...`. En Compose eso
produce `401`. Además, los tokens de servicio que se emiten dentro de la red tienen el emisor interno,
así que la solución no puede aceptar solo el público.

Ver `proposal.md` para la motivación y las specs de `web-frontend`, `evaluacion` y
`programas-y-fondos` para los requisitos.

## Goals / Non-Goals

**Goals:**

- Construir y ejecutar el portal en un contenedor Next.js con `next start`.
- Publicar el portal en Compose en el puerto `3000`.
- Pasar la configuración pública y las rewrites como build args.
- Aceptar en Evaluación y Programas tanto el emisor público como el interno del realm.
- Cubrir con pruebas de integración ambos emisores y el rechazo de un tercero.
- Mantener el redirect de Keycloak y los orígenes CORS coherentes con el portal.

**Non-Goals:**

- No cambiar a `output: "standalone"`.
- No modificar Postulaciones.
- No versionar usuarios, contraseñas o secretos de Keycloak.
- No sembrar datos de Programas o Postulaciones.
- No agregar un gateway ni un proxy inverso adicional.

## Decisions

### D1. Imagen del portal con `next start`

`src/Web/Dockerfile` es multi-stage sobre `node:22-alpine`:

1. `deps`: `npm ci` con `package-lock.json`.
2. `build`: copia `node_modules`, el código y los build args; ejecuta `npm run build`.
3. `runner`: copia `package.json`, `node_modules`, `.next` y `public`; ejecuta `npm start`
   (`next start`) con `PORT=3000` y `HOSTNAME=0.0.0.0`.

**Alternativa descartada:** `output: "standalone"`. Reduce el tamaño de la imagen, pero exige tocar
`next.config.ts` y cambia el flujo de build. Para la demo se prioriza el menor riesgo.

### D2. Configuración de build

`NEXT_PUBLIC_*` se incrusta en el bundle del navegador y `next.config.ts` evalúa las rewrites al
construir. Por eso el Dockerfile recibe como `ARG` y `ENV`:

- `NEXT_PUBLIC_API_URL` (Evaluación desde el navegador).
- `NEXT_PUBLIC_KEYCLOAK_URL`, `NEXT_PUBLIC_KEYCLOAK_REALM`,
  `NEXT_PUBLIC_KEYCLOAK_CLIENT_ID` y `NEXT_PUBLIC_AUTH_MODO`.
- `NEXT_PUBLIC_EVALUACION_PROGRAMA_DEFECTO` y `NEXT_PUBLIC_EVALUACION_CICLO_DEFECTO`.
- `POSTULACIONES_API_URL=http://postulacion:8080`.
- `PROGRAMAS_API_URL=http://programas:8080`.

Un cambio en estas variables exige reconstruir la imagen. Se documenta en el runbook y en
`.env.example`.

**Alternativa descartada:** configuración en runtime. Next no expone `NEXT_PUBLIC_*` en runtime sin un
endpoint de configuración adicional; sería un cambio mayor y fuera del alcance.

### D3. Servicio `web` en Compose

Se agrega el servicio `web` con `build.context: ./src/Web`, `dockerfile: Dockerfile`, build args,
`ports: ${WEB_PORT:-3000}:3000`, `environment` de runtime para `PORT`, `HOSTNAME`,
`POSTULACIONES_API_URL` y `PROGRAMAS_API_URL`, y `depends_on` de `postulacion`, `evaluacion`,
`programas` y `keycloak`. No se agrega healthcheck propio; el portal se verifica con una petición a
`http://localhost:3000`.

### D4. Emisores aceptados en Evaluación y Programas

Se agrega una variable de emisor público por servicio, con respaldo en `KEYCLOAK_ISSUER`:

- `EVALUACION_KEYCLOAK_ISSUER`
- `PROGRAMAS_KEYCLOAK_ISSUER`

En `ConfiguracionDeSeguridad` de cada API:

- Se conserva `Authority = {KEYCLOAK_URL}/realms/{KEYCLOAK_REALM}` para descargar el JWKS y validar
  firma, audiencia y vencimiento.
- Se calcula el emisor interno del realm.
- Si hay emisor público configurado, se fija `ValidIssuers` con ambos emisores, sin duplicados.
- Si no hay emisor público, se conserva el comportamiento actual (solo emisor interno).

Así el navegador (emisor público) y los clientes de servicio (emisor interno) siguen funcionando.

**Alternativa descartada:** usar solo `ValidIssuer` público como hace Postulaciones. Rechazaría los
tokens de servicio emitidos dentro de la red. No se modifica Postulaciones para no ampliar el alcance;
se deja anotado como observación.

### D5. Pruebas primero

En Evaluación y Programas:

- Extender la fábrica de pruebas para emitir tokens con un emisor indicado y configurar
  `ValidIssuers` con el emisor interno y el público.
- Escribir primero la prueba de token con emisor público (debe fallar antes del cambio).
- Cubrir token con emisor interno, token de otro emisor y ausencia de configuración.

En Web:

- Verificar el build de la imagen y el arranque con `docker compose up -d --build web`.
- Verificar que el HTML del portal responde en `:3000` y que las rewrites apuntan a los servicios
  internos.
- La verificación funcional de login y llamadas se hace en la tarea integrada con Keycloak.

### D6. Redirect y CORS

- El cliente `ascenso-web` ya tiene redirect `http://localhost:3000/*`; si `WEB_PORT` cambia, se debe
  actualizar en Keycloak antes de la demo.
- Evaluación en Development ya permite `http://localhost:3000`; si el portal usa otro origen, se
  ajusta `CORS_ORIGENES_PERMITIDOS`.
- Las llamadas a Postulaciones y Programas pasan por las rewrites de Next; no requieren CORS en el
  navegador.

## Risks / Trade-offs

- **[Variables públicas incrustadas en el build]** → documentar que un cambio de URL o puerto exige
  `docker compose build web`.
- **[Descarga de `next/font/google` durante el build]** → el build de Docker necesita internet; si
  falla, se puede usar una fuente local en un cambio aparte.
- **[Imagen más grande por `node_modules`]** → aceptable para la demo; `standalone` queda como mejora
  posterior.
- **[Aceptar dos emisores]** → se aceptan únicamente los emisores exactos configurados; la firma,
  audiencia y vencimiento se siguen validando. Un token de otro emisor se rechaza.
- **[Postulaciones con `ValidIssuer` público único]** → fuera del alcance; si se detecta un problema
  con tokens de servicio hacia Postulaciones, se corrige en un cambio posterior.

## Migration Plan

1. Agregar `src/Web/Dockerfile` y `.dockerignore`.
2. Agregar el servicio `web` a `docker-compose.yml` y las variables a `.env.example`.
3. Agregar `EVALUACION_KEYCLOAK_ISSUER` y `PROGRAMAS_KEYCLOAK_ISSUER` a Compose.
4. Escribir las pruebas de emisor público/interno y confirmar el rojo.
5. Implementar `ValidIssuers` en Evaluación y Programas.
6. Construir y levantar todo; verificar `/salud`, portal y login real.
7. Aprovisionar los usuarios demo de Keycloak y recorrer el portal.

**Rollback:** eliminar el servicio `web` y los build args; quitar las variables de emisor público y
volver a `ValidIssuer`/emisor interno. No hay migraciones de datos ni cambios de esquema.
