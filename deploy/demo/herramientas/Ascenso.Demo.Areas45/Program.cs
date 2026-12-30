using System.Text.Json;
using Ascenso.GestionDeBecas.Application.LineaDeTiempo;
using Ascenso.Desembolsos.Domain.Comun;
using Ascenso.Desembolsos.Infrastructure.Tiempo;
using Ascenso.Desembolsos.Domain.DatosDePago;
using Ascenso.Desembolsos.Domain.Revisiones;
using Ascenso.Desembolsos.Infrastructure;
using Ascenso.Desembolsos.Infrastructure.Persistencia;
using Ascenso.Desembolsos.Infrastructure.Seguridad;
using Microsoft.AspNetCore.DataProtection;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Npgsql;
using Testcontainers.PostgreSql;
using G = Ascenso.GestionDeBecas.Infrastructure.Persistencia;

var cuotas = JsonSerializer.Deserialize<Cuota[]>(File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "areas4-5-demo.json")))!;
if (args is ["aislado" or "certificar-aislado", ..])
{
    await using var pg = new PostgreSqlBuilder().WithImage("postgres:16").Build();
    await pg.StartAsync();
    var cs = new NpgsqlConnectionStringBuilder(pg.GetConnectionString());
    await using var admin = new NpgsqlConnection(cs.ConnectionString);
    await admin.OpenAsync();
    await new NpgsqlCommand("CREATE DATABASE ascenso_seguimiento", admin).ExecuteNonQueryAsync();
    var ruta = Directory.CreateTempSubdirectory("demo45-");
    try
    {
        var cfg = new ConfigurationBuilder().AddInMemoryCollection(new Dictionary<string, string?>
        { ["DESEMBOLSOS_CLAVES_RUTA"] = ruta.FullName }).Build();
        if (args[0] == "certificar-aislado")
            await ProbarCertificacion(cs, cfg);
        else
            for (int i = 0; i < 2; i++) await Cargar(cs, cfg, Id(1), Id(7), "V-20000001", Id(2), Id(3), Id(5), null, true, false);
    }
    finally { ruta.Delete(true); }
}
else if (args is ["sembrar" or "verificar" or "certificar" or "verificar-certificacion", var archivo, ..])
{
    var certificar = args[0] is "certificar" or "verificar-certificacion";
    var lote = 0;
    if (certificar && (args.Length < 3 || !int.TryParse(args[2], out lote) || lote is < 1 or > 99))
        throw new ArgumentException("Indique un lote entre 1 y 99.");
    var valores = new Dictionary<string, string?>(StringComparer.OrdinalIgnoreCase);
    foreach (var linea in File.ReadLines(archivo))
    {
        var limpia = linea.Trim();
        if (limpia.StartsWith('#') || !limpia.Contains('=')) continue;
        var partes = limpia.Split('=', 2);
        var clave = partes[0].Trim();
        if (clave.Length > 0) valores[clave] = partes[1].Trim().Trim('"', '\'');
    }
    var cfg = new ConfigurationBuilder().AddInMemoryCollection(valores).AddEnvironmentVariables().Build();
    if (!certificar && args.Length > 2 && args[2].Length > 0) cfg["DESEMBOLSOS_CLAVES_RUTA"] = args[2];
    var ruta = cfg["DESEMBOLSOS_CLAVES_RUTA"];
    if (!certificar && (!Directory.Exists(ruta) || !Directory.EnumerateFiles(ruta, "key-*.xml").Any()))
        throw new Exception("Se requiere el directorio de claves existente de Desembolsos.");
    var cs = new NpgsqlConnectionStringBuilder
    {
        Host = "127.0.0.1",
        Port = int.Parse(cfg["POSTGRES_PORT"] ?? "5432"),
        Username = cfg["POSTGRES_USER"],
        Password = cfg["POSTGRES_PASSWORD"],
        Database = "ascenso_identidad"
    };
    await using var con = new NpgsqlConnection(cs.ConnectionString);
    await con.OpenAsync();
    async Task<Guid> Identidad(string sql) => await new NpgsqlCommand(sql, con).ExecuteScalarAsync() is Guid id
        ? id : throw new Exception("Ejecute primero la semilla del área 7.");
    var persona = await Identidad("SELECT id FROM administracion.cuenta WHERE correo='becario.demo@ascenso.test' AND es_becario AND estado='Activa'");
    var programa = Guid.Parse(cfg["KEYCLOAK_DEMO_PROGRAMAS"]!.Split([',', ';', ' ', '\t'], StringSplitOptions.RemoveEmptyEntries)[0]);
    var actor = await Identidad($"SELECT id FROM administracion.usuario WHERE correo='coordinador.demo@ascenso.test' AND '{programa}'::uuid=ANY(programas)");
    await using var periodo = await new NpgsqlCommand("SELECT id,codigo FROM administracion.periodo_academico WHERE lower(estado)='actual'", con).ExecuteReaderAsync();
    if (!await periodo.ReadAsync()) throw new Exception("El Área 7 debe tener un periodo Actual para HU-47.");
    var periodoId = periodo.GetGuid(0);
    var codigo = periodo.GetString(1);
    if (await periodo.ReadAsync()) throw new Exception("Hay varios periodos actuales en Área 7.");
    var (becario, identificacion) = await ResolverBecario(cfg, persona);
    if (certificar)
        await CargarCertificacion(cs, new(persona, becario, programa, actor, periodoId, codigo),
            lote, args.Contains("--temporizados"), args[0] == "verificar-certificacion", false);
    else
        await Cargar(cs, cfg, persona, becario, identificacion, programa, actor, periodoId, codigo, false, args[0] == "verificar");
}
else throw new Exception("Use sembrar-areas4-5-demo.ps1");

