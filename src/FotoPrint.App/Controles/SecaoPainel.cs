namespace FotoPrint.App;

/// <summary>
/// Seção do painel da direita: título com ícone que abre e fecha e, embaixo, as opções do assunto. Fechada, mostra no
/// título o que está escolhido (<see cref="Resumo"/>). Função nova do painel entra numa seção existente ou numa nova.
/// </summary>
sealed class SecaoPainel : FlowLayoutPanel
{
    private readonly CabecalhoSecao _titulo;
    private readonly FlowLayoutPanel _corpo;
    private System.Windows.Forms.Timer? _timer;

    /// <summary>A pessoa (ou o "Procurar") abriu ou fechou.</summary>
    public event EventHandler? Alternou;

    public SecaoPainel(string icone, string titulo, bool aberta, params Control[] opcoes)
    {
        Name = titulo;
        AutoSize = true;
        AutoSizeMode = AutoSizeMode.GrowAndShrink;
        FlowDirection = FlowDirection.TopDown;
        WrapContents = false;
        Padding = Padding.Empty;
        Margin = new Padding(0, 0, 0, 8);
        _titulo = new CabecalhoSecao { Text = titulo, Icone = icone, Margin = Padding.Empty, AccessibleName = titulo };
        _corpo = new FlowLayoutPanel
        {
            AutoSize = true, AutoSizeMode = AutoSizeMode.GrowAndShrink, FlowDirection = FlowDirection.TopDown, WrapContents = false,
            Padding = new Padding(14, 0, 12, 12), Margin = Padding.Empty, Tag = "superficie-baixo",
        };
        _corpo.Controls.AddRange(opcoes);
        Controls.Add(_titulo);
        Controls.Add(_corpo);
        _titulo.Aberta = aberta;
        _corpo.Visible = aberta;
        _titulo.Alternou += (_, _) => { _corpo.Visible = _titulo.Aberta; Alternou?.Invoke(this, EventArgs.Empty); };
    }

    public bool Aberta
    {
        get => _titulo.Aberta;
        set
        {
            if (_titulo.Aberta == value) return;
            _titulo.Aberta = value;
            _corpo.Visible = value;
            Alternou?.Invoke(this, EventArgs.Empty);
        }
    }

    public string Resumo { get => _titulo.Resumo; set { if (_titulo.Resumo != value) _titulo.Resumo = value; } }
    public bool ResumoAlerta { set { _titulo.ResumoAlerta = value; _titulo.Invalidate(); } }

    /// <summary>Põe as opções depois (seção montada só quando aparece).</summary>
    public void Preencher(params Control[] opcoes) { _corpo.Controls.AddRange(opcoes); if (Width > 0) Ajustar(Width); }

    /// <summary>Largura livre para as opções numa seção de largura <paramref name="w"/>.</summary>
    public int Dentro(int w) => w - _corpo.Padding.Horizontal;

    /// <summary>A coluna dá a largura; as linhas, botões e textos de dentro acompanham.</summary>
    public void Ajustar(int w)
    {
        SuspendLayout();
        MinimumSize = MaximumSize = new Size(w, 0);
        _titulo.Width = w;
        _corpo.MinimumSize = _corpo.MaximumSize = new Size(w, 0);
        AjustarFilhos(_corpo, Dentro(w));
        ResumeLayout();
    }

    private static void AjustarFilhos(Control pai, int w)
    {
        foreach (Control c in pai.Controls)
        {
            int livre = w - c.Margin.Horizontal;
            switch (c)
            {
                case PainelDeCards: c.MinimumSize = c.MaximumSize = new Size(livre + c.Margin.Horizontal, 0); break;
                case FlowLayoutPanel { FlowDirection: FlowDirection.TopDown }: AjustarFilhos(c, livre - c.Padding.Horizontal); break;
                case Label { AutoSize: true }: c.MaximumSize = new Size(livre, 0); break;
                case TextBox: c.Width = w - Tema.E(20); break; // a moldura do campo passa um pouco dele
                case DeslizadorComNumero: c.Width = livre; break;
                case TableLayoutPanel { AutoSize: true }: c.MinimumSize = c.MaximumSize = new Size(livre, 0); break;
                case TableLayoutPanel or Botao or Segmentado: c.Width = livre; break;
                case Panel and not FlowLayoutPanel: c.Width = livre; break;
            }
        }
    }

    /// <summary>Pisca o contorno do título: é aqui que mora o que a pessoa procurou.</summary>
    public void Destacar()
    {
        _titulo.Destacado = true;
        _timer ??= new System.Windows.Forms.Timer { Interval = 1600 };
        _timer.Stop();
        _timer.Tick -= Apagar;
        _timer.Tick += Apagar;
        _timer.Start();
    }

    private void Apagar(object? s, EventArgs e) { _timer!.Stop(); if (!_titulo.IsDisposed) _titulo.Destacado = false; }

    protected override void Dispose(bool disposing) { if (disposing) _timer?.Dispose(); base.Dispose(disposing); }
}
