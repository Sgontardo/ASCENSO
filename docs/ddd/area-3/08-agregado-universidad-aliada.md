# 08 · Agregado UniversidadAliada (soporte)

**HU:** HU-30, HU-31 · **RF:** RF-14

## Estado

`UniversidadId`, `Nombre`, `IdentificacionLegal` (RIF, único), `ContactoDesignado` (Enlace de universidad aliada), `DatosBancariosDeLaUniversidad`, `IntegracionAcademica?` (URL de la API, formato y escala de notas; las credenciales van en variables de entorno, nunca aquí), `Convenios[]`, `Carreras[]`, `Costos[]`, `Version`.

| Entidad hija | Atributos | Estados |
|---|---|---|
| `Convenio` | `ConvenioId`, `Resumen`, `Documento` (`ReferenciaDeArchivo` en Firebase), `VigenciaDelConvenio` (inicio, fin), `RegistradoEn` | `Vigente`, `Vencido` |
| `CarreraDelConvenio` | `CarreraId`, `Nombre`, `AgregadaEn`, `RetiradaEn?` | activa / retirada |
| `CostoDeMatriculaDeReferencia` | `CarreraId`, `PeriodoAcademicoId`, `Monto` (> 0), `RegistradoEn`, `Correcciones[]` (monto anterior, nuevo, justificación) | — |

## Transiciones del convenio

```mermaid
stateDiagram-v2
    [*] --> Vigente : Registrar / Renovar (fecha actual dentro de la vigencia)
    Vigente --> Vencido : VencerSiCorresponde (proceso diario, fecha fin pasada)
    Vencido --> [*]
    note right of Vencido : Renovar crea un convenio nuevo; el vencido queda en el historial (FA-3)
```

## Comportamiento

| Método | Regla | Evento | HU |
|---|---|---|---|
| `Registrar` (fábrica) | Fin posterior al inicio; al menos una carrera; costo > 0 por carrera para el periodo indicado; documento ya guardado en Firebase. El convenio nace Vigente si hoy está dentro de la vigencia. | `UniversidadAliadaRegistrada` | HU-30 pasos 1–6 |
| `RenovarConvenio` | Nuevas fechas y documento; el anterior se conserva. La universidad vuelve a estar disponible. | `ConvenioRenovado` | HU-30 FA-3 |
| `VencerSiCorresponde(hoy)` | Si el convenio Vigente tiene fin < hoy, pasa a Vencido. Idempotente. No toca becas vigentes (FA-5). | `ConvenioVencido` | HU-30 paso 8, CA-30.4 |
| `AgregarCarrera` | Exige su costo de referencia para un periodo. | `CarreraDelConvenioAgregada` | HU-30 FA-4 |
| `RetirarCarrera` | Impide nuevas postulaciones a esa carrera; no afecta becas vigentes. | `CarreraDelConvenioRetirada` | HU-30 FA-4 |
| `RegistrarCostos` | Por cada carrera: costo > 0 y que no exista ya un costo de esa carrera para ese periodo. Todo o nada. | `CostoDeMatriculaRegistrado` | HU-31 |
| `CorregirCosto` | Solo si el costo **no se usó** en ninguna oferta, renovación ni desembolso; exige justificación. | `CostoDeMatriculaCorregido` | HU-31 FA-1 |
| `ObtenerCosto(carrera, periodo)` | Devuelve el costo del periodo o `null` (HU-31 FA-3: la operación que lo necesita se bloquea y se alerta a la Dirección). | — | HU-31 FA-3, HU-34 FA-3 |
| `CambiarDatosBancarios` | Exige `ComprobanteOtp` válido (nota de HU-30, igual que HU-41). | `DatosBancariosDeLaUniversidadCambiados` | HU-30 (nota) |
| `TieneConvenioVigente` / `EsCarreraElegible(carreraId)` | Consultas que usa la configuración del programa y el perfil del postulante. | — | CA-27.2, CA-27.3 |

## Invariantes

| ID | Invariante | Fuente | Error |
|---|---|---|---|
| INV-UNI-01 | La identificación legal es única (índice único + consulta previa). | CA-30.2 | `Universidad.IdentificacionDuplicada` |
| INV-UNI-02 | El fin del convenio es posterior al inicio. | HU-30 FA-2 | `Convenio.FechasInvalidas` |
| INV-UNI-03 | El convenio tiene al menos una carrera. | CA-30.3 | `Convenio.SinCarreras` |
| INV-UNI-04 | Costo de matrícula > 0. | HU-31 FA-2 | `Costo.MontoInvalido` |
| INV-UNI-05 | Un solo costo por carrera y periodo. | HU-31 paso 4 | `Costo.YaRegistrado` |
| INV-UNI-06 | Un costo usado en un cálculo no se corrige. | RD-10, CA-31.4 | `Costo.YaUsadoEnCalculos` |
| INV-UNI-07 | Un solo convenio Vigente a la vez; vencido no vuelve a Vigente. | HU-30 FA-3 | `Convenio.TransicionInvalida` |
| INV-UNI-08 | Los datos bancarios solo cambian con OTP. | HU-30 (nota), restricción de OTP del PRD (RN-11) | `Universidad.OtpRequerido` |

## Cómo se sabe si un costo "ya se usó"

El agregado no conoce las ofertas ni las renovaciones. `CorregirCosto` recibe el dato desde la aplicación, que lo obtiene del puerto `IUsoDeCostosDeMatricula.SeUso(universidad, carrera, periodo)` (ofertas de este contexto + renovaciones del Área 5 + desembolsos del Área 4) **en la misma transacción**. Además, cada oferta guarda una copia del costo con el que se calculó (`CostoDeReferenciaAplicado`), de modo que un costo nuevo nunca altera montos ya calculados (CA-31.2) aunque la verificación llegara tarde.

## Vencimiento programado

`VencerConveniosCumplidos` (Hangfire, diario a las 00:05 hora de Caracas) carga las universidades con convenio Vigente y fin < hoy, llama a `VencerSiCorresponde` una por una (un agregado por transacción) y deja en el outbox la notificación a la Dirección y a los Coordinadores de los programas que la tienen como elegible (consulta `ProgramasQueUsanUniversidad`). Si se interrumpe, al reanudar procesa solo las que siguen Vigentes.
