# Proposal: HU-77 Controlar el acceso a cada operación y dato

## Why

La interfaz puede ocultar botones, pero alguien puede llamar directamente a un servicio o cambiar un identificador en la URL. Para proteger los datos socioeconómicos de los postulantes y los fondos de la Fundación, cada operación y cada dato deben entregarse solo a quien tiene la identidad, el permiso y el alcance necesarios, verificados en el servidor (RF-37, RD-23, RD-25, RN-25).

## What Changes

- En cada operación el servidor verifica, en orden: sesión válida y, si el rol lo exige, segundo factor; permiso del tipo de usuario para esa operación (HU-76); alcance sobre el programa del dato (HU-75), o que el dato sea propio para Postulantes y Becarios.
- Entrega solo los campos que el permiso puede ver: datos socioeconómicos y documentos del expediente solo con el permiso de verlos y alcance en el programa (RD-25, CA-77.3).
- Sesión vencida o inválida: se rechaza y se pide iniciar sesión (FA-1).
- Sin permiso, fuera de alcance o dato ajeno: responde "No tiene permiso para esta operación" sin revelar si el dato existe, y registra `AccesoDenegado` (FA-2, FA-3, CA-77.1, CA-77.2, CA-77.4).
- Con 10 accesos denegados en 10 minutos, se avisa a la Dirección (FA-4, CA-77.5).
- Un conflicto de interés declarado con el postulante deja su postulación fuera del alcance del usuario (FA-5, CA-77.6).
- Un evaluador solo recibe su propia evaluación, nunca los puntajes de otros (CA-77.7); un Administrador financiero no puede crear ni modificar rúbricas (CA-77.8).

## Capabilities

### New Capabilities

- `control-de-acceso`: verificación en el servidor de identidad, permiso, alcance y propiedad del dato en cada operación, con respuesta uniforme, protección de campos sensibles y alertas (Área 7, BC Identidad y Acceso).

### Modified Capabilities

(ninguna)

## Impact

- **Trazabilidad:**
  - RF-37 (control de acceso) y RNF de seguridad de datos socioeconómicos y financieros.
  - HU-77: CA-77.1 a CA-77.8 y FA-1 a FA-5.
  - Reglas RD-23 (verificación en el servidor), RD-25 (datos socioeconómicos), RN-25 (separación evaluación y finanzas), RN-12 (segundo factor), RN-02 (conflicto de interés) y RN-03 (bitácora).
  - Bitácora: `AccesoDenegado` (solo sobre datos sensibles u operaciones restringidas).
- **Microservicios:**
  - `Ascenso.Administracion` (**modificado**; contexto Identidad y Acceso): servicio de autorización (`ServicioDeAutorizacion`) consultado por todos los servicios, con permisos, alcance y conflictos.
  - Servicio de autorización de `Ascenso.Administracion` (no se creó el paquete compartido `Ascenso.Seguridad`): políticas por permiso, filtro de alcance y respuesta uniforme, que usan todos los microservicios. `Ascenso.Evaluacion` (Área 2) ya tiene una versión local (`AlcanceDelPrograma`) que se alinearía con este paquete.
  - Comunicaciones (Área 6): aviso a la Dirección ante intentos repetidos.
- **Documentación de referencia:** `docs/ddd/area-7/09-servicio-de-autorizacion.md`, `07-agregado-tipo-de-usuario.md`, `08-agregado-conflicto-de-interes.md`, `17-trazabilidad-reglas.md` y `18-arquitectura-hexagonal-y-antipatrones.md`.
