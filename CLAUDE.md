# FotoPrint — Gerenciador de impressão de imagens (MC Serviços)

> Programa Windows para imprimir imagens em layouts pré-definidos (presets),
> no estilo do "Imprimir Imagens" nativo do Windows, porém com presets ilimitados, tamanhos
> personalizados, modo colado com linha de corte, molde redondo e modo pôster.
> Usado por TODOS os funcionários da loja → simplicidade é requisito, não detalhe.

## Stack (não trocar sem perguntar)
- C# / .NET 8, **WinForms** (`net8.0-windows`)
- Impressão: `System.Drawing.Printing` (PrintDocument, PrintPreviewControl)
- Imagens: `System.Drawing` (formatos: JPG, PNG, BMP, GIF, TIFF). Respeitar a **orientação EXIF** (fotos de celular).
- Persistência: JSON em `%AppData%\FotoPrint2\` (presets.json, papeis.json, config.json)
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
| `MainForm.Acoes.cs` | catálogo das ferramentas (`Acao`): Procurar (Ctrl+K), Exportar, "…" do programa, da folha e da lista |
| `MainForm.Painel.cs` | painel da direita, Folha / Foto; tudo da aba Foto (medida, enquadrar, girar, moldura, contorno) e a medida editada na lista |
| `MainForm.Ferramentas.cs` | ferramentas da foto na barra de cima (`_barraSelecao`) e o menu Alinhar |
| `MainForm.SelecaoLista.cs` | várias fotos escolhidas na lista, de folhas diferentes (`_escolhidas`) |
| `MainForm.Lateral.cs` | aba Folha e aba Pôster: as seções, os cartões, `AplicarModo`, resumo das seções |
| `MainForm.TamanhoLivre.cs` | Livre / Por medida / Por Quantidade, medida por foto, moldura fixa (`GravarMolduraFixa`) |
| `MainForm.FrenteVerso.cs`, `MainForm.Poster.cs` | os dois trabalhos especiais |
| `MainForm.MontagemPoster.cs` | pôster montado à mão: o quadro, as fotos nele, as folhas A4 que saem (contas em `MontagemPoster`, no Core) |
| `MainForm.EdicaoPagina.cs` | alinhar, linhas de corte, ajustes/giros à mão (`_ajustes`, `_girosPeca`), zoom |
| `MainForm.Historico.cs` | Ctrl+Z (`EstadoTela`) e TODOS os atalhos de teclado (`ProcessCmdKey`) |
| `MainForm.Janela.cs` | laterais escondidas (F9), largura puxada, tela cheia, Repetir fotos |
| `MainForm.Presets.cs`, `MainForm.Impressora.cs` | catálogo e ordem dos presets; tema, impressora, margens, driver |
| `MainForm.Imagens.cs` | adicionar/arrastar fotos, linhas da lista |
| `MainForm.EditarFora.cs` | editar a foto no app Fotos do Windows e trazer de volta ao salvar (`EditorDoWindows.cs` abre) |
| `MainForm.MenuPeca.cs` | botão direito na peça e no papel (menus no estilo do Canva: `MenuCanva`) |
| `MainForm.Posicao.cs` | painel da esquerda, abas Camadas (a lista) e Posição (ordem, alinhar, medida, lugar, girar); fotos fora das folhas (`ListaFora.cs`) |
| `MainForm.Juntar.cs` | "Juntar tudo na mesma folha" (Livre) |
| `MainForm.Folhas.cs` | nova/duplicar/excluir folha, girar/espelhar/recortar/cortar/esticar, camadas |
| `MainForm.CopiarColar.cs`, `MainForm.EntreFolhas.cs` | Ctrl+C/X/V; arrastar entre folhas, folhas manuais, duplicar/remover/selecionar, `RecriarLinhas` |
| `MainForm.EntreProjetos.cs` | fotos de uma aba para outra: colar, "Levar para outro projeto", arrastar até a aba |
| `MainForm.Layout.cs` | `Recalcular`, montar as folhas, resumo |
| `MainForm.Impressao.cs`, `MainForm.Projeto.cs` | confirmar/imprimir; projeto .fotoprint, PDF, PNG/JPEG |

**Função nova na tela: onde entra** (22/12/2026, detalhe em `docs/interface-nova/PLANO.md`). Tipo de trabalho → trilho; só a foto
clicada → seção da aba Foto (posição e ordem → aba Posição do painel Camadas); todas ou a folha → seção da aba Folha; gera arquivo → Exportar; muda só a visão → pílula da folha; do
programa → "…". Sempre uma `Acao` em `MainForm.Acoes.cs` com palavras de busca. A barra de cima tem só as
ferramentas da foto que o dono pediu de volta; outra só a pedido dele.

**A folha na tela é a `partial class PreviewPagina`, também dividida por assunto (21/12/2026):** `PreviewPagina.cs` (campos,
eventos, propriedades) e `.Posicao`, `.Zoom`, `.Mouse`, `.Teclado`, `.Ajudantes`, `.CorteSeco`, `.Folhas` (botões de cada página), `.Recorte`, `.BarraRecorte`,
`.Desenho` e `.BarraFlutuante`. Os controles próprios (botão, chave, cards…) ficam em `Controles/`, uma classe por arquivo.

Desempenho medido com 60 fotos / 30 folhas: `Recalcular` ~1 ms, Ctrl+D ~30 ms, Ctrl+Z ~20 ms (o que pesa é criar
linhas novas da lista, ~20 ms cada).
A App só converte mm → unidades do Graphics (`PageUnit = Millimeter`) e desenha.

**Unidade na interface: centímetros.** Tudo que o funcionário vê ou digita é em cm
(vírgula decimal, até 2 casas, ex.: 5,5 cm). Core, JSON e testes guardam em mm (sem erro de
arredondamento). A conversão cm ↔ mm acontece só na tela (`Medidas.CmParaMm` / `FormatarCm`).

**Caixa de diálogo: só pela `Caixa`** (`Caixa.cs`), nunca `MessageBox` ou `TaskDialog`. Título diz o que aconteceu, botão diz o que faz.
Recado que não pede resposta: `Avisar` (aviso rápido na folha).

## Onde ler mais
- `docs/ESPECIFICACAO.md`: conceitos e regras por assunto (papel, margens, presets, pôster, frente e verso, recorte, PDF…). Leia a seção do assunto antes de mexer nele.
- `docs/HISTORICO.md`: o que mudou em cada versão e por quê. Procure nele o nome da função ou da tela.
- `VISUAL.md`: o visual (cada tipo de trabalho tem a sua cor, em `Areas.cs`).
- Os identificadores internos usam "FotoPrint2" (pasta de dados, mutex, menu do Windows, projeto). Não trocar: perderia as configurações dos PCs da loja.

## Regras de trabalho
- Ao fim de cada fase, rodar `dotnet build` e `dotnet test` sem erros antes de considerar pronta.
- Não avançar de fase sem o usuário confirmar o teste real na impressora (EPSON L3250).
- Interface e mensagens em português do Brasil.
- Medidas sempre em mm no Core; nunca pixels. Na tela, sempre cm.

- Versão nova: registrar em `docs/HISTORICO.md` e, se mudar uma regra, em `docs/ESPECIFICACAO.md`. Este arquivo fica curto.
