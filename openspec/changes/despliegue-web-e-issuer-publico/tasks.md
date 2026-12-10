# Tasks — Despliegue web y emisor público de Keycloak

Cada grupo escribe primero sus pruebas y confirma el fallo (rojo → verde). No se versionan secretos ni
se modifican usuarios de Keycloak.

## 1. Emisor público en Evaluación

- [ ] 1.1 Extender `ApiDePrueba` de Evaluación para emitir tokens con un emisor indicado y configurar
      `ValidIssuers`; agregar pruebas de emisor público aceptado, emisor interno aceptado, emisor
      ajeno rechazado y ausencia de configuración; confirmar el fallo rojo inicial.
- [ ] 1.2 Implementar en `ConfiguracionDeSeguridad` la lectura de `EVALUACION_KEYCLOAK_ISSUER` (con
      respaldo en `KEYCLOAK_ISSUER`) y fijar `ValidIssuers` con el emisor interno y el público; verificar
      que las pruebas de 1.1 pasan y que las existentes de seguridad siguen verdes.
- [ ] 1.3 Agregar `EVALUACION_KEYCLOAK_ISSUER` al servicio `evaluacion` de `docker-compose.yml` y
      documentarla en `.env.example`; verificar con `docker compose config` que resuelve el emisor
      público esperado.

## 2. Emisor público en Programas

- [ ] 2.1 Extender `ApiDePrueba` de Programas para configurar `ValidIssuers` y agregar las mismas
      pruebas de emisor público, interno, ajeno y sin configuración; confirmar el fallo rojo inicial.
- [ ] 2.2 Implementar en `ConfiguracionDeSeguridad` la lectura de `PROGRAMAS_KEYCLOAK_ISSUER` (con
      respaldo en `KEYCLOAK_ISSUER`) y fijar `ValidIssuers` con ambos emisores; verificar que las
      pruebas de 2.1 y las existentes de seguridad pasan.
- [ ] 2.3 Agregar `PROGRAMAS_KEYCLOAK_ISSUER` al servicio `programas` de `docker-compose.yml` y
      documentarla en `.env.example`; verificar con `docker compose config` que resuelve el emisor
      público esperado.

## 3. Servicio Web con `next start`

- [ ] 3.1 Crear `src/Web/Dockerfile` multi-stage y `src/Web/.dockerignore`; verificar que
      `docker build -f src/Web/Dockerfile src/Web` termina sin errores.
- [ ] 3.2 Agregar el servicio `web` a `docker-compose.yml` con build args, puerto y `depends_on`, y
      documentar `WEB_PORT` y `POSTULACIONES_API_URL` en `.env.example`; verificar con
      `docker compose config` y con `docker compose up -d --build web` que el portal responde en
      `http://localhost:3000`.
- [ ] 3.3 Verificar que el build usa `NEXT_PUBLIC_API_URL=http://localhost:5002`,
      `NEXT_PUBLIC_KEYCLOAK_URL=http://localhost:8080`, `POSTULACIONES_API_URL=http://postulacion:8080`
      y `PROGRAMAS_API_URL=http://programas:8080`; confirmar que un cambio de estas variables exige
      reconstruir la imagen.
- [ ] 3.4 Documentar en `docs/operacion/despliegue-web.md` el build, el arranque, la reconstrucción por
      cambio de variables, el redirect de Keycloak y el CORS de Evaluación; verificar que los comandos
      documentados se ejecutan tal cual.

## 4. Verificación integrada

- [ ] 4.1 Ejecutar `docker compose up -d --build` y verificar `/salud` de `postulacion`, `evaluacion` y
      `programas`, y la carga del portal en `:3000`.
- [ ] 4.2 Aprovisionar los usuarios demo de Keycloak y verificar el login real del Coordinador con 2FA;
      recorrer una pantalla de Postulaciones, una de Evaluación y una de Programas sin `401`.
- [ ] 4.3 Ejecutar las pruebas de `src/Evaluacion/Ascenso.Evaluacion.sln` y de
      `src/Programas/Ascenso.Programas.sln`, y validar el change con
      `openspec.cmd validate despliegue-web-e-issuer-publico --strict`; confirmar que no hay secretos ni
      cambios de Keycloak en el diff.

## Workflow follow-up

- Con el entorno desplegado, completar la verificación E2E de los Flujos 1–3 de
  `area2-cierre-integraciones-y-contratos`.
- Abrir el PR hacia `develop` para revisión (merge a cargo de Sergio).
- Tras integrar, archivar con `openspec.cmd archive despliegue-web-e-issuer-publico --yes`.
