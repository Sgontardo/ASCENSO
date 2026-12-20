# Tasks — Contratos y acuerdos interáreas de las Áreas 6 y 7

Este change es estrictamente documental (no modifica código C#, migraciones, `docker-compose.yml` ni `realm-ascenso.json`).

## 1. Verificación previa contra código real

- [x] 1.1 Contrastar los nombres y campos reales de eventos en `src/GestionDeBecas` (`ReporteAcademicoRecibido`, `ReporteAcademicoTardio`, `ReporteAcademicoCertificadoPorUniversidad`, `RenovacionSolicitada`, `RenovacionAprobada`, `PeriodoDeReporteAbierto`, `VentanaDeRenovacionAbierta`, `BecaRevocada`, `BecaReactivada`) y `src/GestionDeBecas/.../OutboxYDespachador.cs`.
- [x] 1.2 Contrastar `src/Postulaciones` (comandos/eventos de perfil con `identificacion`, `ValidIssuers` actual y `/internos/personas/{personaId}/nombre`) y `src/Administracion/Ascenso.Administracion.Domain/Usuarios/TiposDeUsuario.cs` (lista exacta de permisos e incompatibilidades).
- [x] 1.3 Contrastar `src/Comunicaciones`, `src/Reporteria`, `src/Administracion` (`UnidadDeTrabajo`, rutas `/internos/*`, `/api/identidad/otp/*`), `src/Desembolsos/CONTRATOS-PENDIENTES.md` y `deploy/keycloak/realm-ascenso.json`.

## 2. Crear documento canónico de acuerdos

- [x] 2.1 Crear `docs/acuerdos/contratos-interareas-areas6-7.md` con las 9 secciones contractuales completas:
  - Resumen ejecutivo y alcance (Áreas 6–7 vs Áreas 1–5; separación entre P0-A núcleo y P0-B integraciones).
  - Eventos de seguimiento académico y renovación (Área 5 → Área 6) con payloads JSON exactos, emisor de aperturas y regla de `escalaMaxima`.
  - Contactos reales (Áreas 1, 3 y 7 → Comunicaciones) y campo `nombre` en `BecarioHabilitado` (Área 3 → Reportería HU-68).
  - Propagación de `identificacion` hacia Keycloak (`PerfilDePostulanteActualizado`, Área 1 → Área 7).
  - Catálogo de clientes M2M de Keycloak (`client_credentials`, `defaultClientScopes`, rol, audiencia, variables vacías de `.env.example`) y política de autenticación en rutas `/internos/*` + transición segura de `/api/identidad/otp/*` para `Desembolsos` y `GestionDeBecas`.
  - Lista definitiva de permisos del personal (D-A7-08) y pares incompatibles (RD-24, manteniendo D-A7-04), alineada al 100% con `TiposDeUsuario.cs`.
  - Documentos de soporte para auditoría externa (Áreas 2, 3 y 4 → Reportería) con política fail-soft a `faltantes.csv`.
  - Consulta de uso de periodo académico (Áreas 1, 3 y 5 → Administración, CA-78.6 fail-closed) y búsqueda de postulante para conflicto de interés (Área 1, HU-79, RD-25).
  - Estándar de pruebas (`xUnit + NSubstitute + FluentAssertions` + Testcontainers) y verificación de `CA-80.6` con cliente SignalR automatizado.
  - Tabla de eventos pendientes de bitácora consolidada (`RegistroDeBitacora`, incluyendo `Comunicaciones` y `Administracion`) y enrutamiento de `EVENTOS_DESTINOS` en Compose.

## 3. Actualizar documentación DDD de Áreas 6 y 7

- [x] 3.1 Actualizar `docs/ddd/area-6/20-decisiones-y-supuestos.md`: corregir §3 indicando que `Comunicaciones` y `Administracion` aún deben publicar `RegistroDeBitacora` en su `UnidadDeTrabajo`, reflejar los eventos reales del Área 5 tras HU-51..56 y enlazar `docs/acuerdos/contratos-interareas-areas6-7.md`.
- [x] 3.2 Actualizar `docs/ddd/area-7/19-decisiones-y-supuestos.md`: cerrar los ítems "⚠️ Validar" resueltos (D-A7-03, D-A7-04, D-A7-08), reflejar que OTP es compartido entre Área 4 (`Desembolsos`) y Área 5 (`GestionDeBecas`), documentar `PerfilDePostulanteActualizado` para `identificacion` y enlazar `docs/acuerdos/contratos-interareas-areas6-7.md`.
- [x] 3.3 Actualizar `docs/ddd/area-7/07-agregado-tipo-de-usuario.md`: retirar la marca de "propuesta" para la lista D-A7-08, dejarla como definitiva y confirmar consistencia exacta con `src/Administracion/Ascenso.Administracion.Domain/Usuarios/TiposDeUsuario.cs`.

## 4. Validación y cierre del change

- [x] 4.1 Verificar que todos los enlaces relativos Markdown entre `docs/acuerdos/contratos-interareas-areas6-7.md` y `docs/ddd/` apunten a archivos existentes y que no se haya escrito ningún secreto ni contraseña.
- [x] 4.2 Ejecutar `openspec validate area6-7-contratos-y-acuerdos-interareas --strict` y confirmar 0 errores.
- [x] 4.3 Archivar `area6-7-contratos-y-acuerdos-interareas` en `openspec/changes/archive/2026-12-20-area6-7-contratos-y-acuerdos-interareas` sincronizando `openspec/specs/contratos-interareas-areas6-7/spec.md` y ejecutar `openspec validate --specs`.
