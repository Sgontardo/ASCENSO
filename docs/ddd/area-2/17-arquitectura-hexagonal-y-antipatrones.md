# 17 · Arquitectura hexagonal y anti-patrones

## Ubicación en la arquitectura

*DDD dice qué poner en el centro; la arquitectura dice cómo protegerlo (Clase 09, slide 33). Las dependencias apuntan hacia el dominio.*

```
src/Evaluacion/
├── Ascenso.Evaluacion.sln                ← solución propia del microservicio (D-A2-04)
├── Ascenso.Evaluacion.Domain/            ← sin referencias a EF Core, MediatR, ASP.NET ni librerías externas
│   ├── Comites/          ComiteEvaluador, MiembroDelComite, eventos, IComiteEvaluadorRepository
│   ├── Ciclos/           CicloDeEvaluacion, Rubrica, Criterio, PeriodoDeRevision, RubricaFactory, ...
│   ├── Evaluaciones/     Evaluacion, NotaDeCriterio, DeclaracionDeConflicto, ServicioDeAsignacion, ...
│   ├── Rankings/         Ranking, PosicionEnRanking, CasoLimite, ServicioDeConsolidacion, PoliticaDeLineaDeCorte
│   ├── ListasDeEspera/   ListaDeEspera, EntradaDeListaDeEspera, ...
│   ├── Visibilidad/      PoliticaDeVisibilidad
│   └── Comun/            Dinero (shared kernel), Puntaje, Justificacion, Ids tipados, RaizDeAgregado, IEventoDeDominio, Result, Result<T>, Error
├── Ascenso.Evaluacion.Application/       ← comandos y consultas MediatR (IRequest<Result<T>>), validadores FluentValidation,
│                                           behaviors (RegistroTecnico, AlcanceDelPrograma, Validacion, Transaccion), DTOs,
│                                           puertos (ICondicionesDelPrograma, IDirectorioDeEvaluadores, IUnidadDeTrabajo, IUsuarioActual, IReloj…)
├── Ascenso.Evaluacion.Infrastructure/    ← EF Core + Npgsql (esquema "evaluacion", migraciones), repositorios, unidad de trabajo,
│                                           bitácora de solo inserción, outbox + despachador Hangfire, adaptadores (Keycloak, TraductorDeProgramas)
├── Ascenso.Evaluacion.Api/               ← controladores (ISender), JWT de Keycloak + políticas, ResultadoHttp (Error → HTTP), Program.cs
└── tests/
    ├── Ascenso.Evaluacion.Domain.Tests/        ← un test por CA numérico (16-trazabilidad-reglas.md)
    ├── Ascenso.Evaluacion.Application.Tests/   ← handlers y behaviors con NSubstitute
    ├── Ascenso.Evaluacion.Integration.Tests/   ← PostgreSQL en Testcontainers + WebApplicationFactory (único lugar con autenticación de prueba)
    └── Ascenso.Evaluacion.ArchitectureTests/   ← NetArchTest
```

El dominio no conoce el reloj del sistema: los métodos reciben `DateTimeOffset ahora`, que el handler obtiene de `IReloj`.

## Vista hexagonal del microservicio

```mermaid
flowchart LR
    subgraph ENTRADA["Adaptadores de entrada"]
        CTRL["Controladores HTTP en Ascenso.Evaluacion.Api"]
        JWT["Autenticación JWT Keycloak, políticas y ContextoDeUsuarioMiddleware"]
        JOBS["Trabajos Hangfire: despacho de outbox, alertas de revisión y vencimiento, cierre de listas"]
    end

    subgraph APP["Capa Application"]
        BEH["Pipeline MediatR, FluentValidation y behaviors: RegistroTecnico, Autorizacion, AlcanceDelPrograma, Validacion, Transaccion"]
        HAND["Handlers de comandos y consultas"]
        PORTS["Puertos de salida: repositorios, lecturas CQRS, IAutorizacion, IDirectorioDeEvaluadores, catálogos, condiciones, conflictos, unidad de trabajo y publicación"]
    end

    subgraph DOM["Capa Domain sin dependencias externas"]
        AGG["Agregados: ComiteEvaluador, CicloDeEvaluacion, Evaluacion, Ranking, ListaDeEspera"]
        VO["Value Objects: Puntaje, Justificacion, Dinero e identificadores tipados"]
        EVT["Eventos de dominio e IEventoDeDominio"]
        SRV["Servicios de dominio: ServicioDeAsignacion, ServicioDeConsolidacion, PoliticaDeLineaDeCorte, PoliticaDeVisibilidad"]
    end

    subgraph INFRA["Capa Infrastructure"]
        EF["EvaluacionDbContext, EF Core, Npgsql, esquema evaluacion y migraciones"]
        REPO["Repositorios, lecturas CQRS y RegistroDeEventosProcesados"]
        UOW["UnidadDeTrabajo: SaveChanges, bitácora y outbox en la misma transacción"]
        OUTBOX["DespachadorDeOutbox, Hangfire PostgreSQL, PublicadorDeIntegracionHttp y PublicadorDeEventosAutenticados"]
        ACL["Adaptadores ACL: CatalogoDeCiclosHttp, CatalogoDePostulacionesHttp, ConsultaDeExpedienteHttp, CondicionesDelProgramaHttp, ConflictosDelCoordinadorHttp, AutorizacionHttp y DirectorioDeEvaluadoresKeycloak"]
        SIM["Adaptadores simulados solo en Development: AutorizacionSimulada, directorios y catálogos simulados"]
    end

    CTRL --> BEH
    JWT --> CTRL
    JOBS -->|"ISender"| BEH
    BEH --> HAND
    HAND --> AGG
    HAND --> PORTS
    AGG --> VO
    AGG --> EVT
    AGG --> SRV
    PORTS -.->|"implementados por"| REPO
    PORTS -.->|"implementados por"| UOW
    PORTS -.->|"implementados por"| ACL
    REPO --> EF
    UOW --> EF
    OUTBOX --> EF
    ACL -->|"HTTP y Keycloak hacia Áreas 1, 3 y 7"| EXT["Servicios externos"]
    SIM -.->|"reemplazan en Development"| ACL
```

