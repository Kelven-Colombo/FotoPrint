# FotoPrint: histórico de versões e decisões

Pedidos do dono e como foram feitos, por versão. Versão nova: seção nova no começo de "Por versão".

## Por versão

### Versão 1.13.2 (28/12/2026): arrastar entre projetos só copia
- Pedido do dono: arrastar até outra aba movia a foto. Agora sempre copia, e o projeto de origem fica como estava. Para tirar da origem: Ctrl+X ou "Levar para outro projeto" → "Mover para".

### Versão 1.13.1 (28/12/2026): impressora instalada com o programa aberto
- A lista de impressoras só era lida ao abrir a aba. Agora é lida ao mandar imprimir e ao abrir a lista (`AtualizarImpressoras`), e há um ⟳ ao lado dela no resumo da impressão (também no Ctrl+K).

### Versão 1.13.0 (28/12/2026): fotos de um projeto para outro
- Pedido do dono: copiar, transferir e arrastar fotos entre as abas. Tudo em `MainForm.EntreProjetos.cs`.
- Antes o Ctrl+C era de cada aba. Agora a cópia é um retrato comum a todas (`_levadas`), com imagens próprias no destino: vale mesmo se a aba de origem mudar ou fechar.
- Arrastar da folha ou da lista até a aba: ela acende (`BarraAbas.Alvo`), soltar move, com Ctrl copia. Parar 0,6 s abre a aba com a foto na mão (`FantasmaLevado.cs`). O ＋ cria um projeto.
- Ctrl+C e Ctrl+X passaram a valer também para fotos escolhidas na lista em folhas diferentes.

### Versão 1.12.1 (24/12/2026): barrinha das folhas na janela estreita
- Com a janela perto do menor tamanho, a barrinha "1 / 2" saía cortada. Agora encolhe e fica no meio; no aperto máximo as setas saem e a rodinha troca de folha (`PosicionarFlutuantes`, `MainForm.cs`).

### Versão 1.12.0 (24/12/2026): uma cor por tipo de trabalho
- Padrão visual novo do dono: Fotos azul, Frente e verso violeta, Pôster magenta, Silhouette verde-água; a base grafite ficou. Detalhe em `VISUAL.md`.
- `Areas.cs` monta a paleta da área; `PintarArea` (`MainForm.Janela.cs`) troca a cor em `AplicarModo`, na página inicial e ao mudar de aba.
- Página inicial: cartões cheios, cartão novo "Frente e verso" (era o único trabalho sem atalho) e "Abrir projeto" por último.
- Barra de cima lisa e neutra, com um fio da cor do trabalho embaixo. A faixa colorida do primeiro teste deixava quadrados em volta dos botões e o dono achou forte demais.
- Animações curtas (`Animacao.cs`, `TelaPronta.cs`): pílulas que deslizam, chaves, setas, botões, cartões e rolagem da página inicial, caixas e avisos. Parado não gasta processador; a chegada dos cartões custa de 6 a 9 ms por quadro.

### Versão 1.11.0 (23/12/2026): caixas de diálogo novas
- As caixas do Windows (`MessageBox`, `TaskDialog`) eram ignoradas pela equipe. Todas viraram `Caixa` (`Caixa.cs`): a janela de trás escurece,
  título com o que aconteceu, texto curto, cor e sinal por tipo, botões com o verbo ("Não salvar") e motivo técnico ou lista num quadro à parte.
- Apagar tem botão vermelho e o Enter cai no Cancelar. Imprimir ou exportar sem fotos oferece "Adicionar fotos".

### Versão 1.11.0 (23/12/2026): editar a foto no Fotos do Windows
- Pedido da loja: usar o editor do Windows em vez de fazer um dentro do FotoPrint. "Editar foto" (topo da aba Foto, fora das seções; ícone na
  barra de cima, a pedido do dono; botão direito na foto; Ctrl+K): `EditorDoWindows.cs` abre, `MainForm.EditarFora.cs` leva e traz, contas em `FotoEditada` (Core, com testes).
- O Fotos não tem endereço (`ms-photos:`) documentado para abrir na edição: é usado o comando do botão direito do Explorer (`IExplorerCommand`
  do próprio Fotos). Se ele faltar, abre o Fotos normal; sem o Fotos, o Paint.
- Cada Salvar vira um arquivo novo em `versoes`, para o Ctrl+Z voltar uma versão por vez.

### Versão 1.10.0: ajustes depois do segundo teste (23/12/2026)
Onde este trecho e os seguintes discordarem, vale este.
- **"Juntar tudo na mesma folha" não fazia nada** (bug): era uma chave que só decidia se páginas de PDF entravam na arrumação
  automática; com folhas já mexidas à mão, nem isso. Virou botão (`MainForm.Juntar.cs`, conta em `MotorLivre.JuntarNumaFolha`): traz tudo para
  uma folha; se não couber, pergunta entre diminuir todas igual e manter os tamanhos em menos folhas. Grupos continuam juntos.
- **Entrar no Pôster descartava a arrumação** (bug): `TrocarLadoDasFotos` começava sempre do zero. A pergunta da entrada ganhou, como primeira
  opção, "Usar a folha como está montada" (`FotografarFolhas`, `ComecarDaFolha`): cada folha vira um pôster, com lugar, giro, corte, moldura e
  cantos. Com pôster já começado, só pergunta se a folha de fotos mudou desde então (`AssinaturaDaFolha`).
- **Painel "Camadas"** (era "Fotos"), à esquerda, com as abas **Camadas** (a lista) e **Posição** (botões em duas colunas, com ícone e nome,
  como no Canva; medida, lugar e giro embaixo). Saiu a segunda lista de camadas (`ListaCamadas`); as fotos fora das folhas ficam no pé da lista
  (`ListaFora`). À direita ficam só Folha e Foto.
- **Arrastar na lista, no Livre, muda só quem fica por cima.** Nos tamanhos prontos as fotos continuam trocando de lugar.
- **Imprimir sempre na barra de cima**, com ou sem os painéis; saiu o cartão do pé do painel. A impressora se troca na confirmação.
- **Barra de cima:** saíram "FotoPrint" e "MC Serviços"; Tela cheia sempre à vista (na própria tela cheia, no canto da folha); as ferramentas
  são centralizadas pela tabela, não mais por conta própria, que às vezes usava a altura errada e as deixava fora da linha.

### Versão 1.10.0: ajustes depois do primeiro teste da interface nova (22/12/2026)
Onde este trecho e o seguinte discordarem, vale este.
- **Várias fotos escolhidas na lista** (`MainForm.SelecaoLista.cs`): valia só dentro da folha da foto clicada e se perdia ao mudar de
  folha ou recalcular. Agora `_escolhidas` guarda as fotos, de qualquer folha; painel, girar, espelhar, contorno, travar, duplicar e
  Delete valem para todas (um Ctrl+Z só). Ctrl/Shift são lidos ao apertar o botão; tremer a mão não vira arraste.
- **Tamanho pronto depois do Livre reagrupa tudo** (`ReagruparNoMolde`): voltavam os lugares guardados do A4 inteiro, um por folha.
- **Aba Posição** separada (alinhar, lugar, travar, camadas). Escolher outra foto continua nela.
- **Medida editável nas duas listas** (`EditarMedidaNaLista`): clique na medida; Enter, Esc ou clicar fora fecha.
- **Contorno:** espessura e cor de volta, na aba Foto e na aba Folha (a mesma para todos). Saiu o tracejado em volta de todas as peças:
  só a selecionada e a que está sob o mouse têm marca na tela.
- **"Layout da folha"** (era "Tamanho das fotos"): Livre | Por medida | Por Quantidade em cima; tamanhos prontos embaixo.
- **Páginas como no Canva** (`PreviewPagina.Folhas.cs`): em cima de cada uma, mover, duplicar, excluir e adicionar; embaixo da última,
  "+ Adicionar página".
- **Ferramentas da foto de volta na barra de cima** (`MainForm.Ferramentas.cs`), no lugar do Procurar, que ficou no "…" e no Ctrl+K.

### Versão 1.10.0: interface nova (22/12/2026, pedido do usuário: "a tela está abarrotada")
Proposta, tabela do "para onde foi cada coisa" e critérios em `docs/interface-nova/PLANO.md`. Nenhuma função saiu; os atalhos
de antes continuam. Impressão, exportação e projeto não mudaram (só a tela).
- **Trilho à esquerda** com os tipos de trabalho (Fotos, Frente e verso, Pôster, Silhouette, que era a aba "Recorte"): `Trilho`.
- **Barra de cima curta:** Início, Arquivo, desfazer/refazer, Procurar, Exportar e "…". As ferramentas da foto saíram dela
  (`MontarBarraSelecao` e `MontarMenuAlinhar` não existem mais).
- **Painel Folha | Foto** (`MainForm.Painel.cs`), em seções que abrem e fecham (`SecaoPainel`) e mostram fechadas o que está
  valendo. Clicar numa foto (folha ou lista) abre Foto; clicar no vazio volta a Folha. O painel "Organizar" virou a seção
  "Posição e camadas" da aba Foto.
