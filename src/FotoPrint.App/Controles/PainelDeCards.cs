using System.Drawing.Drawing2D;
using FotoPrint.Core;

namespace FotoPrint.App;

/// <summary>Painel cujos filhos já nascem na escala da tela (não são escalados de novo com a janela).</summary>
sealed class PainelDeCards : FlowLayoutPanel
{
    protected override bool ScaleChildren => false;
}
