# Tasks: HU-05 Crear y enviar una postulación dentro de la ventana

Referencias:
- `design.md` (decisiones 1 a 6).
- `docs/ddd/area-1/08-agregado-postulacion.md`.

En cada grupo, las pruebas se escriben **antes** que el código (TDD: rojo → verde → refactor).

## 1. Modelo de dominio documentado

- [ ] 1.1 Actualizar `08-agregado-postulacion.md` con RD-116 a RD-119 y el evento `PostulacionIniciada`.
- [ ] 1.2 Actualizar `13-eventos-de-dominio.md` y `16-trazabilidad-reglas.md`.

## 2. Dominio

- [ ] 2.1 Escribir las pruebas de `EstadoPostulacion` (transiciones permitidas y prohibidas, RN-26) y verificar que fallan.
- [ ] 2.2 Escribir las pruebas de `Postulacion.Iniciar` y `Enviar` y verificar que fallan:
  - CA-05.1 envío válido con número y copia; CA-05.2 faltante; CA-05.3 opcionales;
  - CA-05.4 ciclo Programado y Cerrado; CA-05.6 hora del servidor;
  - acumulación conservada; RD-118 carrera no elegible; RD-119 doble envío.
- [ ] 2.3 Escribir las pruebas de `NumeroPostulacion` y `CopiaPerfil`.
- [ ] 2.4 Implementar. Verificar que pasan.

## 3. Aplicación

- [ ] 3.1 Escribir las pruebas de `IniciarPostulacion` con dobles del verificador de doble beneficio (FA-1) y de `EnviarPostulacion`. Verificar que fallan.
- [ ] 3.2 Implementar comandos y validadores. Verificar que pasan.

## 4. Infraestructura

- [ ] 4.1 Migración de `postulaciones` con el índice único parcial, cambios de estado, copias del perfil y secuencias de número.
- [ ] 4.2 Prueba de integración: dos creaciones simultáneas dejan una (RD-116); dos envíos simultáneos dejan un evento (RD-119).
- [ ] 4.3 Prueba de integración: CA-01.6 la copia no cambia al actualizar el perfil.
- [ ] 4.4 Eventos `PostulacionIniciada` y `PostulacionRecibida` por outbox (CA-05.7).

## 5. API y autorización

- [ ] 5.1 Endpoints de la decisión 6; postulación ajena responde 404.
- [ ] 5.2 Frontend: avance de obligatorios, lista de faltantes y mensaje de ciclo cerrado; conserva el avance (FA-6).

## 6. Verificación de la HU

- [ ] 6.1 Verificar que cada escenario del spec (CA-05.1 a CA-05.7, FA-1 a FA-7, RD-116 a RD-119) tiene al menos una prueba.
- [ ] 6.2 Ejecutar `dotnet test src/Postulaciones/Ascenso.Postulaciones.sln`.
- [ ] 6.3 Ejecutar `openspec validate hu05-crear-enviar-postulacion --strict`.

- [ ] Probar el límite exacto de cierre y el reemplazo tras el envío sin alterar la copia del perfil.

## Workflow follow-up

- [ ] Abrir el PR de `feature/hu05-crear-enviar-postulacion` hacia `develop`; el merge lo hace Sergio.
- [ ] Tras el merge, archivar con `openspec archive hu05-crear-enviar-postulacion --yes`.
