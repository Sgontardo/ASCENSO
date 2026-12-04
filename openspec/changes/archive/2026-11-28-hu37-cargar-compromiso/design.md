# Design: HU-37 Cargar el compromiso firmado

Modelo: `docs/ddd/area-3/10-agregado-compromiso-del-becario.md` (INV-COM-01, 04, 05, 07).

## Decisiones

### 1. `CompromisoDelBecario.Cargar(becarioId, ArchivoFirmado, ahora)`
- Dueño (`Compromiso.NoEsDelBecario`) → estado: Pendiente o Rechazado cargan; En revisión no (`Compromiso.EnRevision`, FA-4); Aprobado no (`Compromiso.YaAprobado`).
- Agrega `VersionDelCompromiso(Numero, Archivo, CargadaEn)` (INV-COM-04: nunca se borra ni se reemplaza), estado **En revisión**, `Version` sube, evento `CompromisoCargado`.
- `PuedeCargar(becarioId)` valida lo mismo **antes** de subir el archivo, para no guardar archivos que no se usarán.
- Pasada la fecha límite **todavía se puede cargar** mientras el Coordinador no dé de baja la beca (FA-3, doc 10).

### 2. `ArchivoFirmado` (RD-01)
- PDF, JPG o PNG, hasta 10 MB. La aplicación además verifica la firma del contenido (`%PDF`, `\x89PNG`, `FF D8 FF`): un archivo que dice ser PDF pero no lo es se rechaza (`Compromiso.ArchivoInvalido`).
- Se guarda en `compromisos/{becaId}/v{numero}-{guid}.{ext}` (Firebase; simulado en Development). Si la transacción falla, la compensación lo borra.

### 3. Beca Otorgada (`IConsultaEstadoBeca`)
- La beca es del Área 5 (D-A3-03). Se mantiene una réplica mínima `estados_de_beca` con los eventos `BecaOtorgada`, `BecaActivada`, `BecaSuspendida`, `BecaReactivada`, `BecaRevocada` y `BecaConcluida` (contenido con `becaId`). Sin registro, la beca se considera Otorgada (recién creada a partir de `OfertaAceptada`). Si no está Otorgada: `Compromiso.BecaNoOtorgada`.

### 4. Vencimiento (FA-3, CA-37.4)
- `AlertarVencimiento(ahora)`: si está Pendiente o Rechazado, la fecha límite pasó y la alerta no se emitió, marca la alerta y registra `CompromisoNoEntregadoATiempo` (INV-COM-07: una sola vez). Proceso `AlertaDeCompromisosVencidos` diario a las 00:10 (Caracas), una transacción por compromiso, actor Sistema.

### 5. Desembolsos (RN-17, CA-37.3)
- `HabilitaDesembolsosQuery(becaId)`: sin compromiso → verdadero (programa sin compromiso); con compromiso → verdadero solo si está Aprobado. La consumen el Área 4 (cuenta de servicio) y Finanzas/Dirección.

### 6. Becario dueño y autorización
- Tipo de usuario `Becario` (rol que el Área 7 asigna con `BecarioHabilitado`), sin 2FA (la HU no lo exige). El becario se identifica por el `sub` del token (`Becario.UsuarioId`).
- Una beca sin compromiso o de otro becario responde 404 en la consulta del becario (no revela la existencia).

### 7. Documento del compromiso (paso 2)
- `IGeneradorDeDocumentoDelCompromiso` con el mismo escritor PDF de la carta (extraído a `EscritorPdf`): texto de obligaciones, identificación del becario, programa, monto por periodo, duración y fecha límite de entrega. Se genera al vuelo (no se guarda).

### 8. API
| Ruta | Respuestas |
|---|---|
| `GET /api/programas/becas/{becaId}/compromiso` | 200 (estado, fecha límite, motivo del último rechazo, versiones) · 404 |
| `GET .../compromiso/documento` | 200 `application/pdf` · 404 |
| `POST .../compromiso/versiones` (multipart `archivo`) | 201 · 400 archivo inválido · 404 · 409 en revisión o aprobado · 422 beca no Otorgada |
| `GET .../compromiso/habilita-desembolsos` | 200 `{ habilitaDesembolsos }` (servicio, Finanzas o Dirección) |
