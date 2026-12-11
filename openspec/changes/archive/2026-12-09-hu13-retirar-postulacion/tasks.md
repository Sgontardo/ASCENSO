# Tasks: HU-13 Retirar voluntariamente una postulación

Referencias:
- `design.md` (decisiones 1 a 3).
- `docs/ddd/area-1/08-agregado-postulacion.md` (invariante 9).

En cada grupo, las pruebas se escriben **antes** que el código (TDD: rojo → verde → refactor).

## 1. Modelo de dominio documentado

- [x] 1.1 Actualizar `08-agregado-postulacion.md` con RD-136 y RD-137.
- [x] 1.2 Actualizar `16-trazabilidad-reglas.md`.

## 2. Dominio

- [x] 2.1 Escribir las pruebas de `Retirar` y verificar que fallan:
  - CA-13.1 desde En verificación y desde Recibida; CA-13.2 En evaluación;
  - RD-137 en preparación; CA-13.3 ninguna transición desde Retirada;
  - aviso al Coordinador solo desde En verificación.
- [x] 2.2 Implementar y verificar las pruebas de dominio.

## 3. Aplicación e infraestructura

- [x] 3.1 Probar que el comando rechaza una postulación ajena (FA-5).
- [x] 3.2 Confirmar estado, historial, bitácora y evento en la misma transacción.
- [x] 3.3 Probar retiro y completitud simultáneos (CA-13.4).
- [x] 3.4 Probar una nueva postulación al mismo ciclo después del retiro (FA-4, RD-136).

## 4. API y frontend

- [x] 4.1 Endpoint de la decisión 3.
- [x] 4.2 Mostrar el botón solo en estados permitidos, con confirmación, advertencia y motivo opcional.

## 5. Verificación de la HU

- [x] 5.1 Verificar los estados, la propiedad, la cancelación, la concurrencia, el historial y la emisión del evento.
- [x] 5.2 Ejecutar `dotnet test src/Postulaciones/Ascenso.Postulaciones.sln`.
- [x] 5.3 Ejecutar `openspec validate hu13-retirar-postulacion --strict`.

- [x] Probar que el cambio Recibida a En verificación invalida la confirmación original y permite iniciar una nueva.
- [x] Verificar el aviso al postulante y el aviso al Coordinador únicamente si el retiro ocurre en verificación. Usar directorio y correo simulados en Comunicaciones.

## Workflow follow-up

- [x] Integrar `feature/hu13-retirar-postulacion` en `develop` (PR #135).
- Archivado a cargo del Área 1 una vez integrado este cierre: `openspec archive hu13-retirar-postulacion`.
- Validación de despliegue diferida para Postulaciones y Comunicaciones. Configurar el destino de eventos y el directorio de destinatarios del entorno, y confirmar la entrega por SMTP. Las pruebas de cierre usan un directorio y un proveedor de correo simulados.
