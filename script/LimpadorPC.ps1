# ============================================================================
#  Limpador de PC — versão script (o motor do LimpadorPC.exe, em PowerShell)
#
#  Uso:
#     powershell -ExecutionPolicy Bypass -File .\LimpadorPC.ps1            # pergunta antes de limpar
#     powershell -ExecutionPolicy Bypass -File .\LimpadorPC.ps1 -Simular   # só mede, não apaga nada
#     powershell -ExecutionPolicy Bypass -File .\LimpadorPC.ps1 -Force     # limpa sem perguntar
#
#  Só toca nas categorias listadas. Ficheiros em uso são ignorados.
# ============================================================================

[CmdletBinding()]
param(
    [switch] $Force,
    [switch] $Simular
)

$ErrorActionPreference = 'SilentlyContinue'

$script:liberado = 0
$script:apagados = 0
$script:simular = [bool] $Simular
$script:falhas = 0

function Limpar-Pasta {
    param([string] $Caminho)

    if ([string]::IsNullOrWhiteSpace($Caminho) -or -not (Test-Path -LiteralPath $Caminho)) { return }

    Get-ChildItem -LiteralPath $Caminho -Force -Recurse -File -ErrorAction SilentlyContinue | ForEach-Object {
        $tamanho = $_.Length
        if ($script:simular) {
            $script:liberado += $tamanho
            $script:apagados++
            return
        }
        try {
            [IO.File]::SetAttributes($_.FullName, [IO.FileAttributes]::Normal)
            [IO.File]::Delete($_.FullName)
            $script:liberado += $tamanho
            $script:apagados++
        } catch {
            $script:falhas++
        }
    }

    if ($script:simular) { return }

    Get-ChildItem -LiteralPath $Caminho -Force -Recurse -Directory -ErrorAction SilentlyContinue |
        Sort-Object { $_.FullName.Length } -Descending | ForEach-Object {
            if (-not (Get-ChildItem -LiteralPath $_.FullName -Force -ErrorAction SilentlyContinue)) {
                Remove-Item -LiteralPath $_.FullName -Force -Recurse -ErrorAction SilentlyContinue
            }
        }
}

function Limpar-CachesNavegadores {
    $perfis = @(
        "$env:LOCALAPPDATA\Microsoft\Edge\User Data",
        "$env:LOCALAPPDATA\Google\Chrome\User Data",
        "$env:LOCALAPPDATA\BraveSoftware\Brave-Browser\User Data"
    )

    $pastas = @()
    foreach ($perfil in $perfis) {
        Get-ChildItem -LiteralPath $perfil -Directory -ErrorAction SilentlyContinue | ForEach-Object {
            foreach ($sub in @('Cache', 'Code Cache', 'GPUCache')) {
                $pastas += Join-Path $_.FullName $sub
            }
        }
    }
    foreach ($sub in @('Cache', 'Code Cache', 'GPUCache')) {
        $pastas += Join-Path "$env:LOCALAPPDATA\Opera Software\Opera Stable" $sub
    }

    foreach ($pasta in $pastas) { Limpar-Pasta $pasta }
}

# ------------------------------------------------------------------ contexto

$admin = ([Security.Principal.WindowsPrincipal][Security.Principal.WindowsIdentity]::GetCurrent()).IsInRole(
    [Security.Principal.WindowsBuiltInRole]::Administrator)

$alvos = @(
    'Ficheiros temporarios do utilizador',
    'Ficheiros temporarios do Windows',
    'Cache de internet (INetCache)',
    'Cache dos navegadores',
    'Relatorios de falhas (WER)',
    'Reciclagem',
    'Cache DNS'
)

Write-Host ''
Write-Host 'Limpador de PC' -ForegroundColor Cyan
Write-Host ('Modo: ' + $(if ($script:simular) { 'SIMULACAO (nada e apagado)' } else { 'limpeza real' })) -ForegroundColor Gray
Write-Host ('Administrador: ' + $(if ($admin) { 'sim' } else { 'nao' })) -ForegroundColor Gray

if (-not $script:simular) {
    Write-Host 'Vai limpar:' -ForegroundColor Gray
    foreach ($a in $alvos) { Write-Host "  - $a" }
    if (-not $admin) {
        Write-Host 'Sem privilegios de administrador: %WINDIR%\Temp e os relatorios WER podem ser ignorados.' -ForegroundColor Yellow
    }
    if (-not $Force) {
        $resposta = Read-Host 'Escreve S para continuar'
        if ($resposta -notmatch '^(s|sim)$') {
            Write-Host 'Cancelado. Nada foi apagado.' -ForegroundColor Yellow
            return
        }
    }
}

Write-Host ''

# ------------------------------------------------------------------ limpeza

Write-Host 'Ficheiros temporarios do utilizador' -ForegroundColor White
Limpar-Pasta "$env:LOCALAPPDATA\Temp"

Write-Host 'Ficheiros temporarios do Windows' -ForegroundColor White
Limpar-Pasta "$env:WINDIR\Temp"

Write-Host 'Cache de internet (INetCache)' -ForegroundColor White
Limpar-Pasta "$env:LOCALAPPDATA\Microsoft\Windows\INetCache"

Write-Host 'Cache dos navegadores' -ForegroundColor White
Limpar-CachesNavegadores

Write-Host 'Relatorios de falhas (WER)' -ForegroundColor White
Limpar-Pasta "$env:LOCALAPPDATA\CrashDumps"
Limpar-Pasta "$env:ProgramData\Microsoft\Windows\WER\ReportQueue"
Limpar-Pasta "$env:ProgramData\Microsoft\Windows\WER\ReportArchive"

Write-Host 'Reciclagem' -ForegroundColor White
if ($script:simular) {
    $lixo = 0
    foreach ($unidade in (Get-PSDrive -PSProvider FileSystem | Where-Object { $_.Name -match '^[A-Z]$' })) {
        $lixo += (Get-ChildItem -LiteralPath (Join-Path $unidade.Root '$Recycle.Bin') -Force -Recurse -File -ErrorAction SilentlyContinue |
                  Measure-Object -Property Length -Sum).Sum
    }
    $script:liberado += [long] $lixo
    Write-Host ('  ~{0:N1} MB na lixeira' -f ($lixo / 1MB)) -ForegroundColor DarkGray
} else {
    Clear-RecycleBin -Force -ErrorAction SilentlyContinue
}

Write-Host 'Cache DNS' -ForegroundColor White
if (-not $script:simular) { ipconfig /flushdns | Out-Null }

# ------------------------------------------------------------------ resumo

Write-Host ''
if ($script:simular) {
    Write-Host ('Seria libertado: {0:N1} MB em {1} ficheiro(s)' -f ($script:liberado / 1MB), $script:apagados) -ForegroundColor Green
} else {
    Write-Host ('Ficheiros apagados: {0}' -f $script:apagados) -ForegroundColor Green
    Write-Host ('Espaco libertado: {0:N1} MB' -f ($script:liberado / 1MB)) -ForegroundColor Green
    if ($script:falhas -gt 0) {
        Write-Host ('Ignorados (em uso ou sem permissao): {0}' -f $script:falhas) -ForegroundColor DarkGray
    }
}
Write-Host 'Concluido.' -ForegroundColor Cyan
