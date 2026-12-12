using System.Drawing.Drawing2D;
using FotoPrint.Core;

namespace FotoPrint.App;

// Molduras, como no Canva: prontas (Polaroid, bordas, coração, estrela...), personalizáveis (forma, borda, paspatur,
// base) e "Minhas molduras" salvas. Vale para todas as cópias da foto; muda ao vivo e vira um passo do Ctrl+Z.
partial class MainForm
{
    private static readonly Color[] CoresMoldura =
    [
        Color.White, Color.Black, Color.FromArgb(201, 162, 39), Color.FromArgb(139, 90, 43),
        Color.FromArgb(225, 29, 72), Color.FromArgb(236, 72, 153), Color.FromArgb(37, 99, 235), Color.FromArgb(0, 168, 120),
    ];
    private static readonly string[] NomesCoresMoldura = ["Branco", "Preto", "Dourado", "Madeira", "Vermelho", "Rosa", "Azul", "Verde"];

    /// <summary>Abre a janelinha das molduras para as fotos das peças selecionadas.</summary>
    private void MostrarPopupMolduras(IReadOnlyList<ItemImagem> fotos, Control? ancora = null)
    {
        if (fotos.Count == 0) return;
        var antes = fotos.Select(f => f.MolduraEstilo).ToList();
        var sel = _preview.Selecionadas;
        var atual = fotos[0].MolduraEstilo ?? new EstiloMoldura();
        var dicas = new ToolTip();
        int largura = Tema.E(352);

        var popup = new ToolStripDropDown { Padding = new Padding(1), Renderer = new RenderizadorMenu(), BackColor = Tema.Atual.Superficie };
        var col = new FlowLayoutPanel
        {
            FlowDirection = FlowDirection.TopDown, WrapContents = false, AutoSize = true, AutoSizeMode = AutoSizeMode.GrowAndShrink,
            Padding = new Padding(Tema.E(16), Tema.E(12), Tema.E(16), Tema.E(12)), Tag = "superficie",
        };
        var abas = new Segmentado { Opcoes = ["Prontas", "Personalizar"], Width = largura, Height = Tema.E(36), Margin = new Padding(0, 0, 0, Tema.E(10)) };
        col.Controls.Add(abas);

        // ---- Prontas ----
        var grade = new GradeMolduras { Width = largura, Margin = Padding.Empty };
        col.Controls.Add(grade);

        // ---- Personalizar ----
        var pers = new FlowLayoutPanel
        {
            FlowDirection = FlowDirection.TopDown, WrapContents = false, AutoSize = true, AutoSizeMode = AutoSizeMode.GrowAndShrink,
            Margin = Padding.Empty, Visible = false,
        };
        col.Controls.Add(pers);
        Label Rotulo(string t, int topo = 6) => new()
        {
            Text = t, AutoSize = true, Tag = "secundario", Font = Tema.Fonte(9), Margin = new Padding(0, Tema.E(topo), 0, Tema.E(4)),
        };
        var formas = new EscolhaForma { Width = largura, Margin = Padding.Empty };
        pers.Controls.Add(Rotulo("Forma", 0));
        pers.Controls.Add(formas);
        var borda = new DeslizadorComNumero(0, 20, 0.1, 1, "mm") { Width = largura };
        var corBorda = new EscolhaCor(CoresMoldura, NomesCoresMoldura) { Margin = new Padding(0, Tema.E(4), 0, 0) };
        pers.Controls.Add(Rotulo("Borda colorida"));
        pers.Controls.Add(borda);
        pers.Controls.Add(corBorda);
        var espaco = new DeslizadorComNumero(0, 30, 0.1, 1, "mm") { Width = largura };
        var corEspaco = new EscolhaCor(CoresMoldura, NomesCoresMoldura) { Margin = new Padding(0, Tema.E(4), 0, 0) };
        pers.Controls.Add(Rotulo("Margem em volta da foto (paspatur)"));
        pers.Controls.Add(espaco);
        pers.Controls.Add(corEspaco);
        var baseMm = new DeslizadorComNumero(0, 40, 0.5, 1, "mm") { Width = largura };
        pers.Controls.Add(Rotulo("Margem a mais embaixo (como na Polaroid)"));
        pers.Controls.Add(baseMm);
        dicas.SetToolTip(borda.CampoNumero, "Espessura da borda colorida em mm (0 = sem borda)");
        dicas.SetToolTip(espaco.CampoNumero, "Espaço entre a borda e a foto, em mm (0 = a foto encosta na borda)");
        dicas.SetToolTip(baseMm.CampoNumero, "Espaço a mais embaixo, em mm (a Polaroid tem uns 12 mm)");

        var linhaSalvar = new TableLayoutPanel
        {
            ColumnCount = 2, RowCount = 1, Width = largura, Height = Tema.E(40), Margin = new Padding(0, Tema.E(12), 0, 0),
        };
        linhaSalvar.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
        linhaSalvar.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
        var nome = new TextBox { Dock = DockStyle.Fill, PlaceholderText = "Nome da moldura", Margin = new Padding(0, Tema.E(4), Tema.E(8), 0) };
        var salvar = new Botao { Text = "💾  Salvar nas minhas", Estilo = EstiloBotao.Secundario, Height = Tema.E(34), AutoSize = true, Margin = Padding.Empty };
        dicas.SetToolTip(salvar, "Guarda esta moldura em \"Minhas molduras\", para usar de novo");
        linhaSalvar.Controls.Add(nome, 0, 0);
        linhaSalvar.Controls.Add(salvar, 1, 0);
        pers.Controls.Add(linhaSalvar);

        var tirar = new Botao { Text = "✕  Tirar a moldura", Estilo = EstiloBotao.Fantasma, Width = largura, Height = Tema.E(34), Margin = new Padding(0, Tema.E(10), 0, 0) };
        col.Controls.Add(tirar);

        var host = new ToolStripControlHost(col) { AutoSize = false, Margin = Padding.Empty, Padding = Padding.Empty };
        bool mostrando = false;
        void MostrarValores()
        {
            mostrando = true;
            formas.Forma = atual.Forma;
            borda.Valor = atual.BordaMm;
            corBorda.Cor = Color.FromArgb(atual.BordaCor);
            espaco.Valor = atual.EspacoMm;
            corEspaco.Cor = Color.FromArgb(atual.EspacoCor);
            baseMm.Valor = atual.BaseMm;
            grade.Atual = atual;
            mostrando = false;
        }
        void Aplicar(EstiloMoldura m, bool mostrar = true)
        {
            atual = m;
            var valendo = m.Vazia ? null : m;
            foreach (var f in fotos) f.MolduraEstilo = valendo;
            if (mostrar) MostrarValores();
            else grade.Atual = atual;
            _preview.Invalidate();
            PedirMiniaturas();
        }
        void Mexeu(Func<EstiloMoldura, EstiloMoldura> mudar)
        {
            if (mostrando) return;
            Aplicar(mudar(atual) with { Nome = "" }, mostrar: false);
        }
        formas.Escolheu += f => Mexeu(m => m with { Forma = f });
        borda.Mudou += v => Mexeu(m => m with { BordaMm = v });
        espaco.Mudou += v => Mexeu(m => m with { EspacoMm = v });
        baseMm.Mudou += v => Mexeu(m => m with { BaseMm = v });
        corBorda.Escolheu += c => Mexeu(m => m with { BordaCor = c.ToArgb(), BordaMm = m.BordaMm > 0 ? m.BordaMm : 3 });
        corEspaco.Escolheu += c => Mexeu(m => m with { EspacoCor = c.ToArgb(), EspacoMm = m.TemMargem ? m.EspacoMm : 3 });
        foreach (var e in new[] { corBorda, corEspaco })
            e.DialogoAberto += aberto => popup.AutoClose = !aberto;
        foreach (var d in new[] { borda, espaco, baseMm })
            d.CampoNumero.KeyDown += (_, e) => { if (e.KeyCode is Keys.Enter or Keys.Escape) popup.Close(); };

        void Itens() => grade.Definir(Molduras.Prontas, _config.MinhasMolduras);
        grade.Escolheu += m => Aplicar(m ?? new EstiloMoldura());
        grade.ExcluirPedido += m =>
        {
            _config.MinhasMolduras.Remove(m);
            SalvarConfig();
            Itens();
            Redimensionar();
        };
        salvar.Click += (_, _) =>
        {
            string n = nome.Text.Trim();
            if (n.Length == 0) n = $"Minha moldura {_config.MinhasMolduras.Count + 1}";
            var nova = atual with { Nome = n };
            _config.MinhasMolduras.RemoveAll(m => string.Equals(m.Nome, n, StringComparison.CurrentCultureIgnoreCase));
            _config.MinhasMolduras.Add(nova);
            SalvarConfig();
            nome.Text = "";
            Itens();
            abas.Selecionado = 0;
            TrocarAba();
            Avisar($"Moldura \"{n}\" salva em Minhas molduras.");
        };
        tirar.Click += (_, _) => { Aplicar(new EstiloMoldura()); popup.Close(); };

        void Redimensionar()
        {
            col.PerformLayout();
            host.Size = col.PreferredSize;
            popup.Size = new Size(host.Width + popup.Padding.Horizontal, host.Height + popup.Padding.Vertical);
        }
        void TrocarAba()
        {
            col.SuspendLayout();
            grade.Visible = abas.Selecionado == 0;
            pers.Visible = abas.Selecionado == 1;
            col.ResumeLayout();
            Redimensionar();
        }
        abas.Escolheu += (_, _) => TrocarAba();

        Itens();
        MostrarValores();
        Tema.Aplicar(col);
        col.BackColor = Tema.Atual.Superficie;
        popup.Items.Add(host);
        Redimensionar();
        popup.Closed += (_, _) =>
        {
            bool mudou = !fotos.Select(f => f.MolduraEstilo).SequenceEqual(antes);
            BeginInvoke(() =>
            {
                popup.Dispose();
                dicas.Dispose();
                if (!mudou) return;
                Recalcular();
                _preview.Selecionar(sel);
            });
        };
        FecharMenuAberto();
        if (ancora != null) popup.Show(ancora, new Point(0, ancora.Height + 2));
        else
        {
            var onde = Cursor.Position;
            popup.Show(new Point(onde.X + Tema.E(8), onde.Y + Tema.E(8)));
        }
    }
}

