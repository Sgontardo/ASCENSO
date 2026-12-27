<#
.SYNOPSIS
    Aprovisiona de forma idempotente los elementos de demostración del realm `ascenso`.

.DESCRIPTION
    Aplica sobre un Keycloak en ejecución:
      - los protocol mappers `programas`, `es_jefatura_del_comite`, `becarioId` e
        `identificacion` de `ascenso-web`;
      - los clientes de servicio con cuenta habilitada, su rol de realm y su audiencia;
      - los usuarios demo `coordinador.demo`, `evaluador1.demo`, `evaluador2.demo`,
        `postulante.demo`, `finanzas.demo`, `direccion.demo` y `becario.demo` con sus roles,
        atributos, correo verificado y `CONFIGURE_TOTP` (los perfiles de postulante y becario sin
        segundo factor).

    Es idempotente: en una segunda ejecución no duplica usuarios ni clientes y conserva los roles,
    atributos, contraseñas y estados OTP existentes. Nunca imprime contraseñas ni secretos.

    La contraseña de los usuarios demo se recibe en tiempo de ejecución (parámetro
    `-ContrasenaDemo` o variable `KEYCLOAK_DEMO_CONTRASENA`). Solo se usa al crear un usuario; en
    las ejecuciones siguientes la contraseña existente se conserva.

    Los secretos de los clientes de servicio se escriben en `.env` solamente cuando la variable
    correspondiente no existe o está vacía, según el mapa `$script:VariablesDeSecreto` (incluye
    los clientes M2M de las Áreas 4, 5, 6 y 7 y los existentes de Evaluación, Programas y
    Gestión de Becas).

    Contrato de salida:
      0 = aprovisionamiento aplicado;
      1 = error de configuración o de Keycloak (no se imprimen secretos).

.PARAMETER RutaDelEnv
    Ruta del archivo `.env`. Por defecto, el de la raíz del proyecto.

.PARAMETER ContrasenaDemo
    Contraseña de los usuarios demo que se creen en esta ejecución. También se lee de
    `KEYCLOAK_DEMO_CONTRASENA`.

.PARAMETER Programas
    UUID(s) de los programas a cargo de `coordinador.demo`, separados por coma o punto y coma.
    También se leen de `KEYCLOAK_DEMO_PROGRAMAS`.

.EXAMPLE
    $env:KEYCLOAK_DEMO_CONTRASENA = '<contraseña de demostración>'
    $env:KEYCLOAK_DEMO_PROGRAMAS = '8a2c5d10-3b4e-4f61-8c70-00000000c0a1'
    powershell -ExecutionPolicy Bypass -File deploy/keycloak/aprovisionar-demo.ps1
#>
[CmdletBinding()]
param(
    [string]$RutaDelEnv,
    [string]$ContrasenaDemo = $env:KEYCLOAK_DEMO_CONTRASENA,
    [string]$Programas = $env:KEYCLOAK_DEMO_PROGRAMAS
)

$ErrorActionPreference = 'Stop'

if ([string]::IsNullOrWhiteSpace($RutaDelEnv)) {
    $RutaDelEnv = Join-Path $PSScriptRoot '..\..\.env'
}
$rutaDelRealm = Join-Path $PSScriptRoot 'realm-ascenso.json'

$script:UrlKeycloak = ''
$script:Realm = 'ascenso'
$script:Token = ''
$script:Env = @{}
$script:EnvModificado = $false

