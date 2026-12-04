# Diagnósticos do Kagero HD Millennia

## Uso

Abra **Sistema > Configurações > Diagnósticos**, durante a execução do jogo.
Ative **Registrar desempenho nesta sessão** para coletar medições. O perfilador
detalhado também pode ser aberto com **Shift+P**; ele conserva a interface técnica
herdada, incluindo exportação CSV e sondagem opcional de funções.

**Exportar relatório de diagnóstico** grava um JSON local e mostra seu caminho.
O botão funciona mesmo com a medição desligada; nesse caso pode não haver
amostras de desempenho. A preferência de coleta vale apenas para a sessão.
Nenhum arquivo é enviado automaticamente.

Os relatórios de falhas continuam ativos sem precisar ligar a medição. Uma
exceção que chega à entrada do jogo agora grava o relatório e abre a tela de
falha do runtime quando a janela ainda funciona. O launcher também preserva
falhas anteriores à entrada do jogo, incluindo inicialização e compilação.

## Arquivos

Os caminhos abaixo ficam no diretório de dados do launcher: `%LOCALAPPDATA%\KageroHDMillennia`
no Windows e `$XDG_DATA_HOME/kagero-hd-millennia` ou `~/.local/share/kagero-hd-millennia`
no Linux. `KAGEROHDMILLENNIA_DATA` permite escolher outro diretório. Na execução
de desenvolvimento por `Deception.csproj`, é usado o diretório de trabalho.

| Arquivo | Conteúdo e retenção |
|---|---|
| `diagnostics/launch-latest.json` | Até 32 etapas da inicialização atual; substituído atomicamente. |
| `diagnostics/session-latest.json` | Até 60 amostras recentes; atualizado a cada 5 s, quando já existem medições. |
| `diagnostics/session-<data>-<id>.json` | Exportação manual. Cada exportação tem um nome próprio. |
| `crashes/<data>-<tipo>.log` | Exceção, pilha, contexto do runtime e do Kagero. O runtime conserva os 20 relatórios mais recentes e limita a 12 por processo. |

O histórico publica aproximadamente uma amostra por segundo enquanto há quadros
e a coleta está ativa. O relógio e os percentis vêm dos quadros medidos, não do
intervalo do gravador em disco. Uma pausa ou travamento pode deixar a última
amostra antiga; `latestSampleAgeMs` e `recording` explicitam essa condição.

O JSON inclui versão/commit, sistema, arquitetura, memória do processo, backend
gráfico, dispositivo de áudio realmente aberto e medições. Não copia saves,
imagem de disco, código recompilado ou memória do jogo. O log de falha inclui
também as últimas linhas do console, que podem conter caminhos locais.
Um dump de RAM só é criado se `KAGEROHDMILLENNIA_CRASH_RAM=1` for definido;
ele é separado dos JSONs e deve permanecer local, fora do repositório.

## Interpretação das medições

| Campo | Significado |
|---|---|
| `frames.fps` | Limites de quadro registrados pelo perfilador por segundo. Não mede a frequência da lógica do jogo nem necessariamente cada varredura do monitor. |
| `averageMs`, `p95Ms`, `p99Ms`, `maxMs` | Distribuição da duração dos quadros na janela recente, limitada a 600 quadros. Percentis pelo método de ordem mais próxima. |
| `workMs` | Tempo decorrido fora das esperas e trocas de buffer que o perfilador identifica. Pode incluir espera ainda não classificada; não equivale ao consumo efetivo de CPU. |
| `waitMs`, `swapMs` | Esperas identificadas e tempo bloqueado na troca de buffer/driver. `swapMs` não é tempo de execução da GPU. |
| `processCpuPercent` | Tempo de CPU de todas as threads dividido pelo tempo decorrido e pelo número de processadores lógicos disponíveis. `intervalSeconds` informa o intervalo. |
| `gpuMs`, `gpuFrames` | Média dos passes com queries concluídas e quantidade de quadros utilizados. Resultado pendente, quadro sem presents ou backend sem timer produz ausência de medição (`null`), não zero. |
| `gpuQueriesDropped` | Total de queries descartadas pelo runtime; ajuda a identificar medições incompletas. |
| `gcMs`, `jitMs`, `allocatedBytes` | Pausas de GC, tempo de JIT e alocações registrados pelo perfilador no intervalo dos quadros. |
| `audioUnderruns*`, `audioStalls*` | Filas de áudio esvaziadas e reinícios da reprodução: totais e diferenças desde a amostra anterior. Não são medições da latência até o alto-falante. |
| `overlay` | Último overlay anunciado como carregado pelo runtime. Não identifica por si só sala, capítulo ou uma partida em andamento. |

