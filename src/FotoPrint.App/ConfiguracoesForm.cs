namespace FotoPrint.App;

/// <summary>Configurações: integração com o Windows (menu do botão direito e "Enviar para").</summary>
sealed class ConfiguracoesForm : Form
{
    private readonly Label _statusMenu, _statusEnviar, _statusProjeto;
    private readonly Botao _btnMenu, _btnEnviar, _btnProjeto;

    public ConfiguracoesForm(FotoPrint.Core.ConfigApp config, Action salvar)
    {
        Text = "Configurações — FotoPrint";
        Font = Tema.Fonte(10);
        Size = new Size(720, 780);
        MinimumSize = new Size(600, 440);
        StartPosition = FormStartPosition.CenterParent;
        ShowInTaskbar = false;
        MinimizeBox = false;
        MaximizeBox = false;

        var raiz = new FlowLayoutPanel
        {
            Dock = DockStyle.Fill,
            FlowDirection = FlowDirection.TopDown,
            WrapContents = false,
            Padding = new Padding(20, 16, 20, 16),
            AutoScroll = true,
        };
        raiz.Controls.Add(new Label { Text = "Integração com o Windows", AutoSize = true, Font = Tema.Fonte(13, FontStyle.Bold), Margin = new Padding(0, 0, 0, 4) });
        raiz.Controls.Add(new Label
        {
            Text = "Para abrir fotos direto do Explorador de Arquivos. Vale só para o seu usuário deste PC.",
            AutoSize = true,
            MaximumSize = new Size(640, 0),
            Tag = "secundario",
            Margin = new Padding(0, 0, 0, 14),
        });

        (var cardMenu, _statusMenu, _btnMenu) = Cartao(
            "Botão direito → \"Imprimir com FotoPrint\"",
            "Selecione as fotos ou PDFs, clique com o botão direito e escolha \"Imprimir com FotoPrint\". " +
            "No Windows 11 o item fica em \"Mostrar mais opções\" (ou Shift + botão direito).");
        (var cardEnviar, _statusEnviar, _btnEnviar) = Cartao(
            "Enviar para → FotoPrint",
            "Botão direito → \"Enviar para\" → \"FotoPrint\". Também funciona com pastas e outros arquivos.");
        (var cardProjeto, _statusProjeto, _btnProjeto) = Cartao(
            "Abrir projetos .fotoprint com duplo clique",
            "Projetos salvos pelo FotoPrint (Arquivo → Salvar projeto) abrem direto no programa com duplo clique, com o ícone do FotoPrint.");
        raiz.Controls.Add(cardMenu);
        raiz.Controls.Add(cardEnviar);
        raiz.Controls.Add(cardProjeto);
        // Fotos que chegam pelo Windows quando a janela já tem um trabalho.
        var cardJanela = new Panel { Width = 640, Height = 122, Tag = "superficie", Margin = new Padding(0, 0, 0, 12) };
        (string? Valor, string Texto)[] opcoes = [(null, "Perguntar toda vez"), ("nova", "Abrir em janela nova"), ("juntar", "Juntar ao trabalho aberto")];
        var combo = new ComboBox { DropDownStyle = ComboBoxStyle.DropDownList, Width = 250, Location = new Point(370, 46) };
        combo.Items.AddRange(opcoes.Select(o => (object)o.Texto).ToArray());
        combo.SelectedIndex = Math.Max(0, Array.FindIndex(opcoes, o => o.Valor == config.ArquivosDeFora));
        combo.SelectedIndexChanged += (_, _) => { config.ArquivosDeFora = opcoes[combo.SelectedIndex].Valor; salvar(); };
        cardJanela.Controls.AddRange([
            new Label { Text = "Fotos abertas pelo Windows com um trabalho já aberto", AutoSize = true, Font = Tema.Fonte(10.5f, FontStyle.Bold), Location = new Point(16, 12) },
            new Label { Text = "Botão direito, \"Enviar para\" ou duplo clique quando a janela da frente já tem fotos. Janela vazia sempre recebe direto.", AutoSize = true, MaximumSize = new Size(340, 0), Tag = "secundario", Location = new Point(16, 38) },
            combo,
        ]);
        raiz.Controls.Add(new Label { Text = "Várias janelas", AutoSize = true, Font = Tema.Fonte(13, FontStyle.Bold), Margin = new Padding(0, 10, 0, 4) });
        raiz.Controls.Add(new Label
        {
            Text = "Cada janela é um trabalho separado. Arquivo → Nova janela (Ctrl+Shift+N). Arrastar fotos para uma janela junta nela. " +
                   "Várias fotos selecionadas juntas no Windows entram todas no mesmo lugar.",
            AutoSize = true,
            MaximumSize = new Size(640, 0),
            Tag = "secundario",
            Margin = new Padding(0, 0, 0, 10),
        });
        raiz.Controls.Add(cardJanela);
        Controls.Add(raiz);

        _btnMenu.Click += (_, _) => Alternar(IntegracaoWindows.MenuInstalado, IntegracaoWindows.InstalarMenu, IntegracaoWindows.RemoverMenu);
        _btnEnviar.Click += (_, _) => Alternar(IntegracaoWindows.EnviarParaInstalado, IntegracaoWindows.InstalarEnviarPara, IntegracaoWindows.RemoverEnviarPara);
        _btnProjeto.Click += (_, _) => Alternar(IntegracaoWindows.ProjetoAssociado, IntegracaoWindows.AssociarProjeto, IntegracaoWindows.DesassociarProjeto);

        Atualizar();
        Tema.Escalar(this);
        Tema.Aplicar(this);
    }