// Gestión utiliza el sub de Keycloak. Desembolsos utiliza el atributo becarioId.
static async Task<(Guid, string)> ResolverBecario(IConfiguration cfg, Guid persona)
{
    var url = cfg["KEYCLOAK_URL"];
    var raiz = new Uri(string.IsNullOrWhiteSpace(url) ? "http://localhost:8080/" : url.TrimEnd('/') + "/");
    if (!raiz.IsLoopback) throw new Exception("Use el Keycloak local de demo.");
    using var cliente = new HttpClient(new HttpClientHandler { AllowAutoRedirect = false }) { BaseAddress = raiz };
    using var formulario = new FormUrlEncodedContent(new Dictionary<string, string>
    {
        ["grant_type"] = "password",
        ["client_id"] = "admin-cli",
        ["username"] = cfg["KEYCLOAK_ADMIN_USER"] ?? throw new Exception("Falta el usuario de administración."),
        ["password"] = cfg["KEYCLOAK_ADMIN_PASSWORD"] ?? throw new Exception("Falta la clave de administración.")
    });
    using var respuesta = await cliente.PostAsync("realms/master/protocol/openid-connect/token", formulario);
    respuesta.EnsureSuccessStatusCode();
    using var token = JsonDocument.Parse(await respuesta.Content.ReadAsStringAsync());
    cliente.DefaultRequestHeaders.Authorization = new("Bearer", token.RootElement.GetProperty("access_token").GetString());
    using var cuenta = JsonDocument.Parse(await cliente.GetStringAsync($"admin/realms/ascenso/users/{persona}"));
    var atributos = cuenta.RootElement.GetProperty("attributes");
    var id = atributos.GetProperty("becarioId")[0].GetString();
    var identificacion = atributos.GetProperty("identificacion")[0].GetString();
    if (!Guid.TryParse(id, out var becario) || becario == Guid.Empty || string.IsNullOrWhiteSpace(identificacion))
        throw new Exception("Revise los atributos del becario en aprovisionar-demo.ps1.");
    return (becario, identificacion);
}

static Guid Id(int n) => Guid.Parse($"45de0000-0000-4000-8000-{n:D12}");

