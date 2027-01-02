# Lab ao vivo: deixa o Lab aberto e o atualiza sozinho quando algo muda no projeto.
#   shaders                          -> trocados na hora pelo próprio Lab (lab/LiveReload.cs)
#   código, dados, modelos, texturas -> abre a versão nova por trás; a antiga só fecha quando a nova está pronta
# Termina quando a janela do Lab é fechada. Conversa com o jogo por arquivos em .godot/ao_vivo.
param([string[]]$Extra = @()) # opções a mais para o Lab, como --tab=campo
$ErrorActionPreference = 'Stop'
$raiz = Split-Path $PSScriptRoot -Parent
$pasta = "$raiz\.godot\ao_vivo"
. "$PSScriptRoot\comum.ps1"

$unico = New-Object Threading.Mutex($false, 'Local\IronGambitLabAoVivo')
try { $livre = $unico.WaitOne(0) } catch [Threading.AbandonedMutexException] { $livre = $true }
if (-not $livre) { Write-Host 'O Lab ao vivo já está aberto.'; Start-Sleep 3; exit }

# A janela nova entra no lugar da antiga sem passar na frente do programa em uso nem tomar o teclado dele.
Add-Type @'
using System;
using System.Runtime.InteropServices;
public static class Janelas {
    [DllImport("user32.dll")] public static extern IntPtr GetForegroundWindow();
    [DllImport("user32.dll")] static extern bool SetForegroundWindow(IntPtr w);
    [DllImport("user32.dll")] static extern bool SetWindowPos(IntPtr w, IntPtr after, int x, int y, int cx, int cy, uint flags);
    [DllImport("user32.dll")] static extern uint GetWindowThreadProcessId(IntPtr w, out uint pid);
    [DllImport("user32.dll")] static extern bool AttachThreadInput(uint from, uint to, bool attach);
    [DllImport("kernel32.dll")] static extern uint GetCurrentThreadId();
    public static void Behind(IntPtr w, IntPtr old) { SetWindowPos(w, old, 0, 0, 0, 0, 0x0013); }
    public static void Focus(IntPtr w) {
        uint pid, me = GetCurrentThreadId(), front = GetWindowThreadProcessId(GetForegroundWindow(), out pid);
        bool joined = front != 0 && front != me && AttachThreadInput(me, front, true);
        SetForegroundWindow(w);
        if (joined) AttachThreadInput(me, front, false);
    }
}
'@

$console = Get-Godot
$godot = $console -replace '_console\.exe$', '.exe'
if (-not (Test-Path $godot)) { $godot = $console }
New-Item -ItemType Directory -Force $pasta | Out-Null
'pronto.txt', 'aviso.txt', 'erro.txt' | ForEach-Object { if (Test-Path "$pasta\$_") { Remove-Item "$pasta\$_" } }

function Read-Text($nome) {
    try { [IO.File]::ReadAllText("$pasta\$nome").Trim() } catch { '' }
}

function Show-Notice([string]$texto) {
    if ($texto) { Write-Host "$(Get-Date -Format HH:mm:ss)  $texto" }
    try { [IO.File]::WriteAllText("$pasta\aviso.txt", $texto) } catch { }
}

# Data de cada arquivo que obriga a abrir uma versão nova.
function Get-Snapshot {
    $fotos = @{}
    $arquivos = @(Get-Item "$raiz\project.godot", "$raiz\IronGambit.csproj")
    $arquivos += Get-ChildItem "$raiz\game", "$raiz\lab", "$raiz\data", "$raiz\assets" -Recurse -File
    $arquivos += Get-ChildItem "$raiz\sim", "$raiz\player" -File
    $arquivos += Get-ChildItem "$raiz\docs\conteudo\unidades" -Recurse -File
    foreach ($a in $arquivos) {
        if ($a.Extension -in '.cs', '.csproj', '.json', '.md', '.txt', '.tscn', '.godot', '.glb', '.gltf', '.res', '.png', '.jpg', '.hdr', '.wav', '.ogg') {
            $fotos[$a.FullName] = $a.LastWriteTimeUtc.Ticks
        }
    }
    $fotos
}

