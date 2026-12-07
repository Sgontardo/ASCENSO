# 14 · Arquitectura hexagonal y antipatrones

## Estructura (.NET)

La estructura objetivo conserva las capas hexagonales del proyecto.

```text
src/GestionDeBecas/
├── Ascenso.GestionDeBecas.Domain/             ← CERO dependencias externas
│   ├── Ofertas/
│   ├── Compromisos/
│   ├── Becarios/
│   ├── CicloDeVida/
│   │   ├── Becas/              (Beca, Suspension, Renovacion, SolicitudDePausa, EstadoBeca)
│   │   ├── Seguimiento/        (SeguimientoAcademico, ReporteAcademico, EvaluacionPermanencia, ConsecuenciaPropuesta)
│   │   └── Servicios/          (EvaluadorDePermanencia, PoliticaDeRenovacion, ResolutorDeReporteVigente)
│   ├── Shared/                 (Dinero, PeriodoAcademico, ContextoDeDecision, ComprobanteOtp)
│   └── Puertos/                (interfaces de [09](09-servicios-fabricas-y-repositorios.md))
├── Ascenso.GestionDeBecas.Application/        ← casos de uso por HU, procesos programados, consultas
├── Ascenso.GestionDeBecas.Infrastructure/     ← EF Core + PostgreSQL, outbox, adaptadores por universidad, archivos de la Fundación, publicación a Comunicaciones, OTP
└── Ascenso.GestionDeBecas.Api/                ← controladores API; sin reglas
```

## Regla de dependencia

`Web → Application → Domain ← Infrastructure`. El dominio no conoce a nadie.

## Tests de arquitectura

```csharp
[Fact]
public void El_dominio_no_depende_de_infraestructura()
{
    var resultado = Types.InAssembly(typeof(Beca).Assembly)
        .ShouldNot().HaveDependencyOnAny(
            "Microsoft.EntityFrameworkCore", "Microsoft.AspNetCore", "Npgsql", "Firebase", "System.Net.Mail")
        .GetResult();

    Assert.True(resultado.IsSuccessful);
}

[Fact]
public void El_dominio_no_conoce_los_formatos_de_las_universidades()
{
    var resultado = Types.InAssembly(typeof(Beca).Assembly)
        .ShouldNot().HaveNameMatching(".*Adaptador.*Universidad.*")
        .GetResult();

    Assert.True(resultado.IsSuccessful);
}
```

## Antipatrones a evitar

| Antipatrón | Qué hacer |
|---|---|
| Modelo anémico: `beca.Estado = Revocada` desde un servicio | Setters privados; el estado solo cambia por `Suspender`, `Reactivar`, `Revocar`, etc. |
| Validar OTP, transiciones o fechas de la ventana en el controlador | La regla vive en el agregado; el controlador traduce HTTP |
| Adaptador de cada universidad dentro del dominio | Puerto `IProveedorEstatusAcademico` en el dominio; adaptadores en `Infrastructure` |
| Convertir escalas de notas en el adaptador o en un servicio suelto | VO `Promedio.NormalizarA20()` |
| El sistema suspende o revoca solo por un incumplimiento | Solo propone (RD-19); decide el coordinador (HU-55) |
| Usar `ReporteAcademico` como raíz | Raíz = `SeguimientoAcademico` (RD-17 y versiones) |
| Concluir una beca `Suspendida` | Prohibido; el coordinador resuelve primero (HU-58 FA-3) |
| Concluir una beca con renovación pendiente | Prohibido por RN-24 e INV-BEC-10; esperar la resolución de la renovación |
| `DateTime.Now` para la ventana de renovación o la fecha límite | `IReloj` / hora del servidor |
| Aprobar una renovación sin comprobar la reserva | `PoliticaDeRenovacion` + INV-BEC-08 |
| Referencia de objeto entre agregados (`Beca.Seguimiento`) | Solo por `BecaId` |
| Entidades de dominio decoradas con atributos de EF | Configuración con Fluent API en `Infrastructure` |

## Despliegue objetivo y conmutación

La solución objetivo `Ascenso.GestionDeBecas.sln` vive en `src/GestionDeBecas`, en el puerto `5005`. El dominio contiene Ofertas, Compromisos, Becarios, Becas y Seguimiento Académico. La aplicación añade las consultas y proyecciones de Historial. Infraestructura incluye EF Core, PostgreSQL, adaptadores HTTP autenticados, receptor con deduplicación, outbox, Hangfire y bitácora local.

El plan propone `ascenso_becas`, esquema `becas` y prefijo `/api/becas`. Las alternativas de compatibilidad, incluidos los nombres y rutas anteriores, se resuelven en D13.

Construir el servicio en paralelo, validar la nueva frontera presupuestaria y conmutar los consumidores una vez verificados ambos lados. En cada etapa, mantener un único escritor y productor efectivo por flujo. Validar el recorrido Postulación → Evaluación → Oferta → Aceptación → Compromiso → Desembolso y el acceso mediante enlaces existentes antes del retiro de los componentes de Programas.