- **Medida da foto no painel** (`MedidaFoto`), não mais na lista. Com cópias, a chave "Mudar todas as cópias" escolhe entre a foto
  toda e só a peça clicada (antes havia dois campos, um em cada lugar, com efeitos diferentes).
- **Lista enxuta:** foto, nome, medida para ler, cópias e "…". Completar folha e multiplicar ficam em "Repetir fotos".
- **Tamanhos:** busca, os 6 da vez (os últimos usados primeiro) e "Ver todos"; embaixo, "do seu jeito" (Livre, Medida em cm, Por folha).
- **Procurar (Ctrl+K)** e **F9** (esconde a lista e o painel). Catálogo único de ações em `MainForm.Acoes.cs`.
- **Botão direito curto:** o de todo dia na frente e o resto em "Mais". As ações da folha (duplicar, excluir, miniaturas, moldura
  vazia, arrumar) ficam no "…" ao lado do número da folha.

### Versão 1.10.0: pôster montado à mão e PDF em folha inteira (22/12/2026, pedidos do usuário)
- **Mexer nas fotos dentro do pôster** (mover, cortar, esticar, juntar mais fotos): a aba Pôster ganhou "Um por foto |
  Montar". O automático ficou como era; com mais de uma foto, a entrada na aba pergunta qual dos dois. O pôster montado é uma
  folha única do tamanho das A4 emendadas, então as ferramentas do Livre servem sem versão própria (`_montandoPoster`,
  `MainForm.MontagemPoster.cs`, `MontagemPoster` no Core).
- **Divisas em vermelho e margem das folhas à vista:** tracejado vermelho com faixa branca (aparece em qualquer foto), margem
  listrada em volta do pôster e a visão "Folhas separadas", com cada folha e a sua margem, como sai da impressora.
- **PDF abre em folha A4 inteira**, mesmo junto com fotos (antes caía no Livre, reduzido). Regras em ESPECIFICACAO.md, "PDF".
- **Organização:** o desenho reduzido da prévia estava copiado em três telas e virou `Renderizador.PreviewNaEscala`; o corte da
  foto por folha é um só (`MontagemPoster.Recortar`); impressão do pôster automático e do montado usam o mesmo laço.

### Novidades de 07/12/2026 (pedidos da loja)
- **Espelhar** (menu da peça: "⇋ na horizontal" / "⇅ na vertical"): `ItemImagem.EspelharH/V`, vale para todas as cópias.
  A foto é espelhada ANTES do recorte e do giro, como se o arquivo fosse assim (`PreviewBase`, `CarregarParaImprimir`), então
  prévia, impressão, PDF (sem o atalho do JPG original) e PNG seguem sozinhos; ao espelhar, o recorte é espelhado junto.
  Com a foto deitada na tela (giro total 90/270), "horizontal" da tela troca a vertical da foto (`EspelharPecas`).
  No Ctrl+Z (`FotoNaLista`) e no projeto (`FotoProjeto.EspelharH/V`).
- **Enviar para a folha ▸** (menu da peça): folhas que existem e, no livre, "Nova folha (no fim)". Usa `MoverEntreFolhas`
  (mesmo lugar na folha; no livre aceita `destino == _paginas.Count`).
- **Botão direito no papel** (fora das peças, `PreviewPagina.MenuFolha` → `MostrarMenuFolha`): Colar nesta folha, Nova
  folha em branco abaixo, Duplicar esta folha, Excluir esta folha, Selecionar tudo. Na barra das páginas: **＋** e **⧉**.
- **Folha em branco** (Ctrl+Enter, só no modo livre): deixa todas as folhas manuais e guarda o número em `_folhasEmBranco`
  (folha manual sem peças; em `MontarFolhasLivres` entra na numeração e não some). No Ctrl+Z (`EstadoTela.Brancas`) e no
  projeto (`ProjetoDados.FolhasEmBranco`). **Duplicar** (Ctrl+Shift+D): livre = cópias fixas das peças na folha de baixo;
  pronto = repete as peças daquela folha na fila (folha cheia leva os ajustes junto: `DeslocarAjustes`). **Excluir**: tira
  as peças da folha (Ctrl+Z traz). Tudo bloqueado com multiplicador > ×1 e no frente e verso (`PodeMexerEntreFolhas`).
- **Colar de fora** (arquivos/imagem, Ctrl+V ou botão direito): as fotos entram na **folha ativa** (`AdicionarNaFolhaAtiva`
  → `ColarNaFolhaAtiva`), num passo só do Ctrl+Z. Com folhas manuais/em branco, colar deixa tudo manual e põe no lugar
  livre mais perto.

### Versão 1.6.0: sugestões de UX como no Canva (09/12/2026, pedido do usuário: "aplica todas"; a cor continua a nossa)
- **Medidas ao vivo:** a etiqueta segue o mouse (18/20 px ao lado): mover = "X · Y cm" do canto da seleção; redimensionar =
  medida (várias: "N peças · medida"); girar = ângulo.
- **Espaços iguais (como no Canva):** ao mover, se o vão até a vizinha (na mesma faixa) fica igual a outro vão que já
  existe, ou a peça fica no meio de duas, gruda (mesmo limiar das guias) e mostra as marcas rosa com o valor em cm.
  Lógica em `Core.Espacos.Igualar` (com testes); só no eixo que a guia não prendeu; Alt desliga.
- **Barra de ferramentas na faixa de cima** (`MontarBarraSelecao`/`AtualizarBarraSelecao` em MainForm.EdicaoPagina.cs):
  depois do Alinhar ▾, ícones de recortar a foto (1 peça), espelhar ▾, cantos, travar, Organizar e os 6 alinhamentos
  (esquerda, centro, direita, topo, meio, base; distribuir fica no menu Alinhar). **Sempre à vista (fora do pôster),
  acesa com peça selecionada e apagada sem seleção** (pedido de 09/12/2026). O "Mover foto" NUNCA some (também está no
  menu da peça: "⌖ Mover a foto no quadro"). Tela estreita (1366): os alinhamentos saem juntos, depois os de trás.
- **Travar peça** (🔒, Alt+Shift+L, menu da peça, barra flutuante e barra de cima): **só no modo livre** (09/12/2026: nos
  tamanhos prontos atrapalhava; `PodeTravar`, `PreviewPagina.TravasValem`; lá o cadeado fica apagado e o atalho avisa).
  `ItemImagem.Bloqueada` (só vale em folha manual: `BloqueadaNaFolha`; travar deixa as folhas manuais). Travada: seleciona, mas não move, redimensiona,
  estica, gira, nem anda com as setas/painel Organizar; excluir, recortar (Ctrl+X), girar e alinhar avisam
  (`ImpedidoPelaTrava`); laço e Ctrl+A não pegam; ao reordenar a lista ela fica no lugar. Cadeado branco no canto no lugar
  das alças. No Ctrl+Z (`FotoNaLista.Bloqueada`) e no projeto (`FotoProjeto.Bloqueada`); "Arrumar sozinho" destrava.
- **Arrastar foto da lista para a folha:** levando a linha (o mesmo arraste de mudar a ordem) para cima de uma folha
  aparece o fantasma "Soltar na folha N" (`PreviewPagina.MostrarFotoChegando`); soltar põe UMA cópia centrada no ponto
  (`SoltarFotoNaFolha`, via `ColarNaFolhaAtiva` com `_pontoColar`) e a ordem da lista não muda (`ArrasteLista.Cancelar`).
- **Miniaturas das folhas** (botão ▦ na pílula das páginas; lembrado em `ConfigApp.MiniaturasAbertas`): faixa embaixo
  da prévia (`MiniaturasFolhas`) desenhada com a mesma fonte da prévia da impressão (`FontePreviaImpressao`), refeita
  250 ms depois de cada `Recalcular`/edição (`PedirMiniaturas`). Clique = vai para a folha; arrastar = muda a ordem
  (`ReordenarFolha`: folhas manuais, renumera `FolhaFixa`/em branco e a lista segue as folhas). Some na tela cheia.
- **Lista de atalhos:** F1, Ctrl+/ (também a tecla "/" do ABNT2) ou o botão "?" do cabeçalho (`AtalhosForm`).
- **Avisos rápidos (toast)** embaixo da folha (`AvisoRapido`, `MainForm.Avisar(texto, desfazer)`): pílula escura,
  some em ~4 s (para com o mouse em cima). Excluir peças/folha, tirar da folha, travar e mover folha mostram "Desfazer"
  (o mesmo Ctrl+Z). Os avisos de "não dá para alinhar" e "não dá com multiplicador / frente e verso" deixaram de ser
  janelas de mensagem.

### Versão 1.6.2: barra em seções, Ajustes em cartões, linhas de corte e layout por aba (11/12/2026, pedidos do usuário)
- **Barra de ferramentas em seções** (`MontarBarraSelecao`, traço = `Divisoria`): foto (recortar, espelhar ▾, cantos) |
  organizar (**⊟ ▾ = o menu Alinhar**, travar, Organizar) | **⌗ ▾ linhas de corte**. O botão de texto "Alinhar ▾" e os 6
  botões avulsos de alinhar saíram. Em tela estreita saem primeiro Organizar, cantos, espelhar, recortar.
