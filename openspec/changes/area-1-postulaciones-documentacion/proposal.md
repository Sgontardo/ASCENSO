# Proposal

## Why

La Fundación necesita recibir postulaciones a sus programas de beca con reglas claras de ventana, documentación y no doble beneficio. Esta propuesta define el Área 1 (Postulaciones y Documentación) de ASCENSO para que el resto de las áreas (evaluación, otorgamiento, pagos) reciban solo expedientes completos y trazables.

## What Changes

- Registro y actualización del perfil de postulante con copia de datos al enviar (HU-01).
- Verificación de no doble beneficio al iniciar una postulación (HU-02).
- Publicación de ciclos de postulación con apertura y cierre automáticos (HU-03) y consulta de convocatorias abiertas (HU-04).
- Creación y envío de postulaciones dentro de la ventana (HU-05).
- Carga, verificación y subsanación de documentos de soporte (HU-06, HU-08, HU-09).
- Transiciones automáticas al cierre del ciclo y al vencer la subsanación (HU-07, HU-10).
- Anulación justificada de un resultado No elegible en casos límite (HU-11).
- Consulta del estado de la postulación (HU-12) y retiro voluntario (HU-13).

## Capabilities

### New Capabilities

- `perfil-postulante`: registro y actualización del perfil del postulante (HU-01).
- `convocatorias`: publicación de ciclos de postulación y consulta de convocatorias abiertas (HU-03, HU-04).
- `postulaciones`: ciclo de vida de la postulación: inicio, envío, cierre, consulta y retiro (HU-02, HU-05, HU-07, HU-12, HU-13).
- `documentos-postulacion`: carga, verificación y reemplazo de documentos de soporte (HU-06, HU-08, HU-09).
- `completitud-documental`: verificación automática de la completitud y anulación de No elegible (HU-10, HU-11).

### Modified Capabilities

Ninguna; es la primera versión de estas capacidades.

## Impact

- Fuera de alcance de esta área: evaluación y ranking (Área 2), ofertas y otorgamiento de becas (Área 3), recordatorios y plantillas de notificación (Área 6), configuración y aprobación de programas (HU-26 a HU-28).
- Dependencias: servicio de archivos de la Fundación (Firebase), bitácora transversal (RN-03), servicio de notificaciones por correo (RF-29), autenticación con verificación en dos pasos para el Coordinador.
- La Regla B de no doble beneficio (RN-01) se vuelve a verificar en el Área 3 al emitir y aceptar la oferta.
