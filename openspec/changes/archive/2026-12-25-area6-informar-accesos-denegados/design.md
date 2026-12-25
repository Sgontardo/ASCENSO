## Decisions

- **AOP en lugar de una llamada en cada caso de uso.** Hay seis puntos de denegación en Reportería y varios en Comunicaciones. Un behavior de MediatR, segundo en la cadena después del registro técnico, los cubre todos y también los futuros. Queda fuera de la transacción, así que una llamada lenta no retiene la base.
- **Motivo por código de error.** `General.AccesoDenegado` se informa como `SinPermiso`. Otro `*.AccesoDenegado` (por ejemplo, el consentimiento de otro becario) se informa como `DatoAjeno`. El fuera de alcance de programas también se ve como `SinPermiso` desde estos servicios.
- **La operación es el nombre del caso de uso** (por ejemplo, `BuscarEnBitacora`). Alcanza para la trazabilidad sin inventar un catálogo nuevo.
- **Sin usuario no se informa.** Las llamadas sin usuario (servicios o anónimos) ya se rechazan antes, por política.
- **Fallo silencioso.** Una excepción del adaptador se registra como advertencia y la respuesta sigue siendo el 403 original.
