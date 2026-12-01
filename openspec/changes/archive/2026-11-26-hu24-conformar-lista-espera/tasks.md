# Tasks: HU-24 Conformar y usar la lista de espera

Referencias:
- `proposal.md`, `specs/evaluacion/spec.md` y `design.md` (decisiones 1 a 6, `RD-102` a `RD-107`).
- `docs/ddd/area-2/10-agregado-lista-de-espera.md`, `12-servicios-fabricas-y-repositorios.md`, `13-eventos-de-dominio.md`, `14-casos-de-uso.md`, `15-consistencia-y-concurrencia.md`, `16-trazabilidad-reglas.md`, `18-decisiones-y-supuestos.md` y `docs/ddd/area-6/15-eventos-de-dominio.md` (actualizados en planificación).

En cada grupo, las pruebas nuevas se escriben **antes** del código que falta (TDD: rojo → verde → refactor). Cada prueba de aceptación lleva su CA, FA o RD en el nombre. Todo el trabajo se limita a `src/Evaluacion`, sus pruebas y la documentación indicada; no se implementan pantallas Next.js ni código en otras áreas.

## 1. Línea base y caracterización

- [x] 1.1 Ejecutar como línea base `dotnet test src/Evaluacion/Ascenso.Evaluacion.sln --no-restore` y verificar que los documentos DDD actualizados en planificación coinciden con `design.md`.

## 2. Dominio: agregado `ListaDeEspera`, eventos y estados

- [x] 2.1 Escribir pruebas rojas en `Ascenso.Evaluacion.Domain.Tests` para `ListaDeEspera`: `CA-24.1` (`Conformar` con ranking emitido de corte 10 y 6 bajo el corte → posiciones `1..6` en `EnEspera`, evento `ListaDeEsperaConformada` con entradas y vigencia para `CA-24.6`; falla si el ranking sigue `Preliminar`); `CA-24.3` (`ProponerSiguiente` con 1.000,00 propone la 1.ª, marca `Propuesta` y registra `PostulanteDeListaDeEsperaPropuesto`); `CA-24.4` (800,00 liberado con 1.ª=1.000,00 y 2.ª=700,00 salta la 1.ª y propone la 2.ª); `CA-24.5`/`FA-5` (segunda liberación no vuelve a proponer ni salta una entrada `Propuesta`, solo evalúa `EnEspera`); `FA-1` (sin `EnEspera` → `ListaVacia` + `CupoReintegradoPorListaVacia`); `FA-2` (ninguna cabe → `PresupuestoInsuficiente` + `PresupuestoLiberadoInsuficienteParaListaDeEspera` con ambos montos); `FA-3` (vigencia vencida o cerrada → `ListaVencidaOCerrada` sin eventos); y `RegistrarOfertaEmitida` (pasa `Propuesta`/`EnEspera` a `Llamada`, conserva orden relativo de las demás e idempotente si no existe). Verificar el rojo antes de implementar el dominio.
- [x] 2.2 Implementar `ListaDeEspera`, `EntradaDeListaDeEspera`, `EstadoDeEntradaEnListaDeEspera`, `MotivoDeLiberacionDeCupo`, `ResultadoDePropuesta`, `ListaDeEsperaErrors`, `IListaDeEsperaRepository`, `VigenciaDeListaDeEspera.Vencio(DateOnly hoy)` y los eventos (`ListaDeEsperaConformada`, `PostulanteDeListaDeEsperaPropuesto`, `CupoReintegradoPorListaVacia`, `PresupuestoLiberadoInsuficienteParaListaDeEspera`). Verificar verde todas las pruebas de 2.1 y regresión completa de `Domain.Tests`.

## 3. Aplicación: conformación en emisión, consulta y eventos idempotentes

- [x] 3.1 Escribir pruebas rojas en `Ascenso.Evaluacion.Application.Tests` para: `EmitirRankingHandler` conformando `ListaDeEspera` atómicamente en la misma transacción (`RD-102`, `CA-24.1`, `CA-24.6`); `ObtenerListaDeEspera` (`FA-4`: posición, postulante, puntaje, monto, estado, vigencia; `RD-46` 404 de otro programa); `ProponerSiguienteAlLiberarseCupo` (CA-24.3, CA-24.4, FA-1, FA-2, FA-3, idempotencia por `EventoId`, toma `FOR UPDATE` sobre el ciclo antes de cargar `ListaDeEspera`, 404 si no existe lista); `RetirarDeListaDeEsperaAlEmitirOferta` (`Llamada`, idempotencia por `EventoId`); y serialización JSON completa de los 4 eventos nuevos sin incluir notas/comentarios por criterio ni secretos. Verificar el rojo.
- [x] 3.2 Implementar el puerto `ILecturaDeListaDeEspera`, actualización de `EmitirRankingHandler` (`IListaDeEsperaRepository`), `ObtenerListaDeEspera` (`ListaDeEsperaDto`), `ProponerSiguienteAlLiberarseCupo` y `RetirarDeListaDeEsperaAlEmitirOferta` (con `IRegistroDeEventosProcesados` y `FOR UPDATE` en `ICicloDeEvaluacionRepository`). Verificar verde todas las pruebas de `Domain.Tests` y `Application.Tests`.

