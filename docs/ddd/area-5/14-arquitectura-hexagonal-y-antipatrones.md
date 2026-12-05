# 14 · Arquitectura hexagonal y antipatrones

## Estructura (.NET)

La solución es la misma que en `area-4/14`; aquí solo cambia lo que contiene `Domain` y `Infrastructure`.

```text
src/Seguimiento/
├── Ascenso.Seguimiento.Domain/             ← CERO dependencias externas
│   ├── Academic/
│   │   ├── Becas/              (Beca, Suspension, Renovacion, SolicitudDePausa, EstadoBeca)
│   │   ├── Seguimiento/        (SeguimientoAcademico, ReporteAcademico, EvaluacionPermanencia, ConsecuenciaPropuesta)
│   │   └── Servicios/          (EvaluadorDePermanencia, PoliticaDeRenovacion, ResolutorDeReporteVigente)
│   ├── Shared/                 (Dinero, PeriodoAcademico, ContextoDeDecision, ComprobanteOtp)
│   └── Puertos/                (interfaces de [09](09-servicios-fabricas-y-repositorios.md))
├── Ascenso.Seguimiento.Application/        ← casos de uso por HU, procesos programados, consultas
├── Ascenso.Seguimiento.Infrastructure/     ← EF Core + PostgreSQL, outbox, adaptadores por universidad, Firebase, SMTP, OTP
└── Ascenso.Seguimiento.Api/                ← controladores API; sin reglas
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