# Variables de `.env` donde se publica el secreto de cada cliente de servicio.
$script:VariablesDeSecreto = @{
    'postulaciones-convenios'      = 'POSTULACIONES_CONVENIOS_CLIENT_SECRET'
    'postulaciones-ranking'        = 'POSTULACIONES_RANKING_CLIENT_SECRET'
    'evaluacion-programas'          = 'EVALUACION_PROGRAMAS_CLIENT_SECRET'
    'evaluacion-postulaciones'      = 'EVALUACION_POSTULACIONES_CLIENT_SECRET'
    'programas-evaluacion'          = 'PROGRAMAS_EVALUACION_CLIENT_SECRET'
    'gestion-becas-programas'       = 'GESTION_BECAS_PROGRAMAS_CLIENT_SECRET'
    'gestion-becas-desembolsos'     = 'GESTION_BECAS_DESEMBOLSOS_CLIENT_SECRET'
    'desembolsos-programas'         = 'DESEMBOLSOS_PROGRAMAS_CLIENT_SECRET'
    'desembolsos-seguimiento'       = 'DESEMBOLSOS_SEGUIMIENTO_CLIENT_SECRET'
    'revisiones-programas'          = 'REVISIONES_PROGRAMAS_CLIENT_SECRET'
    'revisiones-gestion-becas'      = 'REVISIONES_GESTION_BECAS_CLIENT_SECRET'
    'revisiones-postulaciones'      = 'REVISIONES_POSTULACIONES_CLIENT_SECRET'
    'programas-gestion-becas'       = 'PROGRAMAS_GESTION_BECAS_CLIENT_SECRET'
    'comunicaciones-administracion' = 'COMUNICACIONES_ADMINISTRACION_CLIENT_SECRET'
    'comunicaciones-postulaciones'  = 'COMUNICACIONES_POSTULACIONES_CLIENT_SECRET'
    'comunicaciones-programas'      = 'COMUNICACIONES_PROGRAMAS_CLIENT_SECRET'
    'reporteria-administracion'     = 'REPORTERIA_ADMINISTRACION_CLIENT_SECRET'
    'reporteria-auditoria'          = 'REPORTERIA_AUDITORIA_CLIENT_SECRET'
    'administracion-calendario'     = 'ADMINISTRACION_CALENDARIO_CLIENT_SECRET'
    'desembolsos-identidad'         = 'DESEMBOLSOS_IDENTIDAD_CLIENT_SECRET'
    'gestion-becas-identidad'       = 'GESTION_BECAS_IDENTIDAD_CLIENT_SECRET'
    'gestion-becas-configuracion-academica' = 'GESTION_BECAS_CONFIGURACION_ACADEMICA_CLIENT_SECRET'
    'gestion-becas-presupuesto'     = 'GESTION_BECAS_PRESUPUESTO_CLIENT_SECRET'
    'gestion-becas-d8'              = 'GESTION_BECAS_D8_CLIENT_SECRET'
    'postulaciones-administracion'  = 'POSTULACIONES_ADMINISTRACION_CLIENT_SECRET'
    'evaluacion-administracion'     = 'EVALUACION_ADMINISTRACION_CLIENT_SECRET'
    'programas-administracion'      = 'PROGRAMAS_ADMINISTRACION_CLIENT_SECRET'
    'programas-comunicaciones'      = 'PROGRAMAS_COMUNICACIONES_CLIENT_SECRET'
    'gestion-becas-administracion'  = 'GESTION_BECAS_ADMINISTRACION_CLIENT_SECRET'
    'desembolsos-eventos'           = 'DESEMBOLSOS_EVENTOS_CLIENT_SECRET'
    'postulaciones-eventos'         = 'POSTULACIONES_EVENTOS_CLIENT_SECRET'
    'evaluacion-eventos'            = 'EVALUACION_EVENTOS_CLIENT_SECRET'
    'programas-eventos'             = 'PROGRAMAS_EVENTOS_CLIENT_SECRET'
    'gestion-becas-eventos'         = 'GESTION_BECAS_EVENTOS_CLIENT_SECRET'
    'comunicaciones-eventos'        = 'COMUNICACIONES_EVENTOS_CLIENT_SECRET'
    'reporteria-eventos'            = 'REPORTERIA_EVENTOS_CLIENT_SECRET'
    'administracion-eventos'        = 'ADMINISTRACION_EVENTOS_CLIENT_SECRET'
}

function Leer-Env {
    param([string]$Ruta)

    if (-not (Test-Path -LiteralPath $Ruta)) {
        throw "No existe el archivo .env en '$Ruta'. Copie .env.example y complete los valores."
    }

    $valores = @{}
    $lineas = [System.IO.File]::ReadAllLines($Ruta, [System.Text.Encoding]::UTF8)
    foreach ($linea in $lineas) {
        $texto = $linea.Trim()
        if ($texto.Length -eq 0 -or $texto.StartsWith('#')) { continue }
        $separador = $texto.IndexOf('=')
        if ($separador -le 0) { continue }
        $nombre = $texto.Substring(0, $separador).Trim()
        $valor = $texto.Substring($separador + 1).Trim()
        if (($valor.StartsWith('"') -and $valor.EndsWith('"')) -or
            ($valor.StartsWith("'") -and $valor.EndsWith("'"))) {
            $valor = $valor.Substring(1, $valor.Length - 2)
        }
        $valores[$nombre] = $valor
    }
    return $valores
}