El dominio no referencia `Application`, `Infrastructure`, ASP.NET Core ni EF Core; lo protege `DependenciasEntreCapasTests` con NetArchTest. Las dependencias apuntan hacia el dominio y la infraestructura implementa los puertos definidos en la capa de aplicación.

Regla protegida con un test (Clase 09, slide 31):

```csharp
[Fact]
public void Domain_No_Depende_De_Nada_De_Afuera()
{
    var resultado = Types.InAssembly(typeof(Evaluacion).Assembly)
        .ShouldNot()
        .HaveDependencyOnAny("Ascenso.Evaluacion.Application", "Ascenso.Evaluacion.Infrastructure",
                             "Microsoft.AspNetCore", "Microsoft.EntityFrameworkCore")
        .GetResult();

    Assert.True(resultado.IsSuccessful);
}
```

## Anti-patrones a evitar

| No hacer | Hacer |
|---|---|
| `evaluacion.Estado = "Enviada"` con setters públicos (**modelo anémico**) | `evaluacion.Enviar(...)`; setters `private` |
| Validar "pesos suman 100" en el controlador o en el front | `Rubrica.Validar()`; el front solo muestra el error |
| Un agregado `Ciclo` enorme con rúbrica, evaluaciones, ranking y lista | Cinco agregados chicos conectados por Id |
| `Evaluacion` con `public Postulacion Postulacion` (navegación al agregado de otro contexto) | `PostulacionId` y `PostulanteId` |
| Cambiar la postulación a Rechazada desde este servicio con un UPDATE a la tabla del Área 1 | Publicar `RankingEmitido` / `ListaDeEsperaCerrada`; el Área 1 decide |
| `decimal puntaje`, `string justificacion` sueltos | `Puntaje`, `Justificacion` (Value Objects que se validan al nacer) |
| Repositorio que expone `IQueryable<Evaluacion>` | Métodos del negocio: `ObtenerDeLaPostulacion`, `MiembrosConConflictoCon` |
| Publicar eventos antes de guardar | Registrar en el agregado; la unidad de trabajo los deja en el outbox en la misma transacción |
| Escribir la bitácora en el handler, o fuera de la transacción del cambio | La unidad de trabajo la escribe con el `SaveChanges`; si falla, el cambio no se confirma (D-A2-03) |
| Lanzar excepciones para errores esperados del negocio (`throw new MiembroNoActivoException()`) | Devolver `Result` con un `Error` de código estable (`ComiteErrors.MiembroNoActivo`); las excepciones quedan para fallos inesperados (D-A2-02) |
| Devolver la entidad `Ranking` en la respuesta HTTP | `RankingDto` filtrado por `PoliticaDeVisibilidad` |
| `DateTime.Now` dentro del dominio | `IReloj` en la aplicación; el dominio recibe `ahora` (permite probar vencimientos) |
| `UseSqlite` / `EnsureCreated` | PostgreSQL con migraciones de EF Core (D-A2-05) |
| Un esquema de autenticación que acepta a cualquiera fuera de las pruebas | JWT de Keycloak validado en cada endpoint; el esquema de prueba solo en `Integration.Tests` (D-A2-06) |
| Adaptadores de otras áreas que aceptan cualquier dato en producción | Adaptador real; el simulado solo en `Development` y pruebas (D-A2-08) |
