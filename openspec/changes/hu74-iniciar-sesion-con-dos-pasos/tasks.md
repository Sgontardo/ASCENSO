# Tasks: HU-74 Iniciar sesión con verificación en dos pasos

Referencias:
- `design.md` (decisiones 1 a 4).
- `docs/ddd/area-7/06-agregado-usuario.md` y `09-servicio-de-autorizacion.md`.

En cada grupo, las pruebas se escriben **antes** que el código (TDD: rojo → verde → refactor). Depende de la HU-73.

## 1. Keycloak

- [ ] 1.1 Configurar como código el flujo con OTP condicional por rol, la *required action* de OTP y la protección contra fuerza bruta.
- [ ] 1.2 Pruebas de integración con un contenedor de Keycloak: CA-74.2 (comité externo), FA-1 (primer ingreso), CA-74.3 (5 códigos), código vencido, CA-74.5 (postulante sin OTP).

## 2. Política común

- [ ] 2.1 Escribir las pruebas de la política `SesionConDosPasos` y verificar que fallan: token interno sin marca → 401; con marca → pasa; token de postulante sin marca → pasa.
- [ ] 2.2 Implementar la política en el paquete compartido y aplicarla por defecto a los endpoints del personal.
- [ ] 2.3 Prueba de CA-74.4 (revocar una beca sin segundo factor) y de CA-74.1 (pantalla financiera).
- [ ] 2.4 Prueba de arquitectura: ningún endpoint interno sin la política.

## 3. Bitácora y restablecimiento

- [ ] 3.1 Traductor de eventos de Keycloak a `SesionIniciadaConDosPasos`, `SegundoFactorConfigurado` y `VerificacionEnDosPasosFallida`; aviso de bloqueo.
- [ ] 3.2 Prueba de FA-4: tras restablecer, el siguiente ingreso pide vincular de nuevo.

## 4. Cierre

- [ ] 4.1 Verificar que cada escenario del spec tiene al menos una prueba.
- [ ] 4.2 Ejecutar `openspec validate hu74-iniciar-sesion-con-dos-pasos --strict`.
