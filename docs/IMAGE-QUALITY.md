# Qualidade da imagem no Kagero

A tela de título e os vídeos usam arte de baixa resolução do disco. Uma janela
maior e uma escala de renderização alta ampliam essa arte; não acrescentam os
detalhes que uma textura ou um vídeo HD teria. O quadriculado pode vir tanto do
dithering produzido pelo renderizador quanto do padrão já gravado na imagem.

## Controles disponíveis

Em **Sistema > Configurações > Vídeo**, junto da escala de renderização:

| Opção | Efeito | Disponibilidade |
|---|---|---|
| Cor em 24 bits (menos quadriculado) | Preserva os oito bits por canal do sombreamento, sem a quantização e o dithering de saída em 15 bits. | OpenGL 4.5, 3.3 e 2.1. |
| Suavizar texturas ampliadas | Interpola as cores decodificadas de texturas ampliadas, dentro dos limites conhecidos de cada polígono ou sprite. | OpenGL 4.5 e 3.3; desabilitada na interface em 2.1. |
| Suavizar vídeos | Interpola os pixels RGB24 depois da decodificação. | OpenGL 4.5, 3.3 e 2.1. |

As três preferências começam ativadas no fork e podem ser alteradas durante a
partida. Para comparar com a aparência anterior, desative as três. São guardadas
em `interface.ini`, pelas chaves `TrueColor`, `SmoothTextures` e `SmoothMovies`.
A seleção do backend OpenGL continua exigindo reinício.

A filtragem de texturas pode deixar letras menos nítidas. Ela preserva a decisão
original de transparência de cada texel, portanto não elimina os degraus da
silhueta de todas as letras ou sprites. Texturas sem limites conhecidos, sprites
que atravessam a borda da página e certos caminhos especiais conservam sua
amostragem anterior. Texturas de substituição já usam o filtro próprio.

O filtro atua nas texturas, sem reduzir o quadro 3D renderizado à resolução do
PS1. Mipmaps e anisotropia continuam tratando texturas pequenas ou vistas de
lado. Os vídeos são filtrados depois de reconstruir cada cor: interpolar os
valores empacotados da VRAM diretamente produziria cores incorretas.

## Limites e validação

Essas opções reduzem alguns artefatos de apresentação. Não removem todo dithering
já presente na arte, não restauram informação perdida e não constituem um pacote
HD. Uma tela inicial realmente mais detalhada exige uma nova arte e a substituição
dos elementos correspondentes, incluindo logotipo e textos. Essa parte integra
o trabalho de recursos e interface do [roteiro](KAGERO-HD-ROADMAP.md).

Os [relatórios de diagnóstico](DIAGNOSTICS.md) registram a escala, as preferências
e a disponibilidade da suavização de texturas. Os testes sem GPU conferem os
padrões e a leitura das preferências desativadas; o CI compila e liga os shaders.
A aceitação visual precisa comparar a mesma tela, com a mesma escala e opções,
especialmente rosto, letras, transparências e divisões entre blocos da imagem.
O agente não captura a janela do jogo; a revisão visual é feita pelo usuário.
