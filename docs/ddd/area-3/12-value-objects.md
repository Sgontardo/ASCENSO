# 12 · Value Objects

*Sin identidad · inmutables · se validan al nacer (fábrica que devuelve `Result<T>`) · se comparan por valor.* En C# son `record` o `sealed record`. Los marcados *(HU-26)* ya existen en `src/Programas/Ascenso.Programas.Domain/Programas/`.

## Dinero y presupuesto

| VO | Regla | Usado en |
|---|---|---|
| `Dinero` *(HU-26)* | `decimal` con máximo 2 decimales; nunca `float` ni `double`; moneda única de la Fundación (D-A3-11). `Crear` rechaza negativos; `CrearConSigno` los admite solo para ajustes. Operaciones: `Sumar`, `Restar`, `Multiplicar`, `EsMayorQue`. Shared Kernel con Áreas 4 y 5. | Aportes, ajustes, reservas, montos de oferta, costos |
| `SolicitudDeReserva` | Origen (`Oferta`, `Beca`, `Renovacion`), `OrigenId`, `PeriodoAcademicoId`, `Monto` > 0, `OcupaCupo`, `OperacionId`. | `ProgramaDeBeca.Reservar` (HU-33) |
| `ResultadoDeReserva` | `Aceptada(reservaId)` o `Rechazada(motivo, montoPedido, disponible)`; motivos: `PresupuestoInsuficiente`, `SinCupoDisponible`, `ProgramaNoVigente`. | HU-33, HU-34 FA-2, contrato con Área 5 |
| `MontoDeOferta` | Monto por periodo + costo de referencia aplicado + cobertura usada. | `OfertaDeBeca.Emitir` |
| `CostoDeReferenciaAplicado` | `UniversidadId`, `CarreraId`, `PeriodoAcademicoId`, `Monto`. Copia inmutable en la oferta. | CA-31.2 |

## Programa

| VO | Regla | Usado en |
|---|---|---|
| `NombrePrograma` *(HU-26)* | 3 a 120 caracteres, recortado; se compara normalizado (sin mayúsculas ni espacios sobrantes). | HU-26 |
| `Cobertura` *(HU-26)* | Jerarquía Strategy: `CoberturaTotal` (monto = costo), `CoberturaParcial(1..99)` (monto = costo × %), `CoberturaMontoFijo(> 0)` (monto fijo). `EsCompleta` es verdadero solo para `CoberturaTotal` (regla B de no doble beneficio). | HU-26, HU-34 (`CalcularMonto`), RN-01 |
| `Cupo` *(HU-26)* | Entero > 0. | HU-26, HU-33 |
| `DuracionEnPeriodos` *(HU-26)* | Entero > 0. | HU-26, HU-34 |
| `Observaciones` | Se recorta; no vacío; máximo 2.000 caracteres (`Revision.ObservacionesRequeridas`, `Revision.ObservacionesDemasiadoLargas`). | HU-28 FA-1, CA-28.3 |
| `DecisionDeRevision` | `Tipo` (`Aprobado`, `Devuelto`), `DecisorId`, `Fecha`, `VersionRevisada`, `Texto?` (observaciones o comentario). Elemento del historial de revisiones. | HU-28 spec §7 |
| `Justificacion` | Texto recortado de 5 a 1.000 caracteres (`Ajuste.JustificacionInvalida`). Igual que el VO del Área 2. | Ajustes (HU-29 FA-4), corrección de costos (HU-31 FA-1) |
| `MontoDeAjuste` *(HU-29)* | `decimal` distinto de cero, positivo o negativo, con 2 decimales como máximo (`Ajuste.MontoInvalido`). Separado de `Dinero` porque `Dinero` no admite negativos. | `AjusteDeAporte` |

## Configuración