## 4. Infraestructura: persistencia EF Core, migración `Hu24ListaDeEspera` y concurrencia PostgreSQL

- [x] 4.1 Escribir pruebas de integración PostgreSQL/Testcontainers en rojo en `Ascenso.Evaluacion.Integration.Tests` (`ListaDeEsperaPersistenciaTests`): migración y tablas `evaluacion.lista_de_espera` y `evaluacion.entrada_de_lista_de_espera` (incluidos índices); ida y vuelta completo de `ListaDeEspera` al emitir ranking (estado de postulaciones intacto `CA-24.2`, bitácora y outbox atómicos para `ListaDeEsperaConformada` con datos de `CA-24.6`); persistencia de `Propuesta`, `Llamada`, `CupoReintegradoPorListaVacia` y `PresupuestoLiberadoInsuficienteParaListaDeEspera`; rollback si falla la bitácora; tolerancia a fallo del despachador de outbox; idempotencia de evento duplicado en `eventos_procesados`; y carrera concurrente de dos liberaciones simultáneas (`FOR UPDATE` garantizando propuestas distintas, `RD-106`). Verificar el rojo antes de crear la migración.
- [x] 4.2 Implementar los mapeos en `EvaluacionDbContext.cs`, `ListaDeEsperaRepository` y `LecturaDeListaDeEspera` en `Persistencia/`, registrar en `DependencyInjection.cs` de Infraestructura y generar la migración `Hu24ListaDeEspera` (actualizando `EvaluacionDbContextModelSnapshot`). Verificar en verde `ListaDeEsperaPersistenciaTests` y todas las pruebas de persistencia previas.

## 5. API, autorización, OpenAPI y pruebas HTTP

- [x] 5.1 Escribir pruebas HTTP rojas en `Ascenso.Evaluacion.Integration.Tests` (`ListaDeEsperaApiTests` y `SwaggerTests`): `POST /ranking/emision` seguido de `GET /lista-de-espera` (`CA-24.1`, `FA-4`); `POST /api/evaluacion/integracion/eventos/cupo-liberado` (`CA-24.3`, `CA-24.4`, `CA-24.5`/`FA-5`, `FA-1`, `FA-2`, `FA-3`, reintento idempotente con mismo `EventoId`); `POST /api/evaluacion/integracion/eventos/oferta-emitida` (retiro conservando orden relativo); autorización `401`/`403`/`404` en `GET /lista-de-espera` (Coordinador con `amr: otp` `200`, sin `amr: otp` `403`, miembro comité `403`, otro programa `404`) y en endpoints de integración (`Integracion` `200`, `Coordinador` con `amr: otp` `200`, `MiembroDelComite` `403`, sin token `401`). Verificar el rojo antes de crear controladores.
- [x] 5.2 Implementar la política `IntegracionDeEventos` en `ClaimsDeAscenso.cs` / `ConfiguracionDeSeguridad.cs`, `ListaDeEsperaController` y `IntegracionEventosController` con documentación XML/Swagger completa, y actualizar `SwaggerTests`. Verificar en verde `ListaDeEsperaApiTests`, `SwaggerTests` y toda la solución.

## 6. Verificación integral en Docker real y validación final

- [x] 6.1 Levantar Docker local (PostgreSQL 16 + Keycloak 25 reales con JWT reales de Coordinador responsable con `amr: otp`, Coordinador sin `amr: otp`, miembro común, y cliente/usuario con rol `Integracion`) junto a `Ascenso.Evaluacion.Api` real y ejecutar el recorrido E2E completo: consolidar y emitir ranking → comprobar `GET /lista-de-espera` (`CA-24.1`, `FA-4`), filas reales en `lista_de_espera`, `entrada_de_lista_de_espera`, `bitacora` y `outbox` (`CA-24.6`) → enviar `POST .../cupo-liberado` (`800,00` salta 1.000,00 y propone 700,00, `CA-24.4`) → verificar `CA-24.5`/`FA-5`, idempotencia con mismo `EventoId`, retiro con `POST .../oferta-emitida` → probar `FA-1`, `FA-2` y `FA-3` (vencimiento en BD) más fallo HTTP del outbox sin revertir BD. Limpiar contenedores y datos temporales sin dejar secretos.
- [x] 6.2 Contrastar cobertura 1:1 de todos los escenarios de `specs/evaluacion/spec.md`, ejecutar `dotnet test src/Evaluacion/Ascenso.Evaluacion.sln --no-restore` completo (incluyendo `ArchitectureTests` y `Integration.Tests`), ejecutar `openspec.cmd validate hu24-conformar-lista-espera --strict`, `openspec.cmd status --change hu24-conformar-lista-espera` y `git diff --check`. Entregar el resumen sin iniciar otra historia.

## Workflow follow-up

- Archivar el cambio con `openspec.cmd archive hu24-conformar-lista-espera --yes` cuando Sergio lo indique tras completar y revisar la implementación.
- El commit, push, PR y merge los realiza Sergio.