- **Ordem do alinhar, do centro para fora em pares** (menu Alinhar, submenu da peça, painel Organizar): centro na
  horizontal, centro na vertical | topo, base | esquerda, direita | distribuir.
- **"Editar página" não desliga mais sozinho:** frente e verso e pôster não mexem na chave; quem decide se a edição vale
  é `EditandoPagina` (chave ligada e fora do pôster/frente e verso). Use `EditandoPagina` para LER; a chave só a pessoa muda.
- **Lista de imagens com seleção múltipla** (`CliqueNaLinha`): clique = só ela; Ctrl + clique soma/tira; Shift + clique
  pega o intervalo desde a última clicada. As peças são selecionadas na folha da foto clicada (outra folha avisa).
  O foco vai para a folha, então Ctrl+A em seguida pega tudo.
- **Cada aba de tamanho guarda o seu arranjo** (Livre, Prontos, Medida, Por folha): folhas manuais/em branco ficam em
  `_fixasPorModo[aba]` (`TrocarModoDasFixas`, `ChaveFixas`), e a Medida/Por folha não começam mais vazias ao voltar.
  **Voltando de um modelo para o Livre** (segmento ou clicar no card ativo) pergunta (`PerguntarVoltaAoLivre`):
  "Levar este layout para o Livre" (`LevarLayoutParaLivre`: cada foto fica no lugar e na medida do modelo, com o giro
  automático virando o giro da foto; redondo vira cantos 100%) ou "Voltar ao Livre como estava" ou Cancelar.
  **"↺ Restaurar"** ao lado do título "Tamanho" (`RestaurarModoAtual`): a aba atual volta ao padrão (tira posições,
  tamanhos e giros mudados à mão, grupos, travas e folhas em branco; no Livre, a medida volta à natural). Ctrl+Z desfaz.