function Guardar-Env {
    param([string]$Ruta, [hashtable]$Valores)

    $lineas = [System.IO.File]::ReadAllLines($Ruta, [System.Text.Encoding]::UTF8)
    $vistas = @{}
    for ($i = 0; $i -lt $lineas.Count; $i++) {
        if ($lineas[$i] -match '^([^#=]+)=') {
            $nombre = $matches[1].Trim()
            $vistas[$nombre] = $i
        }
    }

    foreach ($nombre in $Valores.Keys) {
        if ($vistas.ContainsKey($nombre)) {
            $lineas[$vistas[$nombre]] = "$nombre=$($Valores[$nombre])"
        }
        else {
            $lineas += "$nombre=$($Valores[$nombre])"
        }
    }

    $utf8SinBom = New-Object System.Text.UTF8Encoding($false)
    [System.IO.File]::WriteAllLines($Ruta, $lineas, $utf8SinBom)
}

function Invoke-AdminApi {
    param(
        [Parameter(Mandatory = $true)][string]$Metodo,
        [Parameter(Mandatory = $true)][string]$Ruta,
        $Cuerpo = $null,
        [switch]$PermitirNoEncontrado,
        [switch]$DevolverRespuesta
    )

    $parametros = @{
        Method      = $Metodo
        Uri         = "$script:UrlKeycloak/admin/realms/$script:Realm$Ruta"
        Headers     = @{ Authorization = "Bearer $script:Token" }
        ContentType = 'application/json; charset=utf-8'
    }
    if ($null -ne $Cuerpo) {
        # Se envía UTF-8 explícito: PowerShell 5.1 usa la página ANSI del sistema para los strings y
        # Keycloak rechaza el JSON con acentos si no llega en UTF-8.
        $json = ConvertTo-Json -InputObject $Cuerpo -Depth 30 -Compress
        $parametros.Body = [System.Text.Encoding]::UTF8.GetBytes($json)
    }

    try {
        if ($DevolverRespuesta) {
            return Invoke-WebRequest @parametros -UseBasicParsing
        }
        return Invoke-RestMethod @parametros
    }
    catch {
        $respuesta = $_.Exception.Response
        if ($PermitirNoEncontrado -and $null -ne $respuesta -and [int]$respuesta.StatusCode -eq 404) {
            return $null
        }
        $detalle = ''
        if ($null -ne $_.ErrorDetails -and -not [string]::IsNullOrWhiteSpace($_.ErrorDetails.Message)) {
            $detalle = $_.ErrorDetails.Message
        }
        elseif ($null -ne $respuesta) {
            try {
                $lector = New-Object System.IO.StreamReader($respuesta.GetResponseStream())
                $detalle = $lector.ReadToEnd()
                $lector.Dispose()
            }
            catch { $detalle = '' }
        }
        if ($detalle.Length -gt 500) { $detalle = $detalle.Substring(0, 500) }
        if ($detalle.Length -gt 0) {
            throw "$($_.Exception.Message) $detalle"
        }
        throw
    }
}

function Obtener-TokenDeAdministrador {
    $cuerpo = @{
        grant_type = 'password'
        client_id  = 'admin-cli'
        username   = $script:AdminUser
        password   = $script:AdminPassword
    }
    try {
        $respuesta = Invoke-RestMethod -Method Post `
            -Uri "$script:UrlKeycloak/realms/master/protocol/openid-connect/token" `
            -Body $cuerpo -ContentType 'application/x-www-form-urlencoded'
    }
    catch {
        throw 'No se pudo autenticar como administrador en Keycloak. Revise KEYCLOAK_ADMIN_USER y KEYCLOAK_ADMIN_PASSWORD en .env.'
    }
    if ([string]::IsNullOrWhiteSpace($respuesta.access_token)) {
        throw 'Keycloak no devolvió un token de administrador.'
    }
    return $respuesta.access_token
}

