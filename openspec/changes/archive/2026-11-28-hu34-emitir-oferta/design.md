# Design: HU-34 Emitir la oferta y la carta de otorgamiento

Modelo: `docs/ddd/area-3/09-agregado-oferta-de-beca.md`, `13` (servicios) y `15` (caso de uso).

## Decisiones

### 1. Agregado `OfertaDeBeca` (nace Emitida)
- Estado: `Id`, `ProgramaId`, `CicloId`, `PostulacionId`, `PostulanteId`, `UniversidadId`, `CarreraId`, `PeriodoAcademicoId`, `Origen` (`Ranking`, `ListaDeEspera`), `TipoDeCobertura`, `CostoDeReferenciaAplicado?`, `MontoPorPeriodo`, `DuracionEnPeriodos`, `Condiciones` (copia en texto), `ExigeCompromiso`, `FechaLimiteDeRespuesta`, `Carta` (`ReferenciaDeArchivo`, PDF en Firebase), `ReservaId`, `Estado`, `EmitidaEn`, `Version`.
- `Emitir` exige monto > 0, duración > 0, días para responder > 0, carta y reserva (INV-OFE-01). La fecha límite es el final del día (23:59:59, Caracas) de hoy + días (INV-OFE-09).
- INV-OFE-02 (una oferta Emitida o Aceptada por postulación): índice único parcial en `ofertas_de_beca(postulacion_id)` + consulta previa (`Oferta.YaExisteParaLaPostulacion`, 409).

### 2. Servicios de dominio
- `ServicioDeNoDobleBeneficio.Verificar(becas vigentes, destino completo, permite acumulación, periodo)`: **regla B** (RN-01) bloquea si hay una beca vigente de cobertura completa y el destino también lo es, aunque haya acumulación; **regla A** (RF-01) bloquea si hay una beca vigente en el mismo periodo y el programa no permite acumulación.
- `CalculadoraDeMontoDeOferta.Calcular(cobertura, costo?)`: total → costo; parcial → costo × %; monto fijo → el monto. Sin costo y cobertura que lo necesita → `Costo.FaltanteParaElPeriodo` (FA-3).

### 3. Caso de uso `EmitirOfertaCommand(ProgramaId, PostulacionId)` (una postulación, una transacción)
Orden: postulación seleccionada → programa con `FOR UPDATE` (HU-33) → alcance (Coordinador responsable) → oferta previa → no doble beneficio → monto → `Reservar` → carta PDF → Firebase → `OfertaDeBeca.Emitir`.
- **No es `IOperacionDelPrograma`**: el alcance se verifica en el handler después del bloqueo (misma razón que la HU-33, decisión 4).
- **Resultado del negocio** (`Result.Success` con `Emitida = false` y su motivo, la transacción se confirma para dejar la constancia): `DobleBeneficio` (publica `PostulacionRechazadaPorDobleBeneficio`), `CostoDeMatriculaFaltante` (publica `CostoDeMatriculaFaltante`), `PresupuestoInsuficiente` / `SinCupoDisponible` (con el disponible; la reserva deja `ReservaDePresupuestoRechazada`).
- **Errores** (`Result.Failure`, se revierte): `Oferta.PostulacionNoSeleccionada` (CA-34.3, CA-34.4), `Oferta.YaExisteParaLaPostulacion`, `Programa.NoEncontrado`, `Programa.AccesoDenegado`, `Programa.NoVigente`, `Oferta.ProgramaSinConfiguracion`, `Universidad.NoEncontrada`, `Oferta.CartaNoGuardada` (FA-4).
- **FA-4 / CA-34.7**: si generar o guardar la carta falla, se devuelve el error y el `TransaccionBehavior` revierte la reserva. Si la transacción falla después de guardar el archivo, la compensación lo borra (como la HU-30).
- La justificación de la bitácora es "Emisión de oferta (HU-34)".

### 4. Emisión múltiple (FA-6)
- La API recibe varias postulaciones y envía un `EmitirOfertaCommand` por cada una **en su propio alcance de inyección** (contexto de EF nuevo): un fallo no contamina a las demás. Devuelve `{ emitidas, noEmitidas: [{ postulacionId, motivo, disponible? }] }`.
- Además, al revertir una transacción se limpia el `ChangeTracker` (corrección general: nada de un comando revertido queda rastreado).

### 5. Bandeja `postulaciones_seleccionadas` (modelo de lectura)
- Manejadores de integración (`POST /internos/eventos`):
  - `RankingEmitido`: guarda cada elemento de `seleccionadas` (origen `Ranking`).
  - `PostulanteDeListaDeEsperaPropuesto`: guarda la postulación propuesta (origen `ListaDeEspera`).
  - Contenido esperado por postulación: `postulacionId`, `postulanteId`, `nombreDelPostulante`, `identificacion`, `universidadId`, `carreraId`, `periodoAcademicoId` (más `cicloId` y `programaId`). **Coordinación:** el Área 2 debe incluir estos datos (o el Área 1 los publica antes); queda en el PR.
- Al emitirse la oferta la fila se marca y sale de la bandeja.
- La marca de discrepancia (precondición) no llega todavía por eventos: el campo existe y bloquea si viene en `true`.

### 6. Becas vigentes para el no doble beneficio
- `IBecasVigentesReader.DelPostulanteAsync(postulanteId)`: hoy lee las ofertas Emitidas y Aceptadas del propio servicio (la postulación queda Otorgada al emitir; beca vigente = Otorgada, Activa, Suspendida o Renovada, RD-05). La HU-39 sumará las becas del Área 5 desde `historial_de_becas`.

### 7. Carta PDF
- `IGeneradorDeCartaDeOtorgamiento` con un generador PDF propio y mínimo (PDF 1.4, Helvetica, WinAnsi para los acentos), sin dependencias nuevas. Contiene nombre e identificación del postulante, programa, universidad y carrera, cobertura y monto por periodo, duración, condiciones de permanencia, compromiso si aplica y fecha límite (paso 6, CA-34.2).
- Se guarda con `IAlmacenDeDocumentos` en `cartas/{programaId}/{ofertaId}.pdf` (Firebase; simulado en Development).

### 8. API
| Ruta | Respuestas |
|---|---|
| `GET /api/programas/{id}/postulaciones-seleccionadas` | 200 bandeja · 403 Coordinador de otro programa |
| `POST /api/programas/{id}/ofertas` (`postulacionIds`) | 200 resumen (FA-6) · 400 sin postulaciones |

## Riesgos
- Mientras el Área 2 no envíe los datos de la postulación en sus eventos, la bandeja solo se llena por pruebas o por la integración manual.
