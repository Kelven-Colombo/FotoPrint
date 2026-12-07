using FotoPrint.Core;

namespace FotoPrint.App;

/// <summary>
/// Campo "quais folhas", como no Canva: vazio = todas; "1-3, 5, 8" = só essas. Embaixo, uma linha diz o que vai sair
/// ("3 de 8 folhas: 1–3") ou o erro do que foi digitado. Usado na confirmação da impressão e ao exportar.
/// </summary>
sealed class SeletorFolhas : FlowLayoutPanel
{
    private readonly TextBox _texto;
    private readonly Label _dica;
    private int _total;

    public event EventHandler? Mudou;

    public SeletorFolhas(int larguraTexto = 200)
    {
        AutoSize = true;
        FlowDirection = FlowDirection.TopDown;
        WrapContents = false;
        Margin = Padding.Empty;
        _texto = new TextBox { Width = larguraTexto, PlaceholderText = "Todas  (ex.: 1-3, 5, 8)", Margin = new Padding(0, 2, 0, 0) };
        _dica = new Label { AutoSize = true, Tag = "secundario", Margin = new Padding(0, 2, 0, 4) };
        Controls.AddRange([_texto, _dica]);
        _texto.TextChanged += (_, _) => { Atualizar(); Mudou?.Invoke(this, EventArgs.Empty); };
    }

    /// <summary>Quantas folhas existem ("Folha 1" a "Folha N").</summary>
    public int Total
    {
        get => _total;
        set { _total = value; Atualizar(); }
    }

    /// <summary>Folhas escolhidas (a partir de 0), ou null se o texto tem erro.</summary>
    public List<int>? Folhas => SelecaoFolhas.Ler(_texto.Text, _total).Folhas;

    public bool Todas => Folhas is { } f && f.Count == _total;

    public bool Valido => Folhas != null;

    public string Texto { get => _texto.Text; set => _texto.Text = value; }

    public void Focar() => _texto.Focus();

    private void Atualizar()
    {
        var (folhas, erro) = SelecaoFolhas.Ler(_texto.Text, _total);
        if (erro != null)
        {
            _dica.Text = "⚠ " + erro;
            _dica.Tag = "perigo";
        }
        else
        {
            _dica.Text = folhas!.Count == _total
                ? (_total == 1 ? "A folha 1" : $"Todas as {_total} folhas")
                : $"{folhas.Count} de {_total} folhas: {SelecaoFolhas.Descrever(folhas, _total)}";
            _dica.Tag = "secundario";
        }
        _dica.ForeColor = erro != null ? Tema.Atual.Perigo : Tema.Atual.TextoSecundario;
    }
}