/// <summary>Cartões das molduras (prontas + "Minhas molduras"), com uma foto de exemplo dentro de cada uma.</summary>
sealed class GradeMolduras : Control
{
    private readonly List<(EstiloMoldura? M, bool Minha)> _itens = [];
    private int _sobre = -1;
    private readonly ToolTip _dica = new();
    private int _topoMinhas = -1;
    private EstiloMoldura? _atual;
    public EstiloMoldura? Atual { get => _atual; set { _atual = value; Invalidate(); } }
    public event Action<EstiloMoldura?>? Escolheu;
    public event Action<EstiloMoldura>? ExcluirPedido;
    protected override void ScaleControl(SizeF factor, BoundsSpecified specified) { }

    private const int Colunas = 5;
    private int Celula => Width / Colunas;
    private int AlturaCelula => Tema.E(96);
    private int Titulo => Tema.E(22);

    public GradeMolduras()
    {
        SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw, true);
        Cursor = Cursors.Hand;
    }

    public void Definir(IEnumerable<EstiloMoldura> prontas, IEnumerable<EstiloMoldura> minhas)
    {
        _itens.Clear();
        _itens.Add((null, false));
        _itens.AddRange(prontas.Select(m => ((EstiloMoldura?)m, false)));
        _itens.AddRange(minhas.Select(m => ((EstiloMoldura?)m, true)));
        int prontasLinhas = (int)Math.Ceiling((1 + prontas.Count()) / (double)Colunas);
        int minhasN = minhas.Count();
        _topoMinhas = minhasN > 0 ? Titulo + prontasLinhas * AlturaCelula + Tema.E(6) : -1;
        int minhasLinhas = (int)Math.Ceiling(minhasN / (double)Colunas);
        Height = Titulo + prontasLinhas * AlturaCelula + (minhasN > 0 ? Tema.E(6) + Titulo + minhasLinhas * AlturaCelula : 0);
        Invalidate();
    }

    private Rectangle Caixa(int i)
    {
        int prontas = _itens.Count(t => !t.Minha);
        bool minha = i >= prontas;
        int k = minha ? i - prontas : i;
        int topo = minha ? _topoMinhas + Titulo : Titulo;
        return new Rectangle(k % Colunas * Celula, topo + k / Colunas * AlturaCelula, Celula, AlturaCelula);
    }

    private int Indice(Point p)
    {
        for (int i = 0; i < _itens.Count; i++) if (Caixa(i).Contains(p)) return i;
        return -1;
    }

    protected override void OnMouseMove(MouseEventArgs e)
    {
        base.OnMouseMove(e);
        int i = Indice(e.Location);
        if (i == _sobre) return;
        _sobre = i;
        Invalidate();
        string dica = i < 0 ? "" : _itens[i].M is { } m ? m.Nome + (_itens[i].Minha ? " (botão direito: excluir)" : "") : "Sem moldura";
        _dica.SetToolTip(this, dica);
    }

    protected override void OnMouseLeave(EventArgs e) { base.OnMouseLeave(e); _sobre = -1; Invalidate(); }

    protected override void OnMouseClick(MouseEventArgs e)
    {
        base.OnMouseClick(e);
        int i = Indice(e.Location);
        if (i < 0) return;
        if (e.Button == MouseButtons.Right && _itens[i].Minha && _itens[i].M is { } minha) ExcluirPedido?.Invoke(minha);
        else if (e.Button == MouseButtons.Left) Escolheu?.Invoke(_itens[i].M);
    }

    protected override void OnPaint(PaintEventArgs e)
    {
        var g = e.Graphics;
        var p = Tema.Atual;
        g.Clear(Parent?.BackColor ?? p.Superficie);
        g.SmoothingMode = SmoothingMode.AntiAlias;
        var fonteTitulo = Tema.Fonte(9, FontStyle.Bold);
        TextRenderer.DrawText(g, "Prontas", fonteTitulo, new Point(0, 0), p.TextoSecundario);
        if (_topoMinhas >= 0)
            TextRenderer.DrawText(g, "Minhas molduras", fonteTitulo, new Point(0, _topoMinhas), p.TextoSecundario);
        var atual = Atual is { Vazia: false } a ? a.SemNome : null;
        var fonte = Tema.Fonte(8);
        for (int i = 0; i < _itens.Count; i++)
        {
            var caixa = Caixa(i);
            var (m, _) = _itens[i];
            bool escolhida = (m is { Vazia: false } ? m.SemNome : null) == atual;
            int lado = Tema.E(52);
            var amostra = new Rectangle(caixa.X + (caixa.Width - lado) / 2, caixa.Y + Tema.E(4), lado, lado);
            var fundo = Rectangle.Inflate(amostra, Tema.E(4), Tema.E(4));
            using (var forma = Tema.Arredondado(fundo, Tema.E(8)))
            {
                using (var b = new SolidBrush(i == _sobre ? p.SuperficieHover : p.CartaoInterno)) g.FillPath(b, forma);
                if (escolhida || i == _sobre)
                    using (var pen = new Pen(escolhida ? p.Foco : p.ContornoHover, Tema.E(2))) g.DrawPath(pen, forma);
            }
            DesenharAmostra(g, m, amostra);
            TextRenderer.DrawText(g, m?.Nome ?? "Sem moldura", fonte,
                new Rectangle(caixa.X + 2, amostra.Bottom + Tema.E(5), caixa.Width - 4, Tema.E(30)), p.Texto,
                TextFormatFlags.HorizontalCenter | TextFormatFlags.WordBreak | TextFormatFlags.EndEllipsis | TextFormatFlags.NoPadding);
        }
    }

    /// <summary>Uma peça de 6 × 6 cm com a moldura e uma "foto" de exemplo (céu e morro), na escala da caixa.</summary>
    public static void DesenharAmostra(Graphics g, EstiloMoldura? m, RectangleF caixa)
    {
        var estado = g.Save();
        g.TranslateTransform(caixa.X, caixa.Y);
        float escala = caixa.Width / 60f;
        g.ScaleTransform(escala, escala);
        var peca = new Retangulo(0, 0, 60, 60);
        var estilo = m is { Vazia: false } ? m : null;
        var forma = Molduras.FormaDaPeca(estilo, Formato.Retangulo);
        if (estilo != null) Renderizador.PintarMoldura(g, estilo, forma, peca, 0);
        var area = Molduras.AreaDaFoto(estilo, peca);
        using (var clip = Renderizador.CaminhoForma(forma, area))
        {
            g.SetClip(clip, CombineMode.Intersect);
            var r = new RectangleF((float)area.X, (float)area.Y, (float)area.Largura, (float)area.Altura);
            using (var ceu = new LinearGradientBrush(r, Color.FromArgb(125, 180, 235), Color.FromArgb(200, 225, 248), 90f)) g.FillRectangle(ceu, r);
            using (var sol = new SolidBrush(Color.FromArgb(255, 205, 80)))
                g.FillEllipse(sol, r.X + r.Width * 0.62f, r.Y + r.Height * 0.16f, r.Width * 0.2f, r.Width * 0.2f);
            using (var morro = new SolidBrush(Color.FromArgb(70, 150, 95)))
                g.FillPolygon(morro, [new PointF(r.X, r.Bottom), new PointF(r.X, r.Y + r.Height * 0.7f),
                    new PointF(r.X + r.Width * 0.35f, r.Y + r.Height * 0.48f), new PointF(r.X + r.Width * 0.7f, r.Y + r.Height * 0.72f),
                    new PointF(r.Right, r.Y + r.Height * 0.6f), new PointF(r.Right, r.Bottom)]);
        }
        g.Restore(estado);
        // Peça sem moldura (ou de fundo branco): contorno fino para o branco não sumir no cartão.
        using var borda = new Pen(Color.FromArgb(60, 0, 0, 0));
        if (m is not { Forma: not FormaMoldura.Retangulo }) g.DrawRectangle(borda, caixa.X, caixa.Y, caixa.Width, caixa.Height);
    }
}

