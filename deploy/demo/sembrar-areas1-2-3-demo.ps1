[CmdletBinding(SupportsShouldProcess)]
param(
    [string]$RutaDelEnv = "$PSScriptRoot/../../.env",
    [switch]$Aislado,
    [switch]$Verificar,
    [switch]$DemoLocal,
    [switch]$RepararVistaProgramas
)
$ErrorActionPreference = 'Stop'
$proyecto = "$PSScriptRoot/herramientas/Ascenso.Demo.Areas123"
if (!$Aislado -and !$DemoLocal) { throw 'Indique -Aislado o confirme el entorno con -DemoLocal' }
if ($RepararVistaProgramas -and ($Aislado -or $Verificar)) { throw 'La reparación de la vista requiere -DemoLocal y no admite -Aislado ni -Verificar.' }
if (!$PSCmdlet.ShouldProcess($proyecto, 'Ejecutar herramienta de demo de áreas 1, 2 y 3')) { return }
if ($Aislado) {
    dotnet run --project $proyecto -- aislado
}
else {
    $modo = if ($RepararVistaProgramas) { 'reparar-vista-programas' } elseif ($Verificar) { 'verificar' } else { 'sembrar' }
    dotnet run --project $proyecto -- $modo ([IO.Path]::GetFullPath($RutaDelEnv))
}
if ($LASTEXITCODE) { throw 'No se pudo completar la demo de áreas 1, 2 y 3.' }