static async Task CargarCertificacion(NpgsqlConnectionStringBuilder cs,
    ContextoCertificacion45 contexto, int lote, bool temporizados, bool verificar, bool aislado)
{
    var opciones = new DbContextOptionsBuilder<DesembolsosDbContext>();
    var pagos = new NpgsqlConnectionStringBuilder(cs.ConnectionString);
    if (!aislado) pagos.Database = "ascenso_desembolsos";
    opciones.ConfigurarDesembolsos(pagos.ConnectionString);
    await using var d = new DesembolsosDbContext(opciones.Options);
    var destino = new NpgsqlConnectionStringBuilder(cs.ConnectionString) { Database = "ascenso_seguimiento" };
    await using var g = new G.GestionDeBecasDbContext(new DbContextOptionsBuilder<G.GestionDeBecasDbContext>()
        .UseNpgsql(destino.ConnectionString).UseSnakeCaseNamingConvention().Options);
    if ((await g.Database.GetPendingMigrationsAsync()).Any() || (await d.Database.GetPendingMigrationsAsync()).Any())
        throw new InvalidOperationException("Aplique las migraciones pendientes antes de sembrar.");
    await Certificacion45.EjecutarAsync(g, d, contexto, lote, temporizados, verificar);
}

async Task ProbarCertificacion(NpgsqlConnectionStringBuilder cs, IConfiguration cfg)
{
    await Cargar(cs, cfg, Id(1), Id(7), "V-20000001", Id(2), Id(3), Id(5), "2026-2", true, false);
    ContextoCertificacion45 contexto = new(Id(1), Id(7), Id(2), Id(3), Id(5), "2026-2");
    await CargarCertificacion(cs, contexto, 1, true, false, true);
    await using var con = new NpgsqlConnection(cs.ConnectionString);
    await con.OpenAsync();
    var id = Certificacion45.Id(1, 2);
    await using var cmd = new NpgsqlCommand("UPDATE desembolsos.desembolsos SET estado = 'Cancelado' WHERE desembolso_id = @id", con);
    cmd.Parameters.AddWithValue("id", Certificacion45.Id(1, 2, 3));
    if (await cmd.ExecuteNonQueryAsync() != 1) throw new InvalidOperationException($"Falta cuota de {id}.");
    await CargarCertificacion(cs, contexto, 1, true, false, true);
    await CargarCertificacion(cs, contexto, 2, false, false, true);
    await CargarCertificacion(cs, contexto, 1, true, true, true);
    await CargarCertificacion(cs, contexto, 2, false, true, true);
    cmd.CommandText = "SELECT estado FROM desembolsos.desembolsos WHERE desembolso_id = @id";
    if (await cmd.ExecuteScalarAsync() is not "Cancelado") throw new InvalidOperationException("La repetición reinició la cuota.");
}