function Obtener-Cliente {
    param([string]$ClientId)
    $lista = Invoke-AdminApi -Metodo 'Get' `
        -Ruta "/clients?clientId=$([uri]::EscapeDataString($ClientId))&first=0&max=100"
    return @($lista) | Where-Object { $_.clientId -eq $ClientId } | Select-Object -First 1
}

function Obtener-Usuario {
    param([string]$NombreDeUsuario)
    $lista = Invoke-AdminApi -Metodo 'Get' `
        -Ruta "/users?username=$([uri]::EscapeDataString($NombreDeUsuario))&exact=true&first=0&max=100"
    return @($lista) | Where-Object { $_.username -eq $NombreDeUsuario } | Select-Object -First 1
}

function Obtener-RolDelRealm {
    param([string]$Nombre)
    $rol = Invoke-AdminApi -Metodo 'Get' -Ruta "/roles/$([uri]::EscapeDataString($Nombre))" -PermitirNoEncontrado
    if ($null -eq $rol) {
        throw "El realm '$script:Realm' no tiene el rol '$Nombre'. Importe deploy/keycloak/realm-ascenso.json antes de aprovisionar."
    }
    return $rol
}

function Establecer-Propiedad {
    param($Objeto, [string]$Nombre, $Valor)

    if ($null -ne $Objeto.PSObject.Properties[$Nombre]) {
        $Objeto.$Nombre = $Valor
    }
    else {
        $Objeto | Add-Member -NotePropertyName $Nombre -NotePropertyValue $Valor
    }
}

function Asegurar-Mapper {
    param([string]$ClienteId, $Definicion)

    $mappers = Invoke-AdminApi -Metodo 'Get' -Ruta "/clients/$ClienteId/protocol-mappers/models"
    $existente = @($mappers) | Where-Object { $_.name -eq $Definicion.name } | Select-Object -First 1

    if ($null -eq $existente) {
        Invoke-AdminApi -Metodo 'Post' -Ruta "/clients/$ClienteId/protocol-mappers/models" -Cuerpo $Definicion | Out-Null
        return "mapper '$($Definicion.name)' creado"
    }

    $configuracion = @{}
    foreach ($propiedad in $Definicion.config.PSObject.Properties) {
        $configuracion[$propiedad.Name] = $propiedad.Value
    }
    $actualizado = @{
        id              = $existente.id
        name            = $Definicion.name
        protocol        = $Definicion.protocol
        protocolMapper  = $Definicion.protocolMapper
        consentRequired = $false
        config          = $configuracion
    }
    Invoke-AdminApi -Metodo 'Put' -Ruta "/clients/$ClienteId/protocol-mappers/models/$($existente.id)" -Cuerpo $actualizado | Out-Null
    return "mapper '$($Definicion.name)' actualizado"
}

function Asegurar-PerfilDeUsuario {
    $componentes = Invoke-AdminApi -Metodo 'Get' -Ruta '/components?type=org.keycloak.userprofile.UserProfileProvider'
    $componente = @($componentes) | Where-Object { $_.providerId -eq 'declarative-user-profile' } | Select-Object -First 1
    if ($null -eq $componente) {
        return 'perfil de usuario: no se encontró el componente declarativo'
    }

    $configuracion = @{}
    if ($null -ne $componente.config) {
        foreach ($propiedad in $componente.config.PSObject.Properties) {
            $configuracion[$propiedad.Name] = @($propiedad.Value)
        }
    }
    $texto = @($configuracion['kc.user.profile.config'])[0]
    if ([string]::IsNullOrWhiteSpace($texto)) {
        return 'perfil de usuario: sin configuración que actualizar'
    }

    $perfil = $texto | ConvertFrom-Json
    if ($perfil.unmanagedAttributePolicy -eq 'ADMIN_EDIT') {
        return 'perfil de usuario: los atributos administrados ya están habilitados'
    }

    $perfil | Add-Member -NotePropertyName 'unmanagedAttributePolicy' -NotePropertyValue 'ADMIN_EDIT' -Force
    $configuracion['kc.user.profile.config'] = @(($perfil | ConvertTo-Json -Depth 30 -Compress))
    $cuerpo = @{
        id           = $componente.id
        name         = $componente.name
        providerId   = $componente.providerId
        providerType = $componente.providerType
        parentId     = $componente.parentId
        subType      = $componente.subType
        config       = $configuracion
    }
    Invoke-AdminApi -Metodo 'Put' -Ruta "/components/$($componente.id)" -Cuerpo $cuerpo | Out-Null
    return 'perfil de usuario: atributos administrados habilitados (ADMIN_EDIT)'
}