/// <summary>Escolha da forma da moldura: um botão com o desenho de cada forma.</summary>
sealed class EscolhaForma : Control
{
    private static readonly FormaMoldura[] Formas = Enum.GetValues<FormaMoldura>();
    private int _sobre = -1;
    private readonly ToolTip _dica = new();
    private FormaMoldura _forma;
    public FormaMoldura Forma { get => _forma; set { _forma = value; Invalidate(); } }
    public event Action<FormaMoldura>? Escolheu;
    protected override void ScaleControl(SizeF factor, BoundsSpecified specified) { }

    public EscolhaForma()
    {
        SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw, true);
        Height = Tema.E(44);
        Cursor = Cursors.Hand;
    }

    private int Passo => Width / Formas.Length;
    private int Indice(Point p) => p.X / Math.Max(1, Passo) is int i && i < Formas.Length && p.Y >= 0 && p.Y < Height ? i : -1;

    protected override void OnMouseMove(MouseEventArgs e)
    {
        base.OnMouseMove(e);
        int i = Indice(e.Location);
        if (i == _sobre) return;
        _sobre = i;
        Invalidate();
        _dica.SetToolTip(this, i < 0 ? "" : Molduras.NomeDaForma(Formas[i]));
    }

    protected override void OnMouseLeave(EventArgs e) { base.OnMouseLeave(e); _sobre = -1; Invalidate(); }

    protected override void OnMouseClick(MouseEventArgs e)
    {
        base.OnMouseClick(e);
        int i = Indice(e.Location);
        if (i < 0 || e.Button != MouseButtons.Left) return;
        Forma = Formas[i];
        Escolheu?.Invoke(Forma);
    }

    protected override void OnPaint(PaintEventArgs e)
    {
        var g = e.Graphics;
        var p = Tema.Atual;
        g.Clear(Parent?.BackColor ?? p.Superficie);
        g.SmoothingMode = SmoothingMode.AntiAlias;
        for (int i = 0; i < Formas.Length; i++)
        {
            var caixa = new Rectangle(i * Passo + Tema.E(3), Tema.E(2), Passo - Tema.E(6), Height - Tema.E(4));
            bool escolhida = Formas[i] == Forma;
            using (var fundo = Tema.Arredondado(caixa, Tema.E(8)))
            {
                using (var b = new SolidBrush(escolhida ? p.LigadoFundo : i == _sobre ? p.SuperficieHover : p.CartaoInterno)) g.FillPath(b, fundo);
                using var pen = new Pen(escolhida ? p.LigadoBorda : i == _sobre ? p.ContornoHover : p.BordaCartao, escolhida || i == _sobre ? Tema.E(2) : 1);
                g.DrawPath(pen, fundo);
            }
            int lado = Tema.E(22);
            var r = new Retangulo(caixa.X + (caixa.Width - lado) / 2.0, caixa.Y + (caixa.Height - lado) / 2.0, lado, lado);
            using var path = Renderizador.CaminhoForma(Formas[i], r, Formas[i] == FormaMoldura.Retangulo ? Tema.E(3) : 0);
            using var traco = new Pen(escolhida ? p.LigadoTexto : p.Texto, Tema.E(2)) { LineJoin = LineJoin.Round };
            g.DrawPath(traco, path);
        }
    }
}
