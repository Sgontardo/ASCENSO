# Design: HU-20 Consolidar las puntuaciones y emitir el ranking

## Context

Ver `proposal.md` (Why) y `specs/evaluacion/spec.md` (requisitos). Estado actual de `src/Evaluacion`:

- **`CicloDeEvaluacion` (HU-15, HU-16, HU-19):**
  - Tiene `Rubrica` (`Umbral`, `PuntajeMinimo`, `Criterios`) y `Periodo` (`PeriodoDeRevision`: NoIniciado → Abierto → Cerrado).
  - `ICicloDeEvaluacionRepository` ya soporta `ObtenerParaModificar` (`FOR UPDATE`).
- **`Evaluacion` (HU-16, HU-17, HU-18):**
  - Tiene `Estado` (`Asignada`, `EnBorrador`, `Enviada`, `Anulada`), `Puntaje` (`decimal` 0–100, `MidpointRounding.AwayFromZero` a 2 decimales) y `PostulanteId`.
  - `ILecturaDeRevision.EvaluacionesDelCiclo(CicloId)` proyecta todas las evaluaciones del ciclo.
- **Puertos ACL existentes:** `ICatalogoDeCiclos` (Área 1), `ICatalogoDePostulaciones` (Área 1, trae `PostulacionId`, `PostulanteId`, `NombreDelPostulante`, `RecibidaEn`).
- **Área 3 (`src/Becas.Domain/Programas/Dinero.cs`, `D-A3-11`):** modela `Dinero` con **moneda única de la Fundación** (sin campo `Moneda`), `decimal` con máximo 2 decimales (`valor != decimal.Round(valor, 2, MidpointRounding.AwayFromZero)`).
- **Transversal:** MediatR (`IComando` / `IConsulta` + `IRequiereProgramaACargo`), behaviors `RegistroTecnico → AlcanceDelPrograma → Validacion → Transaccion`, `UnidadDeTrabajo` (bitácora + outbox + `xmin`), `ResultadoHttp.ARespuesta()`, política `ClaimsDeAscenso.PoliticaCoordinadorDelPrograma`.

Modelo de referencia: `docs/ddd/area-2/09-agregado-ranking.md`, `11-value-objects.md`, `12-servicios-fabricas-y-repositorios.md`, `13-eventos-de-dominio.md`, `15-consistencia-y-concurrencia.md`, `16-trazabilidad-reglas.md` y `18-decisiones-y-supuestos.md` (D-A2-01 a D-A2-10).

## Goals / Non-Goals

**Goals:**
- Value Object `Dinero` alineado con `D-A3-11` del Área 3, y `Puntaje.Promedio` + `Discrepancia.Entre`.
- Servicios de dominio puros `ServicioDeConsolidacion` y `PoliticaDeLineaDeCorte` probados sin base de datos.
- Agregado core `Ranking` (identidad `CicloId`, máquina de estados `Preliminar → Emitido`) con `PosicionEnRanking` y `CasoLimite`.
- Integración ACL `ICondicionesDelPrograma` hacia el Área 3 (adaptador HTTP + simulado solo en Development/pruebas).
- Persistencia en PostgreSQL con migración `Hu20RankingYConsolidacion` y concurrencia serializada (`FOR UPDATE` sobre el ciclo + `xmin` en `Ranking`).
- Endpoints REST en `RankingController` con JWT + 2FA (`CoordinadorDelPrograma`) y Swagger.

**Non-Goals:**
- Resolución de discrepancias (evaluación adicional / confirmación justificada): **HU-22**. Aquí solo se detectan, se muestran y bloquean `Emitir`, dejando la estructura lista para conservar resoluciones en `Recalcular`.
- Resolución manual de casos límite (empates / presupuesto insuficiente): **HU-23**. Aquí solo se detectan y `Empate` bloquea `Emitir`.
- Conformación y gestión de `ListaDeEspera` como agregado separado: **HU-24 / HU-25**. Aquí `RankingEmitido` publica las postulaciones ordenadas para la lista de espera y su fecha de vigencia.
- Reserva real del presupuesto y emisión de carta de otorgamiento: **Área 3**.