function Get-Changes($antes, $depois) {
    @($depois.Keys | Where-Object { $antes[$_] -ne $depois[$_] }) + @($antes.Keys | Where-Object { -not $depois.ContainsKey($_) })
}

# Espera a gravação terminar: um modelo grande ou vários arquivos seguidos viram uma atualização só.
function Wait-Quiet($foto) {
    while ($true) {
        Start-Sleep -Milliseconds 700
        $nova = Get-Snapshot
        if (@(Get-Changes $foto $nova).Count -eq 0) { return $nova }
        $foto = $nova
    }
}

# Devolve o texto do erro, ou vazio se deu certo.
function Invoke-Build {
    for ($vez = 1; $vez -le 2; $vez++) {
        $saida = Use-BuildLock { dotnet build "$raiz\IronGambit.csproj" -v quiet --nologo -clp:NoSummary }
        if ($LASTEXITCODE -eq 0) { return '' }
        Start-Sleep 2 # outra compilação pode ter segurado os arquivos
    }
    $erros = @($saida | Where-Object { $_ -match 'error' } | ForEach-Object { ($_ -replace '\s*\[[^\]]*\]\s*$', '').Replace("$raiz\", '').Trim() } | Select-Object -Unique -First 4)
    if ($erros.Count) { $erros -join "`n" } else { ($saida | Select-Object -Last 5) -join "`n" }
}

function Invoke-Import {
    # O Godot escreve avisos na saída de erro; aqui só interessa o código de saída.
    $p = Start-Process $console -ArgumentList '--headless', '--path', "`"$raiz`"", '--import' -PassThru -WindowStyle Hidden
    $null = $p.Handle
    $p.WaitForExit()
    if ($p.ExitCode -ne 0) { "O Godot não conseguiu importar os modelos (código $($p.ExitCode))." } else { '' }
}

# Abre uma janela no lugar da atual. Devolve o processo, ou nulo se ela não ficou pronta.
function Open-Lab {
    if (Test-Path "$pasta\erro.txt") { Remove-Item "$pasta\erro.txt" }
    $antiga = if ($janela -and -not $janela.HasExited) { $janela.MainWindowHandle } else { [IntPtr]::Zero }
    $emUso = [Janelas]::GetForegroundWindow()
    $opcoes = @('--path', "`"$raiz`"", '--log-file', "`"$pasta\lab.log`"")
    try { $estado = Read-Text 'estado.json' | ConvertFrom-Json } catch { $estado = $null }
    if ($estado) {
        $j = @($estado.Window)
        if ($j.Count -eq 4 -and $j[2] -gt 200 -and $j[3] -gt 200) { $opcoes += '--position', "$($j[0]),$($j[1])", '--resolution', "$($j[2])x$($j[3])" }
        if ($estado.WindowMode -eq 'Maximized') { $opcoes += '--maximized' }
        if ($estado.WindowMode -in 'Fullscreen', 'ExclusiveFullscreen') { $opcoes += '--fullscreen' }
    }
    $opcoes += 'res://lab/LabApp.tscn', '--', '--ao-vivo'
    if ($antiga -ne [IntPtr]::Zero -and $emUso -ne $antiga) { $opcoes += "--foco=$emUso" }
    $opcoes += $Extra
    $p = Start-Process $godot -ArgumentList $opcoes -PassThru
    $null = $p.Handle
    $arrumada = $antiga -eq [IntPtr]::Zero
    $limite = (Get-Date).AddSeconds(45)
    while ((Get-Date) -lt $limite -and -not $p.HasExited) {
        $p.Refresh()
        $nova = $p.MainWindowHandle
        if ($antiga -ne [IntPtr]::Zero -and $nova -ne [IntPtr]::Zero) {
            if (-not $arrumada) { [Janelas]::Behind($nova, $antiga); $arrumada = $true }
            $frente = [Janelas]::GetForegroundWindow()
            if ($frente -eq $nova) { [Janelas]::Focus($emUso) } else { $emUso = $frente }
        }
        if ((Read-Text 'pronto.txt') -eq "$($p.Id)") {
            # Quem estava com o teclado no Lab continua nele.
            if ($antiga -ne [IntPtr]::Zero -and $emUso -eq $antiga) { [Janelas]::Focus($nova) }
            return $p
        }
        Start-Sleep -Milliseconds 30
    }
    if (-not $p.HasExited) { $p.Kill() }
    $null
}

function Get-OpenError {
    $erro = Read-Text 'erro.txt'
    if ($erro) { $erro } else { 'A versão nova não abriu.' }
}

Write-Host 'Preparando o Lab ao vivo...'
$foto = Get-Snapshot
$janela = $null
$erro = Invoke-Build
if (-not $erro) { $erro = Invoke-Import }
if (-not $erro) {
    $foto = Get-Snapshot
    $janela = Open-Lab
    if (-not $janela) { $erro = Get-OpenError }
}
if ($erro) {
    Write-Host "Não deu para abrir:`n$erro" -ForegroundColor Red
    Write-Host 'Vou tentar de novo assim que algum arquivo mudar.'
}
else { Write-Host 'Lab aberto. Pode deixar as duas janelas abertas; para encerrar, feche o Lab.' }

$devendo = @() # mudanças que ainda não chegaram à tela por causa de um erro
while (-not $janela -or -not $janela.HasExited) {
    Start-Sleep -Milliseconds 400
    $nova = Get-Snapshot
    if (@(Get-Changes $foto $nova).Count -eq 0) { continue }
    $nova = Wait-Quiet $nova
    $mudou = @(Get-Changes $foto $nova) + $devendo | Select-Object -Unique
    $foto = $nova
    if (-not $mudou) { continue }
    $inicio = Get-Date
    $nomes = @($mudou | ForEach-Object { Split-Path $_ -Leaf })
    Show-Notice "Atualizando: $(($nomes | Select-Object -First 3) -join ', ')$(if ($nomes.Count -gt 3) { " e mais $($nomes.Count - 3)" })"

    $erro = ''
    if ($mudou -match '\.(cs|csproj)$') { $erro = Invoke-Build }
    if (-not $erro -and ($mudou -match '\.(glb|gltf|res|png|jpg|hdr|wav|ogg|tscn|godot)$')) {
        $erro = Invoke-Import
        # O Godot regrava as texturas que extrai de cada modelo; isso não é uma mudança nova.
        $modelos = @($mudou -match '\.(glb|gltf)$' | ForEach-Object { [IO.Path]::GetFileNameWithoutExtension($_) })
        $depois = Get-Snapshot
        foreach ($arquivo in Get-Changes $foto $depois) {
            $nome = Split-Path $arquivo -Leaf
            if ($nome -match '\.(png|jpg)$' -and @($modelos | Where-Object { $nome.StartsWith("${_}_") }).Count) { $foto[$arquivo] = $depois[$arquivo] }
        }
    }
    if (-not $erro) {
        if ($janela -and $janela.HasExited) { break }
        $aberta = Open-Lab
        if ($aberta) { $janela = $aberta } else { $erro = Get-OpenError }
    }
    if ($erro) {
        $devendo = $mudou
        Show-Notice "A mudança ainda não entrou; esta é a versão anterior.`n$erro"
    }
    else {
        $devendo = @()
        Show-Notice ''
        Write-Host "$(Get-Date -Format HH:mm:ss)  Atualizado em $([int]((Get-Date) - $inicio).TotalSeconds) s"
    }
}
