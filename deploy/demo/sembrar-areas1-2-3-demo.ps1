[CmdletBinding(SupportsShouldProcess)]
param(
    [string]$RutaDelEnv = "$PSScriptRoot/../../.env",
    [switch]$Aislado,
    [switch]$Verificar,
    [switch]$DemoLocal
)
$ErrorActionPreference = 'Stop'
$proyecto = "$PSScriptRoot/herramientas/Ascenso.Demo.Areas123"
if (!$Aislado -and !$DemoLocal) { throw 'Indique -Aislado o confirme el entorno con -DemoLocal' }
if (!$PSCmdlet.ShouldProcess($proyecto, 'Ejecutar herramienta de demo de áreas 1, 2 y 3')) { return }
if ($Aislado) {
    dotnet run --project $proyecto -- aislado
}
else {
    $modo = if ($Verificar) { 'verificar' } else { 'sembrar' }
    dotnet run --project $proyecto -- $modo ([IO.Path]::GetFullPath($RutaDelEnv))
}
if ($LASTEXITCODE) { throw 'No se pudo completar la demo de áreas 1, 2 y 3.' }
