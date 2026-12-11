# Tasks: HU-09 Reemplazar un documento rechazado

Referencias:
- `design.md` (decisiones 1 a 3).
- `docs/ddd/area-1/08-agregado-postulacion.md` (Documentos).

En cada grupo, las pruebas se escriben **antes** que el código (TDD: rojo → verde → refactor).

## 1. Modelo de dominio documentado

- [x] 1.1 Actualizar `08-agregado-postulacion.md` con `SubsanarDocumento` y RD-129.
- [x] 1.2 Actualizar `16-trazabilidad-reglas.md` con HU-09 y RD-129.

## 2. Dominio

- [x] 2.1 Escribir las pruebas de `SubsanarDocumento` y verificar que fallan:
  - CA-09.2 en plazo; CA-09.3 fuera de plazo; fecha límite propia (HU-11);
  - CA-09.5 Aprobado y Cargado no se reemplazan; RD-129 opcional;
  - FA-3 varios intentos con historial (CA-09.4).
- [x] 2.2 Implementar. Verificar que pasan.

## 3. Aplicación e infraestructura

- [x] 3.1 Escribir las pruebas del caso de uso con archivo inválido (FA-2) y almacenamiento caído. Verificar que fallan.
- [x] 3.2 Implementar reutilizando el flujo de HU-06. Verificar que pasan.
- [x] 3.3 `DocumentoReemplazado` por outbox con `coordinadorId`.

## 4. API y frontend

- [x] 4.1 Endpoint de la decisión 3; postulación ajena responde 404.
- [x] 4.2 Frontend: aviso con motivo y fecha límite (CA-09.1); botón solo en plazo (FA-1).

## 5. Verificación de la HU

- [x] 5.1 Verificar que cada escenario del spec (CA-09.1 a CA-09.5, FA-1 a FA-4, RD-129) tiene al menos una prueba.
- [x] 5.2 Ejecutar `dotnet test src/Postulaciones/Ascenso.Postulaciones.sln`.
- [x] 5.3 Ejecutar `openspec validate hu09-reemplazar-documento-rechazado --strict`.

- [x] Probar la primera carga con una reapertura simulada, el rechazo fuera de ella y el aviso en el outbox.
- [x] Verificar que Comunicaciones avisa al Coordinador al recibir un reemplazo o una primera carga en la reapertura y omite las cargas y reemplazos ordinarios. Usar directorio y correo simulados.
- [x] Verificar con HU-11 la reapertura, la carga del reemplazo, el historial de versiones y la reevaluación al vencer el plazo propio.

## Workflow follow-up

- [x] Integrar `feature/hu09-reemplazar-documento-rechazado` en `develop` (PR #131).
- Archivado a cargo del Área 1 una vez integrado este cierre: `openspec archive hu09-reemplazar-documento-rechazado`.
- Validación de despliegue diferida para Postulaciones y Comunicaciones. Configurar el destino de eventos y el directorio de destinatarios del entorno, y confirmar la entrega por SMTP. Las pruebas de cierre usan un directorio y un proveedor de correo simulados.