A medição de GPU cobre os passes instrumentados existentes. Interface, todas as
transferências de VRAM e outros comandos não instrumentados podem ficar fora
do total. O tempo é lido sem bloquear esperando a GPU, por isso alguns quadros
ainda estão pendentes quando uma amostra é publicada.

## Inicialização e carregamento

O launcher mede `runtime-initialize`, `disc-selection`, `build-key`, `recompile`
e `compile`. `build-cache-hit` registra o reaproveitamento do jogo compilado;
`game-entry` marca a transferência para sua entrada. O relógio começa quando o
diagnóstico do launcher é instalado, depois de preparar o diretório de dados.
`disc-selection` inclui o tempo que o usuário leva para escolher uma imagem.

`finished` indica uma operação encerrada, inclusive se lançou uma exceção.
Nesse caso há também uma marca `failed` e um relatório de falha. A exportação do
jogo só incorpora tempos do launcher escritos pelo processo atual; um arquivo
de uma sessão anterior não é reutilizado como medição desta inicialização.

Isso mede a preparação e a entrada no jogo. Duração de carregamento de cada
sala e decomposição do streaming do CD ainda exigem pontos de medição próprios.

## Ambiente e reprodução

```powershell
$env:KAGEROHDMILLENNIA_PROFILE = '1'
$env:KAGEROHDMILLENNIA_DATA = 'C:\Jogos\Kagero\teste-diagnostico'
.\KageroHDMillennia.exe
```

| Variável | Uso |
|---|---|
| `KAGEROHDMILLENNIA_PROFILE=1` | Coleta desde a entrada do jogo e resumo no console a cada 5 s. `panel` também abre o perfilador. |
| `KAGEROHDMILLENNIA_PROFILE_OUT=<arquivo.csv>` | CSV por quadro; coleta extensa pode gerar um arquivo grande. |
| `KAGEROHDMILLENNIA_PROFILE_SPIKE=<ms>` | Imprime quadros que excedem o limiar de trabalho identificado. |
| `KAGEROHDMILLENNIA_PROFILE_FUNCS=main:8001441C` | Sondagem explícita de uma função. Nenhuma tabela de estágios de King's Field é instalada. |
| `KAGEROHDMILLENNIA_HANG=<segundos>` | Limite do detector de ausência de quadros; padrão 15, zero desliga. Valores negativos ou não finitos são ignorados. |
| `KAGEROHDMILLENNIA_CRASH_RAM=1` | Inclui RAM em um arquivo separado ao registrar falhas. Desligado por padrão. |
| `KAGEROHDMILLENNIA_LOG=<canais>` | Seleciona os canais do runtime. `KF2_LOG` continua como alternativa compatível. |

## Verificação automatizada

```powershell
dotnet run --project tests/Kagero.Diagnostics.Tests -c Release -- <pasta-temporaria>
python -m unittest discover -s scripts/tests -p 'test_verify_package.py' -v
```

O primeiro comando executa nove verificações sem disco e sem GPU: estatísticas,
registro idempotente/tradução, eventos reais do perfilador, resultados de GPU e
áudio simulados, histórico limitado, falha fatal, exportação e erro de escrita,
tempos/erros de inicialização, preferências de imagem e propagação do código de
saída da entrada do jogo. Os casos relacionados ficam agrupados nas nove verificações. As falhas são
criadas em diretórios temporários, sem interromper uma partida do usuário.

O CI executa essas verificações em Windows e Linux antes de produzir os pacotes.
A validação com o disco do jogador e os limites de aceitação estão no
[roteiro do fork](KAGERO-HD-ROADMAP.md).

O objeto `graphics` no JSON registra a escala de renderização, cor em 24 bits,
suavização de texturas/vídeos e suporte do backend ao filtro de texturas.
Uma preferência ativada sem suporte não deve ser interpretada como filtro ativo.
