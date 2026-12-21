# Tasks: HU-59 Solicitar una pausa de la beca

Referencias: `design.md` y `docs/ddd/area-5/06`, `08`, `10`, `11`, `13`. Pruebas antes que el código (TDD).

## 1. Dominio

- [x] 1.1 Escribir las pruebas de `SolicitudDePausa` y `EstadoSolicitudDePausa`; implementar y verificar
- [x] 1.2 Escribir las pruebas de `Beca.SolicitarPausa`: CA-59.1, CA-59.2, inicio pasado, fin anterior, extensión, justificante, beca que no está Activa ni Renovada, una sola Pendiente, aviso urgente; implementar y verificar
- [x] 1.3 Escribir las pruebas de `RetirarSolicitudDePausa` (solo Pendiente); implementar y verificar

## 2. Aplicación

- [x] 2.1 Escribir las pruebas e implementar `SolicitarPausa` (justificante con `IAlmacenDeArchivos`, máximo con `IConfiguracionDelPrograma`, `IReloj`) y `RetirarSolicitudDePausa` con NSubstitute
- [x] 2.2 Implementar la consulta de solicitudes y las notificaciones al Coordinador (urgente) y al Becario

## 3. Infraestructura y API

- [x] 3.1 Crear la migración (`solicitudes_de_pausa`) y los mapeos; verificar con pruebas de integración la bitácora en la misma transacción
- [x] 3.2 Extender `ConfiguracionDelProgramaHttp` con la pausa máxima e implementar los endpoints de la decisión 5 con la política `Becario`; verificar de punta a punta CA-59.1 a CA-59.5

## 4. Verificación de la HU

- [x] 4.1 Recorrer los escenarios de `specs/seguimiento/spec.md` y comprobar que cada uno tiene al menos una prueba; `dotnet test` en verde
- [x] 4.2 Ejecutar `openspec validate hu59-solicitud-de-pausa --strict` y verificar que pasa

## Verificación de la frontera del servicio

- [x] Verificar el contrato de lectura de la duración máxima y la autorización del titular en la API de Gestión de la Beca.

La verificación de D5 cubre la lectura del DTO y los fallos mediante dobles. La exposición interna en Programas y el catálogo de 6A siguen pendientes. Ver las decisiones de HU-59 en `docs/ddd/area-5/15-decisiones-y-supuestos.md`.

## Workflow follow-up

- Revisar el código y hacer el merge de `feature/hu59-solicitud-de-pausa`.
- `openspec archive hu59-solicitud-de-pausa`.