- **"Opções da impressão" virou "Ajustes"**, com um cartão por assunto (`CartaoAjuste`: "Foto no quadro", "Linhas de
  corte", "Espaços", "Folhas"), título com ícone (`RotuloIcone`).
- **Linhas de corte com espessura e cor** (`EstiloCorte`, guardado em `ConfigApp.CorteContorno*/CorteBorda*`; 0 = padrão
  cinza claro 0,1 mm): separado para "em volta das fotos" e "até a borda (refiladora)". Janelinha `MostrarPopupCorte`
  (⌗ da barra ou "Espessura e cor das linhas…" no cartão): liga/desliga, espessura 0,1–0,8 mm, 7 cores + "Outra…"
  (`EscolhaCor`) e "Voltar ao padrão". Vale na prévia, impressão, PNG/JPEG (`Renderizador`, canetas separadas) e PDF.
- **Prévia da confirmação em preto e branco** quando o driver está em preto e branco/escala de cinza
  (`Driver.PretoEBranco`: `dmColor` do DEVMODE; `PreviaImpressao.Fonte.PretoEBranco`; o rótulo diz "preto e branco").
- **Calibração padrão da L3250** (`ConfigApp.VersoPadrao`/`VersoDe`): toda impressora com "L3250" no nome já vem com a
  correção medida na loja (margem longa X −0,5 / Y −0,25 mm; curta X 0 / Y −0,5 mm), na impressão e na janela de
  calibração. Calibrar e salvar na própria impressora tem prioridade.
- **Ajustar a foto na moldura, como no Canva** (🖼 na barra de ferramentas, seção da foto, ou no menu da peça;
  `PreviewPagina.IniciarAjusteNaMoldura`): variante do recorte em que a MOLDURA (a peça) fica parada e a FOTO anda e
  muda de tamanho atrás dela: arrastar = move a foto; bolinhas nos 4 cantos da foto = aumenta/diminui mantendo a
  proporção; **Shift = estica**. A foto nunca fica menor que a moldura nem deixa canto vazio (`Core.Recorte.CobrirMoldura/
  MoverFoto/EscalarFoto`, com testes). Enter/✔ aplica, Esc cancela. Vira o mesmo `ItemImagem.Recorte` de sempre
  (todas as cópias); se esticou, a foto passa a `Encaixe.Esticar` (`PreviewPagina.RecorteEsticou`). O duplo clique
  continua sendo o recorte do Word.
- **Barra do recorte não tampa a foto:** escolhe o primeiro lugar livre que não cobre o recorte nem as alças: embaixo da
  foto, em cima dela, no alto da tela ou no pé (`LayoutBarraRecorte`).

### Depois da 1.6.2: molduras, seletor de cores e calibração da L3250 (versão 1.6.3, 12/12/2026, pedidos do usuário)
- **Calibração padrão da L3250 substitui as antigas:** ao abrir, `ConfigApp.AplicarPadraoL3250` apaga UMA vez as
  calibrações salvas das impressoras "L3250" (`PadraoL3250Aplicado` guarda a versão; `VersaoPadraoL3250` sobe se o padrão
  mudar), e passa a valer `VersoPadrao`. Calibrar e salvar depois disso continua tendo prioridade. Chamado em `Janelas`.
- **Deslizador + número em tudo que é medida contínua (regra do usuário: "como no Canva, lembra sempre disso"):**
  `DeslizadorComNumero(min, max, passo, casas, unidade)` (Deslizador.cs; largura fixa, quem cria define o Width).
  Usado na espessura das linhas de corte (0,05–3 mm) e nas molduras. Muda ao vivo; grava ao soltar/Enter/sair.
- **Seletor de cores moderno** (`SeletorCor.cs`, no lugar do ColorDialog do Windows; abre no "+" do `EscolhaCor`):
  quadrado de saturação/brilho, faixa de matiz, código hex, **conta-gotas** (`ContaGotas`: foto da tela inteira com
  lupa e o código da cor; clique pega, Esc cancela), cores prontas e "usadas há pouco". Muda ao vivo; Esc volta à cor
  de antes; clicar fora ou Enter confirma. `EscolhaCor` aceita amostras próprias (`new EscolhaCor(cores, nomes)`).
- **Molduras, como no Canva** (◙ na barra de ferramentas, seção da foto, ou "◙ Moldura…" no menu da peça;
  `MainForm.Molduras.cs`): janelinha com abas **Prontas** (cartões com uma foto de exemplo: Polaroid, bordas branca,
  preta, dourada, madeira, rosa, azul, círculo, coração, estrela, hexágono, arco, losango + "Minhas molduras", botão
  direito exclui) e **Personalizar** (forma, borda colorida com espessura e cor, margem/paspatur com cor, margem a mais
  embaixo como na Polaroid, "Salvar nas minhas" em `ConfigApp.MinhasMolduras`). Muda ao vivo; ao fechar vira um passo do
  Ctrl+Z. Modelo no Core: `EstiloMoldura` (record) e `Molduras` (`AreaDaFoto`, `DentroDaBorda`, `Contorno` = polígono da
  forma no retângulo, `FormaDaPeca`; com testes). Fica em `ItemImagem.MolduraEstilo` (todas as cópias), no Ctrl+Z
  (`FotoNaLista.MolduraEstilo`) e no projeto (`FotoProjeto.MolduraEstilo`). A MOLDURA ocupa a peça: a foto entra na área de
  dentro (`AreaDaFoto`), então a medida da peça continua a mesma. Desenho: `Renderizador.PintarMoldura/CaminhoForma`
  (prévia, impressão, PNG/JPEG) e `ExportarPdf.Caminho` (vetor). A linha de corte segue a forma de fora. O "Arredondar
  os cantos" vale no retângulo (cantos de dentro concêntricos).

### Depois da 1.6.3: mais Canva (versão 1.6.4, 12/12/2026, pedidos do usuário)
- **Duplo clique = ajustar a foto na moldura** (Canva). O recorte do Word ficou no ⬚ da barra e no menu da peça.
- **Alça do meio do lado CORTA a foto** (a peça muda e a foto preenche, sem deformar; `_esticarCorta`,
  `Renderizador.DesenharPagina(..., esticandoCorta)`, `MarcarEsticadas(..., cortar: true)` = encaixe Preencher).
  **Shift** (no lado ou no canto) = deforma, como antes.
- **Contorno de referência/hover/seleção segue a forma** (cantos arredondados, oval, coração...): `PreviewPagina.ContornoNaTela`.
- **Espaçamento equilibrado** (painel Organizar, menu Alinhar, menu da peça): Vertical e Horizontal (os distribuir, 3+) e
  **Equidistante** (`Alinhamento.Equidistante`, `EdicaoPagina.Equidistante`, com testes): fileiras e colunas com o mesmo
  espaço (mediana dos espaços que existiam; 5 mm se encostadas), move como um bloco.
- **Copiar/colar estilo** (Ctrl+Alt+C / Ctrl+Alt+V, menu da peça; `CopiarEstilo/ColarEstilo` em MainForm.Molduras.cs):
  moldura, cantos e "foto no quadro" (esticada não vai).
- **Baixar só a seleção** (Ctrl+Alt+E, Arquivo, menu da peça; `ExportarSelecaoDialogo`): PNG transparente, JPEG ou PDF
  numa folha do tamanho que as peças ocupam (papel "Seleção"), mesma qualidade das exportações.
- **Moldura vazia** (◙ da barra sem seleção, ou botão direito no papel → "Adicionar moldura vazia aqui"; `ModelosVazios`):
  `ItemImagem.Vazia` com uma "foto" cinza (`ArquivoMolduraVazia`, em %TEMP%) que só aparece na tela (Renderizador com
  `mostrarCelulasVazias` = tela; PDF e pôster pulam). Arrastar uma foto da lista para cima dela (`MolduraVaziaEm` →
  `PreencherMoldura`) troca a vazia por uma cópia da foto no mesmo lugar, tamanho, forma e moldura, cortada para
  preencher. Ctrl+Z traz a vazia; projeto guarda (`FotoProjeto.Vazia`).

### Versão 1.6.5 (12/12/2026, pedidos do usuário)
- **Foto na moldura vazia por qualquer caminho:** além da linha da lista, uma PEÇA da folha levada para cima de uma moldura
  vazia (`PreviewPagina.SoltouNaMoldura` → `PreencherMoldura(..., tirarOrigem: true)`: sai de onde estava) e um ARQUIVO
  do Explorador solto em cima dela (`SoltarArquivoNaMoldura`). Enquanto leva, a moldura fica destacada na forma dela com
  "Soltar na moldura" (`MostrarMolduraAlvo`/`DestacarVaziaEm`). (Antes só a linha da lista funcionava.)
- **Linha "Em volta das fotos" por foto:** com fotos selecionadas, a chave do ⌗ (e "⌗ Linha de corte em volta" no menu
  da peça) vale só para elas (`ItemImagem.ContornoProprio`, null = segue a chave geral; `DefinirContorno`). Sem seleção,
  vale para todas e zera as escolhas por foto. Renderizador e PDF desenham por peça. No Ctrl+Z (`FotoNaLista.Contorno`) e
  no projeto (`FotoProjeto.Contorno`).
- **Janelinhas (popups) que não ficam presas:** linhas de corte, molduras e cantos abrem com `MostrarPopupProtegido`
  (`FiltroPopup`: clique fora em qualquer janela do programa, Esc ou trocar de janela fecham; pausa enquanto o seletor de
  cor está aberto). Antes, depois do seletor de cores o popup perdia o "fechar sozinho" e ficava por cima de tudo.
- Ícone ⭳ (download) no "Baixar só o que está selecionado".
- **Sem as chaves "Mover foto" e "Editar página" na barra de cima** (sobravam): a edição da folha está sempre ligada
  (`_swEditar` segue no código, sempre ligada; ler com `EditandoPagina`) e mexer na foto dentro do quadro é o "ajustar na
  moldura". Fora da edição (frente e verso) o arrastar já move a foto no quadro (`AtualizarModo` → `ModoEdicao.MoverFoto`).
  Saiu também "Mover a foto no quadro" do menu da peça.
- **Recortar e ajustar viraram UMA ferramenta** (⬚ na barra, "Recortar / ajustar a foto" no menu, duplo clique): abre o
  ajustar na moldura; a barra embaixo da foto tem "⬚ Recortar" (vai para o recorte com proporções prontas) e, no recorte,
  "🖼 Ajustar" (volta). Troca = `ClicouBarraRecorte("trocar")` (começa de novo no outro modo).
- **Exportar para o Silhouette (SVG)** (Arquivo; `ExportarPng.Svg`): um .svg por folha com `width/height` em mm (o Studio
  passa a abrir no tamanho certo da folha), a folha como PNG transparente a 600 DPI embutido e, por cima, a camada
  "Linhas de corte" com o contorno de CADA peça em vetor (forma, cantos, giro; `CaminhosDeCorte`; moldura vazia fica de
  fora), vermelho de 0,1 mm. Só folhas de fotos (pôster avisa). No Studio precisa da Designer Edition para abrir SVG.
  Ainda não conferido no Silhouette Studio de verdade.

### Versão 1.6.6: traçar como no Silhouette e aba Recorte (12/12/2026, pedidos do usuário)
- **Traçar a forma da figura** (`Core.Tracado`, com testes; `TracadoPecas` na App): o contorno de corte acompanha a borda
  de um PNG sem fundo, afastado 0–10 mm (`ItemImagem.TracadoMm`, null = desligado), com **borda branca de adesivo**
  opcional (`TracadoBranco`). Como funciona: a peça é desenhada SOZINHA numa máscara (10 px/mm, até 1600 px) com o mesmo
  Renderizador (recorte, encaixe, espelho, cantos e moldura entram sozinhos), a transparência vira contorno (quadrados
  marchando + dilatação por distância exata para o afastamento + buracos preenchidos + Douglas-Peucker/Chaikin) e o
  resultado (mm, relativo à peça reta) fica em cache. Na tela é calculado em segundo plano (`TracadoPecas.Atualizou`
  repinta; enquanto isso usa o último, esticado); impressão, PDF, PNG e exportações esperam. A linha do traçado substitui
  a da peça (vale `ContornoCom`), e o branco é pintado antes da foto. No Ctrl+Z (`FotoNaLista.Tracado/TracadoBranco`) e
  no projeto (`FotoProjeto.Tracado/TracadoBranco`). Foto sem transparência: o contorno sai no formato da peça (avisa).
- **Aba "✂ Recorte"** (4ª aba da lateral; `_modoRecorte`, `ModoAtual` = 3): é a aba Fotos com o bloco "Recorte
  (Silhouette)" em cima (`MontarBlocoRecorte`, preenchido na 1ª vez que abre: `PreencherBlocoRecorte`): contorno pela
  forma, distância (deslizador + número), borda branca, mostrar a linha, e os botões de exportar. Vale para as fotos
  selecionadas, ou todas sem seleção (`AlvoTracado`); atualiza ao mudar a seleção. O Ctrl+Z não tira da aba.
  Também há o ✂ na barra de cima e "Traçar a forma (Silhouette)…" no menu da peça (`MostrarPopupTracado`).
- **Silhouette Studio (edição comum) não abre SVG** (testado pelo usuário: abre GSD, DXF, PNG, JPEG, BMP, GIF, TIFF e os
  próprios .studio). Por isso **"Exportar para o Silhouette Studio (DXF + PNG)"** (`ExportarPng.Silhouette`): por folha,
  um `.dxf` (R12, mm, Y para cima; camada CORTE com o contorno de cada peça ou do traçado, camada FOLHA com o retângulo
  do papel para alinhar) e um `.png` transparente a 600 DPI, mesmo nome. No Studio: abrir o .dxf, mesclar o .png,
  alinhar pelo retângulo da folha e tirar o corte dele. O SVG continua (Designer Edition, Inkscape). Polígonos de corte
  em `ExportarPng.PoligonosDeCorte` (usados no SVG e no DXF). Ainda não conferido no Studio.
- **Seletor de cores que "não abria":** aberto de dentro de uma janelinha, ela pegava o foco de volta e o seletor fechava
  ao perder o foco. Agora fecha só com clique fora dele (filtro de mensagens), Enter ou Esc.

### Versão 1.9.1: margem das marcas do Silhouette e "Por Quantidade" (18/12/2026, pedidos do usuário)
- A aba de tamanho "Por folha" virou **"Por Quantidade"** (só o texto; no código continua o modo 2).
- **Margem da folha na aba Recorte: "Marcas do Silhouette" (padrão) | "Normal"** (`ConfigApp.RecorteMargemNormal`).
  Marcas = o formato do Print & Cut do Studio: área a "Inserir" da borda (padrão 1 cm) e os cantos de cima à esquerda,
  de cima à direita e de baixo à esquerda proibidos (quadrado de Inserir + Comprimento + 1 mm de folga, padrão 3,1 cm;
  `Core.MarcasSilhouette`, com testes). Baixo à direita fica livre. Inserir e Comprimento com deslizador + número
  (`ConfigApp.SilhInsetMm/SilhComprimentoMm`, 0 = padrão 10/20 mm), devem bater com os do Studio.
  Grade dos prontos: `MotorLayout.Calcular(..., zonasProibidas)` tira as casas que tocam um canto e testa a grade
  encostada em cada lado, ficando com a que deixa mais casas. Livre: `MotorLivre.Empacotar(..., zonasProibidas)` →
  `EmpacotarDesviando` (cada peça no primeiro lugar livre da linha, pulando o canto; centraliza só se não cair num canto).
  A margem da folha vira o Inserir (`ComMarcas` no `PresetEfetivo`). Na prévia os cantos ficam hachurados com as marcas
  desenhadas (`PreviewPagina.MarcasSilhouette`); as marcas NÃO saem na impressão/PNG (o Studio imprime as dele).
  A4 com peças de 3 cm: 46 no livre e 47 no 3×3 (antes, com a margem de 1,6 cm, 40).
- **Para depois (pedido do usuário, próximo patch grande):** pincel para corrigir o traçado do PNG (adicionar/remover),
  junto com ferramentas de design, texto e elementos gráficos.

### Versão 1.9.0: mais modelos de fábrica (17/12/2026, pedido do usuário)
- Os modelos que o usuário montou viraram de fábrica (`src/FotoPrint.App/Modelos`, nomes de arquivo sem acento):
  **Foto Passaporte Brasileiro** (4 molduras), **Cartão de Visita Padrão** (10) e **Polaroid** (6), depois do Foto 3×4.
  Nome e descrição em `Modelos.Fabrica`, ordem em `Modelos.OrdemFabrica`. Modelo da pessoa IGUAL (mesmo nome e mesmo
  arquivo) a um de fábrica não aparece de novo; se ela mudou o dela, os dois aparecem.

### Versão 1.8.9: distribuir fotos nas molduras (17/12/2026, pedido do usuário)
- Menu da peça (só quando a folha ativa tem moldura vazia): **"Distribuir esta foto nas molduras"** copia a foto para
  TODAS as molduras vazias da folha; com várias fotos selecionadas, **"Distribuir as N fotos nas molduras"** põe uma em
  cada, na ordem de leitura (de cima para baixo, da esquerda para a direita; `CompararLeitura`). Avisa se sobram molduras
  ou se faltam (fotos de fora ficam onde estavam). Foto solta que entrou numa moldura sai do lugar de antes; a que já
  estava numa moldura fica. `DistribuirNasMolduras` (MainForm.Molduras.cs): deixa as folhas manuais
  (`FixarTodasAsFolhas`) e usa `FotoNaMoldura` (o mesmo de `PreencherMoldura`). Um passo do Ctrl+Z.

### Versão 1.8.8: salvar modelo com moldura e imãs mais fortes (17/12/2026, pedidos do usuário)
- **Bug:** salvar modelo/projeto com uma foto de moldura dava "A possible object cycle was detected ... SemNome.SemNome".
  `EstiloMoldura.SemNome` (propriedade que devolve um record novo) ia para o JSON e o System.Text.Json entrava num laço
  sem fim. Agora `SemNome`, `Vazia` e `TemMargem` têm `[JsonIgnore]` (teste no Core). Propriedade calculada em record que
  vai para o projeto: sempre `[JsonIgnore]`.
- **Imãs mais fortes:** alcance das guias e dos espaços iguais de 5 para 10 px na tela (`PreviewPagina.LimiarGuiaPx`), e as
  bordas da área útil (margem de segurança) puxam de 18 px (`LimiarMargemPx`, `Guias.Alinhar(..., limiarAreaMm)`).
  Redimensionar pelo canto também gruda (`Guias.GrudarCanto`: só o eixo mais perto, a proporção segue) e mostra as guias.
  Alt continua soltando.

### Versão 1.8.7: o corte feito no Livre vale no tamanho pronto (16/12/2026, regra do usuário)
- **Regra:** cortou uma foto no Livre, por qualquer meio, esse corte vira a versão da foto no trabalho; o tamanho pronto
  trabalha em cima dele (não volta à foto original). Ao sair do Livre para um pronto (`SelecionarPreset`,
  `EscolherModoTamanho`), `FixarCortesDoLivre` (MainForm.Presets.cs) grava como `ItemImagem.Recorte` o pedaço que
  aparece em cada peça cortada para preencher (alça do lado com várias peças, medida com o cadeado solto e "Preencher",
  foto movida no quadro), somado ao recorte que já havia (`Core.Recorte.DoQueAparece`, com testes), e só depois tira as
  marcas de corte por foto. Foto que aparece inteira não muda. Ctrl+Z desfaz junto com a troca de tamanho.

### Versão 1.8.6: chave "Preencher a peça" volta a valer e verso sem giro por padrão (16/12/2026, bugs do usuário)
- **Bug:** saindo do Livre para um tamanho pronto, fotos continuavam cortadas com a chave "Preencher a peça" desligada,
  e mexer na chave não mudava nada. Causa: no Livre, puxar a alça do lado da peça (corte seco) marca a foto como
  cortada só para ela (`EncaixeProprio = Preencher`), e a marca por foto vence a chave geral. Agora `LimparCortePorFoto`
  (MainForm.Presets.cs) tira as marcas Preencher/Ajustar por foto (esticada fica) ao sair do Livre para um pronto
  (`SelecionarPreset`, `EscolherModoTamanho`) e sempre que a pessoa mexe na chave (como a do contorno: a chave geral
  zera as escolhas por foto). O recorte feito no corte seco (`ItemImagem.Recorte`) continua (e, desde a 1.8.7, todo
  corte visível no Livre vira recorte antes: ver 1.8.7).
- **"Girar o verso 180°" desligado = verso sem giro** (`VersoEfetivo`): o giro automático pela margem de união
  (`FrenteVerso.VersoPrecisaGirar180`, ainda no Core) não é mais usado; só a chave gira.

### Versão 1.8.5: instalar sem tela, para o MC Launcher (16/12/2026)
- `FotoPrint-Instalar.exe --instalar --silencioso` (`Instalador.InstalarSilencioso`): instala sem janela e sai com código
  0 (instalado) ou 1 (erro, no erros.log). Na primeira vez liga o botão direito e o duplo clique no .fotoprint (os padrões
  da tela); nas seguintes só troca o programa e mantém a integração como a pessoa deixou. **Não mexe no atalho da área de
  trabalho** (`Instalar(areaDeTrabalho: null)`): o MC Launcher cria um "FotoPrint.lnk" lá com o mesmo nome.
- O MC Launcher (repositório `mc-launcher`) passa a baixar o `FotoPrint-Instalar.exe`, instalar assim e abrir o
  instalado; a versão ele lê do próprio exe instalado, então a atualização com um clique do FotoPrint não atrapalha.
  O `FotoPrint.exe` solto continua no release para quem tem launcher antigo.

### Versão 1.8.3: abas, como no navegador (16/12/2026, pedido do usuário: "abrir vários projetos e voltar pra tela inicial fica confuso")
- **Cada trabalho é uma aba** numa janela só (substitui "Várias janelas"). Por baixo continua uma `MainForm` por trabalho
  (nada do estado mudou): só a aba ativa fica visível e as outras ficam escondidas no mesmo lugar e tamanho
  (`Janelas.MostrarAba`: copia limites/maximizado da que estava na frente, mostra a nova e esconde a antiga; o
  `MainForm` do ApplicationContext acompanha). Faixa de abas no alto de cada MainForm (`BarraAbas.cs`, 38 px, some na
  tela cheia): ícone (🏠 = aba vazia/página inicial, ✦ = modelo, 🖼 = trabalho), título (`TituloAba`: projeto, "X (novo)",
  "Início", "Sem título"), • ciano quando não salvo (`AbaNaoSalva`), ✕, dica com o caminho; ＋ e duplo clique no vazio =
  aba nova; botão do meio fecha; arrastar muda a ordem (`MoverAba`). Código: `MainForm.Abas.cs`.
- **🏠 nunca cobre um trabalho:** numa aba com trabalho, a página inicial abre na SUA aba (uma aba vazia que já exista
  ou uma nova: `Janelas.IrParaInicio`); numa aba vazia, mostra/esconde como antes. Então escolher modelo/tamanho/projeto
  na página inicial cai direto na aba vazia, sem pergunta; `PerguntarOnde` só aparece se a página inicial estiver numa aba
  com trabalho ("Abrir numa aba nova" / "Substituir o trabalho desta aba").
- **Fechar:** ✕ / Ctrl+W fecha só a aba (`FecharAba`: vai para ela se precisar perguntar; `ConfirmarDescartarTrabalho`,
  então trabalho nunca salvo também pergunta; modelo intocado não) e mostra a vizinha da direita. O X da janela com várias
  abas fecha TODAS (`FecharTodas`): confirma uma vez dizendo quantas têm trabalho nunca salvo, depois pergunta em cada
  projeto salvo com mudanças. Com uma aba só, igual a antes.
- **Atalhos:** Ctrl+T (e Ctrl+Shift+N) aba nova, Ctrl+W fechar, Ctrl+Tab / Ctrl+Shift+Tab, Ctrl+1…8 e Ctrl+9 (última).
  Arquivo → "Nova aba (outro trabalho)". Fotos/projetos vindos do Windows e o atalho com o FotoPrint aberto abrem em aba
  nova (os textos dizem "aba"). Título da janela = o da aba da frente.
- **Nomes repetidos numerados (1.8.4):** abas com o mesmo nome ganham número fixo enquanto a aba existir, como o
  "Documento 2" do Word: "Foto 3×4 (novo 2)", "Sem título 2", "cartoes (2)" (mesmo nome de arquivo em pastas diferentes).
  A primeira fica sem número, "Início" nunca é numerada, fechar uma não renumera as outras e a próxima pega o menor número
  livre (`Janelas.NumeroDaAba`, chave em `MainForm.ChaveTituloAba`). O título da janela usa o mesmo nome.

### Versão 1.8.2: página inicial sem estragar o trabalho aberto e atualização com um clique (15/12/2026)
- **Bug grave corrigido (relatado pelo usuário):** com um trabalho aberto (ex.: o modelo 3×4), voltar à página inicial e
  escolher um tamanho mudava o trabalho aberto na hora (3×4 virava 10×15), e abrir outro modelo ia para uma janela nova
  sem avisar. **Regra agora:** todo atalho da página inicial (modelo, recente, abrir projeto, tamanho, adicionar fotos,
  soltar arquivos, folha em branco, pôster, recorte, criar modelo) passa por `PerguntarOnde` (MainForm.Inicio.cs).
  Janela vazia começa direto; com trabalho (`TemTrabalho` = `!Vazia`, que agora conta folhas em branco e peças fora das
  folhas), aparece "Esta janela já tem um trabalho aberto": **Abrir numa janela nova** (padrão; `ComecarEmJanelaNova`,
  com `_pularInicio` para a janela nova não abrir na página inicial), **Substituir / Usar no trabalho aberto**, ou Cancelar.
  Código novo na página inicial: sempre por `PerguntarOnde`, nunca mexer direto no trabalho.
- **Salvar antes de trocar** (`ConfirmarDescartarTrabalho`, usado no Novo, no Abrir e no Substituir): projeto com mudanças
  pergunta como antes; trabalho que nunca foi salvo (fotos soltas, modelo já mexido) pergunta "Salvar ... antes de
  fechar?" (Sim = Salvar como). Modelo aberto e ainda intocado não pergunta (`_estadoDoModelo`). Fechar a janela
  continua perguntando só para projeto salvo com mudanças.
- **Atualização com um clique** (`Atualizacao.cs`, `MainForm.Atualizacao.cs`): ao abrir (2,5 s depois, em segundo
  plano, uma vez por programa: `ProcurarUmaVez`), consulta `api.github.com/repos/Kelven-Colombo/FotoPrint/releases/latest`
  (repositório público, sem login). Versão mais nova com o asset `FotoPrint-Instalar.exe` = botão "⭳ Atualizar para X"
  no cabeçalho + aviso. Clicar: confirma (com "O que mudou" = notas do release), baixa para
  `%TEMP%\FotoPrint\atualizacao` com barra (`BaixandoForm`; confere o tamanho), pergunta em cada janela se salva
  (`Janelas.PodemFecharTodas`), roda o instalador novo com `--atualizar "<exe atual>" <pid>` e fecha tudo
  (`FecharTodasParaAtualizar`). O instalador (`Atualizacao.Aplicar`) espera o processo antigo sair, troca o exe NO MESMO
  LUGAR (instalado ou solto), acerta a versão em "Aplicativos instalados" (`Instalador.AtualizarRegistro`) e abre de novo.
  Sem internet ou erro: nada aparece (vai para o erros.log). Configurações → "Atualizações": chave "Procurar versão nova
  ao abrir" (`ConfigApp.SemProcurarAtualizacao`) e "Procurar agora". Teste: `FOTOPRINT_VERSAO_TESTE=1.8.0` finge versão
  antiga. **Todo release precisa levar o `FotoPrint-Instalar.exe`** (o `publicar.ps1` já gera), senão ninguém acha a
  atualização. Quem está na 1.8.1 ou antes atualiza uma vez à mão (o instalador antigo não conhece `--atualizar`).

### Versão 1.8.1: instalador (15/12/2026, pedido do usuário)
- **Sem ferramenta de fora** (não há Inno Setup/WiX no PC): o instalador É o FotoPrint.exe. O `publicar.ps1` copia
  `dist\FotoPrint.exe` para `dist\FotoPrint-Instalar.exe`; aberto com "instalar"/"setup" no nome (ou `--instalar`),
  `Program.Main` chama `Instalador.Tratar` e mostra o `InstaladorForm` (Instalador.cs) em vez do programa.
- Instala só para o usuário (sem administrador) em `%LOCALAPPDATA%\Programs\FotoPrint\FotoPrint.exe`: atalho no menu
  Iniciar (sempre) e na área de trabalho (chave), botão direito nas fotos e PDFs, duplo clique no .fotoprint e "Enviar
  para" (chaves). A integração é ligada rodando o exe INSTALADO com `--integrar menu,projeto,enviar` (os caminhos ficam
  os dele). Registra em "Aplicativos instalados" (HKCU `...\Uninstall\FotoPrint2`, com `UninstallString` =
  `"exe" --desinstalar` e `QuietUninstallString` com `--silencioso`). Rodar de novo = "Atualizar" (mostra a versão
  instalada); se o FotoPrint instalado estiver aberto, pede para fechar (não fecha sozinho).