## Decisions

### 1. Value Object `Dinero` (`Domain/Comun/Dinero.cs`, RD-80)
Alineado con `D-A3-11` del Área 3 (moneda única de la Fundación, sin campo `Moneda`), viviendo en `Ascenso.Evaluacion.Domain.Comun` para mantener la independencia de solución del microservicio (`D-A2-04`):
- `decimal Valor` (`>= 0`, normalizado a 2 decimales).
- `public static readonly Dinero Cero = new(0m);`
- `public static Result<Dinero> Crear(decimal valor)`:
  - Si `valor < 0` → `Dinero.Negativo`
  - Si `valor != decimal.Round(valor, 2, MidpointRounding.AwayFromZero)` → `Dinero.DecimalesExcesivos`
  - Devuelve `new Dinero(decimal.Round(valor, 2, MidpointRounding.AwayFromZero))`
- Operaciones seguras: `Sumar(Dinero otro)`, `Restar(Dinero otro)` (falla o exige `otro.Valor <= Valor`), `CabeEn(Dinero presupuesto)` (`Valor <= presupuesto.Valor`), comparaciones `<`, `<=`, `>`, `>=` y `Sumar(IEnumerable<Dinero>)`.

### 2. `Puntaje.Promedio` y `Discrepancia` (`Domain/Comun/Puntaje.cs` y `Domain/Rankings/Discrepancia.cs`)
- Se agrega `Puntaje.Promedio(IReadOnlyCollection<Puntaje> puntajes)` en `Puntaje.cs`: promedio simple redondeado a 2 decimales con `MidpointRounding.AwayFromZero` (`76,00` y `82,00` → `79,00`; `85,00`, `60,00` y `70,00` → `71,67`).
- `Discrepancia` (`sealed record`): `decimal Diferencia`, `bool Resuelta`, `string? FormaDeResolucion`, `string? Justificacion`.
  - `Discrepancia.Entre(IReadOnlyCollection<Puntaje> puntajes)`: `null` si hay `< 2` puntajes; si no, `max - min`.
  - `UmbralDeDiscrepancia.EsSuperadoPor(decimal diferencia)`: `diferencia > Puntos` (estrictamente mayor, CA-21.2).

### 3. Servicios de dominio puros (`Domain/Rankings/`)
1. **`ServicioDeConsolidacion`:**
   - Recibe `IReadOnlyList<PostulacionAConsolidar>` (solo las En evaluación del catálogo del Área 1, con `PostulacionId`, `PostulanteId`, `NombreDelPostulante`, `RecibidaEn`, `MontoEstimado` y sus `Puntaje`s de evaluaciones **Enviadas** — las Anuladas se excluyen por RD-07) y `Rubrica`.
   - Valida que cada postulación tenga al menos una evaluación Enviada; calcula `PuntajeConsolidado = Puntaje.Promedio(puntajes)` y `Discrepancia` si `diferencia > rubrica.Umbral.Puntos`.
   - Ordena por `PuntajeConsolidado.Valor` descendente, luego `RecibidaEn` ascendente y `PostulacionId.Valor` ascendente (RD-83, decisión 12).
