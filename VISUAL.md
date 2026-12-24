# Visual do FotoPrint

Vale no lugar da skill `visual-padrao` (que é mais azulada). O que não está aqui segue a skill.

## Ideia
Grafite quase preto no escuro, branco neutro no claro. Contornos finos, ícones de traço e espaço em volta das coisas.
**Cada tipo de trabalho tem a sua cor** (24/12/2026): ela diz onde a pessoa está.

## Áreas (`Areas.cs`)
| Trabalho | Degradê |
|---|---|
| Fotos | `#1D5FD6` → `#0A7AA9` |
| Frente e verso | `#7130D8` → `#A438C9` |
| Pôster | `#B01F86` → `#CD3D66` |
| Silhouette | `#0B756C` → `#0A7A91` |
| Abrir projeto (não é área) | `#44557C` → `#5F6F98` |

- Cheio da área: botão Imprimir, item ativo do trilho, opção escolhida (`Segmentado`), cartões da página inicial.
- A barra de cima é lisa e neutra: a cor da área fica só num fio de 2 embaixo (na página inicial, as quatro cores) e no Imprimir. Faixa toda colorida foi testada e recusada pelo dono (24/12/2026).
- Fundo, cartões e bordas puxam de leve para a cor (`Tema.Montar`). O resto usa os nomes da `Paleta`, nunca cor solta.
- Trilho escuro nos dois temas, com cada ícone na sua cor.
- Página inicial não é área: fundo neutro e cartões cheios, cada um na sua cor.
- Vermelho, amarelo e verde são de situação. Trabalho novo ganha cor nova, com branco a 4,5:1 nas duas pontas.
- Fio da barra de cima: `Tema.PintarFio`.

## Movimento
- Curto (80 a 260 ms; a chegada dos cartões soma 530), começa rápido e pousa devagar. Tudo passa por `Transicao` (`Animacao.cs`): um relógio só, desligado quando nada se mexe.
- Anima: pílula do trilho e das abas, chave, seta das seções, mouse em cima e aperto dos botões, cartões e rolagem da página inicial, caixas de diálogo e aviso rápido.
- Não anima: a folha, a troca de cor da tela inteira nem a altura das seções (pesa em PC fraco).
- Com "Efeitos de animação" desligado no Windows, ou por área de trabalho remota, tudo muda na hora.
- Desenho pesado que se mexe: guardar em `TelaPronta` e só copiar os pedaços a cada quadro.

## Cores de base (`Tema.cs`, antes da cor da área)
| Nome | Claro | Escuro |
|---|---|---|
| Fundo | `#F5F6F8` | `#0B0E13` |
| Barra (cabeçalho e rodapé) | `#FFFFFF` | `#0B0E13` |
| Superficie (cartão) | `#FFFFFF` | `#141921` |
| CartaoInterno (botão) | `#FFFFFF` | `#1E2530` |
| SuperficieHover | `#EBEEF3` | `#2A323F` |
| Borda | `#D5DAE2` | `#353F4E` |
| Texto / secundário | `#14171D` / `#4B5565` | `#EDF0F4` / `#A9B2C0` |
| LigadoFundo / borda | `#EFF4FF` / `#8FB0F5` | `#12262E` / `#2B7B94` |
| FundoPreview | `#E9ECF0` | `#10141A` |

## Medidas (em 100%; a escala da tela multiplica)
Cabeçalho 62 com botões de 40; rodapé 76 com botões de 42; lista 304; lateral 384; trilho 86; barra da prévia 52; cards 80;
campos com 7 de folga em cima e embaixo. Cantos: cartão 14, botão 12, campo 10.

## Ícones
Traço 1,8, 18 px dentro de botão, cor do texto (`Icones.cs`). Sem emoji colorido.
