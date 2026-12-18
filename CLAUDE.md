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

# FotoPrint — Gerenciador de impressão de imagens (MC Serviços)

> Nome provisório. Programa Windows para imprimir imagens em layouts pré-definidos (presets),
> no estilo do "Imprimir Imagens" nativo do Windows, porém com presets ilimitados, tamanhos
> personalizados, modo colado com linha de corte, molde redondo e modo pôster.
> Usado por TODOS os funcionários da loja → simplicidade é requisito, não detalhe.

## Stack (não trocar sem perguntar)
- C# / .NET 8, **WinForms** (`net8.0-windows`)
- Impressão: `System.Drawing.Printing` (PrintDocument, PrintPreviewControl)
- Imagens: `System.Drawing` (formatos: JPG, PNG, BMP, GIF, TIFF). Respeitar a **orientação EXIF** (fotos de celular).
- Persistência: JSON em `%AppData%\FotoPrint\` (presets.json, papeis.json, config.json)
- Testes: xUnit no projeto `FotoPrint.Core.Tests`
- Publicação: `powershell -ExecutionPolicy Bypass -File publicar.ps1` (roda os testes e gera `dist\FotoPrint.exe`:
  self-contained, single-file, compactado, só recursos pt-BR). Não precisa instalar .NET nos PCs da loja.
  Ícone: `src/FotoPrint.App/FotoPrint.ico` (usado no .exe e em todas as janelas via `Tema.Icone`). Desde 08/12/2026 segue o
  padrão de ícones do usuário (skill `icone-padrao`): duas fotos sobrepostas, a de trás branca e a da frente em ciano com
  uma montanha vazada. Desenho em `icone/icone.xaml` (as outras ideias ficaram como `icone/ideia-*.xaml`); gerar de novo:
  `powershell -STA -ExecutionPolicy Bypass -File "$env:USERPROFILE\.claude\skills\icone-padrao\gerar-icone.ps1" -Xaml icone\icone.xaml -Saida icone\saida -Ico src\FotoPrint.App\FotoPrint.ico`.

## Estrutura da solução
```
FotoPrint.sln
src/
  FotoPrint.Core/        # lógica pura, SEM WinForms: modelos, motor de layout, pôster, presets (JSON)
  FotoPrint.App/         # WinForms: telas, impressão, instância única, integração com Explorer
tests/
  FotoPrint.Core.Tests/  # testes do motor de layout e do pôster