- **Desinstalar** (`--desinstalar`): confirma (opção de apagar também configurações/tamanhos/modelos), tira integração,
  atalhos e o registro e apaga a pasta com um `cmd` depois que o processo fecha. Projetos salvos não são apagados.
- Teste sem mexer no PC: `FOTOPRINT_INSTALAR_TESTE=<pasta>` troca a pasta, os atalhos e a chave ("FotoPrint2-Teste") e
  não mexe na integração.
- O FotoPrint.exe solto continua funcionando como antes (cópia direta para os PCs).

### Versão 1.8.0: página inicial, modelos, janela nova pelo atalho e foto na moldura (15/12/2026, pedidos do usuário)
- **Página inicial (hub)** (`PaginaInicial.cs`, controle desenhado à mão com rolagem própria; ligação em `MainForm.Inicio.cs`):
  aparece ao abrir uma janela vazia (por cima de tudo abaixo do cabeçalho; o meio do cabeçalho some). Saudação, 5 atalhos
  (Adicionar fotos em destaque, Folha em branco, Abrir projeto, Pôster, Recorte), **Modelos** (figurinha da folha, "Usar
  modelo" sob o mouse, botão direito = excluir/mostrar na pasta, cartão "Criar um modelo"), **Abertos recentemente**
  (`ConfigApp.Recentes`, até 12, com figurinha), **Tamanhos prontos** por categoria (miniatura com as peças; clique escolhe
  o tamanho) e a chave "Mostrar esta página ao abrir" (`ConfigApp.SemPaginaInicial`). Soltar arquivos nela = adicionar.
  Botão 🏠 no cabeçalho e "Página inicial" no Arquivo; Esc volta para a folha; some sozinha quando chega foto (`Recalcular`).
- **Modelos** (`Modelos.cs`): projeto .fotoprint que abre como trabalho NOVO (sem nome; título "X (novo, do modelo)";
  `AbrirProjeto(arquivo, modelo)`). De fábrica: recursos `Modelo.*` (pasta `src/FotoPrint.App/Modelos`, tirados para
  %TEMP%\FotoPrint\modelos); o 1º é o **"Foto 3×4"** (6 molduras vazias 3,2 × 4,2 no alto de um A4, modelo da loja).
  Da pessoa: Arquivo → "Salvar como modelo…" (`PedirNome`) grava em %AppData%\FotoPrint2\Modelos. Com trabalho na janela,
  o modelo abre em janela nova.
- **Miniatura no projeto:** todo projeto/modelo salvo leva `miniatura.png` (1ª folha, molduras vazias aparecem;
  `MiniaturaDoTrabalho`, `Projeto.LerMiniatura`). Sem ela, `Modelos.Figurinha` desenha a folha pelas molduras do JSON.
- **Atalho com o FotoPrint aberto = janela nova** (como no Word): `Janelas.Receber` sem arquivos abre `NovaJanela()`
  (com a página inicial) em vez de só trazer a janela aberta para a frente.
- **Foto dentro de moldura** (`ItemImagem.NaMoldura`, ligado em `PreencherMoldura`; no Ctrl+Z e no projeto):
  **Delete/Excluir tira só a foto** e a moldura fica vazia no lugar (`EsvaziarMolduras`, chamado no começo de
  `RemoverSelecao`; Delete de novo exclui a moldura). Menu da peça: **"Desanexar a foto da moldura"** (`DesanexarDaMoldura`):
  a moldura fica vazia e a foto vira peça solta por cima, no tamanho em que aparecia, 5 mm deslocada, sem forma/moldura.

### Versão 1.7.1: linha da borda do adesivo e Ctrl no corte seco (15/12/2026, pedidos do usuário)
- **Problema da "Borda branca (adesivo)":** (1) branco no papel branco não dá para ver na hora de cortar na tesoura;
  (2) o "Traçar" do Silhouette Studio ignora o branco e traçava só a figura. Agora a borda branca ganha a **"Linha em volta
  da borda (impressa)"** (aba Recorte e janelinha do traçado, `ControlesLinhaAdesivo`): chave (padrão ligada), espessura
  (deslizador + número, 0,05–1 mm, padrão 0,2) e cor (padrão cinza escuro `90,90,90`; cor clara o Studio também ignora).
  Global em `EstiloCorte.AdesivoLinha/AdesivoCor/AdesivoMm` (`ConfigApp.AdesivoSemLinha/AdesivoCor/AdesivoMm`). Sai na
  prévia, impressão, PDF, PNG/JPEG e no PNG do Silhouette (`Renderizador`: lista `adesivos`, desenhada mesmo com
  `larguraLinhaCorteMm = 0`; `ExportarPdf` idem). Fica no traçado (onde a máquina corta); na tela a vermelha passa por cima.
  É do traçado da figura, não do "Contorno da peça" (que continua no formato do quadro).
- **Ctrl no corte seco:** com Ctrl, puxar a alça do meio de um lado mexe o lado oposto igual, ao contrário (o centro fica),
  sem passar da foto nos dois lados (`Core.EdicaoPagina.EsticarSimetrico`, com testes; `PreviewPagina.LimiteCorteSeco`).
  A alça do lado aceita o clique com Ctrl já apertado (antes Ctrl + clique só somava à seleção).

### Versão 1.7.0: corte seco, ferramentas de contorno separadas e WebP (15/12/2026, pedidos do usuário)
- **Corte seco nas alças do meio dos lados (como no Canva):** puxar a alça do lado (sem Shift) com UMA peça selecionada
  não mexe mais na foto (antes a foto era recentralizada e mudava de escala para preencher). A foto fica parada no lugar
  e na escala; só a borda da peça anda, até no máximo a borda da foto inteira (pode voltar a mostrar o que estava
  escondido). Ao soltar, vira `ItemImagem.Recorte` daquela peça (`PreviewPagina.PrepararCorteSeco/LimitarCorteSeco/
  CalcularCorteSeco`, resultado em `CorteSeco` → `MainForm._corteSeco` → `MarcarEsticadas`). Enquanto arrasta, a prévia
  desenha a foto inteira parada (`Renderizador.DesenharPagina(..., fotoFixa)`). Foto esticada continua esticada na mesma
  escala. Várias peças juntas continuam como antes; Shift continua deformando.
- **Contorno da peça ≠ traçado da figura (separados de vez):** desfeito o que a 1.6.9 fez (a linha impressa seguia o
  traçado). **"Contorno da peça"** (⌗, cartão "Linhas impressas", menu "Contorno da peça (impresso)") é sempre o formato
  do quadro (retângulo, redondo, preset, moldura, cantos). **"Traçado da figura (Silhouette)"** (aba Recorte, ✂, "Traçar a
  figura") é só a linha vermelha da tela, a borda branca e o corte dos arquivos DXF/SVG; não imprime e não muda o contorno
  da peça. Renderizador e PDF não usam mais o traçado nas linhas impressas.
- **Borda branca (adesivo) visível na tela:** o branco sobre o papel branco não aparecia (e dentro do quadro a prévia da
  foto tem fundo branco). Agora, só na tela, ganha uma sombra cinza do lado de fora do traçado, desenhada depois da foto.
  Na impressão e nas exportações continua só o branco. Precisa de distância maior que 0 (dica da chave explica).
- **WebP:** `ImagemWebp.ParaPng` converte com o leitor do Windows (WinRT `BitmapDecoder`, com transparência e EXIF) para
  PNG em `%TEMP%\FotoPrint\webp\{guid}` (apagado depois de 1 dia junto com os PDFs), dentro de `ItemImagem.Carregar`;
  a lista mostra o nome original (`NomeOriginal`). `.webp` entrou em `ItemImagem.Extensoes`, no filtro do "Adicionar
  imagens" e em `IntegracaoWindows.ExtensoesPadrao`. Sem o codec do Windows, avisa para instalar "Extensões de Imagem da Web".

### Versão 1.6.9: só o PNG para o Studio, nomes mais claros e contorno por peça (14/12/2026, pedidos do usuário)
- **Só o PNG basta** (decisão do usuário): o botão principal da aba Recorte e "Exportar para o Silhouette Studio (PNG na
  medida)" geram só o PNG (`ExportarPng.Silhouette(..., comDxf: false)`); DXF + PNG e SVG ficam como opções. No 2º teste
  o Studio ainda cortou a borda de cima/esquerda (a arte entrava encostada em X 0 / Y 0): agora o PNG tem um **filete
  branco de 2 px em volta da folha toda** (invisível no papel branco), então entra com 21 × 29,7 cm e a arte no mesmo
  lugar (centralizada) do FotoPrint. Ainda falta o usuário confirmar.
- **Contorno impresso segue a forma:** em peça traçada, a linha impressa ("Contorno das fotos", estilo do ⌗) acompanha a
  figura, como a vermelha; a vermelha continua só na tela.
- **"Só a selecionada" vale só para as PEÇAS selecionadas:** antes mudava todas as cópias da mesma foto.
  `FotosSoDasPecas(indices)` separa as cópias (folhas manuais via `FixarTodasAsFolhas`, como no travar) quando a
  seleção pega só algumas; `DefinirContornoDasPecas` (⌗ e menu da peça "Contorno impresso") e a aba Recorte
  (`AlvoParaMudar`) usam isso. Com ×N ou frente e verso continua valendo para a foto toda.
- **Margem padrão da aba Recorte: 1,6 cm** (espaço 0,1 cm).
- **Nomes e Ajustes reorganizados** ("meio misturadão"): seção "Ajustes da folha" com 3 cartões: **Folha** (margem de
  segurança, espaço entre as fotos, juntar tudo na mesma folha só no livre), **Foto na peça** ("Preencher a peça (corta
  as sobras)") e **Linhas impressas (cortar à mão)** ("Contorno das fotos", "Guias até a borda (refiladora)", espessura e
  cor). O ⌗ ganhou o título "Linhas impressas (para cortar à mão)". A aba Recorte: "Corte da Silhouette", "Cortar pela
  forma da figura", "Distância do corte até a figura", "Ver o corte na tela (vermelho)". A confirmação da impressão usa
  os mesmos nomes. Corte da Silhouette (máquina, não imprime) ≠ linhas impressas (à mão).

