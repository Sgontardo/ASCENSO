# 07 · Agregado Donante (soporte)

**HU:** HU-29 · **RF:** RF-13

```csharp
public sealed class Donante : AggregateRoot
{
    public Guid Id { get; }                                  // Id tipado pendiente (deuda #6, 19)
    public NombreODenominacion Nombre { get; private set; }
    public TipoDeDonante Tipo { get; }                        // Empresa, Egresado, Persona (no cambia)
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
| `Registrar` | Nace Activo. La identificación se valida con la estrategia de su tipo: empresa → RIF `[JGC]` + 9 dígitos (`J-12345678-9`); persona y egresado → cédula `[VE]` + 6 a 8 dígitos (`V-12345678`) o RIF personal `[VEP]` + 9 dígitos. Se acepta con o sin guiones y en minúsculas; se compara normalizada (`J123456789`). | `DonanteRegistrado` | HU-29 pasos 1–5 |
| `ActualizarContacto` | Solo cambia el contacto; nombre e identificación no se editan. Sin cambios reales, no hay evento. | `DonanteActualizado` | HU-29 FA-6 |
| `Desactivar` | Activo → Inactivo. Desactivar a un Inactivo no tiene efecto. Sus aportes se conservan. | `DonanteDesactivado` | HU-29 FA-5 |

## Invariantes

| ID | Invariante | Fuente | Error |
|---|---|---|---|
| INV-DON-01 | La identificación fiscal tiene el formato de su tipo. | HU-29 paso 4 | `Donante.IdentificacionInvalida` |
| INV-DON-02 | La identificación es única entre donantes: consulta previa con `IDonanteRepository.ObtenerPorIdentificacionAsync` y, para altas simultáneas, índice único `IX_Donantes_IdentificacionNormalizada` (`UnitOfWork` traduce la violación en `IdentificacionDuplicadaException`). | CA-29.1 | `Donante.IdentificacionDuplicada` con `donanteExistenteId` en `Detalles`; la API responde 409 y ofrece abrir el existente (FA-1) |
| INV-DON-03 | Un donante Inactivo no recibe aportes nuevos ni sirve para registrar un programa; un id que no es de un donante registrado tampoco. | HU-26 FA-3, HU-29 FA-5 | Aporte: `Donante.Inactivo` / `Programa.DonanteNoRegistrado` (`RegistrarAporteHandler`, antes de `ProgramaDeBeca.RegistrarAporte`). Registro de programa: `Programa.DonanteInactivo` / `Programa.DonanteNoRegistrado` (`IDonanteReader`, que implementa `DonanteRepository`) |
| INV-DON-04 | La identificación no cambia después del registro. | HU-29 FA-6 | — (sin setter) |

## Lo que no vive aquí

- **Los aportes.** Cambian el presupuesto del programa y deben respetar "disponible ≥ 0" junto con las reservas, así que son hijos de `ProgramaDeBeca` ([06](06-agregado-programa-de-beca.md)). La consulta de aportes por donante, por programa o por periodo, con sus ajustes y su neto (CA-29.3), es un modelo de lectura: `ObtenerAportesQuery` sobre el puerto `IAportesReader`.
- **Los datos personales en la bitácora.** Los eventos llevan el contacto anterior y el nuevo, pero la bitácora solo guarda el id, el tipo y los nombres de los campos que cambiaron; nunca identificación, correo ni teléfono. La búsqueda devuelve la identificación enmascarada (`J-*****678-9`).
- **El acceso.** Solo Administrador financiero o Dirección con 2FA registran donantes y aportes; un Coordinador recibe acceso denegado (CA-29.6). Lo resuelve `AutorizacionBehavior`.
