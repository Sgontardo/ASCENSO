# Tasks: HU-05 Crear y enviar una postulación dentro de la ventana

Referencias:
- `design.md` (decisiones 1 a 6).
- `docs/ddd/area-1/08-agregado-postulacion.md`.

En cada grupo, las pruebas se escriben **antes** que el código (TDD: rojo → verde → refactor).

## 1. Modelo de dominio documentado

- [x] 1.1 Actualizar `08-agregado-postulacion.md` con RD-116 a RD-119 y el evento `PostulacionIniciada`.
- [x] 1.2 Actualizar `13-eventos-de-dominio.md` y `16-trazabilidad-reglas.md`.

## 2. Dominio

- [x] 2.1 Escribir las pruebas de `EstadoPostulacion` (transiciones permitidas y prohibidas, RN-26) y verificar que fallan.
- [x] 2.2 Escribir las pruebas de `Postulacion.Iniciar` y `Enviar` y verificar que fallan:
  - CA-05.1 envío válido con número y copia; CA-05.2 faltante; CA-05.3 opcionales;
  - CA-05.4 ciclo Programado y Cerrado; CA-05.6 hora del servidor;
  - acumulación conservada; RD-118 carrera no elegible; RD-119 doble envío.
- [x] 2.3 Escribir las pruebas de `NumeroPostulacion` y `CopiaPerfil`.
- [x] 2.4 Implementar. Verificar que pasan.

## 3. Aplicación

- [x] 3.1 Cubrir `IniciarPostulacion` con el verificador real y dobles de Programas e Historial de Becas (FA-1), y `EnviarPostulacion` con persistencia real.
- [x] 3.2 Implementar comandos y validadores. Verificar que pasan.

## 4. Infraestructura

- [x] 4.1 Migración de `postulaciones` con el índice único parcial, cambios de estado, copias del perfil y secuencias de número.
- [x] 4.2 Prueba de integración: dos creaciones simultáneas dejan una (RD-116); dos envíos simultáneos dejan un evento (RD-119).
- [x] 4.3 Prueba de integración: CA-01.6 la copia no cambia al actualizar el perfil.
- [x] 4.4 Eventos `PostulacionIniciada` y `PostulacionRecibida` por outbox (CA-05.7).

## 5. API y autorización

- [x] 5.1 Endpoints de la decisión 6; postulación ajena responde 404.
- [x] 5.2 Frontend: avance de obligatorios, lista de faltantes y mensaje de ciclo cerrado; conserva el avance (FA-6).

## 6. Verificación de la HU

- [x] 6.1 Verificar el inicio, el envío, la recuperación del avance, la unicidad y el contenido del evento `PostulacionRecibida`.
- [x] 6.2 Ejecutar `dotnet test src/Postulaciones/Ascenso.Postulaciones.sln`.
- [x] 6.3 Ejecutar `openspec validate hu05-crear-enviar-postulacion --strict`.

- [x] Probar el límite exacto de cierre y que los cambios en el perfil no alteran la copia enviada.
- [x] Verificar el reemplazo sin alterar la copia de envío y el procesamiento del cierre con HU-06 y HU-07 mediante la API de Postulaciones y PostgreSQL en Docker.
- [x] Verificar que Comunicaciones genera y entrega un solo correo de recepción con número y próximo paso usando el directorio y el proveedor de correo simulados.

## Workflow follow-up

- [x] Integrar `feature/hu05-crear-enviar-postulacion` en `develop` (PR #101).
- Archivado a cargo del Área 1 una vez integrado este cierre: `openspec archive hu05-crear-enviar-postulacion`.
- Validación de despliegue diferida para Postulaciones y Comunicaciones. Configurar el destino de eventos y el directorio de destinatarios del entorno, y confirmar la entrega por SMTP. Las pruebas de cierre usan un directorio y un proveedor de correo simulados.
