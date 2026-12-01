# Tasks: HU-75 Gestionar usuarios internos y evaluadores externos

Referencias:
- `design.md` (decisiones 1 a 6).
- `docs/ddd/area-7/06-agregado-usuario.md` y `07-agregado-tipo-de-usuario.md`.

En cada grupo, las pruebas se escriben **antes** que el código (TDD: rojo → verde → refactor). Depende de las HU-73, HU-74 y HU-76.

## 1. Dominio

- [ ] 1.1 Escribir las pruebas de `Usuario` interno y verificar que fallan: CA-75.1 (alta), FA-2 (externo solo con tipo y alcance de comité), cambio de tipo y alcance con evento, desactivar, reactivar (FA-7), restablecer segundo factor (FA-6), sin método de borrado.
- [ ] 1.2 Implementar los métodos y `AlcanceDeProgramas`. Verificar que pasan.

## 2. Aplicación

- [ ] 2.1 Escribir las pruebas de los casos de uso y verificar que fallan: solo Dirección; CA-75.2 (correo de becario); tipo incompatible (RD-24); CA-75.7 (última Dirección, también con dos solicitudes simultáneas).
- [ ] 2.2 Implementar los casos de uso y la ampliación de `IProveedorDeIdentidad`. Verificar que pasan.

## 3. Integración

- [ ] 3.1 Prueba de CA-75.4: cambio de alcance aplicado en la misma sesión.
- [ ] 3.2 Prueba de desactivación con sesión abierta (cierre de sesiones en Keycloak).
- [ ] 3.3 Contrato de `UsuarioDesactivado` con el Área 2 y prueba de CA-75.5.
- [ ] 3.4 Endpoints de administración de usuarios con el permiso `GestionarUsuarios`.

## 4. Cierre

- [ ] 4.1 Verificar que cada escenario del spec tiene al menos una prueba.
- [ ] 4.2 Ejecutar `openspec validate hu75-gestionar-usuarios-internos --strict`.
