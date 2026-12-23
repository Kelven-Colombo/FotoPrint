using FotoPrint.Core;

namespace FotoPrint.App;

/// <summary>"Procurar uma ferramenta" (Ctrl+K): digita, escolhe com as setas e Enter (ou clique). Esc ou clicar fora fecha.</summary>
sealed class ProcurarForm : Form
{
    private readonly IReadOnlyList<Acao> _acoes;
    private readonly TextBox _busca;
    private readonly ListaTema _lista;
    private readonly Label _vazio;

    public Acao? Escolhida { get; private set; }

    public ProcurarForm(IReadOnlyList<Acao> acoes)
    {
        _acoes = acoes;
        Text = "Procurar uma ferramenta";
        Font = Tema.Fonte(10);
        FormBorderStyle = FormBorderStyle.None;
        ShowInTaskbar = false;
        StartPosition = FormStartPosition.Manual;
        KeyPreview = true;
        Padding = new Padding(Tema.E(12));
        ClientSize = new Size(Tema.E(600), Tema.E(470));

        _lista = new ListaTema { Dock = DockStyle.Fill, Cursor = Cursors.Hand };
        _lista.Formatar = o => o is Acao a ? (a.Nome, a.Falta?.Invoke() ?? a.Onde, a.Atalho) : ("", "", null);
        _vazio = new Label
        {
            Text = "Nada com esse nome. Tente outra palavra, como \"margem\", \"borda\" ou \"3x4\".", Dock = DockStyle.Fill,
            TextAlign = ContentAlignment.MiddleCenter, Tag = "secundario", Visible = false,
        };
        // Tabela: a moldura do campo é desenhada pelo pai, em volta dele.
        var topo = new TableLayoutPanel { Dock = DockStyle.Top, Height = Tema.E(52), ColumnCount = 1, RowCount = 1 };
        topo.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
        _busca = new TextBox { Dock = DockStyle.Fill, Font = Tema.Fonte(12), PlaceholderText = "O que você quer fazer?", AccessibleName = "Procurar uma ferramenta" };
        topo.Controls.Add(_busca, 0, 0);
        Controls.Add(_lista);
        Controls.Add(_vazio);
        Controls.Add(topo);
        Tema.Aplicar(this);
        BackColor = _lista.BackColor;
        topo.BackColor = _lista.BackColor;

        _busca.TextChanged += (_, _) => Filtrar();
        _lista.MouseMove += (_, e) =>
        {
            int i = _lista.IndexFromPoint(e.Location);
            if (i >= 0 && i != _lista.SelectedIndex) _lista.SelectedIndex = i;
        };
        _lista.MouseUp += (_, e) => { if (e.Button == MouseButtons.Left && _lista.IndexFromPoint(e.Location) >= 0) Escolher(); };
        Deactivate += (_, _) => { if (Escolhida == null) Close(); };
        Filtrar();
        Shown += (_, _) => _busca.Focus();
    }

    /// <summary>Texto da busca (também usado nos testes da tela).</summary>
    public string Busca { get => _busca.Text; set => _busca.Text = value; }

    private void Filtrar()
    {
        var achadas = _acoes.Select((a, i) => (a, i, p: BuscaDeAcoes.Pontuar(_busca.Text, a.Nome, a.Palavras + " " + a.Onde)))
            .Where(x => x.p > 0).OrderByDescending(x => x.p).ThenBy(x => x.i).Select(x => x.a).Take(60).ToArray();
        _lista.BeginUpdate();
        _lista.Items.Clear();
        _lista.Items.AddRange(achadas);
        if (achadas.Length > 0) _lista.SelectedIndex = 0;
        _lista.EndUpdate();
        _lista.Visible = achadas.Length > 0;
        _vazio.Visible = achadas.Length == 0;
    }

    private void Escolher()
    {
        if (_lista.SelectedItem is not Acao a) return;
        Escolhida = a;
        DialogResult = DialogResult.OK;
        Close();
    }

    protected override bool ProcessCmdKey(ref Message msg, Keys keyData)
    {
        switch (keyData)
        {
            case Keys.Escape: Close(); return true;
            case Keys.Enter: Escolher(); return true;
            case Keys.Down or Keys.Up when _lista.Items.Count > 0:
                _lista.SelectedIndex = Math.Clamp(_lista.SelectedIndex + (keyData == Keys.Down ? 1 : -1), 0, _lista.Items.Count - 1);
                return true;
        }
        return base.ProcessCmdKey(ref msg, keyData);
    }

    protected override void OnPaint(PaintEventArgs e)
    {
        base.OnPaint(e);
        using var pen = new Pen(Tema.Atual.Borda);
        e.Graphics.DrawRectangle(pen, 0, 0, Width - 1, Height - 1);
    }
}
