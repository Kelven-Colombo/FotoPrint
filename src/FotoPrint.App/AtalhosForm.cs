namespace FotoPrint.App;

/// <summary>Lista de atalhos do teclado e do mouse (F1 ou Ctrl+/), em grupos, como a do Canva.</summary>
sealed class AtalhosForm : Form
{
    private static readonly (string Grupo, (string Tecla, string Faz)[] Itens)[] Lista =
    [
        ("Peças na folha",
        [
            ("Clique · Ctrl/Shift + clique", "Selecionar · somar à seleção"),
            ("Arrastar no fundo · Ctrl+A", "Selecionar várias · todas da folha"),
            ("Setas · Shift + setas", "Mover 0,5 mm · 5 mm"),
            ("Alt ao arrastar", "Mover sem as guias (sem imã)"),
            ("Shift + canto · alças dos lados", "Esticar (deformar)"),
            ("Duplo clique", "Recortar / ajustar a foto na moldura"),
            ("Alça do lado · com Shift", "Corta a foto · deforma"),
            ("Ctrl+D", "Duplicar (repete a distância da última cópia)"),
            ("Delete", "Excluir"),
            ("Ctrl+R", "Girar a peça 90°"),
            ("Ctrl+G · Ctrl+Shift+G", "Agrupar · desagrupar"),
            ("Alt+Shift+L", "Travar · destravar"),
            ("Ctrl+PgUp · Ctrl+PgDn", "Avançar · recuar uma camada"),
            ("Ctrl+Shift+PgUp · PgDn", "Trazer para a frente · enviar para o fundo"),
            ("Esc", "Limpar a seleção"),
        ]),
        ("Editar",
        [
            ("Ctrl+C · Ctrl+X · Ctrl+V", "Copiar · recortar · colar (também entre projetos)"),
            ("Arrastar até outra aba", "Mover para o outro projeto (com Ctrl, copia)"),
            ("Ctrl+Alt+C · Ctrl+Alt+V", "Copiar estilo · colar estilo"),
            ("Ctrl+Z · Ctrl+Y", "Desfazer · refazer"),
            ("Ctrl+K", "Procurar uma ferramenta"),
        ]),
        ("Folhas",
        [
            ("Ctrl+Enter", "Nova folha em branco"),
            ("Ctrl+Shift+D", "Duplicar a folha"),
            ("Rodinha · Shift + rodinha", "Rolar · rolar para o lado"),
            ("Ctrl + rodinha · Ctrl+ − 0", "Zoom · ver a folha inteira"),
            ("Botão do meio", "Arrastar a visão"),
            ("F9 · F11", "Esconder a lista e o painel · tela cheia"),
        ]),
        ("Arquivo",
        [
            ("Ctrl+N · Ctrl+O", "Novo · abrir projeto"),
            ("Ctrl+S · Ctrl+Shift+S", "Salvar · salvar como"),
            ("Ctrl+P", "Imprimir"),
            ("Ctrl+E", "Exportar PDF"),
            ("Ctrl+Shift+E · Ctrl+Shift+J", "Exportar PNG · JPEG"),
            ("Ctrl+Alt+E", "Baixar só o que está selecionado"),
            ("Ctrl+T · Ctrl+W", "Nova aba · fechar a aba"),
            ("Ctrl+Tab · Ctrl+1…9", "Próxima aba · ir para a aba"),
            ("F1 · Ctrl+/", "Esta lista"),
        ]),
    ];

    public AtalhosForm()
    {
        Text = "Atalhos — FotoPrint";
        Font = Tema.Fonte(10);
        Size = new Size(640, 760);
        MinimumSize = new Size(520, 400);
        StartPosition = FormStartPosition.CenterParent;
        ShowInTaskbar = false;
        MinimizeBox = false;
        MaximizeBox = false;
        KeyPreview = true;
        KeyDown += (_, e) => { if (e.KeyCode is Keys.Escape or Keys.F1) Close(); };

        var raiz = new FlowLayoutPanel
        {
            Dock = DockStyle.Fill,
            FlowDirection = FlowDirection.TopDown,
            WrapContents = false,
            AutoScroll = true,
            Padding = new Padding(20, 14, 20, 16),
        };
        foreach (var (grupo, itens) in Lista)
        {
            raiz.Controls.Add(new Label
            {
                Text = grupo.ToUpperInvariant(),
                AutoSize = true,
                Tag = "secundario",
                Font = Tema.Fonte(8, FontStyle.Bold),
                Margin = new Padding(0, raiz.Controls.Count == 0 ? 0 : 14, 0, 4),
            });
            var tabela = new TableLayoutPanel { ColumnCount = 2, AutoSize = true, MinimumSize = new Size(560, 0), Margin = Padding.Empty, Tag = "superficie", Padding = new Padding(12, 6, 12, 6) };
            tabela.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 250));
            tabela.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
            foreach (var (tecla, faz) in itens)
            {
                tabela.Controls.Add(new Label { Text = tecla, AutoSize = true, Font = Tema.Fonte(9.5f, FontStyle.Bold), Margin = new Padding(0, 5, 8, 5) });
                tabela.Controls.Add(new Label { Text = faz, AutoSize = true, MaximumSize = new Size(290, 0), Margin = new Padding(0, 5, 0, 5) });
            }
            raiz.Controls.Add(tabela);
        }
        Controls.Add(raiz);
        Tema.Escalar(this);
        Tema.Aplicar(this);
    }
}
