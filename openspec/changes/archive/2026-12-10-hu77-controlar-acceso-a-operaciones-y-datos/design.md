# Design: HU-77 Controlar el acceso a cada operación y dato

> **Microservicio:** `Ascenso.Administracion` (`src/Administracion`, contexto Identidad y Acceso). Las Áreas 6 y 7 son tres microservicios desde el 2026-12-06: `Ascenso.Comunicaciones`, `Ascenso.Reporteria` y `Ascenso.Administracion`.

## Context

Ver `proposal.md` (Why) y `specs/control-de-acceso/spec.md` (requisitos). Usa `Ascenso.Administracion` (HU-73, PR #30), los tipos de usuario (HU-76, PR #33) y el alcance de los usuarios internos (HU-75, PR #32). Ninguno está mergeado todavía en develop. El Área 2 ya aplica un behavior `AlcanceDelPrograma` y valida el JWT de Keycloak en `Ascenso.Evaluacion`.

Modelo de referencia:
- `docs/ddd/area-7/09-servicio-de-autorizacion.md` (servicio abierto `Autorizar`, orden de verificaciones, respuesta uniforme).
- `07-agregado-tipo-de-usuario.md`, `08-agregado-conflicto-de-interes.md`, `17-trazabilidad-reglas.md` (RD-23, RD-25, RN-25) y `18-arquitectura-hexagonal-y-antipatrones.md`.
- Nota de diseño de la HU: el JWT de Keycloak lleva identidad y tipo de usuario; permisos y alcance se consultan en cada servicio; la protección real es la del servidor.

## Goals / Non-Goals

**Goals:**
- Servicio de autorización en `Ascenso.Administracion` y paquete compartido `Ascenso.Seguridad` para todos los microservicios.
- Respuesta uniforme, registro de `AccesoDenegado` y alerta por intentos repetidos.
- Filtrado de campos sensibles en el servidor.

**Non-Goals:**
- Definir los permisos de cada área (cada área declara los suyos en la lista fija de la HU-76).
- Declarar conflictos (HU-79 y HU-17).

## Decisions

### 1. Servicio de autorización
- `GET /autorizacion/contexto/{usuarioId}` devuelve permisos, alcance (programas o todos), roles externos y personas con conflicto declarado. Los servicios lo cachean por usuario unos segundos e invalidan con `PermisosDeUsuarioCambiados`, `PermisosDeTipoCambiados`, `UsuarioDesactivado` y `ConflictoDeInteresDeclarado`.

### 2. Paquete `Ascenso.Seguridad`
- Política `SesionConDosPasos` (HU-74) y atributo `[RequierePermiso(Permiso.X)]` por endpoint o comando.
- Behavior `AlcanceBehavior`: comprueba que el programa del recurso esté en el alcance, que el recurso sea propio para Postulante y Becario, y que no haya conflicto con el postulante (FA-3, FA-5).
- Toda denegación devuelve el mismo `404`/`403` uniforme con el texto "No tiene permiso para esta operación" (decisión: 404 tanto para inexistente como para fuera de alcance, para no revelar existencia; CA-77.4).
- `AccesoDenegado` se registra en la bitácora local cuando el recurso es sensible o la operación restringida.

**Patrones:** Policy, Chain of Responsibility (verificaciones en orden), Proxy (filtrado de campos).

### 3. Campos sensibles
DTO con proyecciones por permiso: sin `VerDatosSocioeconomicos` + alcance, los campos socioeconómicos y los documentos no se serializan (CA-77.3). Evaluaciones: el servicio del Área 2 devuelve solo la del evaluador solicitante (CA-77.7). Rúbricas: el permiso de editarlas no existe en el tipo Administrador financiero y la incompatibilidad lo impide (CA-77.8).

### 4. Alerta por intentos repetidos
Contador deslizante por usuario (ventana de 10 minutos) en el servicio de autorización alimentado por los `AccesoDenegado`; al llegar a 10 publica `AccesosDenegadosRepetidos` y Comunicaciones avisa a la Dirección (CA-77.5).

## Risks / Trade-offs

- [Latencia por consultar el contexto en cada operación] → Mitigación: caché corta con invalidación por eventos.
- [Servicios que no adoptan el paquete] → Mitigación: prueba de arquitectura en cada servicio.

## Open Questions

- Código HTTP uniforme (404 o 403) a acordar con el equipo para todos los servicios.
