# VibranceCM

Aplicativo para Windows, no estilo do VibranceGUI, que muda a **vibrância digital** (NVIDIA) ou a **saturação** (AMD) da tela quando um jogo vai para o primeiro plano e volta ao valor do Windows quando você sai dele.

## Funcionalidades

- Detecta GPU **NVIDIA** (NVAPI) ou **AMD** (ADL).
- Vibrância padrão para o Windows e uma vibrância própria para cada jogo.
- Troca automática quando o jogo ganha ou perde o foco (`SetWinEventHook`), mais uma verificação a cada 2 s caso o driver resete o valor.
- Opção de aplicar só no monitor onde o jogo está.
- **Resolução por jogo** (por exemplo, 1280×960 esticado): a troca é feita só no monitor do jogo e a resolução original volta quando você sai dele. A troca é temporária e nunca altera a resolução salva no Windows. Funciona até sem GPU NVIDIA/AMD.
- **Adicionar a partir de um programa aberto**: lista os programas com janela, com ícone e caminho.
- Aviso quando os drivers da NVIDIA e da AMD estão instalados ao mesmo tempo. O app continua funcionando, porque notebooks com GPU integrada AMD e dedicada NVIDIA têm os dois drivers de propósito.
- Ícone na bandeja com Abrir / Pausar / Sair. Fechar a janela só a esconde.
- Iniciar com o Windows (chave `Run` do usuário) e iniciar minimizado.
- Uma única instância: abrir o `.exe` de novo mostra a janela que já está rodando.
- Ao sair, todos os monitores voltam para a vibrância e a resolução do Windows.

## Anti-cheat

O VibranceCM não lê nem escreve na memória de jogos, não injeta nada e não desenha overlay. A vibrância é alterada no driver de vídeo, como faz o painel da NVIDIA/AMD.

Para saber qual jogo está na frente, o app usa **só o nome do `.exe`**, tirado da lista de processos do Windows. Ele **não abre o processo do jogo** durante o monitoramento. O caminho completo dos programas só é lido quando você abre a lista "Adicionar de um programa aberto", e mesmo assim com o acesso mínimo do Windows.

Ainda assim, nenhum fornecedor de anti-cheat publica o que monitora, então não existe garantia. Alguns campeonatos também proíbem qualquer software externo que altere a imagem.

## Escala de vibrância

A interface usa uma porcentagem que não depende do fabricante: **50% = padrão do driver** e **100% = máximo**, como no painel da NVIDIA.

| GPU    | Valor cru do driver       | 0%  | 50% | 100% |
|--------|---------------------------|-----|-----|------|
| NVIDIA | DVC 0–63                  | 0*  | 0   | 63   |
| AMD    | Saturação 0–200 (padrão 100) | 0 | 100 | 200  |

\* A API de DVC legada da NVIDIA não desce abaixo do padrão, então valores abaixo de 50% ficam iguais a 50%.

## Estrutura

```
src/VibranceCM.Core/        Biblioteca sem interface
  Gpu/                      IVibranceProvider, VibranceRange, fábrica
  Gpu/Nvidia/               NVAPI via nvapi_QueryInterface
  Gpu/Amd/                  ADL (atiadlxx.dll)
  Display/                  DisplayMode, DisplayModeService (resolução por jogo)
  Monitoring/               ForegroundWatcher, RunningApps, ProcessNames
  Settings/                 AppSettings, SettingsStore (JSON), RuleMatcher
  VibranceController.cs     Decide e aplica a vibrância e a resolução de cada monitor
src/VibranceCM/             App WinForms (janela, bandeja, editor de regras)
tests/VibranceCM.Tests/     Testes xUnit com GPU falsa
```

As configurações ficam em `%APPDATA%\VibranceCM\settings.json`.

## Compilar e rodar

É preciso ter o .NET SDK 8 ou mais novo.

```powershell
dotnet build
```

```powershell
dotnet test
```

```powershell
dotnet run --project src/VibranceCM
```

Para gerar um `.exe` único:

```powershell
dotnet publish src/VibranceCM -c Release -p:PublishSingleFile=true --self-contained true -o publish
```

## Limitações conhecidas e próximos passos

- Só foi testado em uma máquina sem GPU NVIDIA/AMD: as chamadas reais à NVAPI e à ADL ainda precisam ser validadas em hardware.
- NVIDIA: usar `NvAPI_GetDVCInfoEx`/`SetDVCLevelEx` para permitir valores abaixo de 50%.
- AMD: a ADL está sendo substituída pela ADLX; drivers futuros podem exigir um provedor ADLX.
- Ideias: opção "só em tela cheia", atalho de teclado para pausar e aviso de atualização.