```
Regra: todo cálculo de posição/tamanho fica no Core, em **milímetros**, testável sem impressora.

**A tela principal é uma `partial class MainForm` dividida por assunto (08/12/2026).** Cada arquivo é uma seção;
código novo vai no arquivo do assunto (e um assunto novo e grande ganha o seu `MainForm.Xxx.cs`):
| Arquivo | O que tem |
|---|---|
| `MainForm.cs` | campos principais, construtor (monta a janela e liga os eventos), Completar folha |
| `MainForm.Lateral.cs` | lateral direita: abas Fotos / Frente-verso / Pôster, opções, cards, resumo das opções |
| `MainForm.TamanhoLivre.cs` | Livre / Medida / Por folha, medida por foto, moldura fixa (`GravarMolduraFixa`) |
| `MainForm.FrenteVerso.cs`, `MainForm.Poster.cs` | as duas abas especiais |
| `MainForm.EdicaoPagina.cs` | menu Alinhar, ajustes/giros à mão (`_ajustes`, `_girosPeca`), zoom |
| `MainForm.Historico.cs` | Ctrl+Z (`EstadoTela`) e TODOS os atalhos de teclado (`ProcessCmdKey`) |
| `MainForm.Janela.cs` | laterais recolhidas, largura puxada, tela cheia, grupos de opções |
| `MainForm.Presets.cs`, `MainForm.Impressora.cs` | catálogo e ordem dos presets; tema, impressora, margens, driver |
| `MainForm.Imagens.cs` | adicionar/arrastar fotos, linhas da lista |
| `MainForm.MenuPeca.cs` | botão direito na peça e no papel (menus no estilo do Canva: `MenuCanva`) |
| `MainForm.Posicao.cs` | painel "Posição" (Organizar / Camadas; lista em `ListaCamadas.cs`) |
| `MainForm.Folhas.cs` | nova/duplicar/excluir folha, girar/espelhar/recortar/cortar/esticar, camadas |
| `MainForm.CopiarColar.cs`, `MainForm.EntreFolhas.cs` | Ctrl+C/X/V; arrastar entre folhas, folhas manuais, duplicar/remover/selecionar, `RecriarLinhas` |
| `MainForm.Layout.cs` | `Recalcular`, montar as folhas, resumo |
| `MainForm.Impressao.cs`, `MainForm.Projeto.cs` | confirmar/imprimir; projeto .fotoprint, PDF, PNG/JPEG |
Desempenho medido com 60 fotos / 30 folhas: `Recalcular` ~1 ms, Ctrl+D ~30 ms, Ctrl+Z ~20 ms (o que pesa é criar
linhas novas da lista, ~20 ms cada).
A App só converte mm → unidades do Graphics (`PageUnit = Millimeter`) e desenha.

**Unidade na interface: centímetros.** Tudo que o funcionário vê ou digita é em cm
(vírgula decimal, até 2 casas, ex.: 5,5 cm). Core, JSON e testes guardam em mm (sem erro de
arredondamento). A conversão cm ↔ mm acontece só na tela (`Medidas.CmParaMm` / `FormatarCm`).

## Conceitos

### Papel
- Padrão: A4 (21 × 29,7 cm). Usuário pode cadastrar papéis personalizados (nome, largura, altura).

### Margem de segurança (liga/desliga + valor em cm)
- Chave **"Margem de segurança"** + campo em cm no painel de opções. Padrão 0,3 cm (3 mm); cada preset pode ter a sua
  (`Preset.MargemSegurancaMm`). Abaixo, "3 mm" significa "o valor da margem de segurança em uso". Evita que peças saiam cortadas na borda.
- **Sempre começa LIGADA** ao abrir o programa (não é lembrada entre sessões, para evitar acidentes).
- Ligada: área útil = papel − max(margem física da impressora [HardMarginX/Y], 3 mm) em cada lado.
- Desligada: área útil = papel − margem física da impressora (0 se o driver estiver em modo sem bordas).
  Mostrar aviso visível (ex.: faixa amarela "Margem de segurança desligada") enquanto estiver desligada.
- **A margem NUNCA altera o tamanho das peças.** Uma peça 10×15 sai com exatamente 10 × 15 cm.
  A margem só muda quantas peças cabem na folha e a posição da grade.
- Exceção: o preset "Folha A4 inteira" usa a área útil como tamanho da peça (20,4 × 29,1 cm ligada, 21 × 29,7 cm desligada).
- Ao ligar/desligar, preview e contagem por folha atualizam na hora.

### Preset
| Campo | Descrição |
|---|---|
| Nome, Categoria | ex.: "10×15", categoria "Fotos" |
| LarguraMm, AlturaMm | tamanho da peça (exibido/digitado em cm) |
| UsarAreaUtil | bool — a peça ocupa toda a área útil (preset "Folha A4 inteira") |
| Formato | `Retangulo` \| `Circulo` (circulo = recorta a imagem em molde redondo, fora fica branco) |
| Encaixe | `Preencher` (corta excesso, centralizado) \| `Ajustar` (imagem inteira, sobra branco). **Na v1 quem decide é a chave "Cortar" da tela principal**; o campo existe no JSON mas não aparece no editor |
| EspacamentoMm | idem: na v1 quem decide é a chave "Espaço entre fotos" da tela principal |
| LinhaCorte | bool — traço fino (0,1 mm, cinza claro) no contorno de cada peça; no Circulo o traço é circular |
| Orientacao | `Automatica` (testa peça em pé e deitada, usa a que cabe MAIS por folha) \| `Retrato` \| `Paisagem` |
| GirarImagemAuto | bool — gira a imagem 90° se a orientação dela não bate com a da peça (default true) |
| Papel | referência ao papel (default A4) |
| ConfigDriver | opcional: impressora + DEVMODE (base64) salvos do diálogo do driver |
| Protegido | presets de fábrica = true: não podem ser editados/excluídos, só duplicados |

### Distribuição das imagens (fila)
1. Fila = imagens selecionadas, cada uma repetida pelo seu nº de cópias.
2. **Multiplicador global** (×1, ×2, ×3...) multiplica a seleção inteira; cópias por imagem podem ser ajustadas individualmente.
3. Peças preenchem as células em ordem, imagens diferentes **misturadas na mesma folha**, criando páginas conforme necessário.
4. Botão **"Completar folha"**: aumenta as cópias da última imagem até preencher a última página.
5. Grade centralizada na área útil.

### Opções da impressão (painel na tela principal)
- **Cortar para preencher a peça**: ligada = `Preencher`; desligada = `Ajustar` (foto inteira na proporção original,
  o lado maior limitado pela peça). **Vem do preset** ao selecioná-lo (`Preset.Encaixe`; editável no editor como
  "Foto no quadro") e pode ser mudada para o trabalho atual. Folha inteira vem desligada; fotos e 3×4 vêm ligadas.
  Com `Ajustar` em peça retangular, a linha de corte contorna a **foto**, não a sobra branca.
- **Linha de corte em volta das fotos** (contorno cinza de 0,1 mm): **vem do preset** (`Preset.LinhaCorte`; os de
  fábrica vêm **desligados** desde 03/12/2026, a pedido do usuário: quem quiser liga) e pode ser mudada no trabalho.
  A chave também começa desligada no modo livre. Independente das "Linhas de corte até a borda".
- **Espaço entre fotos** (default desligada) + valor em cm (0,1–5, default 0,2): vale para todos os tamanhos e é lembrado.
- **Linhas de corte até a borda**: vale para todos; **sempre começa desligada** (não é lembrada).
- **Margem de segurança** + valor em cm (0,1–5): **vem do preset** (`MargemSegurancaMm`, padrão 0,3 cm; 3×4 = 0,6 cm;
  editável no editor) e pode ser mudada para o trabalho atual. A chave sempre começa ligada.
- Abaixo da margem, texto mostrando a margem física informada pelo driver. Na L3250 ela é ~0,3 cm,
  então desligar a margem de segurança não muda nada no modo normal (só em impressão sem bordas, Fase 3).
- A prévia mostra hachurada a faixa da borda onde nada é impresso.

### Aviso de resolução
Se a imagem tiver menos de 150 DPI efetivos no tamanho de impressão, mostrar ícone de alerta na miniatura (não bloqueia).
Feito: selo ⚠ no canto da miniatura (tooltip com o DPI) e "⚠ N com resolução baixa" no resumo da lista.
Recalcula ao trocar de tamanho e ao ligar/desligar "Cortar".

### Refinamentos (v1.1)
- **Confirmar impressão** (`ConfirmarImpressaoForm`): resumo (impressora, tamanho, papel, folhas, peças, opções) + avisos
  (margem desligada, resolução baixa, folhas ajustadas à mão, última folha incompleta) + botão "Preferências da impressora"
  (o resumo é recalculado depois). Enter = Imprimir, Esc = Cancelar.
  **Ctrl+P** abre (01/12/2026). A **impressora pode ser trocada ali** (lista suspensa; é a mesma escolha do cartão de impressão e continua
  valendo se cancelar). Se a margem da outra impressora mudar a grade, os ajustes à mão somem com aviso e voltam ao escolher
  de novo uma com a mesma grade (`MainForm.ConfirmarImpressao`); se não couber, o Imprimir fica apagado.
- **Zoom na prévia** (convenção do Canva): **Ctrl + rodinha** = zoom no cursor (até 8×); rodinha = rolar
  (Shift = para o lado); a rodinha rola a tira de folhas (no pôster sem zoom, troca de folha); botão do meio arrasta a visão.
  Ctrl + / Ctrl − / Ctrl 0 e botões − / + / Ajustar. Sem zoom no duplo clique.
- **Mover foto no quadro** (chave, sempre começa desligada): arrastar uma foto muda o enquadramento
  (`ItemImagem.DeslocX/Y`, de -1 a 1; `EncaixeImagem.Deslocar`). Vale para todas as cópias daquela foto.
  Só tem efeito com "Cortar" ligado. Botão "Centralizar fotos" desfaz.
- **Girar foto** (botão ⟳ em cada linha da lista): +90° no sentido horário a cada clique, para todas as cópias
  daquela foto (`ItemImagem.Rotacao`). Rotação final = automática (deitar/levantar para caber) + a escolhida
  (`EncaixeImagem.RotacaoTotal` / `CalcularComRotacao`), então cada clique gira o que se vê na tela. Zera o enquadramento.
  Vale na prévia, na impressão, no pôster (usa `LarguraGirada/AlturaGirada`) e entra no Ctrl+Z. A miniatura gira junto.
- **Girar a peça na folha — ângulo livre** (como Word/Canva): com uma peça selecionada em "Editar a página", alça **↻**
  embaixo dela; arrastar gira em qualquer ângulo ("imã" de 3° em 0/45/90…, Shift = passos de 15°), mostrando o ângulo.
  Também "↻ Girar a peça na folha" no menu da peça / Ctrl+R (+90°). A peça INTEIRA (moldura + foto) gira no centro.
  **Nunca recusa**: gira no lugar, mesmo passando da margem (desde 08/12/2026, 3ª rodada; antes diminuía para caber:
  `EdicaoPagina.CaberGirado` com `EdicaoPagina.SemLimite`); girar ignora a regra de não sobrepor (mover depois volta a respeitar).
  Modelo: `_ajustes` guarda a moldura RETA (tamanho original, centrada no lugar) e `_girosPeca[(folha, célula)]` o ângulo
  (double). Seleção/mover/redimensionar/guias/alinhar trabalham na CAIXA girada (`EnvolventeGirado`) e convertem de
  volta com `MolduraPelaCaixa`; clique usa `PontoDentroGirado`; o contorno de seleção é desenhado girado.
  Linha de corte: peça reta (0/90/180/270) usa o retângulo normal; peça "torta" tem o contorno girado e NÃO gera
  "linhas até a borda" (só bloqueia as outras: `LinhasCorte.AteABorda(..., obstaculos)`).
  Some com os ajustes quando a grade muda; "Voltar a folha ao original" também zera.
  Diferente de "⟳ Girar a foto no quadro" (que só gira a imagem dentro da moldura).
- **Menu da peça** (botão direito numa foto da folha, em qualquer modo menos o pôster): Girar 90° / Duplicar / Remover.
  Peças são cópias de uma foto da lista, então: Duplicar = +1 cópia; Remover = −1 cópia (0 = sai da lista);
  "Girar só esta" numa foto com várias cópias divide a entrada da lista (antes / girada / depois) para a peça girar
  sem sair do lugar (`GirarUmaPeca`; cópias da mesma foto usam `ItemImagem.CriarCopia`, que compartilha as miniaturas).
  "Girar todas as cópias" gira a foto inteira. Com "Editar a página" e várias peças selecionadas, o menu vale para a
  seleção; atalhos Delete (remover) e Ctrl+D (duplicar). Tudo entra no Ctrl+Z.
- **Copiar / colar**: Ctrl+C (peças selecionadas, ou "Copiar" no menu da peça) guarda foto + nº de cópias e marca a
  área de transferência com o formato "FotoPrint.Pecas". Ctrl+V (na janela toda, menos digitando): se a marca está lá,
  soma as cópias (foto removida volta para a lista); senão cola **arquivos copiados no Explorador** ou **imagem copiada**
  (salva em %TEMP%\FotoPrint\colada-*.png e entra na lista). Testes não devem mexer na área de transferência do usuário.
  Desde 03/12/2026 as peças coladas entram na **folha ativa** (ver "Folhas contínuas e entre folhas"); com multiplicador,
  frente e verso ou pôster, continua somando cópias. **Ctrl+X** (ou "Recortar" no menu da peça) = copiar + remover.
- **Editar a página** (chave, **começa LIGADA** desde 07/12/2026, pedido do usuário): clicar seleciona, arrastar move, alças nos cantos redimensionam
  mantendo a proporção; setas = 0,5 mm (Shift = 5 mm). Mínimo 5 mm. **Pode passar da margem e sair do papel** (ver
  "Fora da folha", 08/12/2026); o imã das guias continua puxando para as bordas da área útil.
  **Seleção múltipla**: Ctrl + clique soma/tira; arrastar no fundo faz laço (pega o que o laço tocar); Ctrl+A; Esc limpa.
  O grupo move junto e redimensiona como um bloco (alças no retângulo que envolve todos).
  **Sobreposição (07/12/2026):** por padrão as peças PODEM ficar uma por cima da outra, como no Canva
  (`PreviewPagina.PermitirSobrepor`, `ConfigApp.PermitirSobrepor`, chave no menu Alinhar). Desligada: a peça encosta e
  para; arrastando na diagonal, desliza rente à peça do caminho (`MoverGrupoSemSobrepor`, `SemSobrepor`).
  Nos dois casos o imã das guias gruda a borda de uma na borda da outra.
  **Livre na folha**: só casas COM FOTO são peças. As casas vazias da grade (tracejadas) não se selecionam, não
  bloqueiam o caminho nem servem de guia (`PreviewPagina.Ocupadas`); casa vazia coberta por uma foto movida não é
  desenhada. (Erro corrigido em 07/11/2026: as vazias bloqueavam e as peças pareciam presas à grade.)
  Ajustes valem por folha (`_ajustes[(folha, célula)]`) e somem se a grade mudar (tamanho, papel, margem, espaço).
- **Guias de alinhamento** (como no Canva): ao mover, borda/centro da peça (ou do grupo) gruda na borda/centro das
  outras peças com foto, nas bordas da área útil e no centro da folha, a até 5 px na tela; linhas rosa.
  Segurar **Alt** move livre. Lógica em `Guias.Alinhar` (Core, com testes); a guia é aplicada antes do "sem sobreposição".
- **Alinhar ▾** (desde 1.6.2 é o ícone ⊟ ▾ da barra de ferramentas). **A referência é automática, como no Canva (09/12/2026):**
  1 peça, ou um GRUPO inteiro (Ctrl+G), alinha **em relação à folha**; 2 ou mais peças soltas alinham **entre si**
  (`PreviewPagina.AlinharEntreSi`; a escolha "Entre as peças / Em relação à folha" saiu; o menu mostra "Alinhando…").
  Entre si (`EdicaoPagina.AlinharEntreSi`): bordas/centros do retângulo que envolve a seleção; distribuir (3+ soltas) =
  pontas ficam, as do meio com espaços iguais. À folha: esquerda/direita/topo/base
  = bordas da área útil; centros = centro do papel. Várias peças vão juntas como um bloco (a formação não muda).
  Distribuir = espaços iguais entre as peças e até as bordas da área útil. Se sobreporia uma peça não selecionada ou
  não cabe, não aplica e avisa (`EdicaoPagina.Alinhar`). O menu tem também "Voltar a folha ao original".
- **Desfazer / refazer (qualquer mudança)**: Ctrl+Z, Ctrl+Y (ou Ctrl+Shift+Z) e botões ↶ ↷ sempre à vista.
  O histórico guarda a tela inteira (`EstadoTela`): fotos (ordem, cópias, enquadramento), tamanho escolhido, opções,
  multiplicador, ajustes à mão, aba e opções do pôster. Não guarda impressora nem tema. Até 80 passos.
  Registro: `RegistrarEstado()` no fim do `Recalcular` e ao concluir edições na prévia; adicionar várias fotos de uma vez
  vira um passo só. Fotos removidas não são descartadas (o Ctrl+Z traz de volta); descarte só ao fechar.
  Atalhos ficam no `ProcessCmdKey` da janela e não agem enquanto se digita num campo.
- **Linhas de corte até a borda** (chave, sempre começa desligada): prolonga as bordas das peças até a borda do papel
  para a refiladora, sem nunca passar por cima de uma peça (`LinhasCorte.AteABorda`).
- **Botão "↺ Padrão"** (preferências do driver): sempre visível; apagado quando a impressora já está no padrão.

### Completar folha
Botão abaixo da lista: "Completar folha (faltam N)". Soma cópias na ÚLTIMA foto da lista até encher a última folha,
sem abrir folha nova. Com multiplicador ×N arredonda para baixo (`Fila.CopiasParaCompletar`).

## Presets de fábrica (v1)
Resultado esperado do motor de layout em A4 (210×297), espaçamento 0, margem física 0:
- **Com margem**: margem de segurança ligada (área útil 204×291).
- **Sem margem**: margem de segurança desligada (área útil 210×297).
**Usar as duas colunas como casos de teste** em `FotoPrint.Core.Tests`.

| Categoria | Preset | Peça (cm) | Formato | Encaixe | Com margem | Sem margem |
|---|---|---|---|---|---|---|
| Fotos | 6×8 | 6 × 8 | Retângulo | Preencher | 9 | 9 |
| Fotos | 9×13 | 9 × 13 | Retângulo | Preencher | 4 | 4 |
| Fotos | 10×15 | 10 × 15 | Retângulo | Preencher | 2 | 2 |
| Fotos | 13×18 | 13 × 18 | Retângulo | Preencher | 2 | 2 |
| Fotos | 20×25 | 20 × 25 | Retângulo | Preencher | 1 | 1 |
| Fotos | Folha A4 inteira | área útil | Retângulo | Ajustar | 1 | 1 |
| Documentos | 3×4 | 3,2 × 4,2 (folga p/ alicate) | Retângulo | Preencher | 36 (margem 0,6 cm) | 45 (deitada) |
| Cartão de visita | 5×9 | 5 × 9 | Retângulo | Preencher | 12 | 12 |
| Cartão de visita | 5×8 | 5 × 8 | Retângulo | Preencher | 12 | 12 |
| Cartão de visita | 6×10 | 6 × 10 | Retângulo | Preencher | 8 | 8 |
| Redondos | 3×3 | 3 × 3 | Círculo | Preencher | 54 | **63** |
| Redondos | 4×4 | 4 × 4 | Círculo | Preencher | 35 | 35 |
| Redondos | 5×5 | 5 × 5 | Círculo | Preencher | 20 | 20 |
| Redondos | 6×6 | 6 × 6 | Círculo | Preencher | 12 | 12 |
| Redondos | 7×7 | 7 × 7 | Círculo | Preencher | 8 | **12** |
| Redondos | 8×8 | 8 × 8 | Círculo | Preencher | 6 | 6 |
| Redondos | 9×9 | 9 × 9 | Círculo | Preencher | 6 | 6 |
| Redondos | 10×10 | 10 × 10 | Círculo | Preencher | 4 | 4 |

3×3 e 7×7 sem margem são **encaixes exatos** (7 × 3 = 21 cm, 3 × 7 = 21 cm): testam a tolerância da seção Precisão.
Também testar: com margem física simulada de 5 mm, a margem de segurança ligada não soma 3 mm por cima (usa o maior valor).

Todos os presets de fábrica: LinhaCorte = false (desde 03/12/2026), Orientacao = Automatica, Protegido = true.
O 3×4 é impresso com 3,2 × 4,2 cm (folga para o alicate cortar o 3×4 de dentro) e tem `MargemSegurancaMm = 6`
(espaço para o alicate encaixar); os demais usam o padrão de 3 mm.
O programa **sempre abre em "Folha A4 inteira"** (`PresetsFabrica.Inicial`), com a foto inteira (sem cortes).
Tamanhos que faltarem são criados pelo usuário no editor de presets; não ampliar a lista de fábrica.
Fora da v1: adesivos/Silhouette, etiqueta escolar (kit multi-tamanho).

## Qualidade da impressão (regra do usuário, 09/11/2026)
**O programa nunca é o gargalo de qualidade.** Na impressão as fotos vão na resolução ORIGINAL (sem reduzir) e com
reamostragem `HighQualityBicubic`; quem decide a qualidade final é o driver (⚙ Preferências: qualidade, tipo de papel).
Não reintroduzir limite de DPI na impressão sem o usuário pedir. (Antes reduzia para 360 DPI; o driver da L3250 trabalha a 720.)
- `Impressao.FotosDaFolha`: carrega cada foto em tamanho real na hora da peça, uma vez por foto/giro, e libera quando a
  última peça dela já foi desenhada (memória limitada mesmo com muitas fotos diferentes na folha).
- Custo medido: folha 3×4 com 12 fotos 4000×3000 diferentes leva ~12 s para ir ao spooler (antes ~4 s).
- Pôster: também na resolução original (uma foto por vez na memória).
- PNG: a folha tem resolução fixa (600 DPI), então lá as fotos entram com até 600 DPI (`dpiMaximo`). PDF: original.

## Precisão (prioridade da v1)
O tamanho impresso tem que bater com o preset na régua. Regras:
- Core calcula tudo em `double`, em mm. Converter para unidades do Graphics **só no momento de desenhar**, sem arredondar posições intermediárias.
- Comparações de "cabe/não cabe" com tolerância de 0,01 mm (senão 7 × 30 mm em 210 mm pode dar 6 por erro de ponto flutuante).
- Posições calculadas a partir da borda do **papel**. Na impressão, o Graphics começa na área imprimível:
  descontar HardMarginX/Y na hora de desenhar (ou usar `OriginAtMargins` corretamente). Senão tudo sai deslocado ~3 mm.
- Não usar escala "ajustar à página" no PrintDocument. Desenhar em 100% com `Graphics.PageUnit = Millimeter`.
- Peça no modo Preencher: a imagem é cortada, nunca a peça é redimensionada. Recorte (clip) exatamente no contorno da peça.
- Linha de corte desenhada **sobre o contorno**, sem somar largura à peça.
- Testes do Core verificam tamanho e posição de cada célula (não só a contagem), incluindo a centralização da grade.
- Após a Fase 1: imprimir um 10×15 e um 5×5 na L3250 e medir com régua antes de seguir.

## Frente e verso com correção do verso (aba "Frente/verso") — feito 13/11/2026, aguardando teste real
Problema da loja: na L3250, com o frente e verso MANUAL do driver Epson ("Impressão frente e verso: Manual (União de
margem longa/curta)"; a folha da frente sai, o driver pede para virar a folha para a direita e devolver à bandeja),
o verso sai deslocado alguns mm. Cada impressora e cada modo têm o seu deslocamento → calibração por impressora + modo.
- **Lista:** 1ª foto = FRENTE, 2ª = VERSO, 3ª = frente do 2º cartão... (etiquetas na lista; cópias = as da frente,
  campo do verso desabilitado; foto sem par fica de fora com aviso). Tamanho/opções = os da aba Fotos (mesma coluna,
  com o bloco "Frente e verso" em cima). Editar página fica desligado (peças na grade).
- **Folhas** na ordem do driver: frente 1, verso 1, frente 2... (`FrenteVerso.Paginar`). No verso, a peça i fica atrás
  da frente i: margem longa espelha na horizontal, curta na vertical (`FrenteVerso.NoVerso`, via `CelulasDaPagina`).
- **Verso 180°** só com a chave "Girar o verso 180°" (desligada por padrão desde a 1.8.6; cópia em `_versosGirados`).
  Antes girava sozinho conforme a margem de união (`VersoPrecisaGirar180`) e a chave invertia.
- **Calibração** (`CalibracaoForm`, `FolhaCalibracao`): imprime 2 páginas com o frente e verso manual. Frente: cruzes
  pretas (braços ±22 mm) em 5 pontos (1 = centro; 2–5 perto dos cantos). Verso: nos mesmos pontos, réguas vermelhas
  X (12 mm abaixo) e Y (12 mm à direita), −8 a +8 mm, marcas de 0,5 mm. Contra a luz, olhando o verso, o número da
  régua onde passa a cruz É a correção, no sistema da página do verso (X → direita, Y → baixo). Simulado nos dois modos
  (deslocamento +1,5/−1 → lê −1,5/+1 → corrigido cai no 0). Guardado em `ConfigApp.AjustesVerso["impressora|Longa"]`.
- **Impressão:** `Impressao.Imprimir(..., deslocamento)` translada só as páginas do verso. PDF/PNG sem correção
  (é coisa da impressora). Confirmação lembra de escolher o modo Manual no driver e avisa se não calibrada.
- Ctrl+Z e projeto guardam o modo, a margem (longa/curta) e o "girar verso".

## Modo Pôster (aba "Pôster" na lateral direita) — feito
- Uma foto ampliada e dividida em várias folhas A4. **Cada foto da lista vira um pôster** (cópias × multiplicador valem).
- **Padrão do pôster da própria Epson**: cada folha com a sua margem normal da impressora, **sem sobreposição e sem
  sangria**. Depois de imprimir, a loja corta a borda branca e emenda as folhas lado a lado.
  (O motor ainda aceita sobreposição, mas a tela sempre passa 0. Não reintroduzir sem o usuário pedir.)
- "Escolher o tamanho por:" dois botões — **Nº de folhas** (na largura × na altura, 1–10) ou **Tamanho em cm**
  (largura da foto; a altura segue a proporção e aparece embaixo; usa o menor número de folhas, foto sempre inteira).
  Mostra "Pôster de L × A cm · N folhas A4 em pé/deitadas".
- Grade automática: testa c×l e l×c, folhas em pé e deitadas, e fica com a foto maior/menos cortada
  (`MotorPoster.PlanejarAutomatico`). "Atalhos de pôster": 2, 4, 6, 9, 12, 16 folhas (`PresetsPoster`), em cards.
- Opções: cortar para preencher (só em Nº de folhas; padrão: foto inteira) e **linhas de corte nas emendas**
  (padrão ligado): linha fina na borda da foto em cada lado onde a folha encontra outra. Na tela a linha é mais grossa
  (1,5 px) para ser vista em "Folha a folha". Não há nomes impressos nas folhas (a visão geral mostra A1, A2, B1…).
- Prévia: "Pôster inteiro" (foto + grade + folha atual em destaque) ou "Folha a folha" (igual à impressão).
  Edição de página/mover foto ficam escondidas nessa aba.
- Impressão: papel sempre em retrato; folha deitada é desenhada girada 90° (margens giradas com `MotorPoster.Girar`).
  Uma foto por vez na memória, reduzida a ~360 DPI no tamanho do pôster.
- Lógica em `MotorPoster` (Core, com testes); desenho em `RenderizadorPoster`.

## Tamanho livre na aba Fotos — feito (09/11/2026)
O mesmo esquema do pôster: "Tamanho" com três botões **Prontos | Medida | Quantidade**.
- **Prontos:** os cards (tamanhos de fábrica e do usuário).
- **Medida:** largura × altura em cm (⇄ troca; "Altura pela proporção da foto" usa a 1ª foto) → mostra "N por folha".
- **Quantidade:** "Fotos por folha" → o programa acha o MAIOR tamanho que cabe, na proporção da 1ª foto da lista
  (3 × 4 em pé se a lista estiver vazia; redondo = 1:1), testando todas as grades e a peça em pé/deitada
  (`TamanhoLivre.PorQuantidade`, Core, com testes; medida arredondada PARA BAIXO em 0,1 mm). Se couber mais que o pedido, avisa.
- Formato Retangular | Redondo nos dois. Ao trocar de Prontos para Medida/Quantidade, começa do tamanho que estava escolhido.
- O preset livre é refeito a cada `Recalcular` (`MontarPresetLivre`), no papel do último tamanho pronto, com as opções da tela.
  Entra no Ctrl+Z (`ConfigLivre` no `EstadoTela`) e no projeto (`LivreModo/Largura/Altura/Quantidade/Redondo`).
- "💾 Salvar nos tamanhos prontos" cria um preset do usuário na categoria "Meus tamanhos".

## Interface (tela principal) — repaginada em 09/11/2026
Inspirada no "Imprimir Imagens" do Windows. Prioridade: o funcionário consegue imprimir com 2 cliques e a prévia é grande.
- **Mais espaço para a folha (03/12/2026, pedido do usuário: "2 camadas de cabeçalho + rodapé"):** uma faixa só em cima
  e SEM rodapé. Na 1920 a prévia passou de ~795 para ~883 px de altura.
- **Cabeçalho (62 px, faixa única):** marca, "📁 Arquivo ▾", ↶ ↷ | no meio (`_barraCentro`) « , Mover foto / Editar página /
  Alinhar (ou Pôster inteiro | Folha a folha), » | Gerenciar presets, Configurações, tela cheia, tema e "Imprimir"
  (`_btnImprimirTopo`, só quando a lateral direita está recolhida). `ConferirCabecalho` mede o que os textos inteiros
  precisam; sem espaço (1366), presets/configurações viram só ícone e "MC Serviços" some.
- **Esquerda (304 px):** lista das imagens (miniatura, nome, cópias, girar, remover, arrastar para reordenar, alerta de DPI).
  "Adicionar imagens" e drag-and-drop de arquivos; resumo e "Completar folha" embaixo.
- **Centro:** só a prévia, com as folhas uma embaixo da outra. Flutuando embaixo (`BarraFlutuante`): **◀ Página X de Y ▶ à esquerda** (`_barraPaginas`) e o
  **zoom à direita**. Prévia estreita (`_paginaCurta`): "1 / 3" e zoom sem o "100%". `PreviewPagina.LarguraFlutuantes`
  diz quanto as pílulas ocupam; quando a folha chegaria nelas (folha deitada, pôster), a prévia deixa a faixa de baixo livre.
- **Direita (384 px):** `Segmentado` Fotos | Pôster. Cada aba é UMA coluna com uma só barra de rolagem (`ColunaRolavel`,
  sem barra horizontal). Fotos: "Opções da impressão" que abre e fecha (`CabecalhoSecao`; fechada mostra um resumo, em
  amarelo se a margem estiver desligada; sempre abre recolhida desde 08/12/2026; `ConfigApp.OpcoesAbertas` ficou sem uso) e "Tamanho" (Prontos | Medida |
  Quantidade). Cards compactos em **duas colunas** (80 px; nome, medida se diferente do nome, nº por folha; dica com a medida).
  Pôster: "Tamanho do pôster" (Nº de folhas | Tamanho em cm), opções e atalhos em duas colunas.
- **Cartão de impressão** (embaixo da lateral direita, fixo, fora da rolagem): **só a impressora e o Imprimir** (pedido do
  usuário, 03/12/2026). "⚙ Preferências" (• quando alteradas) e ↺ padrão ficam na **confirmação da impressão**; o papel
  aparece no resumo dela. **"Multiplicar a lista ×"** fica embaixo da lista de fotos (esquerda), acima do Completar folha.
- **Largura das laterais (07/12/2026):** puxar o vão entre a prévia e a lista (ou a lateral) muda a largura (cursor ↔;
  duplo clique volta ao padrão). Lista 240–560, lateral 330–640 (a 100%); lembradas em `ConfigApp.LarguraLista/LarguraLateral`
  (0 = padrão). `PrepararDivisorasLaterais` no `_raiz`.
- **Recolher laterais:** botões « » nas pontas da barra de cima da prévia escondem a lista de imagens e/ou a lateral de
  tamanhos (coluna vai a 0). Cada janela tem o seu estado; `ConfigApp.ListaRecolhida/LateralRecolhida` guarda como a
  próxima janela abre. Com as duas recolhidas a prévia vai de ~730 para ~1340 px de largura (1366).
- **Tela cheia:** F11 ou botão ⛶ no cabeçalho. Mostra SÓ a folha (pedido do usuário): esconde cabeçalho, cartão de impressão,
  laterais, barra de cima e zoom; sem borda, por cima da barra de tarefas. Aviso "F11 ou Esc para sair" por 2,5 s.
  F11 ou Esc volta (para o mesmo tamanho/posição). Rodinha troca de folha, Ctrl + rodinha dá zoom.
- Controles próprios em `Controles.cs`: `Botao`, `Interruptor`, `Segmentado`, `CabecalhoSecao`, `BarraFlutuante`, cards.
- Lembrar o último preset e a última impressora usados.

## Desempenho (09/11/2026)
Medido com dotnet-trace: o que mais pesava era ler as margens no driver (~1 s por impressora, mais em rede).
- Margens lidas ficam salvas em `ConfigApp.MargensSalvas` (impressora|papel|hash das preferências). O programa abre com
  elas na hora e confere em segundo plano (`ConferirMargensDepois`); depois de aberto, lê as das outras impressoras em
  segundo plano (`LerMargensDasOutrasImpressoras`) para trocar de impressora ser instantâneo.
- Impressora padrão via `GetDefaultPrinterW` (o `new PrinterSettings()` chegava a 1 s). Conferir menu/Enviar para
  (`AtualizarCaminhoSeMudou`, COM) roda fora da tela.
- Fotos: carrega reduzindo direto do arquivo (sem cópia em tamanho real), miniatura feita da prévia, até 4 fotos ao mesmo
  tempo (entram na ordem). A prévia desenha versões reduzidas (1400/700/350/175 px, `ItemImagem.ObterPreview(rot, largura)`):
  36 peças 3×4 pintam em ~15 ms.
- Cards só repintam se o layout mudou; fontes do `Tema.Fonte` são criadas uma vez só.
- Publicar com ReadyToRun ou sem compressão quase não mudou a abertura (~0,2 s) e dobrava o .exe: não usar.

### Visual e tema
- Tema **claro e escuro**. Na primeira vez segue o Windows; depois vale o que o usuário escolheu (config.json).
- Cores em `Tema.cs` (paleta única); controles próprios (`Botao`, `Interruptor`, `CardPreset`, `ListaTema`)
  pintam com `Tema.Atual`. Controles padrão recebem cores em `Tema.Aplicar`. Papéis via `Tag`:
  "superficie", "secundario", "aviso", "perigo".
- O papel na prévia é sempre branco (é o papel), nos dois temas.
- Telas da loja podem ser 1366 × 768: janela abre maximizada e nada pode depender de altura maior.

### Editor de presets (janela separada)
Criar / duplicar / editar / excluir presets e papéis personalizados, com preview ao vivo.
Campos do preset: nome, categoria, largura/altura (cm), formato, orientação, papel, linha de corte, girar foto.
Presets de fábrica: somente "Duplicar". Botão "Salvar configurações do driver no preset" (Fase 3).
Salvar explícito; trocar de item ou fechar com alterações pendentes pergunta "Salvar?".
Papéis: o A4 é fixo; papéis personalizados são guardados sempre em pé (largura ≤ altura).
Renomear um papel atualiza os presets que o usam; excluir um papel em uso é bloqueado.
Exportar/importar presets (arquivo .json com presets + papéis personalizados) para copiar entre os PCs.
Na importação, nomes repetidos ganham " (2)"; papel com mesmo nome e tamanho diferente é renomeado.
Regras (nomes livres, validação, mescla) ficam em `Catalogo` no Core, com testes.

## Driver da impressora
- Botão abre o diálogo nativo via P/Invoke `DocumentProperties` (winspool.drv) com DM_IN_PROMPT | DM_IN_BUFFER | DM_OUT_BUFFER,
  aplicando o DEVMODE resultante em `PrinterSettings.SetHdevmode` / `DefaultPageSettings.SetHdevmode`.
- O DEVMODE pode ser salvo no preset (base64) e reaplicado ao selecioná-lo, se for a mesma impressora. (pendente)
- Margens físicas (HardMarginX/Y) sempre lidas do driver atual, **com o DEVMODE escolhido aplicado**
  (assim "sem margens" na Epson zera a margem física e a chave de margem de segurança passa a importar).
- Feito (`Driver.cs`): botão "Preferências da impressora" no cartão de impressão; o DEVMODE fica lembrado **por impressora**
  em config.json (`DriverPorImpressora`); botão "↺ Padrão" volta ao padrão do driver.
- Papel: se o papel escolhido no driver tem as medidas do papel do preset (±1 mm, ex.: "A4 sem margens"),
  ele é mantido; senão o FotoPrint usa o papel do preset e avisa. Orientação sempre retrato (o motor gira as peças).

## Integração com o Windows Explorer
1. **Menu de contexto clássico** (HKCU, sem admin):
   `HKCU\Software\Classes\SystemFileAssociations\image\shell\FotoPrint` → (Default) "Imprimir com FotoPrint", Icon = caminho do exe
   `...\FotoPrint\command` → `"C:\caminho\FotoPrint.exe" "%1"`
   No Windows 11 aparece em "Mostrar mais opções".
   Usar `MultiSelectModel = Player` na chave do verbo para o item aparecer com mais de 15 arquivos selecionados
   (em vez de mexer no `MultipleInvokePromptMinimum`, que é global do Explorer).
   Ao abrir, se o menu/atalho já estiver instalado com outro caminho de exe, o programa corrige sozinho.
   **Versões antigas (02/12/2026):** ao abrir, `IntegracaoWindows.LimparVersoesAntigas` apaga o que outras versões deixaram:
   itens do botão direito em `image\shell` com nome "FotoPrint*" ou que abrem um `FotoPrint*.exe` (menos `FotoPrint2`),
   atalhos assim no "Enviar para" (menos "FotoPrint 2.lnk") e tipos "FotoPrint*.Projeto" antigos. Se a pessoa tinha um
   deles e não tinha o desta versão, instala o desta versão no lugar (o item continua, uma vez só).
2. **Enviar para:** atalho em `shell:sendto` (recebe todos os arquivos numa execução só).
3. **Instância única:** o Explorer abre um processo por arquivo. Usar Mutex nomeado + Named Pipe:
   a 1ª instância recebe os caminhos das demais, espera ~400 ms sem novos arquivos e abre uma janela só com todos.
   Se a janela já está aberta, novos arquivos são adicionados à lista.
4. Tela de configurações com botões "Instalar/Remover do menu de contexto" e "Instalar/Remover do Enviar para".
5. **Programa padrão para fotos e PDF (03/12/2026):** o Windows não deixa um programa se pôr como padrão sozinho. O botão
   "Usar como padrão" em Configurações registra o FotoPrint como programa capaz (HKCU: tipos `FotoPrint2.Imagem` e
   `FotoPrint2.Pdf` com `MultiSelectModel = Player`, `Software\FotoPrint2\Capabilities` com .jpg .jpeg .png .bmp .gif .tif
   .tiff .pdf, `RegisteredApplications\FotoPrint2`, `OpenWithProgids` de cada extensão) e abre
   `ms-settings:defaultapps?registeredAppUser=FotoPrint2`, onde a pessoa escolhe. O cartão mostra de quantos tipos ele é o
   padrão (lê `UserChoice`); "Tirar da lista" desfaz o registro. Caminho do exe corrigido em `AtualizarCaminhoSeMudou`.
   Feito: `InstanciaUnica.cs` (Mutex + pipe com `CurrentUserOnly`), `IntegracaoWindows.cs`, `ConfiguracoesForm.cs`.
   O usuário ativa pelo botão "Configurações"; nada é instalado sozinho.

### Várias janelas — trabalhos independentes (09/11/2026)
- Um processo só (`Janelas : ApplicationContext`), várias `MainForm`; o programa fecha quando a última janela fecha
  (fechar a primeira não fecha as outras: `OnMainFormClosed`). Título "FotoPrint — janela N" a partir da 2ª.
- Arquivo → "Nova janela (outro trabalho)" / Ctrl+Shift+N.
- Fotos vindas do Windows (instância única → `Janelas.Receber`, lote de ~400 ms) vão para a última janela ativa:
  vazia (sem fotos e sem projeto) recebe direto; com trabalho → TaskDialog "Abrir em janela nova / Juntar a este trabalho /
  Cancelar" com "Lembrar a escolha" (`ConfigApp.ArquivosDeFora`: null = perguntar, "nova", "juntar"; muda em Configurações).
- Projeto .fotoprint (duplo clique, Abrir, arrastar) numa janela com trabalho abre SEMPRE em janela nova.
- Arrastar fotos para uma janela junta nela (escolha explícita).
- Configuração única para todas as janelas (`Janelas.Config`); tema muda em todas. Presets editados numa janela só
  aparecem nas outras ao reabrir.

### Recortar foto, como no Word (03/12/2026)
- **Duplo clique** numa peça da folha (qualquer modo, menos o pôster) ou "✂ Recortar a foto" no menu da peça liga o modo
  de recorte: a foto INTEIRA aparece apagada e o recorte aceso, com alças pretas em "L" nos cantos e traços no meio dos
  lados. Arrastar alça = mexe o lado (Shift num canto mantém a proporção); arrastar dentro = move o recorte.
  **Enter, duplo clique ou clique fora da foto** aplicam; **Esc** (ou Ctrl+Z) cancela. "Tirar o recorte" no menu.
  **Peça girada na folha (07/12/2026):** o recorte trabalha no sistema da peça (`_recCentro`, `_recAngulo`; o mouse é
  girado ao contrário em `Local`) e é desenhado girado. Alça **↻** embaixo do recorte gira a peça na mesma tela
  (imã de 3° em 45°, Shift 15°); Enter aplica recorte + giro (`RecorteAplicado` leva o ângulo). No modo livre com peças
  movidas/giradas à mão, aplicar o recorte deixa as folhas manuais (`FixarTodasAsFolhas`) para nada sair do lugar.
- **Proporções prontas (09/12/2026, como a "Taxa de proporção" do Fotos do Windows):** durante o recorte, barra embaixo
  da foto: **[▭ Forma livre ▾] [⇄] [✔ Aplicar] [✕]**. O ▾ abre a lista (`MostrarProporcoesRecorte`): Forma livre,
  Original (a da foto), "Do tamanho da peça" (só nos tamanhos prontos) e `Core.ProporcaoRecorte.Prontas` (Quadrado, 3 × 4,
  5 × 7, 10 × 15, 13 × 18, 15 × 21, 20 × 25, A4, 9 : 16). Escolher = o maior recorte nessa proporção que cabe na foto,
  no mesmo lugar (`Recorte.NaProporcao`); com proporção escolhida TODAS as alças a mantêm (`ArrastarAlcaTravada`: no
  meio de um lado, o outro eixo acompanha centrado). ⇄ troca em pé ↔ deitada (o nome vira "15 × 10"); começa na
  orientação do recorte. A etiqueta em cima mostra só a medida (Enter/Esc continuam valendo, nas dicas dos botões).
- Vale para **todas as cópias** da foto. Guardado em `ItemImagem.Recorte` (fração 0–1 da foto SEM o giro escolhido,
  já com EXIF; `Core.Recorte` com testes: girar/desgirar, alças, pixels). `LarguraPx/AlturaPx` já são do recorte
  (`LarguraTotalPx/AlturaTotalPx` = foto inteira), então encaixe, DPI, pôster e medida natural seguem sozinhos.
  Prévia/miniatura recortadas (recorte pequeno relê o arquivo para não borrar); impressão/PDF/PNG usam
  `ItemImagem.CarregarParaImprimir` (resolução original recortada; JPG recortado entra no PDF como PNG sem perda).
- **Modo livre:** a peça fica do tamanho do recorte (a foto não muda de escala, como no Word). **Tamanho pronto:** a peça
  não muda; o recorte preenche a peça. Se o recorte trocar "deitada/em pé", o giro escolhido compensa o automático.
- Entra no Ctrl+Z (`FotoNaLista.Recorte`) e no projeto (`FotoProjeto.Recorte` = [x, y, l, a]).

### PDF (03/12/2026)
- Abrir PDF pelo "Adicionar imagens", arrastar, colar, "Enviar para" e **botão direito no PDF** ("Imprimir com
  FotoPrint", chave `SystemFileAssociations\.pdf\shell\FotoPrint2`, instalada/removida junto com a das imagens; quem
  já tinha o item das imagens ganha o do PDF ao abrir a versão nova). Pastas incluem os PDFs.
- **Cada página vira uma foto na lista** (nome "arquivo.pdf · pág. N"), com todas as opções de foto. No modo livre cada
  página fica **numa folha só dela** (`ItemImagem.PaginaPdf`; fotos soltas continuam juntas), a não ser com a chave
  "Juntar tudo na mesma folha" (grupo "Folhas" das opções, só no livre; no Ctrl+Z e no projeto: `ConfigLivre.Juntar`,
  `LivreJuntar`). Motor: `MotorLivre.Empacotar(..., sozinha)`. Leitura pelo leitor
  de PDF do Windows (`Windows.Data.Pdf`, TFM `net8.0-windows10.0.19041.0`, Windows 10 1809+), em `PaginasPdf`:
  PNG a **400 DPI** (lado máximo 9000 px) em `%TEMP%\FotoPrint\pdf\{guid}`; pastas com mais de 1 dia são apagadas
  ao abrir (só a 1ª instância). Atenção: o Windows informa o tamanho da página em 1/96 pol.
- **Tamanho real:** `ItemImagem.DpiDaMedida` = DPI da leitura, então no modo livre a página sai no tamanho do PDF
  (A4 = 21 × 29,7 cm), reduzida só o necessário para caber na área útil. Guardado no projeto (`FotoProjeto.DpiMedida`).
- PDF com senha ou estragado: entra na lista de "não foram abertos" e vai para o erros.log.

### Folhas contínuas e entre folhas, como no Canva (03/12/2026)
- **Tira de folhas:** a prévia mostra todas as folhas uma embaixo da outra ("Folha N" em cima de cada uma; 14 mm entre
  elas, crescem com o zoom). A rodinha rola; ◀ ▶ rolam até a folha; o "Página X de Y" segue a folha do MEIO da tela.
  Uma folha é a **ativa** (contorno em destaque): é nela que se edita, cola e usa o menu. Clicar noutra folha a ativa
  (`PreviewPagina.PaginaAtivada`); se a ativa sai da tela ao rolar, a do meio vira a ativa. As outras são desenhadas com
  `DadosDaPagina` (peças, molduras e giros de cada folha). O pôster continua uma folha por vez.
- **Arrastar para outra folha** (Editar a página ligado): levando a peça (ou a seleção) para cima de outra folha aparece
  um fantasma "Soltar na folha N"; perto da borda de cima/baixo a tira rola sozinha. Soltar dispara `MoverParaFolha`:
  - **Tamanho pronto (grade):** a foto entra na casa mais perto de onde foi solta; as outras andam uma casa (a lista é
    refeita pela fila: `Fila.Compactar`, que junta peças seguidas da mesma foto e clona quando ela reaparece).
  - **Modo livre:** todas as folhas viram **manuais** (`FixarTodasAsFolhas`): cada peça vira uma entrada com cópia 1 e
    `ItemImagem.FolhaFixa/MolduraFixa/GiroFixo` (do jeito que estava na tela, com ajustes e giros). A peça levada fica
    onde foi solta, ou no lugar livre mais perto (`EdicaoPagina.LugarLivre`). Folhas manuais vêm primeiro (renumeradas
    sem buracos: uma folha que fica vazia some); fotos novas e cópias a mais são arrumadas pelo motor em folhas novas
    DEPOIS delas. Em folha manual, mover/girar/redimensionar grava na própria peça (não em `_ajustes`) e a chave do
    layout ignora as folhas manuais. Mudar a medida na lista ou girar ⟳ muda a moldura fixa. "⟲ Arrumar todas as folhas
    sozinho" (menu Alinhar) volta ao automático. Tudo no Ctrl+Z (`FotoNaLista`) e no projeto (`FotoProjeto.Folha/Moldura/Giro`).
  - Não vale com multiplicador acima de ×1 (avisa) nem no frente e verso.
- **Ctrl+X / Ctrl+V:** recortar tira as peças e guarda a posição delas; colar põe na folha ativa: grade/livre automático =
  logo depois da última peça dela; folha manual = no mesmo lugar de onde veio (ou no livre mais perto).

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

### Tamanho pronto com medida por foto e folha em branco (07/12/2026, pedido da loja)
- Nos tamanhos prontos (Prontos, Medida, Por folha; fora do frente e verso e do pôster) cada linha da lista também mostra
  "[L] × [A] cm 🔒", com a medida do tamanho escolhido. Digitar muda **só aquela foto** (`ItemImagem.ProntaLarguraMm/
  ProntaAlturaMm`, separada da medida do modo livre); **↺** volta ao tamanho escolhido. Trocar de tamanho pronto não mexe
  na medida própria. No Ctrl+Z (`FotoNaLista.ProntaL/A`) e no projeto (`FotoProjeto.ProntaLarguraMm/AlturaMm`).
- **Folha em branco** (＋, Ctrl+Enter, botão direito no papel) também no pronto.
- Como funciona: com alguma foto de medida própria, ou com folhas manuais/em branco, o pronto passa a montar as folhas
  como o livre (`_soltas`; `MontarFolhasLivres(..., grade)` com `TamanhoPronto`: a medida própria ou a peça da grade, já
  deitada/em pé). Peças iguais saem na mesma grade (a última linha incompleta fica centralizada). Sem nada disso, a grade
  de sempre. Nas folhas manuais do pronto a peça segue o tamanho (muda junto ao trocar de tamanho, mesmo centro:
  `NoTamanho`); redimensionar à mão numa folha manual vira a medida própria (`GravarMolduraFixa`). "Completar folha"
  some quando está assim.
- Folhas manuais/em branco são de um modo só (livre ou pronto): ao trocar, as do outro modo ficam guardadas
  (`TrocarModoDasFixas`, `_fixasGuardadas`) e voltam ao voltar para ele.

### Cortar por foto e camadas (07/12/2026, pedido da loja)
- **✂ em cada linha da lista** (e "✂ Cortar para preencher (só esta foto)" no menu da peça): liga/desliga o corte só
  daquela foto (`ItemImagem.EncaixeProprio`, null = segue a chave geral; `EncaixeCom(geral)`). Aceso = cortada. Se ficar
  igual ao geral, volta a seguir o geral. Vale na prévia, impressão, PDF e PNG/JPEG (`Renderizador`, `ExportarPdf`),
  no DPI e no mover foto. No Ctrl+Z (`FotoNaLista.Encaixe`) e no projeto (`FotoProjeto.Encaixe`).
- **Camadas** (menu da peça → "☰ Camadas"; Ctrl+PgUp/PgDn uma camada, Ctrl+Shift+PgUp/PgDn frente de todas/fundo;
  Ctrl+] / Ctrl+[ no teclado americano): a ordem de desenho é a ordem das peças da folha (a última fica por cima), então
  `MudarCamada` deixa as folhas manuais (`FixarTodasAsFolhas`; no pronto vira o modo "solto") e troca só a ordem das
  peças daquela folha na lista, sem mexer na posição. A seleção acompanha. Bloqueado com multiplicador > ×1 e no frente e verso.

### Mexer como no Canva, ajustes de uso (08/12/2026, pedido do usuário: "a palavra-chave é UX")
- **Atalhos da seleção valem com o foco em qualquer lugar** (menos digitando num campo ou recortando): Ctrl+D, Delete/
  Backspace, setas (`PreviewPagina.Empurrar`), Ctrl+A, Esc limpa a seleção. Shift + clique também soma/tira peças.
- **Duplicar / remover / colar não rearrumam nada** nas folhas soltas (`_soltas`): `DuplicarSelecao` deixa as folhas
  manuais e põe a cópia 5 mm para baixo/direita (para dentro na borda; `DeslocamentoCopia`), por cima e selecionada;
  `RemoverSelecao` tira só aquelas peças (folha que fica vazia vira folha em branco, não some); `ColarNaFolhaAtiva`
  cola no lugar de origem (em cascata de 5 mm se já houver uma igual ali) e deixa o colado selecionado. Na grade
  continua somando cópias. Mover/girar/redimensionar uma peça de folha automática deixa as folhas manuais ao soltar
  (`AoConcluirEdicao`), então a peça fica onde foi posta mesmo depois de outras mudanças.
- **Lista e folha conversam:** clicar numa linha (sem arrastar; `LinhaImagem.Clicada`) seleciona a peça na folha
  (liga "Editar página" se preciso); a linha da peça selecionada fica com contorno de foco (`LinhaImagem.Selecionada`,
  `MarcarLinhasSelecionadas` via `PreviewPagina.SelecaoMudou`) e a lista rola até ela. Peça sob o mouse ganha contorno.
- **Medida na hora:** a medida da linha acompanha enquanto se arrasta/redimensiona a peça, e o que se digita no campo
  vale a cada tecla (`TextChanged`, sem esperar Enter; o campo onde se digita não é reescrito).
- **Rolagem não volta ao topo:** `RecriarLinhas` reaproveita as linhas (`LinhaImagem.Sincronizar`) e guarda a rolagem;
  `MontarCardsPresets` também guarda a rolagem da lateral.
- **Soltar arquivos em cima de uma folha** = entram nela, centrados no ponto do mouse (`PreviewPagina.PontoNaFolha`,
  `_pontoColar`); fora das folhas, só entram na lista. **Botão direito no papel → "Colar aqui"** cola no ponto clicado
  (peças copiadas vão em grupo, sem desmanchar a formação).

- **Ctrl+D repete o padrão (como no Canva):** duplicou, levou a cópia para outro lugar e deu Ctrl+D de novo nela = a
  próxima cópia anda a mesma distância (original → cópia), para fazer fileiras com espaço igual
  (`_ultimaDuplicacao`; sem mexer, repete os 0,5 cm). Não passa da área útil.
- **Esticar / deformar (como no Word ou o Ctrl+T do Photoshop):** com peças retas (0/90/180/270) selecionadas, aparecem
  alças nos MEIOS dos lados (barrinhas); puxar estica só aquele lado. **Shift + canto** estica sem manter a proporção.
  Os cantos sem Shift continuam mantendo a proporção. A foto INTEIRA vai esticada até a peça: `Encaixe.Esticar`
  (guardado em `ItemImagem.EncaixeProprio`, então Ctrl+Z, projeto e cópias levam junto); foto esticada não gira sozinha
  (`CalcularComRotacao` ignora o giro automático e a MainForm grava o giro que estava em `Rotacao`). Enquanto arrasta, a
  prévia já mostra esticada (`Renderizador.DesenharPagina(..., esticando)`). Ao soltar (`PreviewPagina.Esticou` →
  `MarcarEsticadas`), as folhas ficam manuais (cada peça uma entrada) e, no livre, o cadeado da linha destrava.
  Menu da peça: "⤢ Esticar a foto na peça (deformar)" liga/desliga; o ✂ da linha (ou desmarcar) volta a cortar.
  Lógica em `EdicaoPagina.Esticar/EsticarGrupo/MolduraPelaCaixaEsticada` (Core, com testes); PDF desenha com escala
  diferente em X e Y; o recorte (duplo clique) funciona na foto esticada. Fora do pôster, frente e verso e ×N.
  `FixarTodasAsFolhas` usa `GravarMolduraFixa`, então peça redimensionada no pronto não volta ao tamanho da grade.

### Menus, barra da peça, grupos e painel Posição, como no Canva (08/12/2026, pedido do usuário)
- **Menu da peça** (`MontarMenuPeca`, montado com `MenuCanva`: ícone, texto e atalho em "etiqueta" à direita;
  `RenderizadorMenu` desenha cantos arredondados e ✔ à direita): Copiar, Recortar, Colar, Duplicar, Excluir | Camada ▸,
  Alinhar à página ▸ (ou "Alinhar entre si ▸" com várias soltas), Agrupar/Desagrupar, Posição e camadas… | girar, espelhar, recortar a foto | Foto no quadro ▸
  (cortar / inteira / esticar) | Enviar para a folha ▸. Menu do papel: Colar aqui, Selecionar tudo | nova, duplicar,
  excluir folha | Camadas desta folha…
- **Um menu aberto por vez:** `MostrarMenu` guarda o aberto (`_menuAberto`) e fecha o anterior; trocar de janela
  (`Deactivate`) fecha o menu (antes o menu ficava "congelado" e um segundo abria por cima).
- **Botão direito na linha da lista** (`LinhaImagem.MenuPedido`) seleciona a peça e abre o mesmo menu.
- **Barra flutuante em cima da seleção** (`PreviewPagina.BotoesDaBarra` / `BarraClicada`): ⧉ duplicar, 🗑 excluir,
  ▣ agrupar (2+ peças) ou ◫ desagrupar, 📐 Posição, … (o menu da peça). Fica embaixo da alça ↻ se não houver espaço em
  cima; some enquanto arrasta, recorta e no pôster. A etiqueta de medida só aparece durante a ação.
- **Agrupar** (Ctrl+G / desagrupar Ctrl+Shift+G): deixa as folhas manuais e dá um número às peças (`ItemImagem.Grupo`;
  só vale em folha manual: `GrupoNaFolha`). Clicar, laço ou camadas pegam o grupo todo (`PreviewPagina.ComGrupo`);
  Ctrl+D do grupo cria um grupo novo; "Arrumar todas as folhas sozinho" desfaz os grupos. No Ctrl+Z e no projeto
  (`FotoNaLista.Grupo`, `FotoProjeto.Grupo`).
- **Painel "Posição"** (📐 da barra, menu da peça, menu Alinhar; abre POR CIMA da lista de imagens, ✕ volta):
  - *Organizar:* Para frente / Para trás / Para o topo / Para o fundo (`MudarCamada`), Alinhar à página (6 botões),
    Avançados: largura × altura (cm, 🔒 = proporção; só com 1 peça; `PreviewPagina.MedirSelecao`, mesmo centro), X e Y
    (canto do espaço da seleção a partir da borda do papel; `PosicionarSelecao`) e Girar em graus (`GirarSelecao`).
    Mínimo 5 mm; X/Y podem ser negativos (passar da margem). Arredondamento dos cantos com deslizador (`ControleCantos`).
    Vale a cada tecla; vira UM passo do Ctrl+Z ao parar de digitar (600 ms) ou
    sair do campo (`ConcluirEdicaoPosicao` → `PreviewPagina.ConcluirEdicao`).
  - *Camadas:* TODAS as folhas (título "Folha N", a ativa marcada), cada uma com as peças da FRENTE para o FUNDO (a de
    cima da lista fica por cima na folha), com alça ⠿, miniatura, nome e medida. Clique seleciona (Ctrl/Shift soma; peça
    de outra folha ativa a folha), botão direito = menu da peça, título = vai para a folha, arrastar muda a ordem dentro
    da folha (`MoverCamadaPara(indice, lugar final na ordem de desenho)`, grupo vai junto). Embaixo, "Fora das folhas".
    Atualiza sozinho (`PedirAtualizarPosicao`, uma vez por ciclo; não muda no meio de um arraste).
  - **Nomes na tela (08/12/2026, 4ª rodada):** o painel se chama **"Organizar"** e as abas **"Alinhar | Camadas"** (no
    código continua `Posicao`). Botão só com o ícone 🗂 ao lado do "Adicionar imagens" (`_btnPosicao`) abre na aba Camadas.
- **Rodinha do mouse nunca muda número** (`Campos.SemRodinha`, em todo `NumericUpDown` vestido): ela rola o painel em
  volta. Mudar valor = digitar ou setinhas.
- **Lista de imagens = camadas (08/12/2026, 2ª rodada):** cada linha tem a alça ⠿ à esquerda (cursor de mover); arrastar
  a linha (pela alça, foto ou nome) muda a ordem, e a ordem da lista é a ordem de desenho: **a de baixo na lista fica por
  cima na folha** (no painel Camadas é o contrário, a da frente em cima, como no Canva). Linha com altura fixa
  (`AlturaNormal`/`AlturaComMedida`; a linha da medida não é mais AutoSize) para o contorno de selecionada ficar inteiro;
  o cadeado tem sempre a mesma caixa (só o ícone muda).
- **Cantos arredondados** (menu da peça → "▢ Arredondar os cantos…" abre uma janelinha com deslizador + valor 0–100,
  como no Canva, `MostrarPopupCantos`/`ControleCantos`/`Deslizador`, muda ao vivo e vira um passo do Ctrl+Z ao fechar;
  ou o mesmo deslizador no painel Posição): `ItemImagem.Arredondar` (0–1; raio = valor × metade do lado
  menor), vale para todas as cópias da foto. Renderizador (prévia, impressão, PNG/JPEG) e PDF recortam e desenham a
  linha de corte arredondadas (`Renderizador.RaioDosCantos`/`AdicionarArredondado`; PDF `AddRoundedRectangle`). Com a
  foto inteira (sem cortar) quem arredonda é a foto. Não vale nos presets redondos. No Ctrl+Z e no projeto
  (`FotoNaLista.Arredondar`, `FotoProjeto.Arredondar`).
- **Confirmar impressão com prévia:** à esquerda do resumo, a folha como sai (`PreviaImpressao`, alimentada por
  `MainForm.FontePreviaImpressao`): sem guias nem casas vazias, só as folhas escolhidas em "Quais folhas", ◀ ▶ ou
  rodinha para passar; no frente e verso diz frente/verso, no pôster o nome da folha.
- **Ordem dos presets de fábrica:** Fotos começa pela Folha A4 inteira e vai do maior para o menor
  (A4, 20×25, 13×18, 10×15, 9×13, 6×8). A ordem que a pessoa arrumar à mão continua valendo.
- **Cursor:** fundo da folha com seta normal (não a cruz). **"Opções da impressão" sempre abre recolhida.**

### Arrastar como no Canva e fora da folha (08/12/2026, 3ª rodada, pedido do usuário)
- **Arrastar para mudar a ordem** (lista de imagens e painel Camadas): a linha levantada (sombra, contorno forte) segue
  o mouse e, assim que o meio dela passa do meio da vizinha, as outras deslizam para abrir espaço (animação curta); o
  lugar onde vai cair fica tracejado e as linhas que andaram ficam acesas. Ao soltar, desliza até o lugar e só então a
  ordem muda. Conta e animação em `ReordenarAnimado`. Na lista de imagens o arraste do Windows (DoDragDrop, que só
  trocava com o mouse em cima da outra linha) saiu: `LinhaImagem.ArrasteComecou/Moveu/Terminou` e o controle
  `ArrasteLista` cobre a lista enquanto arrasta (desenha uma "foto" de cada linha; rola sozinho perto das bordas).
  A rodinha do mouse rola a lista com a linha na mão (`FiltroRodinha`: o mouse fica preso na linha e a rodinha iria
  para o controle com foco).
- **Ordem da aba Imagens = ordem das fotos no trabalho:** nas folhas automáticas o motor segue a lista; nas folhas
  arrumadas à mão os LUGARES ficam e as fotos trocam de lugar pela ordem nova (`TrocarLugaresPelaOrdem`: a k-ésima foto
  fixa vai para o centro do lugar que era da k-ésima, com a medida e o giro dela). Antes só mudava qual ficava por cima
  e parecia que nada acontecia. Para mudar só a sobreposição, usar a aba Camadas.
- **Fora da folha:** as peças não ficam mais presas à margem nem ao papel (`EdicaoPagina.SemLimite` em mover,
  redimensionar, esticar, girar, setas e painel Posição; alinhar continua na área útil). O que passa do papel não
  aparece (recorte no papel) e não sai na impressão; a parte de fora da peça selecionada/levada aparece apagada
  (`DesenharForaDoPapel`). Soltar uma peça INTEIRA fora do papel (e fora de outra folha) tira ela da folha
  (`PreviewPagina.SairamDaFolha` → `TirarDaFolha`): vai para `_foraDasFolhas`, apagada em "Fora das folhas" no painel
  Camadas, com o lugar de antes guardado; clique = repor na folha ativa (`ReporNaFolha`, por cima das outras), botão
  direito = repor / excluir de vez. Etiqueta vermelha "Soltar aqui tira a foto da folha" enquanto leva; aviso no topo
  ao soltar. No Ctrl+Z (`EstadoTela.Fora`); não vai para o projeto (Novo/Abrir limpam). A confirmação da impressão
  avisa peças que passam da margem e fotos fora das folhas.
- **A margem da impressora nunca mexe no que foi arrumado (09/12/2026, bug "o Ctrl+P bagunça as peças"):** a margem
  física lida do driver muda ao trocar de impressora, ao mexer nas Preferências (Ctrl+P → ⚙) ou na releitura em segundo
  plano. Antes isso (1) empurrava/encolhia as peças das folhas manuais para dentro da área útil (`FixaNaArea`, removida:
  a peça fica onde a pessoa pôs) e (2) apagava os ajustes à mão da grade. Agora toda troca causada pela impressora passa
  por `RecalcularMantendoPecas` (MainForm.Impressora.cs): com peças mexidas, deixa as folhas manuais antes; onde não dá
  (frente e verso, ×N), devolve os ajustes se a grade nova tiver as mesmas casas, senão avisa na confirmação.
  `NoTamanho` não vira a peça só porque a grade passou a deitá-la. Mudanças da pessoa (margem de segurança, tamanho,
  espaço) continuam rearrumando as folhas automáticas como antes. A mesma `FixaNaArea` era a causa de "esticar /
  cortar / recortar uma peça que passa da folha puxa ela (e as outras) de volta para dentro" (conferido: 1.5.0 puxava,
  1.5.1 não).
- **Hover mais forte, como no Canva (09/12/2026):** `Paleta.ContornoHover` (azul da marca no claro, ciano no escuro,
  meio transparente) + `SuperficieHover` mais forte. Sob o mouse: botões neutros e fantasmas ganham fundo + contorno,
  botões "ligados" contorno `Foco`, cards de tamanho/pôster contorno de 2 px, opções do `Segmentado` fundo + contorno,
  linhas da lista de imagens (`LinhaImagem.AcompanharMouse`: todos os controles de dentro avisam) e do painel Camadas
  contorno, peça na folha contorno de 2 px. Menus continuam só com o fundo.
- **Seleção na folha como no Canva (09/12/2026, 2ª rodada):** peça sob o mouse 2,5 px e selecionada 3 px (`Destaque`);
  alças = bolinhas brancas nos cantos, pílulas brancas nos lados e ↻ numa bolinha branca, todas com sombra e contorno
  cinza fino (`DesenharAlcaBranca`), visíveis sobre qualquer foto. Seleção de várias/girada: retângulo cheio de 2 px.
- **"Editar página" volta ao voltar para Fotos:** frente e verso e pôster desligam a chave; antes ela ficava desligada
  ao voltar e parecia que a folha tinha travado (o painel Camadas religava). Agora `AplicarModo` guarda
  (`_editarAntesDoModo`) e devolve.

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

### Arrastar e soltar (adiantado da Fase 6)
- Arrastar arquivos ou pastas do Explorer para qualquer parte da janela. Pastas: as imagens de dentro (sem subpastas), por nome.
- Arrastar uma linha da lista (pela alça, foto ou nome) muda a ordem (animado, ver "Arrastar como no Canva"); a ordem
  das peças na folha segue a lista.

## Projeto (.fotoprint) e PDF — feito (09/11/2026)
- Botão **"📁 Arquivo ▾"** no cabeçalho: Novo (Ctrl+N), Abrir (Ctrl+O), Salvar (Ctrl+S), Salvar como (Ctrl+Shift+S),
  Exportar PDF (Ctrl+E). O título da janela mostra o nome do projeto e "•" quando há alteração não salva;
  Novo/Abrir/fechar perguntam se quer salvar.
- **Projeto `.fotoprint`** (`Projeto.cs`): zip com `projeto.json` (fotos, cópias, enquadramento, giro, preset embutido,
  opções, ajustes/giros das peças, opções do pôster) + as FOTOS em `imagens/` (sem recomprimir; cada arquivo uma vez).
  Abre igual em outro PC. Grava num .tmp e troca no fim. Ao abrir, extrai em `%TEMP%\FotoPrint\projetos\{guid}`
  (protege contra nomes maliciosos). O preset é resolvido por: de fábrica pelo nome → personalizado igual → o embutido.
  Abrir: leitura em segundo plano (`CarregarProjeto`) e aplicação na thread da tela (`AplicarProjeto` via `NaTela`) —
  mexer em controles fora da thread da tela quebra. Arrastar/abrir um .fotoprint pela lista também abre o projeto.
- Duplo clique em .fotoprint: opcional em Configurações (HKCU `.fotoprint` → `FotoPrint.Projeto`); caminho corrigido sozinho.
- **PDF na qualidade máxima** (`ExportarPdf.cs`, PDFsharp 6.1.1): página no tamanho exato do papel em mm; JPG original
  entra byte a byte (sem recomprimir) quando a orientação EXIF é 1; outros formatos/fotos giradas pelo EXIF entram em
  PNG sem perda na resolução total; linhas de corte em vetor. Mesma lógica do `Renderizador` (giros, recortes, círculo).
  Funciona nas abas Fotos e Pôster (folha deitada = página deitada).
- **PNG com fundo transparente** (`ExportarPng.cs`, menu Arquivo / Ctrl+Shift+E): um PNG por folha
  ("nome - folha 01.png"...), **600 DPI** (qualidade máxima, pedido do usuário: 300 DPI + fotos reduzidas a 360 DPI
  perdiam qualidade) gravado no arquivo, no tamanho exato do papel (A4 = 4961 × 7016 px), 32 bits. As fotos entram com
  até 600 DPI na peça (`ObterParaImpressao(dpiAlvo: 600)`; nunca aumenta). ~1,4 s e ~380 MB de pico por folha.
  O papel fica transparente; só fotos e linhas de corte (se ligadas). Fotos PNG sem fundo continuam sem fundo
  (`CarregarCompleta(transparente: true)`; na impressão continuam sobre branco). Pôster: uma imagem por folha
  (folha deitada = imagem deitada). O desenho roda fora da tela (`Task.Run`) com tudo copiado antes.
- **JPEG em alta qualidade** (07/12/2026; menu Arquivo / Ctrl+Shift+J): o mesmo do PNG (600 DPI, um arquivo por folha),
  papel BRANCO, 24 bits, qualidade 100 (`ExportarPng.Fotos/Poster(..., jpeg: true)`).
- **Escolher as folhas, como no Canva (07/12/2026):** imprimir, PDF, PNG e JPEG perguntam quais folhas: vazio = todas,
  "1-3, 5, 8", ";" também separa, "5-" = da 5 ao fim, "-3", ao contrário ("5-3") (`Core.SelecaoFolhas.Ler/Descrever`,
  com testes; campo `SeletorFolhas` com a linha que diz "2 de 8 folhas: 1, 3" ou o erro). Na impressão o campo fica na
  confirmação ("Quais folhas"; com erro, Imprimir apagado; vale só para aquela impressão). Nas exportações, uma janela
  antes de salvar (`EscolherFolhas`; com 1 folha nem aparece). Frente e verso: o número é da FOLHA de papel (frente +
  verso; `PaginasDasFolhas`); pôster: folhas do pôster. Os arquivos PNG/JPEG levam o número da folha na tela
  ("folha 03"). Ajustes, giros e correção do verso seguem a página original (`idx[j]`).
- Erros vão para `%TEMP%\FotoPrint\erros.log` (`Registro.Erro`).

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

## Regras de trabalho
- Ao fim de cada fase, rodar `dotnet build` e `dotnet test` sem erros antes de considerar pronta.
- Não avançar de fase sem o usuário confirmar o teste real na impressora (EPSON L3250).
- Interface e mensagens em português do Brasil.
- Medidas sempre em mm no Core; nunca pixels. Na tela, sempre cm.
