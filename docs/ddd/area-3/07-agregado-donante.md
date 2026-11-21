# 07 · Agregado Donante (soporte)

**HU:** HU-29 · **RF:** RF-13

```csharp
public sealed class Donante : AggregateRoot
{
    public DonanteId Id { get; }
    public NombreODenominacion Nombre { get; private set; }
    public TipoDeDonante Tipo { get; }                        // Empresa, Egresado, Persona
    public IdentificacionFiscal Identificacion { get; }       // no cambia después del registro (HU-29 FA-6)
    public ContactoDelDonante Contacto { get; private set; }  // persona, correo, teléfono
    public EstadoDonante Estado { get; private set; }         // Activo, Inactivo

    public static Result<Donante> Registrar(NombreODenominacion nombre, TipoDeDonante tipo,
        IdentificacionFiscal identificacion, ContactoDelDonante contacto, DateTimeOffset ahora); // → DonanteRegistrado
    public Result ActualizarContacto(ContactoDelDonante nuevo, DateTimeOffset ahora);         // → DonanteActualizado (anterior y nuevo)
    public Result Desactivar(DateTimeOffset ahora);                                            // → DonanteDesactivado
    public bool PuedeAportar => Estado == EstadoDonante.Activo;
}
```

## Comportamiento

| Método | Regla | Evento | HU |
|---|---|---|---|
| `Registrar` | Nace Activo. La identificación se valida con la estrategia de su tipo: RIF (`J-12345678-9`, `G-…`) para empresa; cédula (`V-`/`E-` y dígitos) para persona y egresado. | `DonanteRegistrado` | HU-29 pasos 1–5 |
| `ActualizarContacto` | Solo cambia el contacto; nombre e identificación no se editan. Sin cambios reales, no hay evento. | `DonanteActualizado` | HU-29 FA-6 |
| `Desactivar` | Activo → Inactivo. Desactivar a un Inactivo no tiene efecto. Sus aportes se conservan. | `DonanteDesactivado` | HU-29 FA-5 |

## Invariantes

| ID | Invariante | Fuente | Error |
|---|---|---|---|
| INV-DON-01 | La identificación fiscal tiene el formato de su tipo. | HU-29 paso 4 | `Donante.IdentificacionInvalida` |
| INV-DON-02 | La identificación es única entre donantes (índice único + consulta previa con `IDonanteRepository.ExisteIdentificacion`). | CA-29.1 | `Donante.IdentificacionDuplicada` (la API ofrece abrir el existente, FA-1) |
| INV-DON-03 | Un donante Inactivo no recibe aportes nuevos ni aparece al registrar un programa. | HU-26 FA-3, HU-29 FA-5 | `Programa.DonanteInactivo` (lo verifica la aplicación con `IDonanteReader` antes de `ProgramaDeBeca.RegistrarAporte`) |
| INV-DON-04 | La identificación no cambia después del registro. | HU-29 FA-6 | — (sin setter) |

## Lo que no vive aquí

- **Los aportes.** Cambian el presupuesto del programa y deben respetar "disponible ≥ 0" junto con las reservas, así que son hijos de `ProgramaDeBeca` ([06](06-agregado-programa-de-beca.md)). La consulta "aportes de un donante a todos sus programas, por periodo" (CA-29.3) es un modelo de lectura (`AportesPorDonanteQuery`).
- **El acceso.** Solo Administrador financiero o Dirección con 2FA registran donantes y aportes; un Coordinador recibe acceso denegado (CA-29.6). Lo resuelve `AutorizacionBehavior`.