async Task Cargar(NpgsqlConnectionStringBuilder cs, IConfiguration cfg, Guid persona, Guid becario, string identificacion, Guid programa, Guid actor, Guid periodoId, string? codigo, bool aislado, bool verificar)
{
    var servicios = new ServiceCollection();
    servicios.AgregarProteccionDeClaves(cfg, true);
    using var proveedor = servicios.BuildServiceProvider();
    var protector = new ProtectorDeDatos(proveedor.GetRequiredService<IDataProtectionProvider>());
    var opciones = new DbContextOptionsBuilder<DesembolsosDbContext>();
    var pagos = new NpgsqlConnectionStringBuilder(cs.ConnectionString);
    if (!aislado) pagos.Database = "ascenso_desembolsos";
    opciones.ConfigurarDesembolsos(pagos.ConnectionString);
    await using var d = new DesembolsosDbContext(opciones.Options);
    var destino = new NpgsqlConnectionStringBuilder(cs.ConnectionString) { Database = "ascenso_seguimiento" };
    await using var g = new G.GestionDeBecasDbContext(new DbContextOptionsBuilder<G.GestionDeBecasDbContext>()
        .UseNpgsql(destino.ConnectionString).UseSnakeCaseNamingConvention().Options);
    if (aislado) { await d.Database.MigrateAsync(); await g.Database.MigrateAsync(); }
    if ((await g.Database.GetPendingMigrationsAsync()).Any() || (await d.Database.GetPendingMigrationsAsync()).Any())
        throw new Exception("Aplique las migraciones pendientes antes de sembrar.");
    var ahora = DateTimeOffset.UtcNow;
    var hoy = DateOnly.FromDateTime(ahora.AddHours(-4).DateTime);
    var periodo = codigo ?? $"{hoy.Year}-{(hoy.Month <= 6 ? 1 : 2)}";
    var academico = PeriodoAcademico.Crear(periodo).Valor;
    var semestre = academico.Numero;
    var certificados = new G.ReportesAcademicosCertificados(g);
    const string referencia = "DEMO-HU47-4501";
    var banco = "Banco Demo";
    var numero = "00000000000000004501";
    var titular = TitularDeLaCuenta.Crear("Becario Demo", identificacion).Valor;
    var datos = DatosBancarios.Crear(banco, TipoDeCuenta.Corriente, numero, titular, new ReglaDeCuenta(20, null)).Valor;
    var pago = await d.DatosDePago.FindAsync(becario);
    if (pago != null && (pago.Banco != banco || protector.Desproteger(pago.NumeroCifrado) != numero))
        throw new Exception("La cuenta existente es distinta. Se conserva sin cambios.");
    if (!verificar && pago == null)
    {
        if (!await d.ReglasDeCuenta.AnyAsync(r => r.Banco == banco)) d.ReglasDeCuenta.Add(new() { Banco = banco, Longitud = 20 });
        d.DatosDePago.Add(new()
        {
            BecarioId = becario,
            Banco = banco,
            TipoDeCuenta = "Corriente",
            NumeroCifrado = protector.Proteger(numero),
            UltimosCuatro = datos.UltimosCuatro(),
            TitularNombre = titular.Nombre,
            TitularIdentificacion = titular.Identificacion,
            IdentificacionDelBecario = titular.Identificacion,
            RegistradoEn = ahora.AddDays(-100),
            ActualizadoEn = ahora.AddDays(-100)
        });
    }
    // Cada área confirma por separado. Una repetición puede completar una proyección pendiente.
    await using var tg = await g.Database.BeginTransactionAsync();
    await using var td = await d.Database.BeginTransactionAsync();
    foreach (var (clave, n, suspendida) in new[] { ("Activa", 100, false), ("Suspendida", 200, true), ("Cancelable", 300, false) })
    {
        // Reserva tres rangos de identificadores (100 activa, 200 suspendida, 300 cancelable E2E-02) para no depender de secuencias de las bases.
        var id = Id(n);
        var cal = Id(n + 1);
        var estado = suspendida ? "Suspendida" : "Activa";
        var version = suspendida ? 3 : 2;
        var revision = hoy.AddDays(-1);
        var desde = ahora.AddDays(-10);
        const string motivo = "Revisión académica";
        const string accion = "Presentar constancia de matrícula";
        const string tipo = "PorIncumplimientoORevision";
        var b = await g.Becas.FindAsync(id);
        var proyeccion = await d.BecasParaPagos.FindAsync(id);
        if (b != null && (b.PersonaId != persona || b.BecarioId != becario || b.ProgramaId != programa || b.OfertaId != Id(n + 2)) ||
            proyeccion != null && (proyeccion.BecarioId != becario || proyeccion.ProgramaId != programa))
            throw new Exception("Los identificadores ya tienen otro propietario.");
        if (!verificar && b == null)
        {
            b = new G.BecaFila
            {
                Id = id,
                OfertaId = Id(n + 2),
                PersonaId = persona,
                BecarioId = becario,
                ProgramaId = programa,
                UniversidadId = Id(4),
                PeriodoActual = periodo,
                PeriodoAcademicoId = periodoId,
                MontoAprobadoDelPeriodo = 600,
                Moneda = "USD",
                DuracionEnPeriodos = 4,
                PeriodosCubiertos = 1,
                Estado = estado,
                VersionDeEstado = version,
                VersionFinanciera = version
            };
            if (suspendida)
            {
                b.SuspensionId = Id(6); b.TipoSuspension = tipo; b.MotivoSuspension = motivo; b.AccionEsperada = accion;
                b.FechaDeRevision = revision; b.ActorSuspension = actor; b.SuspendidaEn = desde;
            }
            g.Becas.Add(b);
            foreach (var (evento, dias, orden) in new[] { ("BecaOtorgada", -120, 1), ("BecaActivada", -119, 2), ("BecaSuspendida", -10, 3) }.Take(version))
                g.Bitacora.Add(new()
                {
                    Id = Guid.NewGuid(),
                    EventoId = Id(n + 10 + orden),
                    AgregadoId = id,
                    TipoDeEvento = evento,
                    ActorId = actor,
                    ActorRol = "Coordinador",
                    Justificacion = evento == "BecaSuspendida" ? motivo : "Demostración",
                    OcurridoEn = ahora.AddDays(dias),
                    RegistradoEn = ahora.AddDays(dias),
                    Datos = evento == "BecaSuspendida" ? JsonSerializer.Serialize(new { periodo, motivo, accionEsperada = accion }) : JsonSerializer.Serialize(new { periodo })
                });
            await g.SaveChangesAsync();
            if (suspendida && !await certificados.RegistrarAsync(id, periodoId, new G.ReporteAcademicoCertificado(
                1, Id(4), 17, 20, 5, 0, true, referencia, new Dictionary<string, Ascenso.GestionDeBecas.Domain.CicloDeVida.Becas.ValorAcademico>(), "Inscrito"), default))
                throw new Exception("No se pudo registrar la constancia demo.");
            await g.Database.ExecuteSqlInterpolatedAsync($"""
                INSERT INTO seguimientos_academicos (id,beca_id,periodo_academico_id,periodo,limite,version,version_certificada,discrepancia,retiro_informado,sin_certificacion)
                VALUES ({Id(n + 3)},{id},{periodoId},{periodo},{hoy.AddDays(15)},0,0,false,false,false)
                """);
        }
        if (!verificar && proyeccion == null)
        {
            if (b?.Estado != estado || b.PeriodoActual != periodo || suspendida && b.FechaDeRevision != revision)
                throw new Exception("El escenario cambió antes de completar la proyección.");
            d.BecasParaPagos.Add(new()
            {
                BecaId = id,
                BecarioId = becario,
                ProgramaId = programa,
                UniversidadId = Id(4),
                Estado = estado,
                MontoAprobadoDelPeriodo = 600,
                Moneda = "USD",
                Periodo = periodo,
                PeriodoAnio = academico.Anio,
                PeriodoNumero = semestre,
                VersionDeEstado = version,
                VersionFinanciera = version,
                ActualizadaEn = suspendida ? desde : ahora.AddDays(-119),
                Suspension = suspendida ? JsonSerializer.Serialize(new { SuspensionId = Id(6), Tipo = tipo, Motivo = motivo, AccionEsperada = accion, FechaDeRevision = revision, RevisionIndefinida = false }) : null
            });
            if (suspendida) d.Add(RevisionDeSuspension.Registrar(Id(6), id, programa, tipo, motivo, revision, desde, version).Valor);
            d.Calendarios.Add(new()
            {
                CalendarioId = cal,
                BecaId = id,
                BecarioId = becario,
                Periodo = periodo,
                PeriodoAnio = academico.Anio,
                PeriodoNumero = semestre,
                Modalidad = "Mensual",
                MontoAprobado = 600,
                Moneda = "USD",
                CreadoEn = ahora.AddDays(-110),
                ActualizadoEn = ahora
            });
            foreach (var c in cuotas.Where(c => c.Beca == clave))
            {
                var fecha = hoy.AddDays(c.Dias);
                var instante = ahora.AddDays(c.Dias);
                var f = new DesembolsoFila
                {
                    DesembolsoId = Id(10 + c.CuotaId),
                    CalendarioId = cal,
                    Monto = c.Monto,
                    FechaProgramada = fecha,
                    DestinatarioTipo = "Becario",
                    DestinatarioId = becario,
                    Estado = c.Estado
                };
                if (c.Estado is "Pagado" or "Devuelto")
                {
                    f.PagoFecha = fecha; f.PagoMonto = c.Monto; f.PagoMoneda = "USD"; f.PagoMetodo = "Transferencia";
                    f.PagoReferencia = $"DEMO-{c.CuotaId}"; f.ConfirmadoEn = instante; f.PagoDestinatarioTipo = "Becario";
                    f.PagoDestinatarioId = becario; f.PagoCuentaDestinoEnmascarada = DatosBancarios.Enmascarar(datos.UltimosCuatro());
                }
                if (c.Estado == "Devuelto")
                {
                    f.DevolucionFecha = fecha.AddDays(1); f.DevolucionMonto = c.Monto; f.DevolucionMoneda = "USD";
                    f.DevolucionMotivo = "Devolución bancaria"; f.DevolucionReferencia = "DEV-DEMO"; f.DevueltoEn = instante.AddDays(1);
                }
                if (c.Estado == "Fallido") { f.FallaFecha = fecha; f.FallaMotivo = "Transferencia rechazada"; f.FallidoEn = instante; }
                d.Desembolsos.Add(f);
            }
        }
        if (!verificar) await d.SaveChangesAsync();
        var filas = await d.Desembolsos.AsNoTracking().Where(x => x.CalendarioId == cal).ToListAsync();
        if (b == null) throw new Exception("Falta la beca de demostración.");
        var entradas = await g.Bitacora.AsNoTracking().Where(x => x.AgregadoId == id).ToListAsync();
        var ficha = new FichaBeca(id, persona, programa, b.OfertaId, b.Estado, b.PeriodoActual, b.CompromisoExigido, b.CompromisoAprobado);
        var hechos = entradas.Select(e => new Hecho(e.EventoId, id, e.TipoDeEvento, e.OcurridoEn, b.PeriodoActual)).ToArray();
        var historia = ProyectorDeHitos.Proyectar(ficha, hechos, new([], false), NivelDeDetalle.Becario, null, null);
        var esperados = new[] { "BecaOtorgada", "BecaActivada", "BecaSuspendida" }.Take(version);
        if (!esperados.SequenceEqual(historia.Hitos.Take(version).Select(h => h.Tipo)) ||
            cuotas.Where(c => c.Beca == clave).Any(c => !filas.Any(x => x.DesembolsoId == Id(10 + c.CuotaId) && x.Monto == c.Monto && x.Estado == c.Estado))
            || b.Estado != estado || !await d.BecasParaPagos.AnyAsync(x => x.BecaId == id && x.Estado == estado)
            || suspendida && !await d.Set<RevisionDeSuspension>().AnyAsync(x => x.BecaId == id && x.FechaDeRevision <= hoy))
            throw new Exception("Escenario incompleto o modificado. Se preservan los datos anteriores.");
    }
    if (protector.Desproteger((await d.DatosDePago.AsNoTracking().SingleAsync(x => x.BecarioId == becario)).NumeroCifrado) != numero)
        throw new Exception("Cuenta no verificable.");
    var registro = new RegistroDeAgregados();
    var cuentas = new DatosDePagoRepository(d, protector, registro);
    var calendarios = new CalendarioDesembolsosRepository(d, registro, new RelojDelSistema());
    if (await cuentas.ObtenerPorBecarioAsync(new BecarioId(becario), default) == null ||
       (await calendarios.ObtenerPorDesembolsoAsync(new DesembolsoId(Id(11)), default))?.Desembolsos.Count != 6 ||
       (await calendarios.ObtenerPorDesembolsoAsync(new DesembolsoId(Id(18)), default))?.Desembolsos.Count != 2)
        throw new Exception("No fue posible reconstruir los agregados financieros.");
    var revisiones = new RevisionesDeSuspensionRepository(d, registro);
    var candidatas = await revisiones.CandidatasParaAviso(hoy, new PoliticaDeAvisos(), default);
    var suspensionId = Id(6);
    if (!candidatas.Contains(suspensionId) && !await d.Set<RevisionDeSuspension>().AnyAsync(r => r.SuspensionId == suspensionId && r.UltimoAvisoEn != null))
        throw new Exception("La suspensión no está disponible para HU-46.");
    var suspendidaDemo = await new G.BecaRepository(g).ObtenerPorIdAsync(new(Id(200)), default);
    if (suspendidaDemo == null || !await certificados.VerificadaAsync(suspendidaDemo, periodoId, referencia, default))
        throw new Exception("Falta la constancia de matrícula vigente de HU-47.");
    await tg.CommitAsync();
    await td.CommitAsync();
    Console.WriteLine("Verificadas tres becas (activa, suspendida y cancelable para E2E-02), sus hitos, la revisión vencida, nueve cuotas y la cuenta protegida.");
}
record Cuota([property: System.Text.Json.Serialization.JsonPropertyName("Cuota")] int CuotaId, string Beca, int Dias, string Estado, decimal Monto);
