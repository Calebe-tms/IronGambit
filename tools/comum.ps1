# Usado por publicar.ps1 e lab_ao_vivo.ps1.

function Get-Godot {
    $godot = $env:GODOT
    if (-not $godot) { $godot = (Get-Command godot*console.exe, godot -ErrorAction SilentlyContinue | Select-Object -First 1).Source }
    if (-not $godot) {
        $godot = (Get-ChildItem "$env:LOCALAPPDATA\Microsoft\WinGet\Packages\GodotEngine*\*\*console.exe" -ErrorAction SilentlyContinue | Select-Object -First 1).FullName
    }
    if (-not $godot) { throw 'Godot nao encontrado. Defina a variavel GODOT com o caminho do executavel.' }
    $godot
}

# Os dois compilam nas mesmas pastas: um espera o outro.
function Use-BuildLock([scriptblock]$Acao) {
    $trava = New-Object Threading.Mutex($false, 'Local\IronGambitCompilacao')
    try { $null = $trava.WaitOne() } catch [Threading.AbandonedMutexException] { }
    try { & $Acao } finally { $trava.ReleaseMutex() }
}

function Read-Utf8([string]$Arquivo) { [IO.File]::ReadAllText($Arquivo) }
function Write-Utf8([string]$Arquivo, [string]$Texto) { [IO.File]::WriteAllText($Arquivo, $Texto, (New-Object Text.UTF8Encoding($false))) }

# Anota a impressao digital de cada modelo: no executavel o arquivo original nao existe, e o Lab precisa saber se ele mudou.
function Update-Models([string]$Raiz) {
    $linhas = Get-ChildItem "$Raiz\assets\personagens" -Directory | Sort-Object Name | ForEach-Object {
        $glb = "$($_.FullName)\$($_.Name).glb"
        if (Test-Path $glb) { "  `"$($_.Name)`": `"$((Get-FileHash $glb).Hash.ToLower())`"" }
    }
    $texto = "{`n$($linhas -join ",`n")`n}`n"
    $arquivo = "$Raiz\data\modelos.json"
    if (-not (Test-Path $arquivo) -or (Read-Utf8 $arquivo) -ne $texto) { Write-Utf8 $arquivo $texto }
}
