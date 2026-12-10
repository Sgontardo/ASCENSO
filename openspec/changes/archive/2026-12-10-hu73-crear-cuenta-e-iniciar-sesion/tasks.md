# Tasks: HU-73 Crear mi cuenta e iniciar sesión

Referencias:
- `design.md` (decisiones 1 a 4).
- `docs/ddd/area-7/06-agregado-usuario.md` y `13-servicios-fabricas-y-repositorios.md`.

En cada grupo, las pruebas se escriben **antes** que el código (TDD: rojo → verde → refactor).

## 1. Contexto en `Ascenso.Administracion`

- [x] 1.1 Crear la solución con Dominio, Aplicación, Infraestructura, Api y sus pruebas, siguiendo `src/Evaluacion` (hecho en el esqueleto común de las Áreas 6 y 7).
- [x] 1.2 Pruebas de arquitectura, base `ascenso_identidad`, bitácora local y outbox.
- [x] 1.3 Configurar el realm `ascenso` de Keycloak (política de contraseñas, verificación de correo, fuerza bruta) como código.

## 2. Dominio

- [x] 2.1 Escribir las pruebas de `Cuenta` y verificar que fallan: creación pendiente de verificación con rol Postulante; activación; bloqueo; `AsignarRolBecario` idempotente (CA-73.5).
- [x] 2.2 Implementar el agregado y sus value objects. Verificar que pasan.

## 3. Aplicación e infraestructura

- [x] 3.1 Escribir las pruebas de `CrearCuentaDePostulante` con un doble de `IProveedorDeIdentidad` y verificar que fallan: cuenta nueva, FA-2, sin aceptar datos, CA-73.3 (mensaje genérico).
- [x] 3.2 Implementar el caso de uso, el adaptador de Keycloak y el traductor de sus eventos a la bitácora.
- [x] 3.3 Pruebas de integración con un contenedor de Keycloak: CA-73.1, CA-73.2, CA-73.4 (bloqueo) y FA-5 (recuperación).
- [x] 3.4 Manejador de `BecarioHabilitado` (agrega el rol Becario/a a la misma cuenta).

## 4. Cierre

- [x] 4.1 Verificar que cada escenario del spec tiene al menos una prueba.
- [x] 4.2 Ejecutar `openspec validate hu73-crear-cuenta-e-iniciar-sesion --strict`.
