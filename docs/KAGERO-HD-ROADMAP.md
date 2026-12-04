# Kagero HD Millennia — ordem de implementação

Atualizado em 04/12/2026. Fork de `dannyowelch/deception2-recomp`, baseado no
commit `fca035979`. Desenvolvimento em `astec10/deception2-recomp`, branch
`kagero-hd/integration`.

A dificuldade estima o trabalho técnico e o risco de regressão. Dentro de cada
faixa, a ordem favorece mudanças que preparam as seguintes. A campanha completa
continua sendo um critério de aceitação, mesmo enquanto as melhorias são pequenas.

## Primeira etapa

| Ordem | Melhoria | Dificuldade | Situação |
|---|---|---|---|
| 1 | Identificar as opções de vídeo e mostrar a opção ativa | Baixa | Implementada. Automático, OpenGL 4.5, 3.3 e 2.1. Troca após reiniciar. |
| 2 | Selecionar a saída de áudio | Baixa | Implementada. Enumeração OpenAL, preferência persistida e retorno ao dispositivo padrão se o escolhido não abrir. |
| 3 | Completar a tradução das configurações para PT-BR | Baixa | Implementada para as configurações comuns e os controles gráficos do jogo. Revisão visual pendente. |
| 4 | Identificar o fork no aplicativo, nos dados e nas atualizações | Baixa | Nome, diretórios, pacote, instalador e repositório ajustados. Arte original do ícone e primeira versão publicada ainda pendentes. |

Os arquivos do projeto privado Kagero e a tradução R09 continuam locais.
Esta etapa não incorpora modelos, texturas ou áudio novos ao jogo. Os pacotes
contêm código e configuração; a compilação do jogo usa o disco do jogador.

## Etapas seguintes

| Ordem | Melhoria | Dificuldade | Dependência ou principal cuidado |
|---|---|---|---|
| 5 | Automatizar builds e validações em Windows e Linux | Média | Concluída. CI aprovado nos dois sistemas, com ZIP/instalador Windows, AppImage Linux e relatórios disponíveis nos artefatos. |
| 6 | Diagnóstico de desempenho e relatório de falhas | Média | Implementada: CPU do processo, quadros, passes da GPU, áudio, tempos de inicialização, exportação e falhas. Carregamento por sala ainda exige instrumentação específica. |
| 7 | Melhorar cópias e recuperação de saves | Média | Aproveitar o mecanismo existente e validar recuperação. |
| 8 | Perfis de teclado, mouse e controle | Média | Preservar os perfis diferentes de caminhada e menus. |
| 9 | Modo noturno e compressão de áudio | Média | Controle opcional no sinal final, com verificação de clipping. |
| 10 | Importação do disco e preparação para uso offline | Média | Importar e verificar todos os dados necessários localmente. |
| 11 | Primeiro pacote de texturas da Millennia | Média | Mapear materiais e testar substituição reversível. |
| 12 | Corrigir inicialização e reinício | Alta | Investigar a falha de hard reset e testar partidas repetidas. |
| 13 | Tela inicial com continuar e gerenciamento de saves | Alta | Reconhecer estados reais do jogo e compatibilidade dos cartões. |
| 14 | Reduzir latência e melhorar sincronização de áudio | Alta | Medir underruns, buffers e relógios sem alterar o ritmo do jogo. |
| 15 | Reconectar ou trocar a saída de áudio durante o jogo | Alta | Recriar contexto e fila sem perder o mixer nem bloquear a partida. |
| 16 | Gerenciar mods e conflitos | Alta | Dependências, ordem de carregamento, desativação e recuperação. |
| 17 | Áudio restaurado e falas em PT-BR | Alta | Catálogo de eventos, pontos de loop e substituição sincronizada. |
| 18 | Controles e câmera mais adequados ao PC | Alta | Separar navegação, planejamento, movimento e câmera. |
| 19 | Interface do jogo em alta resolução | Alta | Textos, coordenadas, fontes e escalas do jogo original. |
| 20 | Acessibilidade | Alta | Legendas, legibilidade, opções visuais e remapeamento por ação. |
| 21 | Canais separados de música, efeitos e vozes | Muito alta | Identificar os eventos antes de misturarem no áudio do PS1. |
| 22 | Separar o renderizador das interfaces OpenGL | Muito alta | Abstrair janela, interface, texturas, comandos e sincronização. |
| 23 | Widescreen real | Muito alta | Corrigir projeção, visibilidade, menus e enquadramento. |
| 24 | Modelos e animações HD | Muito alta | Compatibilizar rig, animações, colisão e dados do jogo. |
| 25 | Renderizador Vulkan | Muito alta | Depende da etapa 22 e de testes de equivalência. |
| 26 | Renderizador Direct3D 11, opcional | Muito alta | Depende da etapa 22; avaliar necessidade frente ao OpenGL. |
| 27 | Renderizador Direct3D 12, opcional | Muito alta | Depende da etapa 22 e exige sincronização explícita. |
| 28 | FPS elevados com lógica independente | Muito alta | Separar simulação, animação, entrada e apresentação. |
| 29 | Áudio espacial | Muito alta | Depende da etapa 21 e das posições e eventos do jogo. |
| 30 | Arquivos nativos e execução sem acessar a imagem do disco | Muito alta | Novo carregador de recursos, índices, streaming e equivalência de dados. |
| 31 | Validar campanha completa e compatibilidade entre plataformas | Muito alta | Progressão, finais, saves, dispositivos e configurações gráficas. |

