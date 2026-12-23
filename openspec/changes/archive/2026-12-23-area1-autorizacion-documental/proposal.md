## Why

El hallazgo de la auditoría del Área 1 identifica dos rutas de lectura de documentos que declaran autenticación sin una política explícita. Se requiere distinguir los permisos de la ruta del alcance sobre el expediente.

## What Changes

- Declarar políticas de autorización para el listado de documentos y la solicitud del enlace firmado.
- Verificar las respuestas por credenciales insuficientes y conservar la respuesta de recurso no encontrado fuera del alcance, incluido un cliente interno ajeno a Evaluación que solicita un enlace.

## Capabilities

### Modified Capabilities

- `postulaciones`: acceso a documentos del RF-03 (HU-06, CA-06.6 y RD-123).

## Impact

- API de Postulaciones y sus pruebas de integración. Se conservan los contratos de alcance del titular, el Coordinador y Evaluación.
