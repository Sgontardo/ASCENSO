# Proposal

## Why

La capa Web no tiene Dockerfile ni servicio en `docker-compose.yml`, así que no puede desplegarse junto
con los microservicios. Además, con Keycloak real dentro de Compose el navegador obtiene tokens con el
emisor público `http://localhost:8080/...`, mientras que Evaluación y Programas validan contra el
emisor interno `http://keycloak:8080/...`; el portal queda desplegado pero las pantallas de esas áreas
responden `401`. Postulaciones ya resuelve esto con `POSTULACIONES_KEYCLOAK_ISSUER`.

Sin esta corrección no se puede mostrar mañana el portal completo con autenticación real.

### Trazabilidad RF / RNF

- **RF-37:** validación del JWT de Keycloak en cada API y autorización por rol y claims.
- **RNF (Despliegue, Operabilidad y Seguridad):** portal ejecutable en Compose, configuración
  declarativa por variables de entorno y aceptación segura del emisor público sin debilitar la
  validación de firma, audiencia ni vencimiento.
- **HU-14 a HU-25 (Área 2) y portal web:** recorrido del Flujo 1–3 desde el navegador.

## What Changes

- Agregar `src/Web/Dockerfile` multi-stage con `npm ci`, `npm run build` y `npm start` (`next start`),
  sin cambiar a `output: "standalone"`.
- Agregar `src/Web/.dockerignore`.
- Agregar el servicio `web` a `docker-compose.yml`, publicado en `:3000`, con build args para
  `NEXT_PUBLIC_*` y `POSTULACIONES_API_URL`/`PROGRAMAS_API_URL`.
- Documentar `WEB_PORT` y `POSTULACIONES_API_URL` en `.env.example`.
- Agregar a Evaluación y Programas la configuración de emisores aceptados
  (`KEYCLOAK_ISSUER`/`EVALUACION_KEYCLOAK_ISSUER`/`PROGRAMAS_KEYCLOAK_ISSUER`) que agrega el emisor
  público a `ValidIssuers` sin quitar el emisor interno del realm ni cambiar `Authority`.
- Agregar pruebas de integración con tokens firmados por la clave de prueba y emitidos por el emisor
  público y por el emisor interno.

## Capabilities

### New Capabilities

<!-- Ninguna. -->

### Modified Capabilities

- `web-frontend`: despliegue del portal en un contenedor Next.js con `next start` y configuración de
  build para Compose.
- `evaluacion`: aceptación del emisor público de Keycloak además del emisor interno cuando el
  servicio corre en contenedor.
- `programas-y-fondos`: aceptación del emisor público de Keycloak además del emisor interno cuando el
  servicio corre en contenedor.

## Impact

- **Artefactos afectados:** `src/Web/Dockerfile`, `src/Web/.dockerignore`, `docker-compose.yml`,
  `.env.example`, `src/Evaluacion/Ascenso.Evaluacion.Api/Seguridad/ConfiguracionDeSeguridad.cs`,
  `src/Programas/Ascenso.Programas.Api/Seguridad/ConfiguracionDeSeguridad.cs` y sus pruebas de
  integración.
- **Microservicios afectados:** Web (Área 2/portal), Evaluación (Área 2) y Programas (Área 3).
- **No afectados:** Postulaciones, Keycloak (realm, usuarios y secretos), base de datos y código de
  negocio.
- **Dependencia:** requiere el change `keycloak-aprovisionamiento-demo` ya integrado y los usuarios
  demo aprovisionados en tiempo de ejecución.
