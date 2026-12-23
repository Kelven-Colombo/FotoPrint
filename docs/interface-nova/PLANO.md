# Interface nova do FotoPrint: proposta

> Depois do primeiro teste (22/12/2026) o dono mudou alguns pontos: aba Posição separada, ferramentas da foto na barra de cima no lugar do
> Procurar, medida editável na lista, "Layout da folha" e botões em cada página. Vale o que está em `docs/HISTORICO.md` e na especificação.

Situação: **aprovada e feita em 22/12/2026**; falta o teste no uso, na loja (etapa 6). Modelo clicável: `modelo.html`, nesta pasta (abre no navegador).
Cores, cantos e ícones continuam os do `VISUAL.md`. Muda onde cada coisa fica.

## O que pesa hoje
| Problema | Na tela |
|---|---|
| Barra de cima cheia | 20 botões; 9 são da foto e ficam apagados na maior parte do tempo |
| Lista de fotos pesada | 7 controles por foto; cabem 3 fotos e meia numa tela de 1000 px de altura |
| Mesma ferramenta em vários lugares | Recortar a foto: lista, barra de cima, barra da foto, botão direito e duplo clique |
| Nomes que se confundem | "Recortar" é cortar a foto, é Ctrl+X e é a aba da Silhouette; a tesoura aparece em 4 funções |
| Opções dentro de opções | Fotos → Livre / Prontos / Medida / Por Quantidade; Pôster tem 3 escolhas seguidas |
| Botão direito longo | mais de 20 linhas com uma foto selecionada |

## A ideia
A tela segue a ordem do trabalho, da esquerda para a direita:

**1. O que vou fazer** (trilho) → **2. Com quais fotos** (lista) → **3. Conferir e mexer** (folha) → **4. Ajustar e imprimir** (painel)

| Lugar | O que mora ali | Limite |
|---|---|---|
| Barra de cima | Arquivo, desfazer, refazer, procurar, Exportar, "⋯" | 7 botões |
| Trilho | tipos de trabalho: Fotos, Frente e verso, Pôster, Silhouette | 7 tipos |
| Lista | foto, nome, cópias e "⋯" | 1 campo e 1 botão por foto |
| Painel, aba **Folha** | o que vale para todas: tamanho, foto no quadro, margem, linhas | 5 seções |
| Painel, aba **Foto** | o que vale para a foto clicada: medida, enquadrar, girar, moldura, posição | 6 seções |
| Barra sobre a foto | Recortar, girar, duplicar, excluir, "⋯" | 5 botões |
| Pílulas embaixo da folha | páginas, zoom e modo de ver | só o que muda a visão |

- Clicar numa foto abre **Foto**; clicar no fundo volta para **Folha**.
- Cada seção fechada mostra o valor atual ("margem 0,3 cm"): dá para conferir sem abrir.
- **Procurar (Ctrl+K):** digita "margem" ou "polaroid" e o programa abre a seção certa, mostrando onde ela fica.
- Imprimir fica na barra de cima, sempre à vista, e é o único azul cheio da tela; a impressora se troca na confirmação (23/12/2026).

## Para onde vai cada coisa
| Hoje | Na interface nova |
|---|---|
| Abas Fotos, Frente/verso, Pôster, Recorte | Trilho ("Recorte" passa a se chamar **Silhouette**) |
| Livre, Prontos, Medida, Por Quantidade | Seção **Layout da folha** (era Tamanho das fotos): cartões e busca; embaixo, "do seu jeito" (Livre, Medida em cm, Quantas por folha) |
| Ajustes da folha | Aba Folha: **Foto no quadro**, **Margem e espaço**, **Linhas para cortar à mão** |
| Juntar tudo na mesma folha; Restaurar | Fim da seção Tamanho das fotos |
| Medida, cadeado, recorte e giro na lista | Aba **Foto** (e girar/recortar na barra sobre a foto) |
| Recortar, espelhar, cantos, molduras (barra de cima) | Aba Foto: **Enquadrar**, **Girar e espelhar**, **Moldura e cantos** |
| Alinhar, travar, Organizar/camadas | Painel **Camadas**, aba **Posição** (23/12) |
| Moldura vazia | "⋯" da folha e Procurar |
| Traçado da figura, borda de adesivo, marcas | Silhouette: **Linha de corte da máquina** e **Marcas de registro** |
| União de margem, girar verso, calibrar | Frente e verso: **Verso** |
| Um por foto / Montar; tamanho; emendas; atalhos de 2 a 16 folhas | Pôster: **Como montar**, **Tamanho do pôster** (com os atalhos), **Emendas** |
| Virar as folhas, arrumar de novo | Pôster: seção Tamanho do pôster e "⋯" da folha |
| Pôster inteiro / Folhas separadas / Folha a folha | Faixa em cima da folha (só no pôster) |
| Multiplicar a lista, Completar folha | Botão **Repetir fotos**, embaixo da lista |
| Nova folha, duplicar, excluir, miniaturas | "⋯" da folha, na pílula das páginas |
| Exportar (8 itens em Arquivo) | Botão **Exportar**: para guardar ou para a Silhouette |
| Gerenciar presets, Configurações, tela cheia, "?", tema | "⋯" da barra de cima |
| Esconder lista e painel (« ») | F9 esconde os dois; as abas na beirada da folha trazem de volta. Puxar a divisória muda a largura |

