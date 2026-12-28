# FotoPrint: especificação

Como cada parte funciona e as decisões do dono, por assunto. O que mudou em cada versão está no `HISTORICO.md`;
quando os dois divergirem, vale o mais recente.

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
  **Ctrl+P** abre (01/12/2026). A **impressora pode ser trocada ali** (lista suspensa; é o único lugar de trocar, e continua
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
- **Dois jeitos** ("Fotos do pôster", no alto da lateral): **Um por foto** = automático, só ver, cada foto da lista vira um
  pôster (cópias × multiplicador valem); **Montar** = as fotos ficam soltas no pôster, para mexer (ver abaixo).
  Entrando na aba com uma foto, abre em Montar (a foto começa igual ao automático); com mais de uma, pergunta.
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
- Prévia: "Pôster inteiro" (foto + grade + folha atual em destaque, com a margem das folhas da ponta hachurada em volta),
  "Folhas separadas" (todas as folhas lado a lado, cada uma com a sua margem, como saem da impressora) ou "Folha a folha".
  Na montagem, "Ver as folhas separadas" fica na lateral (só ver; o mesmo botão volta a editar). A margem não aparece nas
  emendas do pôster inteiro de propósito: ali a foto continua na folha vizinha.
  Edição de página/mover foto ficam escondidas no automático.
- Impressão: papel sempre em retrato; folha deitada é desenhada girada 90° (margens giradas com `MotorPoster.Girar`).
  Uma foto por vez na memória, reduzida a ~360 DPI no tamanho do pôster.
- Lógica em `MotorPoster` (Core, com testes); desenho em `RenderizadorPoster`.

### Pôster montado à mão (22/12/2026) — `MainForm.MontagemPoster.cs`, contas em `MontagemPoster` (Core, com testes)
- O pôster inteiro é UMA folha na tela, do tamanho das folhas A4 emendadas (`QuadroPoster`, só a parte que imprime), com
  todas as ferramentas do Livre: mover, cortar, esticar, girar, camadas, duplicar, colar, várias fotos, vários pôsteres.
  As divisas das folhas A4 aparecem por cima, só na tela, em tracejado vermelho com faixa branca (também no automático). Na impressão, PDF, PNG e JPEG ela é cortada em folhas A4
  (`FolhasDaMontagem`); escolher folhas na confirmação vale para as folhas A4.
- Foto nova entra no pôster que está na tela, sem mexer nas outras; em pôster vazio, ocupa o pôster. Cópias viram peças.
- "Mexer nas fotos" (no automático) leva os mesmos pôsteres, um por foto, para a montagem. "Virar as folhas" troca em pé ↔
  deitadas. "Arrumar as fotos de novo" junta todas no primeiro pôster.
- Mudou o tamanho do pôster: foto que ninguém mexeu vai para o lugar automático novo; o arranjo feito à mão cresce ou
  diminui inteiro, e voltar ao tamanho de antes devolve exatamente o que era.
- Com uma foto a grade se vira sozinha, como no automático; com várias, vale exatamente a largura × altura escolhida.
- Posição, medida, corte e moldura da montagem são só dela: a aba Fotos continua como estava (`TrocarLadoDasFotos`).
- **Entrar no Pôster vindo das Fotos** (`EscolherTipoDePoster`): com folha arrumada ou mais de uma foto, pergunta; a primeira opção é "Usar a folha
  como está montada": cada folha vira um pôster, com o mesmo arranjo (lugar, giro, corte, moldura e cantos), aumentado para o tamanho do pôster
  (`MontagemPoster.DaFolha`). Uma foto só, sem mexer, entra direto. Com pôster já começado, só pergunta se a folha mudou desde então.
- "Multiplicar a lista" não vale na montagem. Silhouette (SVG/DXF) continua bloqueado na aba Pôster.
- Projeto: `ProjetoDados.Montagem`; projeto antigo de pôster abre no automático, como sempre.

## Tamanho livre na aba Fotos — feito (09/11/2026)
Seção "Layout da folha" da aba Folha: em cima, **Livre | Por medida | Por Quantidade**; embaixo, os tamanhos prontos (com busca).
Escolher outro cartão, ou vir de um desses modos, reagrupa todas as fotos na ordem da lista (`ReagruparNoMolde`). Com um cartão escolhido, nenhum dos três fica aceso.
- **Por medida:** largura × altura em cm (⇄ troca; "Altura pela proporção da foto" usa a 1ª foto) → mostra "N por folha".
- **Por Quantidade:** "Fotos por folha" → o programa acha o MAIOR tamanho que cabe, na proporção da 1ª foto da lista
  (3 × 4 em pé se a lista estiver vazia; redondo = 1:1), testando todas as grades e a peça em pé/deitada
  (`TamanhoLivre.PorQuantidade`, Core, com testes; medida arredondada PARA BAIXO em 0,1 mm). Se couber mais que o pedido, avisa.
- Formato Retangular | Redondo nos dois. Ao trocar de um cartão para Por medida/Por Quantidade, começa do tamanho que estava escolhido.
- O preset livre é refeito a cada `Recalcular` (`MontarPresetLivre`), no papel do último tamanho pronto, com as opções da tela.
  Entra no Ctrl+Z (`ConfigLivre` no `EstadoTela`) e no projeto (`LivreModo/Largura/Altura/Quantidade/Redondo`).
- "💾 Salvar nos tamanhos prontos" cria um preset do usuário na categoria "Meus tamanhos".

## Interface (tela principal) — reformulada em 22/12/2026
Da esquerda para a direita, na ordem do trabalho: **o que vou fazer** (trilho) → **com quais fotos** (lista) → **conferir e mexer**
(folha) → **ajustar e imprimir** (painel). O porquê e a regra de onde entra função nova: `docs/interface-nova/PLANO.md`.
(Trechos mais antigos deste arquivo que citam "aba Recorte", "Organizar" ou "barra de cima" valem com os nomes daqui.)
- **Barra de cima (62 px):** Início, "Arquivo ▾", ↶ ↷ | ferramentas da foto | "Exportar ▾", Tela cheia, "…" e **Imprimir**, sempre à vista
  (a dica dele diz a impressora). Ferramentas: recortar, espelhar, cantos, traçado, molduras | alinhar, travar, posição | contorno
  (`AtualizarBarraSelecao`; faltando espaço, saem as menos usadas). Não ganha botão novo sem o dono pedir.
- **Trilho (86 px):** Fotos, Frente e verso, Pôster, Silhouette (`_segModo`, mesmos números de modo de antes: 0 a 3).
- **Painel Camadas (304 px):** abas **Camadas** (a lista) e **Posição**. No frente e verso, só a lista.
  - *Posição* (`MainForm.Posicao.cs`): ordem, alinhar à página, espaço igual (2+), medida, X e Y, girar, travar. Sem foto escolhida, apagada.
  - *Camadas:* miniatura, nome, medida (clique para mudar), cópias, "…" e o ⚠ de resolução; arrastar muda a ordem (no Livre, só quem fica por cima: a de baixo da lista). As fotos fora das folhas ficam no pé (`ListaFora`). Ctrl e Shift + clique
  escolhem várias, mesmo de folhas diferentes (`_escolhidas`). Embaixo, o resumo e "Repetir fotos" (Completar folha e "Tudo da lista ×N"; aceso e com o número quando N > 1, para ninguém imprimir a mais sem ver).
- **Folha:** uma embaixo da outra. Em cima de cada uma: ↑ ↓ duplicar, excluir e +; embaixo da última, "+ Adicionar página" (não no
  pôster nem no frente e verso). Só a peça selecionada e a sob o mouse têm marca em volta. Flutuando: páginas, nova folha e "…" da folha (esquerda), zoom (direita). Prévia estreita: "1 / 3",
  depois saem − e + e por fim a barra do zoom (Ctrl + rodinha continua). No pôster, a faixa de cima escolhe como ver.
- **Painel (384 px):** abas **Folha** (Pôster, no pôster) e **Foto**, cada uma uma coluna de `SecaoPainel` com uma rolagem só.
  - *Folha:* Layout da folha, Foto no quadro, Margem e espaço (título em amarelo sem margem), Contorno e linhas de corte. Frente e
    verso acrescenta "Verso"; Silhouette, "Linha de corte da máquina" e "Marcas de registro".
  - *Pôster:* Como montar, Tamanho do pôster (com os atalhos), Emendas.
  - *Foto:* Medida, Enquadrar, Girar e espelhar, Moldura e cantos, Contorno. Vale para as fotos
    selecionadas ou, onde não há seleção (frente e verso, pôster um por foto), para a última clicada (`AlvoDoPainel`).
    Mudar algo não tira a seleção (`ComSelecao`).
- **Procurar (Ctrl+K, ou no "…"):** lê o catálogo `Acoes` e os tamanhos prontos. Faz a ação ou abre a seção e pisca o título (`IrParaSecao`). O que
  não dá para usar agora diz por quê (`Acao.Falta`). Busca sem acento, em `BuscaDeAcoes` (Core, com testes).
- **Impressora, "⚙ Preferências" e ↺ padrão** ficam na **confirmação da impressão**, com o papel no resumo. O painel não tem mais o cartão
  de impressão no pé (23/12/2026).
- **Largura das laterais (07/12/2026):** puxar o vão entre a prévia e a lista (ou a lateral) muda a largura (cursor ↔;
  duplo clique volta ao padrão). Lista 240–560, lateral 330–640 (a 100%); lembradas em `ConfigApp.LarguraLista/LarguraLateral`
  (0 = padrão). `PrepararDivisorasLaterais` no `_raiz`.
- **Esconder laterais:** F9 (ou "…") esconde a lista e o painel; as abas « » na beirada da folha trazem cada uma de volta. Cada janela tem
  o seu estado; `ConfigApp.ListaRecolhida/LateralRecolhida` guarda como a próxima abre.
- **Tela cheia:** F11 ou "…" da barra de cima. Mostra SÓ a folha (pedido do usuário): esconde cabeçalho, cartão de impressão,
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
- Feito (`Driver.cs`): botão "Preferências" na confirmação da impressão; o DEVMODE fica lembrado **por impressora**
  em config.json (`DriverPorImpressora`); botão "↺ Padrão" volta ao padrão do driver.
- Lista de impressoras: relida do Windows ao mandar imprimir, ao abrir a lista e no ⟳. A escolhida não muda; se saiu do Windows, vale a padrão.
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
- **Fotos entre projetos** (28/12/2026): Ctrl+C / Ctrl+X numa aba e Ctrl+V na outra; botão direito → "Levar para outro projeto"
  (copiar ou mover); ou arrastar da folha ou da lista até a aba (sempre copia, a origem não muda; ＋ = projeto novo; parar em cima abre a aba).
  - A foto guarda lugar, medida, corte, giro, moldura e grupo. Papel diferente: o conjunto encolhe só se não couber. Num tamanho pronto,
    entra na grade; no frente e verso, no pôster automático e com "Multiplicar", entra pela lista.
  - Mover só tira da origem depois que o destino recebeu. Foto travada não sai (dá para copiar). O Ctrl+Z é de cada aba.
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

### Editar no Fotos do Windows (23/12/2026)
- "Editar foto" fica no topo da aba Foto (fora das seções), na barra de cima e no botão direito.
- Vai uma cópia (em `%TEMP%\FotoPrint\editar`), com o recorte e o espelho já aplicados. O arquivo do cliente nunca é alterado.
- A cada Salvar (por cima ou "como cópia" na mesma pasta), a foto muda na folha: mesmo lugar, moldura e cópias; um Ctrl+Z por vez. Vale para
  as entradas escolhidas; uma foto de cada vez.
- Girada ou cortada no editor: o quadro que tinha a proporção da foto acompanha, com a mesma área e o mesmo centro. Moldura e tamanho pronto não mudam.
- Com janela aberta, arraste ou recorte em andamento, a troca espera. O projeto salvo guarda a foto editada.

### PDF (03/12/2026)
- **Abre em folha inteira** (22/12/2026): chegando o primeiro PDF, sozinho ou junto com fotos, a aba Fotos vai para "Folha A4
  inteira" (`ComecarEmFolhaInteira`), cada página numa folha, sem cortar. Quem quiser troca para o Livre. Não muda nada se já
  há PDF na lista, se a pessoa já arrumou peças à mão ou fora do Livre. A margem de segurança (0,3 cm) continua valendo.
- Abrir PDF pelo "Adicionar imagens", arrastar, colar, "Enviar para" e **botão direito no PDF** ("Imprimir com
  FotoPrint", chave `SystemFileAssociations\.pdf\shell\FotoPrint2`, instalada/removida junto com a das imagens; quem
  já tinha o item das imagens ganha o do PDF ao abrir a versão nova). Pastas incluem os PDFs.
- **Cada página vira uma foto na lista** (nome "arquivo.pdf · pág. N"), com todas as opções de foto. No modo livre cada
  página fica **numa folha só dela** (`ItemImagem.PaginaPdf`; fotos soltas continuam juntas). O botão "Juntar tudo na
  mesma folha" (Livre, `MainForm.Juntar.cs`) traz tudo para uma folha, fotos e páginas; se não couber, pergunta entre diminuir e manter os
  tamanhos. (`ConfigLivre.Juntar`/`LivreJuntar` ficaram só para abrir projetos antigos.) Motor: `MotorLivre.Empacotar(..., sozinha)`. Leitura pelo leitor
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

### Tamanho pronto com medida por foto e folha em branco (07/12/2026, pedido da loja)
- Nos tamanhos prontos (Prontos, Medida, Por folha; fora do frente e verso e do pôster) a aba Foto (antes, a linha da lista) também mostra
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
(O painel "Organizar" descrito aqui virou, em 23/12/2026, as abas Camadas e Posição do painel da esquerda: ver "Interface". A lista de
camadas separada, `MoverCamadaPara`, não existe mais.)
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
- **Ordem da lista = ordem das fotos no trabalho** (no Livre, desde 23/12/2026, arrastar muda só quem fica por cima; o que segue vale nos tamanhos prontos)**:** nas folhas automáticas o motor segue a lista; nas folhas
  arrumadas à mão os LUGARES ficam e as fotos trocam de lugar pela ordem nova (`TrocarLugaresPelaOrdem`: a k-ésima foto
  fixa vai para o centro do lugar que era da k-ésima, com a medida e o giro dela). Antes só mudava qual ficava por cima
  e parecia que nada acontecia.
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