function Asegurar-ClienteDeServicio {
    param([string]$ClientId)

    $definicion = @($script:RealmJson.clients) | Where-Object { $_.clientId -eq $ClientId } | Select-Object -First 1
    if ($null -eq $definicion) {
        throw "El realm versionado no define el cliente '$ClientId'."
    }

    $actual = Obtener-Cliente -ClientId $ClientId
    $accion = ''
    if ($null -eq $actual) {
        Invoke-AdminApi -Metodo 'Post' -Ruta '/clients' -Cuerpo $definicion | Out-Null
        $actual = Obtener-Cliente -ClientId $ClientId
        if ($null -eq $actual) { throw "No se pudo crear el cliente '$ClientId'." }
        $accion = 'creado'
    }
    else {
        Establecer-Propiedad $actual 'name' $definicion.name
        Establecer-Propiedad $actual 'enabled' $true
        Establecer-Propiedad $actual 'publicClient' $false
        Establecer-Propiedad $actual 'protocol' 'openid-connect'
        Establecer-Propiedad $actual 'clientAuthenticatorType' 'client-secret'
        Establecer-Propiedad $actual 'standardFlowEnabled' $false
        Establecer-Propiedad $actual 'implicitFlowEnabled' $false
        Establecer-Propiedad $actual 'directAccessGrantsEnabled' $false
        Establecer-Propiedad $actual 'serviceAccountsEnabled' $true
        Establecer-Propiedad $actual 'fullScopeAllowed' $true
        Establecer-Propiedad $actual 'defaultClientScopes' @('roles', 'basic')
        $actual.PSObject.Properties.Remove('secret')
        Invoke-AdminApi -Metodo 'Put' -Ruta "/clients/$($actual.id)" -Cuerpo $actual | Out-Null
        $accion = 'actualizado'
    }

    foreach ($mapper in @($definicion.protocolMappers)) {
        Asegurar-Mapper -ClienteId $actual.id -Definicion $mapper | Out-Null
    }

    $cuentaVersionada = @($script:RealmJson.users) | Where-Object { $_.serviceAccountClientId -eq $ClientId } | Select-Object -First 1
    if ($null -ne $cuentaVersionada) {
        $cuenta = Invoke-AdminApi -Metodo 'Get' -Ruta "/clients/$($actual.id)/service-account-user" -PermitirNoEncontrado
        if ($null -eq $cuenta) {
            throw "El cliente '$ClientId' no tiene cuenta de servicio habilitada."
        }
        $rolesActuales = Invoke-AdminApi -Metodo 'Get' -Ruta "/users/$($cuenta.id)/role-mappings/realm"
        $nombresActuales = @(@($rolesActuales) | ForEach-Object { $_.name })
        foreach ($nombreRol in @($cuentaVersionada.realmRoles)) {
            if ($nombresActuales -notcontains $nombreRol) {
                $rol = Obtener-RolDelRealm -Nombre $nombreRol
                Invoke-AdminApi -Metodo 'Post' -Ruta "/users/$($cuenta.id)/role-mappings/realm" -Cuerpo @($rol) | Out-Null
            }
        }
    }

    return $accion
}

function Asegurar-SecretoEnEnv {
    param([string]$ClientId, $Cliente)

    $variable = $script:VariablesDeSecreto[$ClientId]
    if ([string]::IsNullOrWhiteSpace($variable)) { return 'sin variable de secreto' }
    if (-not [string]::IsNullOrWhiteSpace($script:Env[$variable])) {
        return "secreto conservado en $variable"
    }

    $secreto = Invoke-AdminApi -Metodo 'Get' -Ruta "/clients/$($Cliente.id)/client-secret"
    $valor = $secreto.value
    if ([string]::IsNullOrWhiteSpace($valor)) {
        throw "Keycloak no devolvió el secreto del cliente '$ClientId'."
    }
    $script:Env[$variable] = $valor
    $script:EnvModificado = $true
    return "secreto escrito en .env ($variable)"
}

function Establecer-Contrasena {
    param($Usuario)
    $credencial = @{ type = 'password'; value = $script:Contrasena; temporary = $false }
    Invoke-AdminApi -Metodo 'Put' -Ruta "/users/$($Usuario.id)/reset-password" -Cuerpo $credencial | Out-Null
}

