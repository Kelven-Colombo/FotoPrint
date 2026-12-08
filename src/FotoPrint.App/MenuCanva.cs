namespace FotoPrint.App;

/// <summary>
/// Monta menus de botão direito no estilo do Canva: ícone de traço em cada item, grupos separados por linhas,
/// atalhos num selo à direita, submenus com ▸ e ✔ nas opções ligadas. O desenho é do <see cref="RenderizadorMenu"/>.
/// </summary>
sealed class MenuCanva
{
    public ContextMenuStrip Menu { get; } = new()
    {
        ShowImageMargin = false,
        ShowCheckMargin = false,
        Font = Tema.Fonte(10),
        Padding = new Padding(Tema.E(4), Tema.E(6), Tema.E(4), Tema.E(6)),
    };

    /// <param name="icone">Símbolo do ícone (ver <see cref="Icones"/>), ex.: "⧉".</param>
    /// <param name="marcado">null = item comum; true/false = opção que liga e desliga (✔ quando ligada).</param>
    /// <param name="em">Submenu onde entra (null = menu principal).</param>
    public ToolStripMenuItem Item(string? icone, string texto, Action? acao, string? atalho = null, bool ativo = true,
        bool? marcado = null, ToolStripMenuItem? em = null, string? dica = null)
    {
        var mi = new ToolStripMenuItem($"{icone}  {texto}")
        {
            Enabled = ativo,
            ShortcutKeyDisplayString = atalho ?? (marcado != null ? "    " : null), // espaço para o ✔
            Checked = marcado == true,
            ToolTipText = dica,
        };
        if (acao != null) mi.Click += (_, _) => acao();
        Lista(em).Add(mi);
        return mi;
    }

    /// <summary>Submenu (Camada ▸, Alinhar à página ▸...).</summary>
    public ToolStripMenuItem Sub(string icone, string texto, ToolStripMenuItem? em = null)
    {
        var mi = new ToolStripMenuItem($"{icone}  {texto}");
        mi.DropDown.Padding = Menu.Padding;
        if (mi.DropDown is ToolStripDropDownMenu dm) { dm.ShowImageMargin = false; dm.ShowCheckMargin = false; }
        Lista(em).Add(mi);
        return mi;
    }

    /// <summary>Linha entre grupos (linhas repetidas, no começo ou no fim somem sozinhas).</summary>
    public void Linha(ToolStripMenuItem? em = null) => Lista(em).Add(new ToolStripSeparator());

    private ToolStripItemCollection Lista(ToolStripMenuItem? em) => em?.DropDownItems ?? Menu.Items;

    /// <summary>Tira linhas sobrando e submenus vazios (chamado antes de mostrar).</summary>
    public ContextMenuStrip Pronto()
    {
        Limpar(Menu.Items);
        return Menu;
    }

    private static void Limpar(ToolStripItemCollection itens)
    {
        foreach (var sub in itens.OfType<ToolStripMenuItem>().ToList())
        {
            if (sub.DropDownItems.Count == 0) continue;
            Limpar(sub.DropDownItems);
        }
        for (int i = itens.Count - 1; i >= 0; i--)
        {
            bool linha = itens[i] is ToolStripSeparator;
            bool sobra = linha && (i == 0 || i == itens.Count - 1 || itens[i - 1] is ToolStripSeparator);
            if (sobra) itens.RemoveAt(i);
        }
        while (itens.Count > 0 && itens[0] is ToolStripSeparator) itens.RemoveAt(0);
    }
}
