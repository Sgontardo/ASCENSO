# 18 · Arquitectura hexagonal y anti-patrones

## Ubicación en la arquitectura

*DDD dice qué poner en el centro; la arquitectura dice cómo protegerlo (Clase 09, slide 33). Las dependencias apuntan hacia el dominio.*

Estructura objetivo del microservicio, igual que el Área 2 (D-A2-04). La HU-26 vive hoy en `src/Becas.*` y `tests/Becas.*`; se mueve a esta estructura dentro de la primera HU nueva que se implemente (D-A3-10).

```
src/Programas/
├── Ascenso.Programas.sln                 ← solución propia del microservicio
├── Ascenso.Programas.Domain/             ← sin referencias a EF Core, MediatR, ASP.NET ni librerías externas
│   ├── Programas/      ProgramaDeBeca, Aporte, AjusteDeAporte, ConfiguracionDelPrograma, ReservaDePresupuesto,
│   │                   Cobertura, Cupo, DuracionEnPeriodos, NombrePrograma, VerificadorDeCompletitud, eventos, errores
│   ├── Donantes/       Donante, IdentificacionFiscal (Rif, Cedula), ContactoDelDonante, eventos, errores
│   ├── Universidades/  UniversidadAliada, Convenio, CarreraDelConvenio, CostoDeMatriculaDeReferencia, eventos, errores
│   ├── Ofertas/        OfertaDeBeca, CartaDeOtorgamiento, CalculadoraDeMontoDeOferta, ServicioDeNoDobleBeneficio, eventos, errores
│   ├── Compromisos/    CompromisoDelBecario, VersionDelCompromiso, eventos, errores
│   ├── Becarios/       Becario, eventos
│   └── Comun/          Dinero (shared kernel), Justificacion, ReferenciaDeArchivo, Ids tipados, AggregateRoot, DomainEvent, Result, Error
├── Ascenso.Programas.Application/        ← comandos y consultas MediatR (IRequest<Result<T>>), validadores FluentValidation,
│                                           behaviors (Autorizacion, AlcanceDelPrograma, Validacion, Transaccion), DTOs,
│                                           puertos (IProgramaRepository, IUniversidadesElegiblesReader, IAlmacenDeDocumentos, IReloj…)
├── Ascenso.Programas.Contracts/          ← DTOs e interfaces que consumen otras áreas (IPresupuestoProgramaPort, IConfiguracionDelPrograma,
│                                           IEstadoDelCompromiso, ICondicionesDelPrograma, IBecasVigentesPort) y eventos de integración
├── Ascenso.Programas.Infrastructure/     ← EF Core + Npgsql (esquema "programas", migraciones, xmin), repositorios, unidad de trabajo,
│                                           bitácora de solo inserción, outbox + despachador Hangfire, procesos programados,
│                                           adaptadores (Firebase, generador de PDF, Keycloak, lectores de otras áreas)
├── Ascenso.Programas.Api/                ← controladores (ISender), JWT de Keycloak + políticas, hub SignalR de presupuesto,
│                                           ResultExtensions (Error → ProblemDetails), Program.cs
└── tests/
    ├── Ascenso.Programas.Domain.Tests/        ← un test por CA numérico (17-trazabilidad-reglas.md)
    ├── Ascenso.Programas.Application.Tests/   ← handlers y behaviors con dobles de los puertos
    ├── Ascenso.Programas.Integration.Tests/   ← PostgreSQL en Testcontainers + WebApplicationFactory (único lugar con autenticación de prueba)
    └── Ascenso.Programas.ArchitectureTests/   ← NetArchTest (mismo paquete que la HU-26 y el Área 2)
```

El dominio no conoce el reloj del sistema: los métodos reciben `DateTimeOffset ahora`, que el handler obtiene de `IReloj`.

## Pipeline de behaviors (AOP)

| Orden | Behavior | Qué hace | Estado en la HU-26 |
|---|---|---|---|
| 1 | `AutorizacionBehavior` | Lee el atributo del comando (`[RequiereTipoDeUsuario(Direccion, Requiere2FA = true)]`) y lo compara con `IUsuarioActual`. Sin atributo, el comando no se ejecuta (seguro por defecto). | Existe, pero exige Dirección para **todos** los comandos (deuda técnica). |
| 2 | `AlcanceDelProgramaBehavior` | Para comandos `IComandoDelPrograma`, exige que el Coordinador sea el responsable (`ProgramaDeBeca.CoordinadorId`); para `IComandoDelPostulante` / `IComandoDelBecario`, que el recurso sea del usuario. | No existe. |
| 3 | `ValidacionBehavior` | FluentValidation; acumula todos los errores en una respuesta. | Existe. |
| 4 | `TransaccionBehavior` | Abre la transacción, ejecuta, guarda (bitácora + outbox por cada evento registrado), confirma; si el `Result` es fallo o hay excepción, revierte. | Existe (sin outbox). |

