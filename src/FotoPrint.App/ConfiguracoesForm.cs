namespace FotoPrint.App;

/// <summary>Configurações: integração com o Windows (menu do botão direito e "Enviar para").</summary>
sealed class ConfiguracoesForm : Form
{
    private readonly Label _statusMenu, _statusEnviar, _statusProjeto, _statusPadrao;
    private readonly Botao _btnMenu, _btnEnviar, _btnProjeto, _btnPadrao, _btnTirarPadrao;

    public ConfiguracoesForm(FotoPrint.Core.ConfigApp config, Action salvar)
    {
        Text = "Configurações — FotoPrint";
        Font = Tema.Fonte(10);
        Size = new Size(720, 820);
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
        (var cardPadrao, _statusPadrao, _btnPadrao) = Cartao(
            "Programa padrão para fotos e PDF",
            "Abrir fotos e PDFs com duplo clique direto no FotoPrint. O Windows não deixa o programa fazer isso sozinho: " +
            "o botão abre a tela do Windows já no FotoPrint, e lá você escolhe o padrão de cada tipo (.jpg, .png, .pdf...).");
        cardPadrao.Height = 160;
        _btnTirarPadrao = new Botao { Text = "Tirar da lista", Width = 142, Height = 34, Location = new Point(480, 100), Estilo = EstiloBotao.Fantasma };
        cardPadrao.Controls.Add(_btnTirarPadrao);
        raiz.Controls.Add(cardPadrao);
        // Fotos que chegam pelo Windows quando a janela já tem um trabalho.
        var cardJanela = new Panel { Width = 640, Height = 122, Tag = "superficie", Margin = new Padding(0, 0, 0, 12) };
        (string? Valor, string Texto)[] opcoes = [(null, "Perguntar toda vez"), ("nova", "Abrir em aba nova"), ("juntar", "Juntar ao trabalho aberto")];
        var combo = new ComboBox { DropDownStyle = ComboBoxStyle.DropDownList, Width = 250, Location = new Point(370, 46) };
        combo.Items.AddRange(opcoes.Select(o => (object)o.Texto).ToArray());
        combo.SelectedIndex = Math.Max(0, Array.FindIndex(opcoes, o => o.Valor == config.ArquivosDeFora));
        combo.SelectedIndexChanged += (_, _) => { config.ArquivosDeFora = opcoes[combo.SelectedIndex].Valor; salvar(); };
        cardJanela.Controls.AddRange([
            new Label { Text = "Fotos abertas pelo Windows com um trabalho já aberto", AutoSize = true, Font = Tema.Fonte(10.5f, FontStyle.Bold), Location = new Point(16, 12) },
            new Label { Text = "Botão direito, \"Enviar para\" ou duplo clique quando a aba da frente já tem fotos. Aba vazia sempre recebe direto.", AutoSize = true, MaximumSize = new Size(340, 0), Tag = "secundario", Location = new Point(16, 38) },
            combo,
        ]);
        raiz.Controls.Add(new Label { Text = "Abas (vários trabalhos)", AutoSize = true, Font = Tema.Fonte(13, FontStyle.Bold), Margin = new Padding(0, 10, 0, 4) });
        raiz.Controls.Add(new Label
        {
            Text = "Cada aba é um trabalho separado. ＋ na faixa de abas ou Ctrl+T abre uma aba nova. Arrastar fotos para uma aba junta nela. " +
                   "Várias fotos selecionadas juntas no Windows entram todas no mesmo lugar.",
            AutoSize = true,
            MaximumSize = new Size(640, 0),
            Tag = "secundario",
            Margin = new Padding(0, 0, 0, 10),
        });
        raiz.Controls.Add(cardJanela);

        // Atualizações (Atualizacao.cs): versão nova publicada no GitHub.
        raiz.Controls.Add(new Label { Text = "Atualizações", AutoSize = true, Font = Tema.Fonte(13, FontStyle.Bold), Margin = new Padding(0, 10, 0, 4) });
        var v = Atualizacao.VersaoAtual;
        var cardAtualizar = new Panel { Width = 640, Height = 128, Tag = "superficie", Margin = new Padding(0, 0, 0, 12) };
        var swProcurar = new Interruptor { Text = "Procurar versão nova ao abrir", Checked = !config.SemProcurarAtualizacao, Location = new Point(16, 64) };
        swProcurar.CheckedChanged += (_, _) => { config.SemProcurarAtualizacao = !swProcurar.Checked; salvar(); };
        var statusAtualizar = new Label { AutoSize = true, MaximumSize = new Size(330, 0), Tag = "secundario", Location = new Point(16, 38),
            Text = $"Você está na versão {v.Major}.{v.Minor}.{v.Build}. Quando houver uma nova, aparece \"Atualizar\" no alto da janela." };
        var btnProcurar = new Botao { Text = "Procurar agora", Width = 142, Height = 42, Location = new Point(480, 30) };
        btnProcurar.Click += async (_, _) =>
        {
            btnProcurar.Enabled = false;
            statusAtualizar.Text = "Procurando…";
            var nova = await Atualizacao.ProcurarDeNovo();
            if (IsDisposed) return;
            btnProcurar.Enabled = true;
            if (nova == null)
            {
                statusAtualizar.Text = $"Você está na versão mais nova ({v.Major}.{v.Minor}.{v.Build}). Sem internet, não dá para conferir.";
                return;
            }
            statusAtualizar.Text = $"Versão {nova.Texto} disponível.";
            foreach (var j in Janelas.Atual?.Todas ?? []) j.MostrarNovaVersao(nova);
            // A atualização fecha as janelas: sai das Configurações antes e pergunta pela janela principal.
            var dono = Owner;
            Close();
            if (dono != null) await Atualizacao.Iniciar(dono, nova);
        };
        cardAtualizar.Controls.AddRange([
            new Label { Text = "Atualizar o FotoPrint", AutoSize = true, Font = Tema.Fonte(10.5f, FontStyle.Bold), Location = new Point(16, 12) },
            statusAtualizar, swProcurar, btnProcurar,
        ]);
        raiz.Controls.Add(cardAtualizar);
        Controls.Add(raiz);

        _btnMenu.Click += (_, _) => Alternar(IntegracaoWindows.MenuInstalado, IntegracaoWindows.InstalarMenu, IntegracaoWindows.RemoverMenu);
        _btnEnviar.Click += (_, _) => Alternar(IntegracaoWindows.EnviarParaInstalado, IntegracaoWindows.InstalarEnviarPara, IntegracaoWindows.RemoverEnviarPara);
        _btnProjeto.Click += (_, _) => Alternar(IntegracaoWindows.ProjetoAssociado, IntegracaoWindows.AssociarProjeto, IntegracaoWindows.DesassociarProjeto);
        _btnPadrao.Click += (_, _) =>
        {
            try
            {
                IntegracaoWindows.RegistrarProgramaPadrao();
                IntegracaoWindows.AbrirAplicativosPadrao();
            }
            catch (Exception ex)
            {
                MessageBox.Show(this, "Não foi possível abrir a tela do Windows:\n\n" + ex.Message, "FotoPrint", MessageBoxButtons.OK, MessageBoxIcon.Error);
            }
            Atualizar();
        };
        _btnTirarPadrao.Click += (_, _) => Alternar(() => true, () => { }, IntegracaoWindows.RemoverProgramaPadrao);
        // Volta da tela do Windows: mostra o que a pessoa escolheu lá.
        Activated += (_, _) => Atualizar();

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

        int total = IntegracaoWindows.ExtensoesPadrao.Length, noFotoPrint = IntegracaoWindows.ExtensoesNoFotoPrint();
        bool registrado = IntegracaoWindows.ProgramaPadraoRegistrado();
        _statusPadrao.Text = noFotoPrint == 0 ? "Não é o padrão"
                           : noFotoPrint == total ? "✔ Padrão de todos" : $"✔ Padrão de {noFotoPrint} de {total} tipos";
        _statusPadrao.Tag = noFotoPrint > 0 ? "ok" : "secundario";
        _statusPadrao.ForeColor = noFotoPrint > 0 ? Tema.Atual.Ok : Tema.Atual.TextoSecundario;
        _btnPadrao.Text = noFotoPrint > 0 ? "Mudar no Windows" : "Usar como padrão";
        _btnPadrao.Estilo = EstiloBotao.Secundario;
        _btnTirarPadrao.Visible = registrado;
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