## Validação da primeira etapa

- Launcher Release e publicação autossuficiente `win-x64` compilados localmente.
  O build limpo apresentou quatro avisos já existentes no renderizador e nenhum erro.
- Preferência de áudio salva e recarregada, mantendo volume, mute e campos extras
  de configurações anteriores. Dispositivo padrão, saída Realtek selecionada e
  dispositivo inexistente com retorno ao padrão passaram no Windows.
- 146 chaves de configurações, menus e textos comuns resolveram em PT-BR.
  As 13 chaves específicas de gráficos foram adicionadas em en, pt-BR e es-419;
  a troca de idioma foi exercitada sem reinicializar o processo de verificação.
- Endereço de atualizações, título, prefixo de ambiente e diretórios conferidos.
  Cópia de arquivos ausentes, preservação de destino existente e repetição sem
  novas cópias verificadas com arquivos de teste.
- O manifesto da publicação corresponde aos 49 arquivos de fontes e configuração.
  A publicação não contém disco, save nem `Deception.dll` gerada do jogo.
- Inicialização real com o launcher alterado e a tradução R09: recompilação em
  2,855 s e compilação em 59,390 s. O modo Automático selecionou OpenGL 4.5;
  a saída Realtek foi aberta e a introdução apresentou quadros RGB24 320×240,
  chegando ao quadro 619 antes de encerrar o processo de teste.
- A reinicialização reutilizou o jogo compilado, selecionou OpenGL 3.3 e retornou
  ao dispositivo padrão diante de uma saída inexistente. A introdução chegou ao
  quadro 318 durante os 22 s observados, sem timeout de CD ou relatório de travamento.
- O executável de entrada do pacote Windows (`KageroHDMillennia.exe`) compilou
  com o nome, ícone e executável filho esperados. A sintaxe dos scripts de
  empacotamento PowerShell e Bash foi validada.
- A apresentação visual, a audição e uma campanha completa ainda não foram revisadas.

As verificações locais acima não representam CI remoto, teste de instalador,
execução em Linux ou publicação de uma versão. A arte do ícone permanece a do
upstream. Não há suporte implementado a Vulkan ou Direct3D nesta etapa.

## Validação da etapa 5

- Workflow `ci` ampliado para Windows e Linux; Actions ativado no fork.
- Nove testes de regressão das regras de empacotamento passaram localmente.
- ZIP Windows autossuficiente compilado e conferido: versão `0.1.1`, base
  `91af87e3c`, manifesto com 49 arquivos, conteúdo do ZIP igual ao diretório
  validado, sem disco, saves ou DLL gerada do jogo.
- O launcher do pacote reconheceu e ignorou uma fonte C# fora do manifesto,
  usando um diretório temporário de dados. Essa verificação não executa o jogo.
