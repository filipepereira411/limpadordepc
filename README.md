# Limpador de PC

Limpeza segura de ficheiros temporários e caches no Windows 10/11.
Duas versões que fazem o mesmo, cada uma à sua maneira.

## Estrutura

```
limpadordepc\
├── limpadordepc.html              ← abre no browser (duplo clique)
├── LimpadorPC.exe                 ← aplicação nativa (duplo clique)
├── script\LimpadorPC.ps1          ← motor em PowerShell, para linha de comandos
├── fonte\                         ← código do EXE
│   ├── LimpadorPC.cs
│   ├── app.manifest
│   └── build.ps1
└── README.md
```

| Ficheiro | O que é | Precisa de |
| --- | --- | --- |
| `limpadordepc.html` | Página que se abre no browser: escolhes as categorias e ela **gera** o script PowerShell equivalente (copiar ou descarregar) | qualquer browser |
| `LimpadorPC.exe` | Aplicação nativa (WinForms), analisa tamanhos, mostra o que vai apagar e limpa com confirmação | nada — duplo clique |
| `script\LimpadorPC.ps1` | O motor em PowerShell | PowerShell 5.1 |
| `fonte\` | Fonte do EXE e script de compilação | `csc.exe` do .NET Framework (já vem no Windows) |

> O browser não pode apagar ficheiros do sistema. Por isso a página HTML gera o script em vez
> de limpar diretamente — a limpeza real é feita pelo `.exe` ou pelo `.ps1`.

## Uso

**EXE:** duplo clique. Opcionalmente `Reiniciar como administrador` para incluir
`%WINDIR%\Temp`, relatórios WER, Windows Update, Prefetch e registos CBS/DISM.

> Neste PC não existe conta de administrador ativa — ver `..\admin-local\LEIA-ME.md`.
> Sem admin, essas categorias ficam desativadas, mas a limpeza normal funciona.

**Script:**

```powershell
powershell -ExecutionPolicy Bypass -File .\script\LimpadorPC.ps1            # pergunta antes de limpar
powershell -ExecutionPolicy Bypass -File .\script\LimpadorPC.ps1 -Simular   # só mede, não apaga
powershell -ExecutionPolicy Bypass -File .\script\LimpadorPC.ps1 -Force     # sem perguntas
```

**HTML:** abre `limpadordepc.html`, escolhe as categorias, `Copiar script` ou `Descarregar .ps1`.
Se o `.ps1` vier da internet, desbloqueia primeiro: `Unblock-File .\limpar-pc.ps1`.

## O que é limpo

Selecionadas por predefinição:

- `%LOCALAPPDATA%\Temp` — temporários do utilizador
- `%WINDIR%\Temp` — temporários do Windows (admin)
- `%LOCALAPPDATA%\Microsoft\Windows\INetCache` — cache de internet
- Cache de Edge, Chrome, Brave e Opera, em todos os perfis (`Cache`, `Code Cache`, `GPUCache`)
- Relatórios de falhas: `CrashDumps` e `WER\ReportQueue` / `ReportArchive` (admin)
- Reciclagem (`SHEmptyRecycleBin` / `Clear-RecycleBin`)
- Cache DNS (`ipconfig /flushdns`)

Opcionais (desmarcadas): cache do Windows Update, `Prefetch`, registos `CBS`/`DISM`.

## Segurança

- Só atua dentro das pastas listadas; nada fora é tocado.
- Ficheiros em uso por outros programas são ignorados, nunca forçados.
- Não mexe em `C:\Windows\System32`, no registo, em drivers, em `Downloads` nem em documentos.
- Antes de apagar, o EXE pede confirmação e mostra o total estimado.
- Cada limpeza fica registada em `%LOCALAPPDATA%\LimpadorPC\limpeza-AAAAMMDD-HHMMSS.log`.
- O EXE não pede administrador ao arrancar (manifest `asInvoker`); a elevação é sempre uma
  escolha explícita do utilizador.

Recomendações: fecha os navegadores antes de limpar caches de browser; o Windows recria
`Prefetch` e `%WINDIR%\Temp` automaticamente.

## Compilar

```powershell
powershell -ExecutionPolicy Bypass -File .\fonte\build.ps1
```

Gera `LimpadorPC.exe` na raiz do projeto (~26 KB, `winexe`, sem dependências externas, apenas
.NET Framework 4.x incluído no Windows). Não precisa de Visual Studio, .NET SDK nem internet.

## Alterar categorias

- **EXE:** `ConstruirAlvos()` em `fonte\LimpadorPC.cs` (nome, caminho, `admin`, `recomendado`).
- **HTML:** array `CATEGORIAS` no fim de `limpadordepc.html`, com o bloco PowerShell de cada item.