## Regla protegida con un test

```csharp
[Fact]
public void Domain_No_Depende_De_Nada_De_Afuera()
{
    var resultado = Types.InAssembly(typeof(ProgramaDeBeca).Assembly)
        .ShouldNot()
        .HaveDependencyOnAny("Ascenso.Programas.Application", "Ascenso.Programas.Infrastructure",
                             "Microsoft.AspNetCore", "Microsoft.EntityFrameworkCore", "MediatR")
        .GetResult();

    Assert.True(resultado.IsSuccessful);
}

[Fact]
public void Todo_Comando_Declara_Su_Autorizacion()
{
    var sinAtributo = typeof(RegistrarProgramaCommand).Assembly.GetTypes()
        .Where(t => typeof(ICommand).IsAssignableFrom(t) && !t.IsAbstract)
        .Where(t => t.GetCustomAttribute<RequiereTipoDeUsuarioAttribute>() is null);

    Assert.Empty(sinAtributo);
}
```

## Anti-patrones a evitar

| No hacer | Hacer |
|---|---|
| `programa.PresupuestoTotal = 60000` o una columna `presupuesto_total` editable | Propiedad calculada desde aportes y ajustes (RD-09, CA-26.4) |
| `aporte.Monto = nuevoMonto` o `DELETE FROM aporte` | `RegistrarAjuste` con justificación; trigger que rechaza `UPDATE`/`DELETE` en `aporte` (RD-10) |
| Calcular el disponible en el controlador o en el front | `ProgramaDeBeca.Disponible`; el front solo lo muestra |
| Decidir la reserva con el modelo de lectura de HU-32 | Cargar el programa `FOR UPDATE` y llamar a `Reservar` (RD-12) |
| `ReservaDePresupuesto` como agregado o tabla que cualquiera actualiza | Hija de `ProgramaDeBeca`; solo cambia por sus métodos |
| `oferta.Estado = EstadoOferta.Aceptada` (**modelo anémico**) | `oferta.Aceptar(...)`; setters `private` |
| `DateTime.Now` para comparar con la fecha límite | `IReloj` (hora del servidor, UTC) → `ahora` al dominio |
| `OfertaDeBeca` con `public Postulacion Postulacion` (navegación a otro contexto) | `PostulacionId` y los datos copiados que necesita |
| Cambiar la postulación a Otorgada o crear la beca con un `UPDATE`/`INSERT` en tablas de otras áreas | Publicar `OfertaDeBecaEmitida` / `OfertaDeBecaAceptada`; el dueño decide |
| `Becario : Usuario` o `Becario : Postulante` | `Becario` con `UsuarioId` y `PostulanteId` (directriz 22-oct) |
| "Firma electrónica", OCR o lectura del PDF del compromiso | Referencia al archivo + aprobación explícita del Coordinador |
| Un `AutorizacionBehavior` que solo admite Dirección | Atributo por comando + `AlcanceDelProgramaBehavior` |
| Escribir la bitácora en el handler (como hoy `RegistrarProgramaHandler`) o publicar eventos antes de guardar | Registrar en el agregado; la unidad de trabajo escribe bitácora y outbox con el `SaveChanges` |
| Lanzar excepciones para errores esperados (`throw new PresupuestoInsuficienteException()`) | `Result` con `Error` de código estable (`Programa.PresupuestoInsuficiente`) |
| Devolver la entidad `ProgramaDeBeca` en la respuesta HTTP | `ProgramaRegistradoDto`, `PresupuestoDelProgramaDto` |
| `UseSqlite` / `EnsureCreated` (como hoy la HU-26) | PostgreSQL con migraciones de EF Core (D-A2-05) |
| Credenciales de Firebase, Keycloak o de la API de la universidad en `appsettings.json` | Variables de entorno; claves sin valor en `.env.example` |
| Datos bancarios de la universidad en claro en logs o en la bitácora | Enmascarados (últimos 4 dígitos) |