2. **`PoliticaDeLineaDeCorte`:**
   - Recibe resultados ya ordenados, `CondicionesDeOtorgamiento(int CupoDelCiclo, Dinero PresupuestoDisponible)` y `PuntajeMinimoDeAprobacion?`.
   - **Paso A (RD-82):** separa primero las que tienen `PuntajeConsolidado.Valor < minimo.Valor` → quedan `UbicacionRespectoDelCorte.BajoPuntajeMinimo` (conservan su posición ordinal en la vista, pero no participan en el reparto de cupo ni presupuesto).
   - **Paso B (FA-5):** si `CupoDelCiclo == 0 || PresupuestoDisponible == Dinero.Cero`: todas las elegibles quedan `ListaDeEspera`, `LineaDeCorte = LineaDeCorte.SinSeleccionados()`, alerta `"Sin cupo o presupuesto disponible para otorgar becas en este ciclo"`, sin `CasoLimite` bloqueante.
   - **Paso C (CA-20.3, CA-20.4, FA-3, FA-4):** recorre las elegibles **por grupos de igual `PuntajeConsolidado`** (bloques de empate):
     - Si el grupo completo cabe en el cupo restante **y** la suma de sus montos estimados cabe en el presupuesto restante → todas las del grupo quedan `DentroDelCorte`, se acumula cupo y presupuesto.
     - Si el grupo tiene **2 o más** postulaciones y **al menos una** cabría en el cupo/presupuesto restante pero **no todas** → **FA-3 (`Empate`)**: ninguna del grupo entra todavía automáticamente (o se marcan en `ListaDeEspera` / frontera) y se crea un `CasoLimite` de tipo `Empate` con todas las postulaciones del grupo, `CuposEnDisputa = Math.Min(cupoRestante, grupo.Count)` y `PresupuestoRestante`; todas las elegibles posteriores quedan `ListaDeEspera`.
     - Si el grupo tiene **1 sola** postulación y hay cupo (`cupoUsado < CupoDelCiclo`) pero su monto **no cabe** en `presupuestoRestante` → **FA-4 (`PresupuestoInsuficiente`)**: se crea un `CasoLimite` informativo de tipo `PresupuestoInsuficiente` con esa postulación y `PresupuestoRestante`; esa postulación y las elegibles posteriores quedan `ListaDeEspera`.
     - Si `cupoUsado == CupoDelCiclo` → las elegibles restantes quedan `ListaDeEspera`.
   - **Siempre** devuelve **todas** las posiciones (sin perder ninguna al cortar).

### 4. Agregado `Ranking` (`Domain/Rankings/Ranking.cs`)
- **Identidad:** `CicloId` (1:1 con el ciclo, igual que `CicloDeEvaluacion`). También guarda `ProgramaId`.
- **Máquina de estados:** `EstadoRanking`: `Preliminar` → `Emitido` (definitivo).
- **Propiedades:** `Estado`, `Condiciones` (`CondicionesDeOtorgamiento` snapshot del ciclo), `LineaDeCorte` (`UltimaPosicionDentro`, `CupoUsado`, `PresupuestoUsado`), `Alerta?`, `VigenciaListaDeEspera?` (`DateOnly?`), `ConsolidadoEn`, `EmitidoEn?`, `IReadOnlyList<PosicionEnRanking> Posiciones`, `IReadOnlyList<CasoLimite> CasosLimite`.
- **Fábrica `Result<Ranking> Ranking.Consolidar(CicloDeEvaluacion ciclo, IReadOnlyList<PostulacionAConsolidar> postulaciones, CondicionesDeOtorgamiento condiciones, ServicioDeConsolidacion consolidacion, PoliticaDeLineaDeCorte politica, DateTimeOffset ahora)`:**
  - Si `!ciclo.Periodo.EstaCerrado` → `RankingErrors.RevisionNoCerrada` (FA-1).
  - Ejecuta consolidación + política de línea de corte, guarda posiciones y casos límite, registra `RankingConsolidado` y un `DiscrepanciaDetectada` por cada discrepancia no resuelta.
- **Método `Result Recalcular(...)` (FA-6, CA-20.7):**
  - Si `Estado == Emitido` → `RankingErrors.YaEmitido`.
  - Si `!ciclo.Periodo.EstaCerrado` → `RankingErrors.RevisionNoCerrada`.
  - Reejecuta consolidación y corte conservando marcas de discrepancias ya resueltas por decisión y registra `RankingConsolidado`.
