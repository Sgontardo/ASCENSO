# 01 · Alcance y subdominios

Proyecto **ASCENSO — Plataforma de Becas y Ayudas Estudiantiles** (Fundación Ascenso, UCAB, Desarrollo de Software).
Esta carpeta cubre **solo** el Área 7 del PRD. Las Áreas 1 a 6 aparecen únicamente como contextos vecinos (a quién autorizamos, quién nos manda eventos).

## 1. Qué cubre

| RF | Prioridad PRD | HU | Tema | Dónde se resuelve |
|---|---|---|---|---|
| RF-37 (+RF-01) | Debe | HU-73 | Cuentas de postulante, verificación de correo, bloqueo, recuperar contraseña | `Usuario` ([06](06-agregado-usuario.md)) |
| Restricción 2FA, RF-37 | Debe | HU-74 | Verificación en dos pasos para el personal | `Usuario` + proveedor de identidad ([06](06-agregado-usuario.md)) |
| RF-37 | Debe | HU-75 | Usuarios internos y evaluadores externos | `Usuario` ([06](06-agregado-usuario.md)) |
| RF-37 | Debe | HU-76 | Tipos de usuario y permisos | `TipoDeUsuario`, `CatalogoDeIncompatibilidades` ([07](07-agregado-tipo-de-usuario.md)) |
| RF-37 | Debe | HU-77 | Control de acceso en cada operación | `ServicioDeAutorizacion` ([09](09-servicio-de-autorizacion.md)) |
| RF-38 | Debe | HU-78 | Calendario académico | `CalendarioAcademico` ([10](10-agregado-calendario-academico.md)) |
| RF-39 | Debería | HU-79 | Conflictos de interés (Coordinador / Dirección) | `ConflictoDeInteres`, `ResponsableAlterno` ([08](08-agregado-conflicto-de-interes.md)) |
| RF-40 | Podría | HU-80 | Panel de indicadores para Dirección | `ProyeccionDeIndicadores` ([11](11-modelo-de-lectura-panel-de-indicadores.md)) |

Total: **4 RF** (+ la restricción de verificación en dos pasos), **8 HU** (HU-73 a HU-80).

## 2. Fuera de alcance

- Las decisiones de negocio de las Áreas 1–5. Aquí solo se **autoriza** cada operación y se **publican** periodos y eventos de acceso.
- Notificaciones, recordatorios, consultas, reportes para donantes y bitácora: son del **Área 6** ([`docs/ddd/area-6/`](../area-6/README.md)). Aquí se consumen por puertos (`INotificador`, `IBitacora`).
- El código de un solo uso (OTP) para desembolsar, revocar y cambiar datos de pago es del Área 4 (HU-41, HU-43, HU-48). En [19](19-decisiones-y-supuestos.md) se propone que el Área 7 lo ofrezca como servicio, pero no se especifica aquí.
- Declaración de conflicto del **evaluador** (HU-17, Área 2). El Área 7 cubre la del Coordinador y la Dirección (HU-79) y ofrece el registro único de conflictos que la HU-17 reutiliza.

## 3. Subdominios

La pregunta guía de la clase: *si esta pieza fuera igual a la de la competencia, ¿la Fundación perdería algo?*

| Subdominio | Tipo | Por qué | Qué hacer |
|---|---|---|---|
| Ciclo de becas — Áreas 1–5 | **Core** | Es lo que diferencia a la Fundación | Mejor equipo y mejor modelo (no es de esta área) |
| **Identidad y autenticación** (cuentas, contraseña, 2FA) | **Genérico** | Igual en cualquier sistema | Usar un proveedor de identidad (Keycloak) detrás de una capa anticorrupción |
| **Autorización por tipo de usuario, alcance y conflicto** (RF-37, RF-39) | **Soporte** | Las reglas (alcance por programa, permisos incompatibles, conflicto entre personas, datos socioeconómicos) son de la Fundación | Modelo propio |
| **Calendario académico** (RF-38) | **Soporte** | Todos los contextos dependen de él; reglas propias (un solo Actual, no interrumpir lo en curso) | Modelo propio pequeño |
| **Panel de indicadores** (RF-40) | **Soporte (estratégico)** | La Dirección ve la gestión al instante; no decide quién recibe una beca | Modelo de lectura alimentado por eventos |

## 4. Actores que intervienen en el Área 7

| Actor | Qué hace aquí |
|---|---|
| Postulante | Crea su cuenta, verifica su correo, recupera su contraseña |
| Becario/a | Usa la misma cuenta del postulante con el rol Becario agregado |
| Coordinador de programa | Inicia sesión con 2FA; declara conflictos de interés |
| Miembro del comité evaluador (interno o externo) | Inicia sesión con 2FA; declara conflictos (HU-17, con el registro de esta área) |
| Administrador financiero | Inicia sesión con 2FA |
| Dirección de la Fundación | Usuarios, tipos de usuario, calendario, responsables alternos, panel de indicadores |
| Sistema | Cambio de periodo, aviso de periodo siguiente faltante, detección de accesos denegados repetidos |

## 5. Dependencias de otras áreas

| Área | Qué se necesita |
|---|---|
| Áreas 1–5 | Que cada caso de uso llame `ServicioDeAutorizacion.Autorizar`; que nadie cierre trabajo en curso al recibir `PeriodoActualCambiado` (RN-24). |
| Área 1 | `PersonaId` del perfil del postulante; uso de periodos en ciclos. |
| Área 2 | Usar `DeclararConflictoDeInteres` en la HU-17; reaccionar a `UsuarioDesactivado` y `ConflictoDeInteresDeclarado`. |
| Área 3 | Programa de cada recurso y su responsable; `OfertaDeBecaAceptada` para asignar el rol Becario. |
| Áreas 1, 3, 5 | Saber si un periodo tiene programas, ciclos o becas ligados (para eliminarlo). |
| Área 6 | Enviar los avisos (`INotificador`), registrar en la bitácora (`IBitacora`) y alojar la proyección del panel. |