### Versão 1.6.8: Silhouette Studio na medida (14/12/2026, teste do usuário no Studio)
- **O que o Studio fazia** (medido nos prints do usuário): o DXF entrava encolhido a ~80% e centralizado (o retângulo
  da folha virou 16,83 × 23,80 cm = 21 × 29,7 × 0,8014): é a opção de abrir DXF "Ajustar à página" do Studio. O DXF em
  si está certo (mm, no lugar certo da folha). O PNG entrava com o DOBRO do tamanho e sem as bordas: o Studio lê todo
  PNG como 300 DPI (ignora o DPI gravado) e corta as bordas transparentes.
- **Correção:** o PNG do Silhouette sai a **300 DPI** (`ExportarPng.DpiSilhouette`) com um ponto branco em cada canto
  (assim o Studio não corta a borda e ele entra com 21 × 29,7 cm em X 0 / Y 0, em cima das linhas). A mensagem ao exportar
  diz para escolher, na 1ª vez, Preferências → Importar → abrir DXF "Como está"; e, se as linhas vierem menores, agrupar,
  L = 21 cm (proporção travada), X 0, Y 0. Ainda falta o usuário confirmar no Studio.
- **Linha do traçado separada das linhas de corte:** vermelha e **só na tela** (`Renderizador.MostrarTracadoNaTela`,
  chave "Linha vermelha na tela" na aba Recorte e na janelinha do traçado); não sai na impressão, PDF, PNG/JPEG. Vai só
  como corte no DXF/SVG. A linha "Em volta das fotos" (estilo do ⌗) volta a valer normalmente também nas peças traçadas, e
  ligar o traçado não liga mais essa linha.
