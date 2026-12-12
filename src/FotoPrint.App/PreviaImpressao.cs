using System.Drawing.Drawing2D;

namespace FotoPrint.App;

/// <summary>
/// Prévia limpa da impressão (janela "Confirmar impressão"): só o papel e o que vai sair nele, sem guias, seleção ou
/// casas vazias. Mostra as folhas escolhidas, uma de cada vez, com ◀ ▶ (e a rodinha do mouse) para passar.
/// </summary>
sealed class PreviaImpressao : Panel
{
    /// <summary>Como desenhar: tamanho do papel (mm) de uma página e o desenho dela em mm (origem no canto do papel).</summary>
    public sealed record Fonte(
        Func<List<int>?, List<int>> Paginas,
        Func<int, (double L, double A)> Tamanho,
        Action<Graphics, int, float> Desenhar,
        Func<int, string?> Nome,
        Func<bool>? PretoEBranco = null);

    private readonly Fonte _fonte;
    private readonly Control _papel;
    private readonly Botao _anterior, _proxima;
    private readonly Label _rotulo;
    private List<int> _paginas = [];
    private int _atual;

    public PreviaImpressao(Fonte fonte)
    {
        _fonte = fonte;
        Tag = "superficie";
        Padding = new Padding(12);
        _papel = new TelaPapel(this) { Dock = DockStyle.Fill };
        var barra = new TableLayoutPanel { Dock = DockStyle.Bottom, Height = 48, ColumnCount = 3, RowCount = 1, Padding = new Padding(0, 6, 0, 0) };
        barra.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 44));
        barra.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
        barra.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 44));
        _anterior = new Botao { Text = "◀", Width = 40, Height = 38, Estilo = EstiloBotao.Fantasma, Margin = Padding.Empty };
        _proxima = new Botao { Text = "▶", Width = 40, Height = 38, Estilo = EstiloBotao.Fantasma, Margin = Padding.Empty };
        _rotulo = new Label { Dock = DockStyle.Fill, TextAlign = ContentAlignment.MiddleCenter, Font = Tema.Fonte(10, FontStyle.Bold), Margin = Padding.Empty };
        _anterior.Click += (_, _) => Ir(_atual - 1);
        _proxima.Click += (_, _) => Ir(_atual + 1);
        barra.Controls.Add(_anterior, 0, 0);
        barra.Controls.Add(_rotulo, 1, 0);
        barra.Controls.Add(_proxima, 2, 0);
        Controls.Add(_papel);
        Controls.Add(barra);
        _papel.MouseWheel += (_, e) => Ir(_atual + (e.Delta < 0 ? 1 : -1));
    }

    /// <summary>Folhas escolhidas ("Quais folhas"; null = todas): a prévia mostra só as que vão sair.</summary>
    public void DefinirFolhas(List<int>? folhas)
    {
        int paginaAntes = _atual < _paginas.Count ? _paginas[_atual] : -1;
        _paginas = _fonte.Paginas(folhas);
        int achou = _paginas.IndexOf(paginaAntes);
        _atual = achou >= 0 ? achou : 0;
        AtualizarRotulo();
        _papel.Invalidate();
    }

    /// <summary>Redesenha (trocou a impressora ou as preferências: a margem pode ter mudado).</summary>
    public void Redesenhar() => DefinirFolhas(_ultimas);

    private List<int>? _ultimas;
    public List<int>? Folhas { set { _ultimas = value; DefinirFolhas(value); } }

    private void Ir(int k)
    {
        if (_paginas.Count == 0) return;
        k = Math.Clamp(k, 0, _paginas.Count - 1);
        if (k == _atual) return;
        _atual = k;
        AtualizarRotulo();
        _papel.Invalidate();
    }

    private void AtualizarRotulo()
    {
        _anterior.Enabled = _atual > 0;
        _proxima.Enabled = _atual < _paginas.Count - 1;
        if (_paginas.Count == 0) { _rotulo.Text = "Nenhuma folha"; return; }
        string? nome = _fonte.Nome(_paginas[_atual]);
        _rotulo.Text = $"{_atual + 1} de {_paginas.Count}" + (nome != null ? $"  ·  {nome}" : "")
                       + (_fonte.PretoEBranco?.Invoke() == true ? "  ·  preto e branco" : "");
    }

    /// <summary>Onde o papel é desenhado (centrado, com sombra, sempre branco).</summary>
    private sealed class TelaPapel : Control
    {
        private readonly PreviaImpressao _dono;

        public TelaPapel(PreviaImpressao dono)
        {
            _dono = dono;
            SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer
                   | ControlStyles.ResizeRedraw, true);
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            var g = e.Graphics;
            g.Clear(Parent?.BackColor ?? Tema.Atual.Superficie);
            if (_dono._paginas.Count == 0 || _dono._atual >= _dono._paginas.Count) return;
            int pagina = _dono._paginas[_dono._atual];
            var (l, a) = _dono._fonte.Tamanho(pagina);
            if (l <= 0 || a <= 0) return;
            float folga = Tema.E(10f);
            float escala = (float)Math.Min((Width - 2 * folga) / l, (Height - 2 * folga) / a);
            if (escala <= 0) return;
            float lp = (float)(l * escala), ap = (float)(a * escala);
            float ox = (Width - lp) / 2, oy = (Height - ap) / 2;
            g.SmoothingMode = SmoothingMode.AntiAlias;
            using (var sombra = new SolidBrush(Color.FromArgb(Tema.Atual.Escuro ? 120 : 40, 0, 0, 0)))
                g.FillRectangle(sombra, ox + 3, oy + 4, lp, ap);
            g.FillRectangle(Brushes.White, ox, oy, lp, ap); // o papel é branco nos dois temas
            // Preto e branco escolhido no driver: a prévia mostra em tons de cinza, como vai sair (11/12/2026).
            if (_dono._fonte.PretoEBranco?.Invoke() == true)
            {
                int w = Math.Max(1, (int)Math.Ceiling(lp)), h = Math.Max(1, (int)Math.Ceiling(ap));
                using var bmp = new Bitmap(w, h);
                using (var gb = Graphics.FromImage(bmp))
                {
                    gb.Clear(Color.White);
                    gb.SmoothingMode = SmoothingMode.AntiAlias;
                    Desenhar(gb, pagina, escala, l, a);
                }
                using var cinza = new System.Drawing.Imaging.ImageAttributes();
                cinza.SetColorMatrix(new System.Drawing.Imaging.ColorMatrix(
                [
                    [0.299f, 0.299f, 0.299f, 0, 0],
                    [0.587f, 0.587f, 0.587f, 0, 0],
                    [0.114f, 0.114f, 0.114f, 0, 0],
                    [0, 0, 0, 1, 0],
                    [0, 0, 0, 0, 1],
                ]));
                g.DrawImage(bmp, new Rectangle((int)ox, (int)oy, w, h), 0, 0, w, h, GraphicsUnit.Pixel, cinza);
                return;
            }
            var estado = g.Save();
            g.TranslateTransform(ox, oy);
            Desenhar(g, pagina, escala, l, a);
            g.Restore(estado);
        }

        private void Desenhar(Graphics g, int pagina, float escala, double l, double a)
        {
            g.ScaleTransform(escala, escala);
            g.SetClip(new RectangleF(0, 0, (float)l, (float)a));
            g.InterpolationMode = InterpolationMode.HighQualityBilinear;
            try { _dono._fonte.Desenhar(g, pagina, escala); }
            catch (Exception ex) { Registro.Erro("Prévia da impressão", ex); }
        }
    }
}
