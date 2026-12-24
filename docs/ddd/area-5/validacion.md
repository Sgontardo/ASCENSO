# Validación de entradas de Gestión de Becas

La aplicación registra los validadores por ensamblado y ejecuta ValidacionBehavior antes de abrir la transacción. El comportamiento combina los mensajes en un error Validacion.Datos. Las guardas que requieren otro código o una consulta previa siguen en los manejadores. Las comprobaciones inline se conservan para llamadas directas.

## Inventario de 39 solicitudes

| Grupo | Con FluentValidation | Sin validación previa adicional |
|---|---|---|
| Integración y consultas | ProcesarOfertaAceptada, ProcesarCompromisoAprobado, ObtenerDetalleDeBeca, ObtenerEstadoDeBecaParaPagos, ObtenerRenovacionesDelTitular | ConsultarUsoDePeriodoQuery conserva Periodo.CodigoInvalido |
| Ciclo de vida | SuspenderBeca, PosponerRevisionDeSuspension, ReactivarBeca | ConfirmarSuspension, SolicitarOtpDeRevocacion, RevocarBeca y ConfirmarRevocacionDeBeca dependen de permisos, versión, OTP o estado |
| Reportes y permanencia | ProcesarPeriodoDeReporteAbierto, ObtenerFormulario, EntregarReporteAcademico, ObtenerMiPermanencia | Las condiciones y constancias de los reportes se validan tras resolver el contexto académico |
| Consecuencias | AjustarConsecuencia | IncumplimientosPorDecidir, SolicitarOtpDeConsecuencia, ConfirmarConsecuencia, DescartarConsecuencia y AplicarConsecuencia dependen del actor, la propuesta o el comprobante |
| Renovaciones y cierre | SolicitarRenovacion, AprobarRenovacion, RechazarRenovacion, RegistrarVentanaDeRenovacion, AutorizarSolicitudTardia | RenovacionesPorEvaluar mantiene la autorización |
| Pausas | SolicitarPausa | ObtenerMisPausas admite beca opcional. ObtenerPausasPorEvaluar no recibe parámetros. RetirarSolicitudDePausa, ObtenerJustificante, AprobarPausa y RechazarPausa resuelven el caso antes de decidir |
| Cronología | Ninguna | MisBecas, ConsultarHistoria y DocumentoDeHito comprueban identidad, acceso y titularidad antes de filtrar |

Las reglas de periodo y ciclo de vida dejan pasar a los manejadores las peticiones sin identidad para respetar la prioridad de AccesoDenegado. RechazarRenovacion conserva la prioridad del motivo sobre los datos de la decisión. Los cuatro validadores originales y los quince nuevos se resuelven mediante el mismo registro.
