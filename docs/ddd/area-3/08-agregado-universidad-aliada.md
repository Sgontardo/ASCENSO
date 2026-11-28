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
| `VencerSiCorresponde(programas, ahora)` | Si el convenio Vigente tiene fin < hoy (Caracas), pasa a Vencido. Idempotente. No toca becas vigentes (FA-5). Los programas que usan la universidad los da la aplicación (`IProgramasQueUsanUniversidad`). | `ConvenioVencido` (con `ProgramaIds`) | HU-30 paso 8, CA-30.4 |
| `AgregarCarrera` | Exige su costo de referencia para un periodo. | `CarreraDelConvenioAgregada` | HU-30 FA-4 |
| `RetirarCarrera` | Impide nuevas postulaciones a esa carrera; no afecta becas vigentes. | `CarreraDelConvenioRetirada` | HU-30 FA-4 |
| `RegistrarCostos(periodo, costos, registradoPor, ahora)` *(HU-31, implementado)* | Exige convenio Vigente (`Universidad.SinConvenioVigente`). Por cada carrera: activa y de la universidad (RI-31.1), costo > 0 y sin costo previo para ese periodo ni repetida en la solicitud. Cada error señala la carrera (`carreraId`). Todo o nada; los periodos anteriores conservan su valor (CA-31.2). | `CostoDeMatriculaRegistrado` | HU-31 pasos 3–5, CA-31.1, FA-2 |
| `CorregirCosto(carrera, periodo, monto, justificacion, yaSeUso, registradoPor, ahora)` *(HU-31, implementado)* | Solo si el costo **no se usó** en ninguna oferta, renovación ni desembolso (el dato lo trae la aplicación desde `IUsoDeCostosDeMatricula`, tabla `usos_de_costos`); exige justificación y un monto distinto (RI-31.2). Deja una `CorreccionDeCosto` (monto anterior, nuevo, justificación, quién, cuándo). | `CostoDeMatriculaCorregido` | HU-31 FA-1, CA-31.4 |
| `ObtenerCosto(carrera, periodo)` | Devuelve el costo del periodo o `null` (HU-31 FA-3: la operación que lo necesita se bloquea y se alerta a la Dirección). | — | HU-31 FA-3, HU-34 FA-3 |
| `CambiarDatosBancarios` | Exige un `ComprobanteOtp` con el propósito `CambiarDatosBancariosDeLaUniversidad`. La aplicación lo obtiene en dos pasos (solicitar y confirmar) de `IServicioOtp`, ligado a la huella SHA-256 de la universidad y los datos nuevos, igual que la HU-41 del Área 4. | `DatosBancariosDeLaUniversidadCambiados` (solo banco y cuenta enmascarada) | HU-30 (nota) |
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

## Reglas implícitas (HU-30, implementadas)

No están escritas en la HU; se decidieron en el design de la HU-30 (`openspec/changes/archive/…hu30…/design.md`, decisión 1):

| Id | Regla | Error |
|---|---|---|
| RI-30.1 | No se registra ni se renueva un convenio cuya fecha de fin ya pasó. | `Convenio.YaVencido` |
| RI-31.1 | Solo las carreras activas reciben costos nuevos (una retirada no recibe postulaciones). | `Carrera.NoEncontrada` (con `carreraId`) |
| RI-31.2 | Una corrección debe cambiar el monto. | `Costo.SinCambios` |
| RI-31.3 | Los costos se pueden registrar para cualquier periodo existente, no solo el siguiente. | — (`Programa.PeriodoInexistente` si no existe) |
| RI-30.2 | Un convenio con inicio futuro nace `Vigente`, pero la universidad no está **disponible** hasta su inicio: disponible = convenio Vigente **y** la fecha dentro de su vigencia (`EstaDisponibleEn`). No se agrega un tercer estado que el documento oficial no tiene. | — |
| RI-30.3 | Renovar con un convenio Vigente lo pasa a `Vencido` en la misma operación (siempre uno solo Vigente). No se publica `ConvenioVencido` en ese caso: `ConvenioRenovado` lleva el `ConvenioAnteriorId`. | — |
| RI-30.4 | El nombre de la carrera es único entre las carreras activas, sin distinguir mayúsculas; una retirada puede volver a agregarse como carrera nueva, con su costo. | `Carrera.Repetida` |
| RI-30.5 | Un costo por carrera y periodo también en el registro inicial. | `Costo.YaRegistrado` |
| RI-30.6 | No se retira la última carrera activa. | `Convenio.SinCarreras` |

Las fechas de negocio son días de Caracas (UTC-4, `FechaDeCaracas`): un convenio con fin el 31-dic vence el 1-ene. Las lecturas filtran por `EstaDisponibleEn(hoy)`, así que CA-30.4 se cumple aunque el proceso diario todavía no haya corrido.

## Cómo se sabe si un costo "ya se usó"

El agregado no conoce las ofertas ni las renovaciones. `CorregirCosto` recibe el dato desde la aplicación, que lo obtiene del puerto `IUsoDeCostosDeMatricula.SeUso(universidad, carrera, periodo)` (ofertas de este contexto + renovaciones del Área 5 + desembolsos del Área 4) **en la misma transacción**. Además, cada oferta guarda una copia del costo con el que se calculó (`CostoDeReferenciaAplicado`), de modo que un costo nuevo nunca altera montos ya calculados (CA-31.2) aunque la verificación llegara tarde.

## Vencimiento programado

`VencimientoDeConvenios` (trabajo de Hangfire `programas-vencer-convenios`, diario a las 00:05 hora de Caracas) carga las universidades con convenio Vigente y fin < hoy, llama a `VencerSiCorresponde` una por una (un agregado por transacción, actor `Sistema`) y deja en el outbox `ConvenioVencido` con los programas que la tienen como elegible (`IProgramasQueUsanUniversidad`, que lee la configuración en JSON). Con ese dato el Área 6 notifica a la Dirección y a los Coordinadores. Si se interrumpe, al reanudar procesa solo las que siguen Vigentes.
