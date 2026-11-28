# Tasks: HU-73 Crear mi cuenta e iniciar sesión

Referencias:
- `design.md` (decisiones 1 a 4).
- `docs/ddd/area-7/06-agregado-usuario.md` y `13-servicios-fabricas-y-repositorios.md`.

En cada grupo, las pruebas se escriben **antes** que el código (TDD: rojo → verde → refactor).

## 1. Esqueleto de `Ascenso.Identidad`

- [ ] 1.1 Crear la solución con Dominio, Aplicación, Infraestructura, Api y sus pruebas, siguiendo `src/Evaluacion`.
- [ ] 1.2 Pruebas de arquitectura, esquema `identidad`, bitácora local y outbox.
- [ ] 1.3 Configurar el realm `ascenso` de Keycloak (política de contraseñas, verificación de correo, fuerza bruta) como código.

## 2. Dominio

- [ ] 2.1 Escribir las pruebas de `Usuario` y verificar que fallan: creación pendiente de verificación con rol Postulante; activación; bloqueo; `AsignarRolBecario` idempotente (CA-73.5).
- [ ] 2.2 Implementar el agregado y sus value objects. Verificar que pasan.

## 3. Aplicación e infraestructura

- [ ] 3.1 Escribir las pruebas de `CrearCuentaDePostulante` con un doble de `IProveedorDeIdentidad` y verificar que fallan: cuenta nueva, FA-2, sin aceptar datos, CA-73.3 (mensaje genérico).
- [ ] 3.2 Implementar el caso de uso, el adaptador de Keycloak y el traductor de sus eventos a la bitácora.
- [ ] 3.3 Pruebas de integración con un contenedor de Keycloak: CA-73.1, CA-73.2, FA-3 (enlace vencido), CA-73.4 (bloqueo), FA-5 (recuperación).
- [ ] 3.4 Manejador de `OfertaDeBecaAceptada`.

## 4. Cierre

- [ ] 4.1 Verificar que cada escenario del spec tiene al menos una prueba.
- [ ] 4.2 Ejecutar `openspec validate hu73-crear-cuenta-e-iniciar-sesion --strict`.