function Asegurar-UsuarioDemo {
    param([hashtable]$Definicion)

    $usuario = Obtener-Usuario -NombreDeUsuario $Definicion.Usuario
    $accion = ''

    if ($null -eq $usuario) {
        $cuerpo = @{
            username        = $Definicion.Usuario
            email           = $Definicion.Correo
            firstName       = $Definicion.NombrePila
            lastName        = $Definicion.Apellido
            enabled         = $true
            emailVerified   = $true
            attributes      = $Definicion.Atributos
            requiredActions = @($Definicion.Acciones)
        }
        Invoke-AdminApi -Metodo 'Post' -Ruta '/users' -Cuerpo $cuerpo -DevolverRespuesta | Out-Null
        $usuario = Obtener-Usuario -NombreDeUsuario $Definicion.Usuario
        if ($null -eq $usuario) { throw "No se pudo crear el usuario '$($Definicion.Etiqueta)'." }
        # La contraseña se fija con el endpoint de restablecimiento: Keycloak 26 rechaza el formato
        # de credenciales embebido en el alta del usuario.
        Establecer-Contrasena -Usuario $usuario
        $accion = 'creado'
    }
    else {
        $atributos = @{}
        if ($null -ne $usuario.attributes) {
            foreach ($propiedad in $usuario.attributes.PSObject.Properties) {
                $atributos[$propiedad.Name] = @($propiedad.Value)
            }
        }
        foreach ($clave in $Definicion.Atributos.Keys) {
            $atributos[$clave] = @($Definicion.Atributos[$clave])
        }

        $acciones = @()
        if ($null -ne $usuario.requiredActions) { $acciones += @($usuario.requiredActions) }
        foreach ($requerida in @($Definicion.Acciones)) {
            if ($acciones -notcontains $requerida) { $acciones += $requerida }
        }

        $cuerpo = @{
            username        = $Definicion.Usuario
            email           = $Definicion.Correo
            firstName       = $Definicion.NombrePila
            lastName        = $Definicion.Apellido
            enabled         = $true
            emailVerified   = $true
            attributes      = $atributos
            requiredActions = $acciones
        }
        Invoke-AdminApi -Metodo 'Put' -Ruta "/users/$($usuario.id)" -Cuerpo $cuerpo | Out-Null

        $credenciales = Invoke-AdminApi -Metodo 'Get' -Ruta "/users/$($usuario.id)/credentials"
        if (@($credenciales).Count -eq 0) {
            Establecer-Contrasena -Usuario $usuario
            $accion = 'actualizado (contraseña fijada: no tenía)'
        }
        else {
            $accion = 'actualizado (contraseña existente conservada)'
        }
    }

    $rolesActuales = Invoke-AdminApi -Metodo 'Get' -Ruta "/users/$($usuario.id)/role-mappings/realm"
    $nombresActuales = @(@($rolesActuales) | ForEach-Object { $_.name })
    foreach ($nombreRol in @($Definicion.Roles)) {
        if ($nombresActuales -notcontains $nombreRol) {
            $rol = Obtener-RolDelRealm -Nombre $nombreRol
            Invoke-AdminApi -Metodo 'Post' -Ruta "/users/$($usuario.id)/role-mappings/realm" -Cuerpo @($rol) | Out-Null
        }
    }

    return $accion
}

# ── Validación de parámetros ─────────────────────────────────────────────────
if ([string]::IsNullOrWhiteSpace($ContrasenaDemo)) {
    Write-Host 'ERROR: defina -ContrasenaDemo o KEYCLOAK_DEMO_CONTRASENA para crear los usuarios demo.'
    exit 1
}
$script:Contrasena = $ContrasenaDemo

$listaDeProgramas = @()
foreach ($programa in ($Programas -split '[,;]')) {
    $texto = $programa.Trim()
    if ($texto.Length -eq 0) { continue }
    $guid = [guid]::Empty
    if (-not [guid]::TryParse($texto, [ref]$guid)) {
        Write-Host "ERROR: '$texto' no es un UUID válido en -Programas/KEYCLOAK_DEMO_PROGRAMAS."
        exit 1
    }
    $listaDeProgramas += $guid.ToString()
}
if ($listaDeProgramas.Count -eq 0) {
    Write-Host 'ERROR: defina -Programas o KEYCLOAK_DEMO_PROGRAMAS con el UUID del programa a cargo de coordinador.demo.'
    exit 1
}

