# Visual do FotoPrint

Vale no lugar da skill `visual-padrao` (que é mais azulada). O que não está aqui segue a skill.

## Ideia
Grafite quase preto no escuro, branco neutro no claro. Contornos finos, ícones de traço e espaço em volta das coisas.
Azul cheio só no botão principal (Imprimir). Ciano (escuro) ou azul claro (claro) só no que está escolhido, ligado ou em foco.

## Cores (todas em `Tema.cs`)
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
