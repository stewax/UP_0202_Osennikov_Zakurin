param([string]$SettingsPath, [switch]$NoBuild)
$ErrorActionPreference = 'Stop'
$previousSettings = $env:TEACHER_HIRING_SETTINGS
try {
    if ($SettingsPath) {
        $env:TEACHER_HIRING_SETTINGS = (Resolve-Path -LiteralPath $SettingsPath).Path
    }
    $project = Join-Path $PSScriptRoot 'TeacherHiring.Wpf'
    if ($NoBuild) {
        dotnet run --no-build --project $project --no-launch-profile
    } else {
        dotnet run --project $project --no-launch-profile
    }
} finally {
    $env:TEACHER_HIRING_SETTINGS = $previousSettings
}