- **Especificación `bool PuedeEmitirse`:** `Estado == Preliminar && !_posiciones.Any(p => p.TieneDiscrepanciaSinResolver) && !_casosLimite.Any(c => c.BloqueaEmision)` (donde `BloqueaEmision => Tipo == TipoDeCasoLimite.Empate && !Resuelto`, RD-84).
- **Método `Result Emitir(VigenciaDeListaDeEspera vigencia, UsuarioId coordinadorId, DateTimeOffset ahora)`:**
  - `Emitido` → `RankingErrors.YaEmitido` (CA-20.7).
  - Discrepancias sin resolver → `RankingErrors.DiscrepanciasPendientes(...)` (CA-20.5, FA-2).
  - Empates en el corte sin resolver → `RankingErrors.EmpatesEnLineaDeCorte(...)` (FA-3).
  - Pasa a `Emitido`, guarda `VigenciaListaDeEspera` y `EmitidoEn = ahora`.
  - Registra `RankingEmitido` (con `CicloId`, `ProgramaId`, `CoordinadorId`, `LineaDeCorte`, listas de `Seleccionadas`, `ListaDeEspera`, `RechazadasPorMinimo`, `VigenciaListaDeEspera`, `ahora`) y un `PostulacionRechazada` por cada posición `BajoPuntajeMinimo` (CA-20.6, RF-29).

### 5. Puerto ACL `ICondicionesDelPrograma` (Área 3, D-A2-08)
- `ICondicionesDelPrograma.ObtenerDelCiclo(ProgramaId programaId, CicloId cicloId, IReadOnlyCollection<PostulacionId> postulaciones, CancellationToken ct)` → `Result<CondicionesDelCicloExterno>` (`int CupoDelCiclo`, `Dinero PresupuestoDisponible`, `IReadOnlyDictionary<PostulacionId, Dinero> MontosEstimados`).
- Adaptador HTTP (`AREA3_PROGRAMAS_URL`, `POST /programas/{programaId}/ciclos/{cicloId}/condiciones-de-otorgamiento` o `GET` con postulaciones) y adaptador simulado (`CondicionesDelPrograma:UsarSimulado`, solo permitido en Development y pruebas, verificado en `Program.cs` igual que los demás puertos ACL).

### 6. Casos de uso (MediatR, CQRS) y concurrencia (RD-86)
- **`ConsolidarEvaluaciones(Guid ProgramaId, Guid CicloId)`** (`IComando`, `IRequiereProgramaACargo`) → `Result<RankingDto>`:
  1. Verifica ciclo del programa (`ICatalogoDeCiclos.ObtenerDelPrograma`, RD-46).
  2. Consulta catálogo de postulaciones En evaluación (`ICatalogoDePostulaciones`) y condiciones del Área 3 (`ICondicionesDelPrograma`) **antes** de tomar bloqueos (RD-86).
  3. Toma el `CicloDeEvaluacion` con `ObtenerParaModificar` (`FOR UPDATE`) — serializa consolidación y emisión sobre el mismo ciclo.
  4. Lee las evaluaciones del ciclo (`ILecturaDeRevision.EvaluacionesDelCiclo`) y carga `IRankingRepository.ObtenerDelCiclo(cicloId)`.
  5. Si no existe ranking, crea con `Ranking.Consolidar(...)` y `Agregar`; si existe, llama a `ranking.Recalcular(...)`.
- **`EmitirRanking(Guid ProgramaId, Guid CicloId, DateOnly VigenciaListaDeEspera)`** (`IComando`, `IRequiereProgramaACargo`) → `Result<RankingEmitidoDto>`:
  1. Verifica ciclo del programa (RD-46) y valida `VigenciaDeListaDeEspera.Crear(c.VigenciaListaDeEspera, DateOnly.FromDateTime(_reloj.Ahora.UtcDateTime))`.
  2. Toma el ciclo con `ObtenerParaModificar` (`FOR UPDATE`) y carga `IRankingRepository.ObtenerDelCiclo(cicloId)` (si no existe → `RankingErrors.NoEncontrado`).
  3. Invoca `ranking.Emitir(vigencia, _usuario.Id, _reloj.Ahora)`.