try {
    # ── Configuración y realm versionado ─────────────────────────────────────
    $script:Env = Leer-Env -Ruta $RutaDelEnv

    $script:AdminUser = $script:Env['KEYCLOAK_ADMIN_USER']
    $script:AdminPassword = $script:Env['KEYCLOAK_ADMIN_PASSWORD']
    if ([string]::IsNullOrWhiteSpace($script:Env['KEYCLOAK_URL'])) {
        $puerto = if ([string]::IsNullOrWhiteSpace($script:Env['KEYCLOAK_PORT'])) { '8080' } else { $script:Env['KEYCLOAK_PORT'] }
        $script:UrlKeycloak = "http://localhost:$puerto"
    }
    else {
        $script:UrlKeycloak = $script:Env['KEYCLOAK_URL'].TrimEnd('/')
    }
    if (-not [string]::IsNullOrWhiteSpace($script:Env['KEYCLOAK_REALM'])) {
        $script:Realm = $script:Env['KEYCLOAK_REALM']
    }
    if ([string]::IsNullOrWhiteSpace($script:AdminUser) -or [string]::IsNullOrWhiteSpace($script:AdminPassword)) {
        throw 'Defina KEYCLOAK_ADMIN_USER y KEYCLOAK_ADMIN_PASSWORD en .env.'
    }

    if (-not (Test-Path -LiteralPath $rutaDelRealm)) {
        throw "No existe el realm versionado en '$rutaDelRealm'."
    }
    $script:RealmJson = Get-Content -Raw -Encoding UTF8 $rutaDelRealm | ConvertFrom-Json

    Write-Host "Aprovisionando el realm '$script:Realm' en $script:UrlKeycloak (sin imprimir secretos)."
    $script:Token = Obtener-TokenDeAdministrador

    # ── Mappers del portal ───────────────────────────────────────────────────
    $portal = Obtener-Cliente -ClientId 'ascenso-web'
    if ($null -eq $portal) {
        throw "El realm '$script:Realm' no tiene el cliente 'ascenso-web'."
    }
    $mappersDelPortal = @($script:RealmJson.clients | Where-Object { $_.clientId -eq 'ascenso-web' } |
        Select-Object -ExpandProperty protocolMappers | Where-Object { $_.name -in @('programas', 'es_jefatura_del_comite', 'becarioId', 'identificacion') })
    if ($mappersDelPortal.Count -ne 4) {
        throw 'El realm versionado no define los mappers programas, es_jefatura_del_comite, becarioId e identificacion.'
    }
    foreach ($mapper in $mappersDelPortal) {
        Write-Host ("ascenso-web: " + (Asegurar-Mapper -ClienteId $portal.id -Definicion $mapper))
    }

    Write-Host (Asegurar-PerfilDeUsuario)

    # -- Clientes de servicio ---------------------------------------------------
    $clientesDeServicio = @(
        'postulaciones-convenios',
        'postulaciones-ranking',
        'evaluacion-programas', 'evaluacion-postulaciones', 'programas-evaluacion', 'gestion-becas-programas',
        'gestion-becas-desembolsos',
        'desembolsos-programas', 'desembolsos-seguimiento',
        'revisiones-programas', 'revisiones-gestion-becas', 'revisiones-postulaciones',
        'programas-gestion-becas',
        'comunicaciones-administracion', 'comunicaciones-postulaciones', 'comunicaciones-programas',
        'reporteria-administracion', 'reporteria-auditoria',
        'administracion-calendario',
        'desembolsos-identidad', 'gestion-becas-identidad',
        'gestion-becas-configuracion-academica', 'gestion-becas-presupuesto', 'gestion-becas-d8',
        'postulaciones-administracion', 'evaluacion-administracion', 'programas-administracion',
        'programas-comunicaciones', 'gestion-becas-administracion', 'desembolsos-eventos',
        'postulaciones-eventos', 'evaluacion-eventos', 'programas-eventos', 'gestion-becas-eventos',
        'comunicaciones-eventos', 'reporteria-eventos', 'administracion-eventos'
    )
    foreach ($clientId in $clientesDeServicio) {
        $accion = Asegurar-ClienteDeServicio -ClientId $clientId
        $cliente = Obtener-Cliente -ClientId $clientId
        $estadoDelSecreto = Asegurar-SecretoEnEnv -ClientId $clientId -Cliente $cliente
        Write-Host "cliente ${clientId}: $accion; $estadoDelSecreto"
    }

    # ── Usuarios demo ────────────────────────────────────────────────────────
    # El realm usa registrationEmailAsUsername (HU-73): Keycloak guarda como username el correo. La
    # etiqueta `coordinador.demo` es el nombre corto con el que se documenta y se inicia sesión.
    $usuariosDemo = @(
        @{
            Etiqueta = 'coordinador.demo'; Usuario = 'coordinador.demo@ascenso.test'; Correo = 'coordinador.demo@ascenso.test'
            NombrePila = 'Coordinador'; Apellido = 'Demo'
            Roles     = @('Coordinador'); Acciones = @('CONFIGURE_TOTP')
            Atributos = @{ programas = $listaDeProgramas; es_jefatura_del_comite = @('true') }
        },
        @{
            Etiqueta = 'evaluador1.demo'; Usuario = 'evaluador1.demo@ascenso.test'; Correo = 'evaluador1.demo@ascenso.test'
            NombrePila = 'Evaluador'; Apellido = 'Interno Demo'
            Roles     = @('MiembroDelComite'); Acciones = @('CONFIGURE_TOTP')
            Atributos = @{ tipoDeMiembro = @('Interno') }
        },
        @{
            Etiqueta = 'evaluador2.demo'; Usuario = 'evaluador2.demo@ascenso.test'; Correo = 'evaluador2.demo@ascenso.test'
            NombrePila = 'Evaluador'; Apellido = 'Externo Demo'
            Roles     = @('MiembroDelComite'); Acciones = @('CONFIGURE_TOTP')
            Atributos = @{ tipoDeMiembro = @('Externo') }
        },
        @{
            Etiqueta = 'postulante.demo'; Usuario = 'postulante.demo@ascenso.test'; Correo = 'postulante.demo@ascenso.test'
            NombrePila = 'Postulante'; Apellido = 'Demo'
            Roles     = @('Postulante'); Acciones = @()
            Atributos = @{}
        },
        @{
            Etiqueta = 'finanzas.demo'; Usuario = 'finanzas.demo@ascenso.test'; Correo = 'finanzas.demo@ascenso.test'
            NombrePila = 'Finanzas'; Apellido = 'Demo'
            Roles     = @('AdministradorFinanciero'); Acciones = @('CONFIGURE_TOTP')
            Atributos = @{}
        },
        @{
            Etiqueta = 'direccion.demo'; Usuario = 'direccion.demo@ascenso.test'; Correo = 'direccion.demo@ascenso.test'
            NombrePila = 'Direccion'; Apellido = 'Demo'
            Roles     = @('Direccion'); Acciones = @('CONFIGURE_TOTP')
            Atributos = @{}
        },
        @{
            Etiqueta = 'becario.demo'; Usuario = 'becario.demo@ascenso.test'; Correo = 'becario.demo@ascenso.test'
            NombrePila = 'Becario'; Apellido = 'Demo'
            Roles     = @('Postulante', 'Becario'); Acciones = @()
            Atributos = @{
                becarioId      = @('beca4100-0000-4000-8000-000000000001')
                identificacion = @('V-20000001')
            }
        }
    )
    foreach ($definicion in $usuariosDemo) {
        $accion = Asegurar-UsuarioDemo -Definicion $definicion
        Write-Host "usuario $($definicion.Etiqueta): $accion"
    }

    if ($script:EnvModificado) {
        Guardar-Env -Ruta $RutaDelEnv -Valores $script:Env
        Write-Host '.env actualizado con los secretos faltantes (el archivo está ignorado por git).'
    }
    else {
        Write-Host 'Todos los secretos ya estaban definidos en .env; no se sobrescribió ninguno.'
    }

    Write-Host 'Aprovisionamiento aplicado: no se guardaron contraseñas, estados OTP ni secretos en archivos versionados.'
}
catch {
    Write-Host "ERROR: $($_.Exception.Message)"
    exit 1
}

exit 0
