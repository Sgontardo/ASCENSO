# Tasks — Aprovisionamiento reproducible de Keycloak para la demo

Cada grupo escribe primero su verificación y confirma el fallo (rojo → verde). No se versionan
usuarios con contraseñas, secretos ni estados OTP.

## 1. Verificación primero

- [x] 1.1 Escribir `deploy/keycloak/verificar-aprovisionamiento.ps1` con las comprobaciones de mappers,
      usuarios demo, roles, atributos y clientes de servicio; ejecutarlo contra el Keycloak actual y
      confirmar que falla con código distinto de cero por los elementos faltantes.
- [x] 1.2 Documentar en el propio script el contrato de salida (0 = completo, 1 = faltantes) y
      verificar que no imprime secretos.

## 2. Realm versionado

- [x] 2.1 Agregar los mappers `programas` y `es_jefatura_del_comite` a `ascenso-web` en
      `deploy/keycloak/realm-ascenso.json` y verificar con `openspec.cmd validate --strict` que el
      JSON sigue siendo válido para el realm.
- [x] 2.2 Agregar los clientes `evaluacion-programas`, `evaluacion-postulaciones`,
      `programas-evaluacion` y `gestion-becas-programas` con cuenta de servicio, rol de realm y
      audiencia; verificar que cada uno tiene el rol y la audiencia esperados en el JSON.
- [x] 2.3 Confirmar con una búsqueda en `realm-ascenso.json` que no contiene usuarios, contraseñas,
      estados OTP ni campo `secret`.

## 3. Aprovisionamiento idempotente

- [x] 3.1 Escribir `deploy/keycloak/aprovisionar-demo.ps1` para crear o actualizar los usuarios
      `coordinador.demo`, `evaluador1.demo`, `evaluador2.demo` y `postulante.demo` con sus roles,
      atributos y `CONFIGURE_TOTP`; verificarlo ejecutándolo dos veces sin duplicados.
- [x] 3.2 Obtener los secretos de los clientes de servicio y dejarlos en `.env` solo si faltan;
      verificar que el script no imprime secretos en la salida.
- [x] 3.3 Confirmar que el script no persiste contraseñas, estados OTP ni secretos en archivos
      versionados y que los cambios en `.env` quedan fuera de git.

## 4. Documentación operativa

- [x] 4.1 Crear `docs/operacion/keycloak-demo.md` con el runbook, el ciclo de vida del realm, el reset
      con `down -v`, la exportación sin secretos y los pasos de login con 2FA; verificar que los
      comandos documentados se ejecutan tal cual.
- [x] 4.2 Actualizar `.env.example` con los nombres de las variables nuevas, siempre vacíos, y
      verificar que no contiene valores ni secretos.

## 5. Verificación integrada

- [x] 5.1 Reimportar el realm desde cero o aplicar el script al realm existente y ejecutar
      `verificar-aprovisionamiento.ps1` hasta obtener código 0.
- [x] 5.2 Verificar el login real de `coordinador.demo` con 2FA y confirmar en el token los claims
      `programas`, `es_jefatura_del_comite`, `amr` y `aud`.
- [x] 5.3 Verificar que `Ascenso.Evaluacion.Api` acepta el token en un endpoint de coordinador y
      rechaza sin `programas` o sin `amr: otp`.
- [x] 5.4 Verificar que un token `client_credentials` de `evaluacion-programas` incluye el rol
      `Integracion` y la audiencia `programas-api`, y que Programas acepta la llamada autenticada.
- [x] 5.5 Ejecutar `openspec.cmd validate keycloak-aprovisionamiento-demo --strict` y confirmar que el
      diff no incluye código de microservicios, Dockerfiles de Postulaciones o Web, ni secretos.

## Workflow follow-up

- Con el entorno aprovisionado, completar la tarea 7.2 (E2E de Flujos 1–3) de
  `area2-cierre-integraciones-y-contratos`.
- Abrir el PR hacia `develop` para revisión (merge a cargo de Sergio).
- Tras integrar, archivar con `openspec.cmd archive keycloak-aprovisionamiento-demo --yes`.