- **`ObtenerRanking(Guid ProgramaId, Guid CicloId)`** (`IConsulta`, `IRequiereProgramaACargo`) → `Result<RankingDto>`:
  1. Verifica ciclo del programa (RD-46) y proyecta desde `ILecturaDeRanking.Obtener(cicloId)` (sin tracking; si no existe → `RankingErrors.NoEncontrado`).

### 7. API y autorización (`RankingController`)
Ruta `/api/evaluacion/programas/{programaId:guid}/ciclos/{cicloId:guid}/ranking`, política `ClaimsDeAscenso.PoliticaCoordinadorDelPrograma` (rol `Coordinador` + `amr: otp`) y alcance por programa (`AlcanceDelProgramaBehavior`):

| Método y ruta | Caso de uso | Respuestas |
|---|---|---|
| `GET` | `ObtenerRanking` | 200, 401, 403, 404 |
| `POST /consolidacion` | `ConsolidarEvaluaciones` | 200, 400, 401, 403, 404, 409, 422 |
| `POST /emision` | `EmitirRanking` | 200, 400, 401, 403, 404, 409, 422 |

Todos los errores se traducen vía `ResultadoHttp.ARespuesta()` (422 para reglas de negocio, 400 validación de forma, 403 alcance/2FA/rol, 404 inexistente/otro programa, 409 concurrencia).

### 8. Persistencia (`Hu20RankingYConsolidacion`)
En esquema `evaluacion`:
- Tabla `ranking` (PK `ciclo_id`, `programa_id`, `estado`, `cupo_del_ciclo`, `presupuesto_disponible` `numeric(12,2)`, `ultima_posicion_dentro`, `cupo_usado`, `presupuesto_usado` `numeric(12,2)`, `alerta`, `vigencia_lista_de_espera` `date`, `consolidado_en`, `emitido_en`, `xmin` concurrency token).
- Tabla `posicion_en_ranking` (`OwnsMany`, PK `(ciclo_id, postulacion_id)`, `posicion`, `postulante_id`, `nombre_del_postulante`, `recibida_en`, `puntaje_consolidado` `numeric(5,2)`, `monto_estimado` `numeric(12,2)`, `discrepancia_diferencia` `numeric(5,2)`, `discrepancia_resuelta`, `ubicacion`).
- Tabla `caso_limite` (`OwnsMany`, PK `(ciclo_id, caso_limite_id)`, `tipo`, `postulaciones_involucradas` `jsonb`, `cupos_en_disputa`, `presupuesto_restante` `numeric(12,2)`, `resuelto`).

## Risks / Trade-offs

- **[Llamadas a Área 1 y Área 3 antes del `FOR UPDATE`]** → Evita retener bloqueos de PostgreSQL durante llamadas HTTP. Si falla algún puerto externo, la consolidación falla limpiamente sin abrir transacción bloqueante.
- **[Contrato HTTP del Área 3 todavía en evolución]** → El puerto `ICondicionesDelPrograma` aísla el contrato con capa anticorrupción (D-A2-08) y el simulado permite pruebas completas en desarrollo/CI sin acoplar soluciones.
- **[Recalcular reemplaza colecciones `OwnsMany`]** → EF Core gestiona el reemplazo dentro de la misma transacción; en pruebas de Testcontainers verificaremos explícitamente el recálculo sobre PostgreSQL real.

## Migration Plan

- Migración aditiva `Hu20RankingYConsolidacion` (3 tablas nuevas en esquema `evaluacion`). **Rollback:** revertir la migración.
- Actualizar `.env.example` con `AREA3_PROGRAMAS_URL` y `appsettings.Development.json` con `CondicionesDelProgramaSimulado` para desarrollo y pruebas.

## Open Questions

(ninguna: `Dinero` alineado a `D-A3-11`, carácter informativo de `PresupuestoInsuficiente` y rutas unificadas acordadas con Sergio el 2026-11-22)
