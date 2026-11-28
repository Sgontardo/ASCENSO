# 11 · Becario (entidad raíz, soporte)

**HU:** HU-35 · **RF:** RF-16 ("al aceptar, pasa a ser becario/a del programa y periodo correspondiente") · **Directriz del profesor (12-nov):** la entidad `Becario` **sí existe** en el modelo de dominio para representar al postulante cuando obtiene una beca.

## Qué es y qué no es

| Es | No es |
|---|---|
| La identidad estable del beneficiario: la persona que aceptó al menos una oferta. | Una subclase de `Usuario`, `Persona` o `Postulante` (directriz del 22-oct: el rol es un atributo, no una herencia). |
| El Id al que apuntan la `Beca` (Área 5, `BecarioId`), los desembolsos y datos de pago (Área 4) y el `CompromisoDelBecario`. | Un contenedor de sus becas: las becas se referencian por `BecarioId` desde el Área 5, no al revés. |
| Uno por persona, aunque tenga becas en varios programas o periodos. | El dueño del estado de la beca ni del historial. |

```csharp
public sealed class Becario : AggregateRoot
{
    public BecarioId Id { get; }
    public UsuarioId UsuarioId { get; }          // cuenta en Keycloak (Área 7)
    public PostulanteId PostulanteId { get; }    // perfil del Área 1
    public Identificacion Identificacion { get; } // cédula; clave para el historial (HU-39) y no doble beneficio
    public DateTimeOffset HabilitadoEn { get; }

    public static Becario Habilitar(UsuarioId usuario, PostulanteId postulante,
        Identificacion identificacion, OfertaId ofertaOrigen, DateTimeOffset ahora); // → BecarioHabilitado
}
```

## Ciclo de vida

| Momento | Qué pasa | Evento |
|---|---|---|
| Primera oferta aceptada (HU-35 paso 8) *(HU-35, implementado)* | Se crea el `Becario` en la misma transacción que la aceptación. La aplicación pide al Área 7 (`IDirectorioDeUsuarios.AsignarRolBecario`) agregar el rol fijo Becario/a al usuario, por outbox. | `BecarioHabilitado` |
| Otra oferta aceptada, en el mismo u otro programa | Se reutiliza el `Becario` existente (búsqueda por `PostulanteId`). No se duplica. | — |
| Todas sus becas Concluidas o Revocadas | El `Becario` permanece: es historia. El acceso del rol lo decide el Área 7 según sus becas vigentes. | — |

## Invariantes

| ID | Invariante | Fuente | Error |
|---|---|---|---|
| INV-BCR-01 | Un solo `Becario` por `PostulanteId` (índice único; `Habilitar` es idempotente desde la aplicación). | HU-35, directriz 12-nov | — (se reutiliza) |
| INV-BCR-02 | Nace solo por una oferta Aceptada. | RD-11 (la beca se crea al aceptar) | — (la fábrica exige `ofertaOrigen`) |
| INV-BCR-03 | La identificación no cambia. | HU-39 (consulta por identificación) | — (sin setter) |
