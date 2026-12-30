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
