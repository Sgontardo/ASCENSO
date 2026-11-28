# Proposal: HU-37 Cargar el compromiso firmado

- **Área:** 3 – Programas, Fondos y Otorgamiento de Becas · **RF:** RF-17 · **Prioridad:** Debe tener
- **Actor principal:** Becario/a · **Secundario:** Coordinador de programa (notificado por el Área 6)
- **Reglas:** RN-17, RN-13, RD-01, RN-03
- **Depende de:** HU-35 (compromiso Pendiente al aceptar)
- **Habilita:** HU-38 (revisar), Área 4 (desembolsos solo con compromiso aprobado)
- **Microservicio:** `src/Programas/Ascenso.Programas.*`

## Why

Si el programa exige compromiso, los desembolsos quedan bloqueados hasta que el becario lo entregue firmado y el Coordinador lo apruebe (RN-17). Esta HU cubre la entrega: descargar el documento, cargarlo firmado y avisar si vence sin entregarse.

## What Changes

- **Descargar el compromiso** (paso 2): PDF con las obligaciones configuradas en el programa (HU-27), los datos del becario y los de su beca (programa, monto por periodo, duración, fecha límite de entrega).
- **Cargar el compromiso firmado** (pasos 3–5, CA-37.1, CA-37.2): solo el becario dueño, con el compromiso Pendiente o Rechazado y la beca Otorgada. Se valida formato y tamaño (RD-01: PDF, JPG o PNG, hasta 10 MB, con la firma del archivo), se guarda en Firebase asociado a la beca, se agrega una **versión nueva** (las anteriores se conservan), el compromiso pasa a **En revisión** y se registra `CompromisoCargado` (el Área 6 avisa al Coordinador).
- **Sin carga** (FA-1, FA-4): archivo inválido (`Compromiso.ArchivoInvalido`, indica formatos y tamaño) o compromiso ya En revisión (`Compromiso.EnRevision`).
- **Vencimiento** (FA-3, CA-37.4): proceso diario que registra `CompromisoNoEntregadoATiempo` una sola vez por compromiso Pendiente o Rechazado con la fecha límite vencida; la beca sigue Otorgada y el becario todavía puede cargar.
- **Desembolsos bloqueados** (CA-37.3): consulta `habilita-desembolsos` por beca para el Área 4: verdadera solo si no hay compromiso (programa sin compromiso) o si está Aprobado.
- **Programa sin compromiso** (CA-37.5): no existe compromiso para la beca; las acciones de carga responden 404.

## Capabilities

### Modified Capabilities
- `programas-y-fondos`: entrega del compromiso del becario.

## Impact

- Dominio: `CompromisoDelBecario.Cargar` y `AlertarVencimiento`, entidad `VersionDelCompromiso`, VO `ArchivoFirmado`, eventos `CompromisoCargado` y `CompromisoNoEntregadoATiempo`.
- Aplicación: `CargarCompromisoCommand`, `MiCompromisoQuery`, `DocumentoDelCompromisoQuery`, `HabilitaDesembolsosQuery`, servicio `AlertaDeCompromisosVencidos`; puertos `IConsultaEstadoBeca`, `IGeneradorDeDocumentoDelCompromiso`; tipo de usuario `Becario`.
- Infraestructura: tablas `versiones_del_compromiso` y `estados_de_beca` (alimentada por los eventos de beca del Área 5), PDF del compromiso, trabajo diario 00:10, migración `Hu37CargaDelCompromiso`.
- API: `GET /api/programas/becas/{becaId}/compromiso`, `GET .../compromiso/documento`, `POST .../compromiso/versiones`, `GET .../compromiso/habilita-desembolsos`.
