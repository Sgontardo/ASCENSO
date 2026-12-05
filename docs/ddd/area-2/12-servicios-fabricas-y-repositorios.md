# 12 · Servicios de dominio, fábricas y repositorios

## Servicios de dominio

*Lógica sin dueño. Reciben los agregados ya cargados; no usan repositorios ni base de datos.*

| Servicio | Responsabilidad | Recibe | Devuelve |
|---|---|---|---|
| `ServicioDeAsignacion` | Regla de la HU-16 que toca varios agregados: `EvaluadoresDisponibles` (activos, sin conflicto en el ciclo, sin una evaluación previa de la postulación) y `Asignar` (omite repetidos, rechaza no disponibles, exige el mínimo de 2 válidas o la excepción justificada; RD-50 a RD-53). En HU-22 valida la elegibilidad y crea la adicional mediante `Evaluacion.AsignarAdicional` sin exigir mínimo ni apertura del periodo. | `ComiteEvaluador`, `CicloDeEvaluacion` (periodo abierto en HU-16; admite Cerrado en adicional HU-22), evaluaciones existentes de la postulación, miembros con conflicto con el postulante en el ciclo, `SolicitudDeAsignacion` / elección adicional, coordinador, `ahora` | `Result<IReadOnlyList<Evaluacion>>` / `Result<Evaluacion>` |
| `ServicioDeConsolidacion` | Calcula puntaje consolidado (promedio de Enviadas, sin Anuladas, RD-07) y discrepancia por postulación; en recálculo reevalúa `EvaluacionAdicional` y conserva solo `DecisionJustificada` (HU-20 paso 2, HU-21 FA-3, RD-87). | Postulaciones con puntajes Enviados, `Rubrica`, resoluciones previas | `Result<IReadOnlyList<ResultadoDeConsolidacion>>` |
| `PoliticaDeLineaDeCorte` | Ordena de mayor a menor, separa las que no llegan al puntaje mínimo, recorre acumulando cupo y monto, ubica la línea de corte y detecta casos límite: **empate** en la frontera o **presupuesto insuficiente** con cupo restante; si no hay cupo ni presupuesto, corte en 0 (HU-20 pasos 4–6, FA-3, FA-4, FA-5). | Resultados de consolidación, `CondicionesDeOtorgamiento`, montos estimados, `PuntajeMinimoDeAprobacion?` | Posiciones, `LineaDeCorte`, `CasoLimite`s |
| `PoliticaDeVisibilidad` | RN-08 y reglas derivadas de HU-18/19/22 (implementada en la HU-19, decisión 61 de 18): con el periodo abierto nadie ve puntajes ajenos; tras el cierre el evaluador ordinario ve los de las postulaciones cuya evaluación propia está Enviada (con nombre, RD-75) y el coordinador todos (RD-76); el evaluador adicional nunca ve puntuaciones previas, ni siquiera tras enviar (CA-22.5). | `PeriodoDeRevision`, evaluación propia | `Result PuedeVerPuntuacionesCruzadas` (`Evaluacion.RevisionAbierta`, `Evaluacion.PuntuacionesAccesoDenegado`), `bool CoordinadorPuedeVerPuntuaciones` |

Ejemplo, la consolidación (comprobable con CA-20.1 y CA-22.1):

```csharp
public sealed class ServicioDeConsolidacion
{
    public IReadOnlyList<ResultadoDeConsolidacion> Consolidar(
        IEnumerable<Evaluacion> evaluacionesDelCiclo, Rubrica rubrica)
    {
        return evaluacionesDelCiclo
            .Where(e => e.Estado == EstadoEvaluacion.Enviada)          // las Anuladas no cuentan
            .GroupBy(e => e.PostulacionId)
            .Select(g =>
            {
                var puntajes    = g.Select(e => e.Puntaje!).ToList();
                var consolidado = Puntaje.Promedio(puntajes);           // 76 y 82 → 79,00 ; 85, 60 y 70 → 71,67
                var discrepancia = Discrepancia.Entre(puntajes);        // null si hay una sola
                var marcada = discrepancia is not null && rubrica.Umbral.EsSuperadoPor(discrepancia);
                return new ResultadoDeConsolidacion(g.Key, consolidado, discrepancia, marcada);
            })
            .ToList();
    }
}
```

## Fábricas

| Fábrica | Por qué existe |
|---|---|
| `CicloDeEvaluacion.Abrir(cicloId, programaId, aperturaDelCiclo)` | Nace con rúbrica en Borrador y periodo NoIniciado. La copia del ciclo anterior (HU-15 paso 2) **no** es una fábrica: es la consulta `ObtenerRubricaDelCicloAnterior` (RD-45). |
| `Evaluacion.Asignar(...)` / `Evaluacion.AsignarAdicional(...)` | Nace Asignada; la adicional con su fecha límite propia. |
| `Ranking.Preliminar(cicloId, resultados, condiciones, montos, politica)` | Crear un ranking implica consolidar, ordenar, cortar y detectar casos límite: varios pasos con reglas. |
| `ListaDeEspera.Conformar(rankingEmitido, ahora)` | Se ejecuta atómicamente con `EmitirRanking` (`RD-102`), valida `Estado == Emitido` y construye entradas `1..K` sin alterar el estado `En evaluación` de las postulaciones. |