    private static (Panel Cartao, Label Status, Botao Botao) Cartao(string titulo, string descricao)
    {
        var cartao = new Panel { Width = 640, Height = 128, Tag = "superficie", Margin = new Padding(0, 0, 0, 12), Padding = new Padding(16, 12, 16, 12) };
        var t = new Label { Text = titulo, AutoSize = true, Font = Tema.Fonte(10.5f, FontStyle.Bold), Location = new Point(16, 12) };
        var d = new Label { Text = descricao, AutoSize = true, MaximumSize = new Size(430, 0), Tag = "secundario", Location = new Point(16, 38) };
        var status = new Label { AutoSize = true, Location = new Point(480, 16), Font = Tema.Fonte(9.5f, FontStyle.Bold) };
        var botao = new Botao { Width = 142, Height = 42, Location = new Point(480, 50) };
        cartao.Controls.AddRange([t, d, status, botao]);
        return (cartao, status, botao);
    }

    private void Alternar(Func<bool> instalado, Action instalar, Action remover)
    {
        try
        {
            if (instalado()) remover(); else instalar();
        }
        catch (Exception ex)
        {
            MessageBox.Show(this, "Não foi possível alterar:\n\n" + ex.Message, "FotoPrint", MessageBoxButtons.OK, MessageBoxIcon.Error);
        }
        Atualizar();
    }

    private void Atualizar()
    {
        Mostrar(_statusMenu, _btnMenu, IntegracaoWindows.MenuInstalado());
        Mostrar(_statusEnviar, _btnEnviar, IntegracaoWindows.EnviarParaInstalado());
        Mostrar(_statusProjeto, _btnProjeto, IntegracaoWindows.ProjetoAssociado());
    }

    private static void Mostrar(Label status, Botao botao, bool ativo)
    {
        status.Text = ativo ? "✔ Ativado" : "Desativado";
        status.Tag = ativo ? "ok" : "secundario";
        status.ForeColor = ativo ? Tema.Atual.Ok : Tema.Atual.TextoSecundario;
        botao.Text = ativo ? "Desativar" : "Ativar";
        botao.Estilo = EstiloBotao.Secundario;
    }
}