Nenhuma função sai. Todos os atalhos de hoje continuam iguais; os novos são Ctrl+K e F9.

## Nomes únicos
| Nome | Quer dizer | Ícone |
|---|---|---|
| Recortar a foto | tirar as bordas da foto | esquadros |
| Tirar para colar (Ctrl+X) | mover para outra folha | mover |
| Linhas para cortar à mão | impressas, para tesoura e refiladora | grade |
| Silhouette | corte da máquina | tesoura (só aqui) |

## Onde entra uma função nova
Responder na ordem e parar no primeiro "sim":
1. É um tipo de trabalho com folha própria (calendário, etiqueta)? → **trilho**.
2. Muda só a foto clicada? → seção da aba **Foto**.
3. Muda todas ou a folha? → seção da aba **Folha**.
4. Gera um arquivo? → **Exportar**.
5. Muda só como eu vejo? → pílula da folha.
6. É do programa, usada raramente? → **"⋯"** da barra de cima.

Regras que seguram a bagunça:
- Cada função tem **uma casa**. Barra da foto, botão direito, atalho e Procurar são só caminhos até ela.
- Lugar cheio (limite da tabela) = juntar ou tirar algo antes de pôr outro.
- Seção nova nasce fechada e com resumo. Barra de cima não ganha botão.

**No código:** um catálogo único de ações (`Acao`: nome, palavras de busca, ícone, atalho, onde mora, quando vale, o que faz).
Botões, menus, F1 e Procurar leem dele. Cada seção do painel é uma classe própria (`SecaoPainel`), e cada tipo de trabalho só
diz quais seções mostra. Função nova = uma ação e, se precisar, uma seção, sem mexer no resto da janela.

## Etapas
As etapas 1 a 5 foram feitas de uma vez, a pedido do dono ("vamos testar na prática e ir moldando").

Cada etapa deixa o programa inteiro funcionando e pode ser publicada sozinha.

| Etapa | Muda | Risco |
|---|---|---|
| 1. Catálogo de ações e Procurar | por dentro; na tela, só o Ctrl+K | baixo |
| 2. Barra de cima e Exportar | "⋯", Exportar; as ferramentas da foto ainda ficam | baixo |
| 3. Painel Folha / Foto | as ferramentas da foto e o Organizar vão para o painel | alto: é a maior |
| 4. Lista enxuta, Repetir fotos e botão direito curto | medida sai da lista | médio |
| 5. Trilho e Tamanho das fotos | abas e modos de tamanho | médio |
| 6. Ajuste com a equipe | textos, dicas, tela inicial, ajuda | baixo |

Em toda etapa: testes, impressão e arquivos exportados idênticos aos de antes, projetos antigos abrindo, telas de 1366 e 1920,
escala de 100 a 150%, claro e escuro.

**Teste com a equipe** depois das etapas 3 e 5, sem explicar nada, cronometrando: imprimir 4 fotos 10×15; fazer uma folha de 3×4;
trocar a medida de uma foto só; montar um pôster 2×1 com duas fotos; exportar para a Silhouette.

## Decisões do dono (22/12/2026)
As três recomendações foram aceitas:
1. **Trilho à esquerda** com os tipos de trabalho.
2. **Medida da foto no painel**, fora da lista.
3. **Trocar de aba sozinho** ao clicar na foto.