- **Aba Recorte começa com margem de segurança 1,5 cm e espaço entre fotos 0,1 cm** (`EntrarNoRecorte`); ao sair da aba,
  voltam os valores de antes (`SairDoRecorte`), sem mexer no que fica lembrado.

### Versão 1.6.7 (14/12/2026)
- **Janelinhas (traçado, molduras, linhas de corte, cantos) sumiam ao clicar dentro:** clicar num campo do popup tira o
  foco da janela principal e o `Deactivate` dela fechava o popup. Agora `MostrarPopupProtegido` só fecha no `Deactivate`
  se a janela da frente for de OUTRO programa (`JanelaDesteProgramaNaFrente`); dentro do FotoPrint quem fecha é o
  `FiltroPopup` (clique fora) ou o Esc.


## Fases
**Status:** Fase 1 concluída e aprovada no teste real (05/11/2026: 10×15 e 5×5 medidos na L3250, tamanhos exatos).
Fase 2 implementada (editor, JSON, exportar/importar, lembrar últimos) junto com: chave "Cortar" (imagem inteira),
espaço entre fotos, margem visível na prévia e tema claro/escuro.
Fase 3 adiantada em parte: botão de preferências do driver (lembrado por impressora). Falta salvar o DEVMODE no preset.
Fases 2 e 3 (driver) aprovadas no teste real pelo usuário.
Fase 4 implementada (instância única, botão direito, Enviar para, Configurações) + arrastar e soltar.
Fase 4 e arrastar e soltar aprovados pelo usuário (05/11/2026).
Fase 6 implementada: "Completar folha", alerta de DPI (selo ⚠ na miniatura + contagem no resumo),
ícone do programa e publicação single-file (`publicar.ps1` → `dist\FotoPrint.exe`, ~63 MB). Aprovado pelo usuário.
Refinamentos v1.1 (confirmação, zoom, mover foto, editar página, linhas até a borda) aprovados.
v1.2 (guias de alinhamento, margem de segurança em cm por preset, preset 3×4, abrir na folha inteira) gerado em
06/11/2026. v1.3: menu Alinhar, linhas até a borda sempre desligadas ao abrir, 3×4 com 3,2 × 4,2 cm.
Fase 5 (Pôster) implementada em 06/11/2026, com a lateral em abas Fotos / Pôster.
07/11/2026 (retorno do teste): pôster simplificado no padrão Epson, peças livres das casas vazias, alinhar em relação
à folha, Ctrl+Z para qualquer mudança, botão Padrão sempre visível. Aguardando novo teste.
Pendente (Fase 3): salvar as preferências do driver dentro do preset.
08–09/11/2026: girar foto no quadro, menu da peça, copiar/colar, contorno opcional, giro livre da peça na folha,
projeto .fotoprint e exportar PDF.
09/11/2026: tamanho livre (Medida / Quantidade) na aba Fotos, interface repaginada e otimização de desempenho. Aguardando teste.
**Falta:** DEVMODE salvo no preset (resto da Fase 3).

