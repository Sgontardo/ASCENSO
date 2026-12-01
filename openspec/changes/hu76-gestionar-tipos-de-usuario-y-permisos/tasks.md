# Tasks: HU-76 Gestionar tipos de usuario y permisos

Referencias:
- `design.md` (decisiones 1 a 5).
- `docs/ddd/area-7/07-agregado-tipo-de-usuario.md`.

En cada grupo, las pruebas se escriben **antes** que el código (TDD: rojo → verde → refactor). Depende de la HU-73.

## 1. Dominio

- [ ] 1.1 Escribir las pruebas y verificar que fallan:
  - tipos base sembrados;
  - FA-2: crear tipo; nombre repetido → error;
  - CA-76.2: evaluar + emitir ranking → error con el choque; rúbricas + registrar desembolsos → error;
  - CA-76.4: quitar gestionar usuarios a Dirección → error;
  - todo tipo interno exige segundo factor;
  - FA-5: Postulante y Becario/a no editables.
- [ ] 1.2 Implementar `Permiso`, `TipoDeUsuario` y `CatalogoDeIncompatibilidades`. Verificar que pasan.

## 2. Aplicación

- [ ] 2.1 Escribir las pruebas de `PrevisualizarCambioDePermisos`, `CambiarPermisosDeTipo` y `EliminarTipoDeUsuario` y verificar que fallan: CA-76.5 (conteo y bitácora), CA-76.3 (tipo en uso).
- [ ] 2.2 Implementar los casos de uso. Verificar que pasan.

## 3. Integración y API

- [ ] 3.1 Prueba de CA-76.1: permiso agregado efectivo en la siguiente operación (invalidación de caché).
- [ ] 3.2 Endpoints con el permiso `GestionarTiposDeUsuario`; migración `Hu76TiposDeUsuario`.

## 4. Cierre

- [ ] 4.1 Verificar que cada escenario del spec tiene al menos una prueba.
- [ ] 4.2 Ejecutar `openspec validate hu76-gestionar-tipos-de-usuario-y-permisos --strict`.
- [ ] 4.3 Pedir a cada área la lista de operaciones que necesitan permiso.
