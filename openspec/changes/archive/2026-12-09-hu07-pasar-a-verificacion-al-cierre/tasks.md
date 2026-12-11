# Tasks: HU-07 Pasar las postulaciones a En verificación al cerrar el ciclo

Referencias:
- `design.md` (decisiones 1 a 4).
- `docs/ddd/area-1/09-procesos-programados-y-verificacion-documental.md`.

En cada grupo, las pruebas se escriben **antes** que el código (TDD: rojo → verde → refactor).

## 1. Modelo de dominio documentado

- [x] 1.1 Actualizar `09-procesos-programados-y-verificacion-documental.md` con el procesamiento por postulación, `PostulacionSinEfecto` y el resumen único (RD-124, RD-125, RD-131).
- [x] 1.2 Agregar `PostulacionSinEfecto` y los datos de `CicloDePostulacionCerrado` a `13-eventos-de-dominio.md`.

## 2. Dominio

- [x] 2.1 Cubrir `PasarAVerificacion` y `DejarSinEfecto` (CA-07.1, CA-07.3, retirada no cambia, sin saltos) y de `CicloPostulacion.MarcarCierreProcesado` (una sola vez).
- [x] 2.2 Implementar. Verificar que pasan.

## 3. Aplicación

- [x] 3.1 Cubrir `ProcesarCierreDeCiclo`: CA-07.4 doble ejecución, FA-3 reanudación, FA-2 ciclo vacío, CA-07.5 evento con fecha límite.
- [x] 3.2 Implementar. Verificar que pasan.

## 4. Infraestructura

- [x] 4.1 Migración de `cierre_procesado` y el índice por ciclo y estado.
- [x] 4.2 Encolado desde `AbrirYCerrarCiclos` y reencolado de ciclos pendientes; `DisableConcurrentExecution`.
- [x] 4.3 Prueba de integración (Testcontainers): retiro y cierre simultáneos dejan un solo estado y un solo evento (FA-4).
- [x] 4.4 Prueba de carga básica con 1 000 postulaciones Recibidas.

## 5. Verificación de la HU

- [x] 5.1 Verificar que cada escenario del spec (CA-07.1 a CA-07.5, FA-1 a FA-4, RD-124, RD-125, RD-131) tiene al menos una prueba.
- [x] 5.2 Ejecutar `dotnet test src/Postulaciones/Ascenso.Postulaciones.sln`.
- [x] 5.3 Ejecutar `openspec validate hu07-pasar-a-verificacion-al-cierre --strict`.

- [x] Probar ambos órdenes de cierre y retiro, y la reanudación con un único resumen que incluye las transiciones previas a la interrupción.

- [x] Verificar con Comunicaciones el aviso al titular con su plazo y el resumen único al Coordinador, incluidos los casos de cero expedientes y ausencia de envíos. Usar directorio y correo simulados.

## Workflow follow-up

- [x] Integrar `feature/hu07-pasar-a-verificacion-al-cierre` en `develop` (PR #128).
- Archivado a cargo del Área 1 una vez integrado este cierre: `openspec archive hu07-pasar-a-verificacion-al-cierre`.
- Validación de despliegue diferida para Postulaciones y Comunicaciones. Configurar el destino de eventos y el directorio de destinatarios del entorno, y confirmar la entrega por SMTP. Las pruebas de cierre usan un directorio y un proveedor de correo simulados.