| VO | Regla | Usado en |
|---|---|---|
| `UniversidadElegible` | `UniversidadId` + `CarreraIds` sin repetir. Al guardar puede no tener carreras; el envío exige al menos una (`TieneUniversidadesConCarreras`). | HU-27, CA-27.1 |
| `CondicionDePermanencia` | Nombre; `TipoDeDato` (`Numero`, `SiNo`, `Archivo`, `Texto`); nombre de 3 a 100 caracteres; mínimo o máximo solo si es número y mínimo ≤ máximo; si es obligatoria; `Consecuencia?` (`LlamadoDeAtencion`, `Suspension`, `Revocacion`). Al guardar, la consecuencia y el límite pueden faltar; el envío exige consecuencia en toda condición y límite en las numéricas. `EsPromedioMinimo` marca la condición base: numérica, con mínimo entre 0 y 20, exactamente una al enviar. Es el mismo VO que consume el Área 5 (lenguaje publicado). | HU-27, CA-27.4, Área 5 |
| `ReglasDeRenovacion` | Promedio mínimo opcional en (0, 20], ventana de solicitud en días opcional y ≥ 0, `ExcepcionAConclusionAutomatica` (bool). `EstaCompleta` (promedio y ventana > 0) lo exige el envío. | HU-27 paso 5, RF-26 |
| `PlazosDelPrograma` | Días para responder la oferta, días para entregar el compromiso (solo si se exige), duración máxima de pausa (RF-27), días para el reporte académico, días de antelación de recordatorios (RF-30). Opcionales y ≥ 0 al guardar; el envío exige cada plazo aplicable > 0. `SinCompromiso()` descarta los días del compromiso (CA-27.5). | HU-27 paso 6, CA-27.5 |
| `BorradorDeConfiguracion` | Universidades, condiciones, renovación, plazos y texto del compromiso ya convertidos a VO, sin verificar completitud. Entrada de `ConfiguracionDelPrograma.Crear`. | HU-27 FA-1 |
| `ResultadoDeCompletitud` | Lista de `Faltante(Codigo, Elemento)` (universidad sin carreras, condición sin consecuencia, plazo en cero…). Vacía = completa. | HU-27 paso 8, FA-2 a FA-4 |

## Donantes y universidades

| VO | Regla | Usado en |
|---|---|---|
| `IdentificacionFiscal` *(HU-29)* | Strategy por tipo de donante: empresa → RIF `[JGC]` + 9 dígitos; persona y egresado → cédula `[VE]` + 6 a 8 dígitos o RIF personal `[VEP]` + 9 dígitos. `Valor` con guiones (`J-12345678-9`), `Normalizada` sin guiones y en mayúsculas (`J123456789`, columna con índice único), `Enmascarada` para listados (`J-*****678-9`). Dos identificaciones son iguales si su forma normalizada lo es. | HU-29, CA-29.1 |
| `NombreODenominacion` *(HU-29)* | 2 a 150 caracteres, recortado. | HU-29 |
| `ContactoDelDonante` *(HU-29)* | Persona de contacto (2 a 150), correo válido en minúsculas (máximo 254), teléfono de 7 a 15 dígitos. Se reemplaza entero (FA-6). | HU-29 FA-6 |
| `IdentificacionLegal` | RIF de la universidad (misma validación que `Rif`). | HU-30, CA-30.2 |
| `VigenciaDelConvenio` | Inicio y fin, fin > inicio; `EstaVigenteEn(fecha)`. | HU-30, CA-30.1, CA-30.4 |
| `ContactoDesignado` | Nombre, cargo, correo y teléfono del Enlace de universidad aliada. | HU-30 |
| `DatosBancariosDeLaUniversidad` | Banco, tipo de cuenta, número de cuenta (20 dígitos), titular. Se persiste cifrado; en las respuestas se muestran los últimos 4 dígitos. | HU-30, HU-42 (Área 4) |
| `IntegracionAcademica` | URL de la API, formato y escala de notas. **Sin credenciales** (van en variables de entorno). | HU-30, Área 5 (ACL de universidades) |

## Otorgamiento y compromiso

| VO | Regla | Usado en |
|---|---|---|
| `CartaDeOtorgamiento` | `ReferenciaDeArchivo` + fecha de generación + hash del contenido. | HU-34, CA-34.2 |
| `ReferenciaDeArchivo` | Ruta en Firebase, tipo MIME, tamaño en bytes. Shared Kernel con Áreas 1, 4 y 5. | Cartas, convenios, compromisos |
| `VerificacionDeDobleBeneficio` | Resultado de las reglas A (RF-01) y B (RN-01): `Permite`, `ImpidePorReglaA(beca)`, `ImpidePorReglaB(beca)`. | HU-34 paso 2, HU-35 paso 5 |
| `MotivoDeRechazo` | Texto no vacío. | HU-38 FA-1 |
| `ComprobanteOtp` | Código verificado por Keycloak, con fecha y propósito. Definido en `area-4/08`. | Datos bancarios de la universidad |

## Identificadores

Ids tipados (`ProgramaId`, `DonanteId`, `UniversidadId`, `CarreraId`, `OfertaId`, `CompromisoId`, `BecarioId`, `ReservaId`, `OperacionId`) como `readonly record struct` sobre `Guid`, igual que en el Área 2. La HU-26 hoy usa `Guid` sin tipar; se tipan al migrar al microservicio (deuda técnica en [19](19-decisiones-y-supuestos.md)).
