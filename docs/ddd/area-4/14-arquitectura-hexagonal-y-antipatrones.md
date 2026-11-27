# 14 · Arquitectura hexagonal y antipatrones

## Estructura (.NET)

```text
src/
├── Ascenso.Domain/             ← CERO dependencias externas
│   ├── Disbursement/
│   │   ├── Calendario/         (CalendarioDeDesembolsos, Desembolso, EstadoDesembolso)
│   │   ├── DatosDePago/        (DatosDePagoDelBecario, DatosBancarios)
│   │   └── Servicios/          (PlanificadorDeCalendario)
│   ├── Shared/                 (Dinero, PeriodoAcademico, ContextoDeDecision, ComprobanteOtp)
│   └── Puertos/                (interfaces de [09](09-servicios-fabricas-y-repositorios.md))
├── Ascenso.Application/        ← casos de uso por HU, DTOs, consultas
├── Ascenso.Infrastructure/     ← EF Core + PostgreSQL, outbox, adaptadores (OTP, SMTP, consulta de estado de la beca, lectura del presupuesto)
└── Ascenso.Web/                ← controladores API; sin reglas
tests/
├── Ascenso.Domain.Tests/       ← una prueba por invariante/CA, sin infraestructura
└── Ascenso.Architecture.Tests/
```

## Regla de dependencia

`Web → Application → Domain ← Infrastructure`. El dominio no conoce a nadie.

## Test de arquitectura

```csharp
[Fact]
public void El_dominio_no_depende_de_infraestructura()
{
    var resultado = Types.InAssembly(typeof(CalendarioDeDesembolsos).Assembly)
        .ShouldNot().HaveDependencyOnAny(
            "Microsoft.EntityFrameworkCore", "Microsoft.AspNetCore", "Npgsql", "System.Net.Mail")
        .GetResult();

    Assert.True(resultado.IsSuccessful);
}
```

## Antipatrones a evitar

| Antipatrón | Qué hacer |
|---|---|
| Modelo anémico: `desembolso.Estado = Pagado` desde un servicio | Setters privados; solo se cambia por `ConfirmarPago` y demás métodos |
| Validar OTP, tope o estado de la beca en el controlador | La regla vive en el agregado; el controlador traduce HTTP |
| Referencia de objeto entre agregados (`Desembolso.Beca`) | Solo por `BecaId` |
| Copiar los datos bancarios dentro del desembolso al programarlo | Guardar el `Destinatario` y resolver los datos vigentes al confirmar (CA-41.6) |
| Mover o liberar presupuesto del programa desde este servicio | Nunca: publicar `DesembolsoPagado` / `DesembolsoDevuelto` / `DesembolsoCancelado`; el Área 3 lo hace |
| Reaccionar a un evento de otra área dentro de la transacción del emisor | Consumirlo de forma asíncrona e idempotente |
| `double` o `float` para dinero | `Dinero` con `decimal` |
| `DateTime.Now` en el dominio | `IReloj` / el instante viaja en `ContextoDeDecision` |
| Eventos con entidades o con el número de cuenta completo | Ids y datos mínimos; solo los últimos 4 dígitos |
| Un agregado gigante "Beca financiera" | Mantener `CalendarioDeDesembolsos` y `DatosDePagoDelBecario` separados |
| Entidades de dominio decoradas con atributos de EF | Configuración con Fluent API en `Infrastructure` |