1. **Core + impressão básica:** modelos, motor de layout com testes (tabela acima), tela principal com preview, presets de fábrica fixos em código, impressão.
2. **Presets:** JSON em AppData, editor de presets e papéis, exportar/importar, lembrar últimos usados.
3. **Driver:** botão de preferências (DocumentProperties) + salvar DEVMODE no preset.
4. **Explorer:** instância única, menu de contexto, Enviar para, tela de configurações.
5. **Pôster.**
6. **Acabamento:** "Completar folha", alerta de DPI, drag-and-drop, publicação single-file.


## Origem da versão atual (15/11/2026 a 07/12/2026)

# FotoPrint — Gerenciador de impressão de imagens (MC Serviços)

> **Esta pasta (`Projetos\FotoPrint2`) é a versão nova, que se chama só FotoPrint** (decidido em 30/11/2026; antes "FotoPrint 2").
> Nasceu em 15/11/2026 como cópia do FotoPrint antigo (`Projetos\FotoPrint`, ainda separado). Só esta vai para o GitHub.
> Nome visível e exe: "FotoPrint" / `dist\FotoPrint.exe`. Os identificadores INTERNOS seguem com "2" para não misturar com
> o antigo nem perder configurações: dados em `%AppData%\FotoPrint2` (1ª vez importa do antigo:
> `Armazenamento.ImportarDoFotoPrintAtual`), mutex "FotoPrint2-MC-…", chave do menu `FotoPrint2`, projeto
> `FotoPrint2.Projeto`, atalho "FotoPrint 2.lnk". Namespaces `FotoPrint.*`.
>
> ### Novidades da versão nova (15/11/2026)
> - **Modo livre (padrão ao abrir):** cada foto é um elemento com a SUA medida, como no Canva, até a pessoa ativar
>   um preset. Tamanho: **Livre | Prontos | Medida | Por folha** (`_modoTamanho` 3 = livre; `SegDoModo/ModoDoSeg`).
>   Medida natural = foto a 300 DPI, sem passar da área útil (`ItemImagem.MedidaNatural`), gravada no item na 1ª vez.
>   Cada linha da lista ganha "[L] × [A] cm 🔒" (`LinhaImagem.DefinirModoLivre/MostrarMedida`, evento `MedidaAlterada`).
>   Cadeado travado: mudar um lado muda o outro na proporção atual. Destravado: lados livres (a foto é cortada ou
>   sobra branco, conforme "Cortar"). ⟳ no modo livre também troca largura ↔ altura.
>   `MotorLivre.Empacotar` (Core, com testes): peças na ordem da lista em linhas, folha nova quando não cabe, bloco
>   centralizado; peça maior que a folha é reduzida. `GirarImagemAuto = false` no livre. Editar página, guias, PDF,
>   PNG e impressão usam `CelulasDaPagina` (molduras livres por folha + ajustes à mão). Completar folha some no livre.
>   Clicar num card ativa o molde; clicar de novo no card ativo volta ao livre (medidas guardadas). Frente/verso exige
>   molde (entra em "Prontos"). Medidas/cadeado no Ctrl+Z e no projeto (`FotoNaLista`, `FotoProjeto.LarguraMm/...`).
> - **Ordem dos presets:** ARRASTAR o card para outro lugar da mesma categoria (barra azul mostra onde entra; outra
>   categoria = proibido; `PrepararArraste`, `CardPreset.MarcaArraste`; soltar não vira clique) ou botão direito →
>   primeiro/para cima/para baixo/último da categoria, subir/descer a categoria. Guardada em `ConfigApp.OrdemPresets`
>   (nomes); aplicada em `CarregarCatalogo`.
> - **Medida começa VAZIA** (pedido 15/11): entrar em "Medida" não aplica molde (antes herdava 10 × 15); até digitar,
>   vale o modo livre (`ModoLivreElementos` inclui Medida sem medida). `_medidaL/_medidaA` (0 = vazio) guardam o
>   que foi digitado; os campos só valem ao DIGITAR (TextChanged com `_digitandoMedida`) ou pelas setinhas.
>   **Cadeado no menu Medida** ("🔒 Travado" / "🔓 Solto", entre largura e altura): travado, o outro lado acompanha na
>   proporção atual (ou da 1ª foto, se só um lado foi digitado). No Ctrl+Z e no projeto (`ConfigLivre.Travada`,
>   `LivreTravada`). O botão "Altura pela proporção da foto" saiu (o cadeado faz isso).
> - **Opções da impressão agrupadas:** "Foto no quadro", "Linhas de corte", "Espaços", cada opção numa linha com o
>   nome à esquerda e a chave (e o valor em cm) à direita (`LinhaOpcao`, `GrupoOpcoes`); clicar no nome liga/desliga.
> - **07/12/2026, mais Canva:** abre com "Editar página" LIGADA; peças podem se sobrepor (opção no menu Alinhar, padrão
>   ligada, imã continua); alinhar entre as peças; espelhar foto; enviar peça para outra folha; folha em branco
>   (Ctrl+Enter, só no livre), duplicar (Ctrl+Shift+D) e excluir folha (botão direito no papel e ＋ ⧉ na barra das páginas);
>   colar no botão direito do papel (imagens de fora entram na folha ativa); laterais com largura puxada pelo mouse;
>   recorte de peça girada continua girado e ganha a alça ↻. Ver "Novidades de 07/12/2026".
> - **03/12/2026 (3), estilo Canva:** folhas uma embaixo da outra (rolagem contínua), arrastar peças de uma folha para
>   outra, Ctrl+X / Ctrl+V entre folhas, páginas de PDF cada uma na sua folha (chave "Juntar tudo na mesma folha") e
>   cartão de impressão só com impressora + Imprimir. Ver "Folhas contínuas e entre folhas".
> - **03/12/2026 (2):** uma faixa só em cima e sem rodapé (folha maior; impressão num cartão embaixo da lateral direita)
>   e "Usar como programa padrão para fotos e PDF" em Configurações. Ver "Interface" e "Integração com o Windows".
> - **03/12/2026:** recortar foto como no Word (duplo clique), abrir PDF (cada página vira foto, tamanho real) e
>   contorno em volta das fotos desligado por padrão. Ver as seções "Recortar foto" e "PDF".
> - **Padrão visual, etapa 1 (01/12/2026, skill `visual-padrao`):** cores do padrão nos dois temas, botões, campos, chaves e cards.
>   O falso relevo de 15/11 saiu a pedido do usuário: `Tema.DesenharBloco` (borda de 1 px e filete de luz; principal em degradê)
>   e `Tema.PintarContorno` (cartões arredondados). Tag "barra" = faixa de ponta a ponta (sem cartão); "superficie-baixo" =
>   cartão que continua o `CabecalhoSecao`; "ok" = texto verde. Campos padrão (número, texto, lista): `Campos.cs`; a moldura é
>   desenhada pelo pai, e `Campos.Vestir` soma a folga à margem. Cores só em `Tema.cs`: texto em destaque = `TextoDestaque`,
>   escolhido = `Ligado*`, foco = `Foco`; `Destaque` é só para marcações sobre o papel branco.
> - **Visual grafite e tela maior (01/12/2026, pedido do usuário: "muito azulão, botões imprensados"; referências MC Hub e
>   RecompLauncher):** cores e medidas em `VISUAL.md` (vale no lugar da skill). Azul cheio só no botão principal; ciano/azul
>   suave no que está escolhido. Ícones de traço em vetor (`Icones.cs`): o símbolo no começo do texto do botão ("🖨  Imprimir")
>   vira ícone em `Icones.Separar`, então os TEXTOS no código continuam os mesmos. Menus: `RenderizadorMenu`. Rolagem fina:
>   `RolagemFina` (usar `LarguraUtil`, não `ClientSize`).
>   **Escala:** medidas no código são em 100%. `Tema.Escalar(this)` no fim da montagem da janela, ANTES de `Tema.Aplicar`;
>   tudo que nasce ou muda de tamanho depois usa `Tema.E(px)` (na MainForm, `Med(px)`). Modo `SystemAware` (não PerMonitorV2).
>   Cards, linhas da lista e `CabecalhoSecao` já nascem na escala (não são escalados de novo). `Botao` nunca fica menor que o texto.