> Si basta un constructor, no se inventa una fábrica (Clase 08, slide 41).

## Repositorios

*Uno por raíz de agregado · devuelven agregados completos · la interfaz es del dominio · métodos del negocio, no `IQueryable`.*

```csharp
public interface IComiteEvaluadorRepository
{
    Task<ComiteEvaluador?> ObtenerDelPrograma(ProgramaId programaId);
    Task Guardar(ComiteEvaluador comite);
}

public interface ICicloDeEvaluacionRepository
{
    Task<CicloDeEvaluacion?> ObtenerPorId(CicloId cicloId);
    // la rúbrica del ciclo anterior se lee por ILecturaDeRubricas (CQRS, RD-45), no por el repositorio
    Task Guardar(CicloDeEvaluacion ciclo);
}

public interface IEvaluacionRepository
{
    Task<Evaluacion?> ObtenerPorId(EvaluacionId id);
    Task<IReadOnlyList<Evaluacion>> ObtenerDeLaPostulacion(PostulacionId postulacionId);
    Task<IReadOnlyList<Evaluacion>> ObtenerDelCiclo(CicloId cicloId);
    Task<IReadOnlyList<Evaluacion>> ObtenerPendientesDelMiembro(UsuarioId miembroId, ProgramaId programaId);
    Task<IReadOnlySet<UsuarioId>> MiembrosConConflictoCon(PostulanteId postulanteId, CicloId cicloId); // CA-17.5
    Task Agregar(Evaluacion evaluacion);
    Task Guardar(Evaluacion evaluacion);
}

public interface IRankingRepository
{
    Task<Ranking?> ObtenerDelCiclo(CicloId cicloId);
    Task Guardar(Ranking ranking);
}

public interface IListaDeEsperaRepository
{
    Task<ListaDeEspera?> ObtenerDelCiclo(CicloId cicloId, CancellationToken ct = default);
    Task<IReadOnlyList<CicloId>> ObtenerCiclosConListaVencidaSinCerrar(DateOnly hoy, CancellationToken ct = default); // HU-25, índice (esta_cerrada, vigencia_hasta)
    void Agregar(ListaDeEspera lista);
}
// Consulta de lectura CQRS: ILecturaDeListaDeEspera.Obtener(cicloId, hoy, ct) -> ListaDeEsperaDto? (FA-4, RD-112 con Rechazadas)
```

## Puertos de salida (los define el interior, los implementa Infraestructura)

| Puerto | Para qué | Adaptador |
|---|---|---|
| `ICondicionesDelPrograma` | Cupo del ciclo, presupuesto disponible y monto estimado por postulación (Área 3). | `TraductorDeProgramas` (ACL sobre HTTP del servicio de Programas) |
| `IConflictosDelCoordinador` | Conflictos permanentes entre ciclos declarados por coordinadores (RF-39, Área 7). Fuente única HTTP/ACL en HU-22 (sin proyección local). | `ConflictosDelCoordinadorHttp` (`AREA7_CONFLICTOS_URL`, fallo cerrado fuera de Development) / `ConflictosDelCoordinadorSimulado` (solo desarrollo y pruebas) |
| `ICatalogoDePostulaciones` | Postulaciones En evaluación de un ciclo (id, postulante, nombre, fecha de recepción), Área 1 (HU-16, decisión 36 de 18). | `CatalogoDePostulacionesHttp` (`AREA1_POSTULACIONES_URL`) / `CatalogoDePostulacionesSimulado` (solo desarrollo y pruebas) |
| `IConsultaDeExpediente` | Datos y enlaces a documentos (Firebase) de la postulación, solo lectura; se entrega solo si `Evaluacion.PuedeVerExpediente` (HU-17). | `ConsultaDeExpedienteHttp` (`AREA1_EXPEDIENTES_URL`) / `ConsultaDeExpedienteSimulada` (solo desarrollo y pruebas) |
| `IUnidadDeTrabajo` | Confirmar el cambio **en una sola transacción**: `SaveChanges` + una fila de bitácora por evento + un mensaje de outbox por evento (D-A2-03, D-A2-09). | `UnidadDeTrabajo` (EF Core) + tablas `bitacora` y `outbox` en Postgres; despachador Hangfire hacia el Área 6 |
| `IReloj` | Fecha y hora actual (para probar vencimientos). Vive en Application; el dominio recibe `ahora`. | `RelojDelSistema` |