- [CI remoto #1](https://github.com/astec10/deception2-recomp/actions/runs/47261297901)
  aprovado para o commit `9969e643e`: os jobs `shaders`, `package-windows` e
  `package-linux` terminaram com sucesso. Os nove testes passaram nos dois
  sistemas, assim como o manifesto de 49 arquivos e a exclusão de fontes antigas.
- O runner Windows gerou o ZIP e o instalador Inno Setup; o ZIP passou na
  comparação de todos os arquivos. O runner Linux gerou o AppImage, extraiu seu
  conteúdo e validou os arquivos extraídos. Relatórios JSON e logs foram enviados
  junto dos artefatos. Inno Setup não foi necessário na máquina local.
- Os quatro avisos já existentes no renderizador permanecem. O Actions também
  informou a execução das actions herdadas de Node 20 em Node 24; nenhum desses
  avisos impediu os três jobs de concluir.

O fork remoto ainda não tem tags de versão, então essa execução usou o fallback
documentado `0.0.0`, com o commit de integração do PR `39f9b35d2` no binário.
O checkout local possui as tags herdadas do upstream e produziu `0.1.1`.
Nenhuma tag ou release foi publicada nesta etapa. Quando houver uma tag de
versão no fork, o CI usará a mesma regra de versão já aplicada pelo launcher.

Os pacotes de teste ficam nos artefatos do Actions por 14 dias. A geração e a
inspeção dos pacotes não comprovam instalação/desinstalação nem uma campanha
jogável em Linux. Detalhes e comandos em [PACKAGING.md](PACKAGING.md).

## Etapa 6 e ajuste da imagem

- A página **Diagnósticos** registra uma janela de 60 amostras, exporta JSON e
  abre o perfilador existente. O arquivo automático é atualizado a cada 5 s
  enquanto há amostras. Os relatórios ficam locais e o dump de RAM começa desligado.
- Os tempos do launcher distinguem inicialização, seleção do disco, chave do
  cache, recompilação e compilação. Falhas guardam a etapa e o contexto disponível;
  o launcher agora preserva o código de saída da entrada do jogo.
- Resultados de GPU ausentes permanecem desconhecidos; quadros sem consultas
  emitidas não entram na média como zero. CPU do processo e tempo de parede fora
  das esperas identificadas são medidas diferentes. O último overlay carregado
  não identifica, sozinho, a sala ou a fase atual.
- Nove verificações de diagnósticos e preferências passaram localmente sem disco
  ou GPU. Outros nove testes conferiram as regras dos pacotes, incluindo a
  rejeição de relatórios locais de diagnóstico e falhas no conteúdo distribuído.
- A publicação autossuficiente Windows compilou com os quatro avisos já
  existentes. O manifesto passa a incluir `Diagnostics.cs`: 50 arquivos de
  fontes e configuração, conferidos também nos dois pacotes em CI.
- O relato de imagem pixelada motivou três controles de vídeo: cor em 24 bits,
  suavização de texturas ampliadas e suavização de vídeos. Começam ativados e
  podem ser desligados individualmente. A interpolação das texturas exige
  OpenGL 3.3/4.5; o filtro RGB24 e a cor em 24 bits também funcionam no caminho 2.1.
- Na execução real Windows com R09 e OpenGL 4.5, recompilar levou 2,732 s e
  compilar levou 58,941 s. Foram observados 129 s sem relatório de falha. O
  relatório confirmou os três controles ativos, escala interna 8 e apresentação
  contínua depois do vídeo. A última amostra teve 30,00 quadros/s, p99 de 33,38 ms,
  CPU do processo de 3,65% normalizada e 7,77 ms nos passes medidos da GPU.
- A saída de áudio abriu em 48 kHz. Houve uma fila esvaziada e um reinício durante
  a inicialização; a última amostra registrou zero novos eventos. Isso é uma
  observação do trecho testado, não uma garantia de áudio sem interrupções.
- Reinícios em OpenGL 3.3 e 2.1 reutilizaram a compilação, entregando a execução
  à entrada do jogo em 1,32 s e 1,28 s após instalar o relógio do launcher.
  Ambos chegaram à apresentação contínua, sem relatório de falha, com cerca de
  30 quadros/s na última amostra. A preferência de áudio inexistente retornou
  ao dispositivo padrão, que o relatório identificou corretamente. Em 2.1, o
  relatório indicou que a suavização de texturas não é suportada.
- [CI remoto #3](https://github.com/astec10/deception2-recomp/actions/runs/47427155699)
  aprovado para `ad43bb745`: 22 estágios GLSL e 15 programas verificados com
  glslang; nove testes de diagnósticos e nove de empacotamento em cada sistema;
  ZIP e instalador Windows e AppImage Linux produzidos. Os pacotes carregam
  `0.0.0+8128e90ce`, o commit de integração do PR usado pelo Actions.
- O ZIP Windows desse CI foi baixado, conferido pelo SHA-256 do artefato,
  extraído e novamente validado localmente: 50 arquivos de fontes/configuração,
  sem disco, saves, DLL do jogo gerada ou relatórios locais. Os bytes de todos
  os arquivos extraídos correspondem ao ZIP. Isso não é teste de instalação.

Os detalhes e limites estão em [DIAGNOSTICS.md](DIAGNOSTICS.md) e
[IMAGE-QUALITY.md](IMAGE-QUALITY.md). Filtragem não reconstrói arte HD nem remove
todo padrão gravado nas texturas. A comparação visual da mesma tela e a audição
continuam pendentes; os testes automatizados não as substituem. Também não foram
provocados travamentos reais do jogo para testar o watchdog de ponta a ponta.
O aviso herdado de falha ao anexar o hook `PrimHeap` permanece nos testes de
inicialização; a opção de paredes mais detalhadas ainda exige validação própria.
O próximo item numerado é cópia e recuperação de saves (etapa 7).

## Compatibilidade preservada durante a identificação do fork

Os testes detectaram uma regressão causada pela mudança de `Runtime.AppId`.
O port usava o nome `deception2` para selecionar nove condições de leitura do CD
e uma condição do dispatcher. Com o identificador do fork, essas correções
ficavam desativadas e a introdução entrava em repetidos timeouts `CdlSetloc`.

`Runtime.CompatibilityId` agora mantém o perfil do jogo separado da identidade
da aplicação. O launcher e a entrada de desenvolvimento usam o perfil
`deception2` e o identificador de aplicativo `kagero-hd-millennia`. Chamadores
que não definem um perfil continuam seguindo seu `AppId`. A investigação não
justificou fixar uma versão anterior do .NET nem modificar os dados do disco.
