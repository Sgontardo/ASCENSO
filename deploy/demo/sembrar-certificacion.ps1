[CmdletBinding(SupportsShouldProcess)]
param(
    [string]$RutaDelEnv = "$PSScriptRoot/../../.env",
    [switch]$DemoLocal,
    [switch]$Aislado,
    [ValidateRange(1,99)][int]$Lote = 1,
    [switch]$Temporizados,
    [switch]$OtrasAreas,
    [switch]$Integral,
    [switch]$Verificar
)
$ErrorActionPreference = 'Stop'
if ($DemoLocal -eq $Aislado) { throw 'Indique -DemoLocal o -Aislado.' }
$herramientas = "$PSScriptRoot/herramientas"
$ruta = [IO.Path]::GetFullPath($RutaDelEnv)

if ($Aislado) {
    if ($Verificar) { throw 'El modo aislado ya incluye su propia verificación.' }
    if (!$PSCmdlet.ShouldProcess('PostgreSQL desechable', 'Probar certificación')) { return }
    foreach ($proyecto in @('Ascenso.Demo.Areas123.Tests', 'Ascenso.Demo.Areas67.Tests')) {
        dotnet test "$herramientas/$proyecto" -m:1 --verbosity minimal
        if ($LASTEXITCODE) { throw "Fallaron las pruebas de $proyecto." }
    }
    dotnet run --project "$herramientas/Ascenso.Demo.Areas45" -- certificar-aislado
    if ($LASTEXITCODE) { throw 'Falló la integración aislada de Áreas 4 y 5.' }
    return
}

$modo = if ($Verificar) { 'verificar-certificacion' } else { 'certificar' }
$extras = @()
if ($Temporizados) { $extras += '--temporizados' }
$accion = if ($Integral) { "$modo áreas 1–7" } else { $modo }
if (!$PSCmdlet.ShouldProcess("Demo local, lote $Lote", $accion)) { return }
function Ejecutar-Herramienta([string]$Nombre, [string[]]$Argumentos) {
    $proyecto = "$herramientas/Ascenso.Demo.$Nombre"
    dotnet build $proyecto -m:1 --verbosity quiet
    if ($LASTEXITCODE) { throw "No se pudo compilar $Nombre." }
    dotnet run --no-build --project $proyecto -- @Argumentos
    if ($LASTEXITCODE) { throw "Falló $Nombre en el lote $Lote. Puede repetir el mismo lote tras corregir el error." }
}

$opciones123 = if ($OtrasAreas -or $Integral) { $extras + '--otras-areas' } else { $extras }
Ejecutar-Herramienta Areas123 (@($modo, $ruta, $Lote) + $opciones123)
if ($Integral) {
    Ejecutar-Herramienta Areas45 (@($modo, $ruta, $Lote) + $extras)
    Ejecutar-Herramienta Areas67 @($modo, $ruta, $Lote)
}
