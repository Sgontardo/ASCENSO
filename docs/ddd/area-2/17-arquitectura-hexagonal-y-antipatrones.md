# 17 · Arquitectura hexagonal y anti-patrones

## Ubicación en la arquitectura

*DDD dice qué poner en el centro; la arquitectura dice cómo protegerlo (Clase 09, slide 33). Las dependencias apuntan hacia el dominio.*

```
src/Evaluacion/
├── Ascenso.Evaluacion.Domain/            ← sin referencias a EF Core, ASP.NET ni librerías externas
│   ├── Comites/          ComiteEvaluador, MiembroDelComite, eventos, IComiteEvaluadorRepository
│   ├── Ciclos/           CicloDeEvaluacion, Rubrica, Criterio, PeriodoDeRevision, RubricaFactory, ...
│   ├── Evaluaciones/     Evaluacion, NotaDeCriterio, DeclaracionDeConflicto, ServicioDeAsignacion, ...
│   ├── Rankings/         Ranking, PosicionEnRanking, CasoLimite, ServicioDeConsolidacion, PoliticaDeLineaDeCorte
│   ├── ListasDeEspera/   ListaDeEspera, EntradaDeListaDeEspera, ...
│   ├── Visibilidad/      PoliticaDeVisibilidad
│   └── Comun/            Dinero (shared kernel), Puntaje, Justificacion, Ids tipados, IReloj, RaizDeAgregado, IEventoDeDominio, excepciones
├── Ascenso.Evaluacion.Application/       ← casos de uso (handlers), DTOs Request/Response, puertos (ICondicionesDelPrograma, IPublicadorDeEventos…)
├── Ascenso.Evaluacion.Infrastructure/    ← EF Core + Postgres (esquema "evaluacion"), repositorios, outbox, TraductorDeProgramas (ACL), Hangfire
├── Ascenso.Evaluacion.Api/               ← controladores, validación de JWT, raíz de composición (Program.cs)
└── tests/
    ├── Ascenso.Evaluacion.Domain.Tests/        ← un test por CA numérico (16-trazabilidad-reglas.md)
    └── Ascenso.Evaluacion.ArchitectureTests/   ← NetArchTest
```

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
| Publicar eventos antes de guardar | Registrar en el agregado y publicar después del `SaveChanges` (outbox) |
| Devolver la entidad `Ranking` en la respuesta HTTP | `RankingDto` filtrado por `PoliticaDeVisibilidad` |
| `DateTime.Now` dentro del dominio | `IReloj` inyectado (permite probar vencimientos) |
