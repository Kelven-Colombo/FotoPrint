using FotoPrint.Core;

namespace FotoPrint.App;

sealed partial class MainForm
{
    // ---------------- Página inicial (hub), modelos e recentes ----------------

    private PaginaInicial? _inicio;
    private Botao _btnInicio = null!;
    /// <summary>Trabalho que veio de um modelo e ainda não foi salvo (o título mostra o nome do modelo).</summary>
    private string? _nomeModelo;
    /// <summary>Como o trabalho estava ao abrir o modelo (modelo intocado não pede para salvar).</summary>
    private EstadoTela? _estadoDoModelo;
    /// <summary>Janela aberta pela página inicial de outra janela já com uma ação: não mostra a página inicial ao abrir.</summary>
    private bool _pularInicio;

    private static string VersaoCurta
    {
        get
        {
            var v = typeof(MainForm).Assembly.GetName().Version;
            return v == null ? "" : $"{v.Major}.{v.Minor}.{v.Build}";
        }
    }

    private void MontarInicio()
    {
        var inicio = _inicio = new PaginaInicial { Visible = false, Versao = VersaoCurta, MostrarAoAbrir = !_config.SemPaginaInicial };
        inicio.LayoutDoPreset = p =>
        {
            try
            {
                var papel = Catalogo.BuscarPapel(p.Papel, _papeis);
                return MotorLayout.Calcular(p, papel, MargensPara(papel), _swMargem.Checked);
            }
            catch { return null; }
        };
        // Cada atalho da página inicial COMEÇA algo. Com trabalho nesta janela, pergunta onde (PerguntarOnde):
        // aba nova (padrão, o trabalho fica intacto) ou nesta aba. Nada muda o trabalho aberto sem a pessoa escolher.
        inicio.AdicionarFotos += () =>
        {
            switch (PerguntarOnde("as fotos", ("Juntar ao trabalho aberto", $"As fotos entram em {NomeDoTrabalho}.")))
            {
                case Destino.NovaJanela: ComecarEmJanelaNova(j => _ = j.EscolherArquivos()); break;
                case Destino.Aqui: _ = EscolherArquivos(); break;
            }
        };
        inicio.FolhaEmBranco += () =>
        {
            switch (PerguntarOnde("uma folha em branco", Substituir("uma folha em branco")))
            {
                case Destino.NovaJanela: ComecarEmJanelaNova(j => { if (j.ModoAtual != 0) j.AlternarModo(0); }); break;
                case Destino.Aqui:
                    if (TemTrabalho) { NovoProjeto(); if (TemTrabalho) return; }
                    EsconderInicio();
                    if (ModoAtual != 0) AlternarModo(0);
                    break;
            }
        };
        inicio.AbrirProjeto += AbrirProjetoDialogo;
        inicio.Poster += () => ComecarModo(2, "um pôster", "Fazer pôster com as fotos desta janela");
        inicio.Recorte += () => ComecarModo(3, "o recorte (Silhouette)", "Usar o recorte com as fotos desta janela");
        inicio.NovoModelo += () =>
        {
            void Comecar(MainForm j)
            {
                if (j.ModoAtual != 0) j.AlternarModo(0);
                j.Avisar("Monte a folha (fotos, tamanhos ou molduras vazias: botão direito no papel). Depois: Arquivo → Salvar como modelo.", ms: 8000);
            }
            switch (PerguntarOnde("um modelo novo", ("Fazer o modelo a partir deste trabalho", "Arquivo → Salvar como modelo guarda a folha como está.")))
            {
                case Destino.NovaJanela: ComecarEmJanelaNova(Comecar); break;
                case Destino.Aqui: EsconderInicio(); Comecar(this); break;
            }
        };
        inicio.AbrirModelo += UsarModelo;
        inicio.ExcluirModelo += ExcluirModelo;
        inicio.AbrirRecente += AbrirRecente;
        inicio.TirarRecente += arq =>
        {
            _config.Recentes.RemoveAll(r => string.Equals(r, arq, StringComparison.OrdinalIgnoreCase));
            SalvarConfig();
            AtualizarInicio();
        };
        inicio.EscolherPreset += p =>
        {
            void Usar(MainForm j)
            {
                if (j.ModoAtual != 0) j.AlternarModo(0);
                j.SelecionarPreset(p);
                j.Avisar($"Tamanho {p.Nome} escolhido. Agora é só adicionar as fotos.");
            }
            switch (PerguntarOnde($"o tamanho {p.Nome}", ($"Usar {p.Nome} no trabalho aberto", $"Muda o tamanho das fotos de {NomeDoTrabalho}.")))
            {
                case Destino.NovaJanela: ComecarEmJanelaNova(Usar); break;
                case Destino.Aqui: EsconderInicio(); Usar(this); break;
            }
        };
        inicio.Soltou += arquivos =>
        {
            // Projeto solto na página inicial = abrir projeto.
            if (arquivos.Length == 1 && string.Equals(Path.GetExtension(arquivos[0]), Projeto.Extensao, StringComparison.OrdinalIgnoreCase))
            {
                AbrirProjetoPerguntando(arquivos[0]);
                return;
            }
            switch (PerguntarOnde("as fotos", ("Juntar ao trabalho aberto", $"As fotos entram em {NomeDoTrabalho}.")))
            {
                case Destino.NovaJanela: ComecarEmJanelaNova(j => _ = j.AdicionarArquivos(arquivos)); break;
                case Destino.Aqui: _ = AdicionarArquivos(arquivos); break;
            }
        };
        inicio.MostrarAoAbrirMudou += mostrar => { _config.SemPaginaInicial = !mostrar; SalvarConfig(); };
        Controls.Add(inicio);
        Resize += (_, _) => PosicionarInicio();
    }

    private void PosicionarInicio()
    {
        if (_inicio == null || !_inicio.Visible) return;
        int topo = _cabecalho.Visible ? PointToClient(_cabecalho.Parent!.PointToScreen(new Point(0, _cabecalho.Bottom))).Y
            : _abas.Visible ? _abas.Bottom : 0;
        _inicio.Bounds = new Rectangle(0, topo, ClientSize.Width, Math.Max(0, ClientSize.Height - topo));
    }

    private void AtualizarInicio()
    {
        if (_inicio == null) return;
        var vistos = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        _inicio.Atualizar(Modelos.Listar(), _presets, _config.Recentes.Where(vistos.Add));
    }

    private void MostrarInicio()
    {
        if (_inicio == null) return;
        _preview.CancelarRecorte();
        AtualizarInicio();
        _inicio.Visible = true;
        PosicionarInicio();
        _inicio.BringToFront();
        _barraCentro.Visible = false;
        _btnInicio.Estilo = EstiloBotao.Ligado;
        _inicio.Focus();
    }

    private void EsconderInicio()
    {
        if (_inicio == null || !_inicio.Visible) return;
        _inicio.Visible = false;
        _barraCentro.Visible = true;
        _btnInicio.Estilo = EstiloBotao.Fantasma;
        _preview.Focus();
    }

    private bool InicioAberto => _inicio?.Visible == true;

    // ---------------- Onde começar: nesta janela ou numa nova ----------------

    private enum Destino { Cancelar, Aqui, NovaJanela }

    /// <summary>Esta janela tem um trabalho (fotos, molduras, folhas em branco ou um projeto aberto).</summary>
    private bool TemTrabalho => !Vazia;

    private (string Titulo, string Texto) Substituir(string oQue) =>
        ("Substituir o trabalho desta aba", $"Fecha {NomeDoTrabalho} (pergunta se quer salvar) e abre {oQue} aqui.");

    /// <summary>
    /// Aba vazia: começa aqui sem perguntar. Com trabalho: pergunta (aba nova é o padrão, como no navegador).
    /// </summary>
    private Destino PerguntarOnde(string oQue, (string Titulo, string Texto) aqui)
    {
        if (!TemTrabalho || Janelas.Atual == null) return Destino.Aqui;
        var nova = new TaskDialogCommandLinkButton("Abrir numa aba nova", $"{Maiuscula(NomeDoTrabalho)} continua aberto na aba dele, do jeito que está.");
        var aquiBotao = new TaskDialogCommandLinkButton(aqui.Titulo, aqui.Texto);
        var r = TaskDialog.ShowDialog(this, new TaskDialogPage
        {
            Caption = "FotoPrint",
            Heading = "Esta aba já tem um trabalho aberto",
            Text = $"Onde abrir {oQue}?",
            Icon = TaskDialogIcon.Information,
            Buttons = { nova, aquiBotao, TaskDialogButton.Cancel },
            DefaultButton = nova,
            AllowCancel = true,
        }, TaskDialogStartupLocation.CenterOwner);
        return r == nova ? Destino.NovaJanela : r == aquiBotao ? Destino.Aqui : Destino.Cancelar;
    }

    private static string Maiuscula(string s) => s.Length == 0 ? s : char.ToUpper(s[0]) + s[1..];

    /// <summary>Abre uma aba nova (sem a página inicial), vai para ela e faz a ação nela; esta aba fica como estava.</summary>
    private void ComecarEmJanelaNova(Action<MainForm> acao)
    {
        EsconderInicio();
        var janela = Janelas.Atual!.NovaJanela(null, this);
        janela._pularInicio = true;
        janela.TrazerParaFrente();
        acao(janela);
    }

    private void ComecarModo(int modo, string oQue, string usarAqui)
    {
        switch (PerguntarOnde(oQue, (usarAqui, $"Vai para essa aba com {NomeDoTrabalho}.")))
        {
            case Destino.NovaJanela: ComecarEmJanelaNova(j => j.AlternarModo(modo)); break;
            case Destino.Aqui: EsconderInicio(); AlternarModo(modo); break;
        }
    }

    /// <summary>
    /// 🏠: numa aba vazia, mostra/esconde a página inicial nela. Numa aba com trabalho, a página inicial abre na sua
    /// própria aba (uma aba vazia que já exista, ou uma nova): o trabalho nunca fica escondido atrás dela.
    /// </summary>
    private void AlternarInicio()
    {
        if (InicioAberto) { EsconderInicio(); return; }
        if (TemTrabalho && Janelas.Atual != null) { Janelas.Atual.IrParaInicio(this); return; }
        MostrarInicio();
    }

    // ---------------- Recentes ----------------

    private void AdicionarRecente(string arquivo)
    {
        try { arquivo = Path.GetFullPath(arquivo); } catch { return; }
        // Modelos (da pessoa e de fábrica) e projetos tirados para a pasta temporária não entram.
        if (arquivo.StartsWith(Path.GetTempPath(), StringComparison.OrdinalIgnoreCase)
            || arquivo.StartsWith(Modelos.Pasta, StringComparison.OrdinalIgnoreCase)) return;
        _config.Recentes.RemoveAll(r => string.Equals(r, arquivo, StringComparison.OrdinalIgnoreCase));
        _config.Recentes.Insert(0, arquivo);
        if (_config.Recentes.Count > 12) _config.Recentes.RemoveRange(12, _config.Recentes.Count - 12);
        SalvarConfig();
    }

    private void AbrirRecente(string arquivo)
    {
        if (!File.Exists(arquivo))
        {
            Avisar("Esse projeto não está mais lá (foi movido ou apagado).");
            _config.Recentes.RemoveAll(r => string.Equals(r, arquivo, StringComparison.OrdinalIgnoreCase));
            SalvarConfig();
            AtualizarInicio();
            return;
        }
        AbrirProjetoPerguntando(arquivo);
    }

    // ---------------- Modelos ----------------

    /// <summary>Abre o modelo como trabalho NOVO (sem nome): salvar pede um nome, o modelo continua igual.</summary>
    private void UsarModelo(Modelo modelo)
    {
        if (!File.Exists(modelo.Arquivo)) { Avisar("O arquivo do modelo não foi encontrado."); AtualizarInicio(); return; }
        var nome = $"o modelo \"{modelo.Nome}\"";
        switch (PerguntarOnde(nome, Substituir(nome)))
        {
            case Destino.NovaJanela: ComecarEmJanelaNova(j => j.AbrirComoModelo(modelo)); break;
            case Destino.Aqui: EsconderInicio(); AbrirComoModelo(modelo); break;
        }
    }

    internal void AbrirComoModelo(Modelo modelo) => _ = AbrirProjeto(modelo.Arquivo, modelo.Nome);

    private void ExcluirModelo(Modelo modelo)
    {
        if (modelo.DeFabrica) return;
        var r = MessageBox.Show(this, $"Excluir o modelo \"{modelo.Nome}\"?\n\nEle vai para a Lixeira do Windows.", "FotoPrint",
            MessageBoxButtons.YesNo, MessageBoxIcon.Question, MessageBoxDefaultButton.Button2);
        if (r != DialogResult.Yes) return;
        try
        {
            Microsoft.VisualBasic.FileIO.FileSystem.DeleteFile(modelo.Arquivo,
                Microsoft.VisualBasic.FileIO.UIOption.OnlyErrorDialogs, Microsoft.VisualBasic.FileIO.RecycleOption.SendToRecycleBin);
        }
        catch (Exception ex)
        {
            Registro.Erro("Excluir modelo", ex);
            MessageBox.Show(this, "Não foi possível excluir o modelo:\n\n" + ex.Message, "FotoPrint", MessageBoxButtons.OK, MessageBoxIcon.Error);
        }
        AtualizarInicio();
    }

    /// <summary>Arquivo → Salvar como modelo: guarda a folha como está (fotos, molduras vazias, tamanho, opções).</summary>
    private void SalvarComoModelo()
    {
        if (_itens.Count == 0 && _folhasEmBranco.Count == 0)
        {
            Avisar("A folha está vazia. Ponha fotos ou molduras vazias (botão direito no papel) antes de salvar o modelo.");
            return;
        }
        string sugestao = _nomeModelo ?? (_arquivoProjeto != null ? Path.GetFileNameWithoutExtension(_arquivoProjeto) : "Meu modelo");
        var nome = PedirNome.Mostrar(this, "Salvar como modelo",
            "Nome do modelo. Ele aparece na página inicial (🏠) e abre sempre como um trabalho novo.", sugestao);
        if (string.IsNullOrWhiteSpace(nome)) return;
        var arquivo = Modelos.ArquivoPara(nome);
        if (File.Exists(arquivo) && MessageBox.Show(this, $"Já existe um modelo \"{Path.GetFileNameWithoutExtension(arquivo)}\". Trocar pelo atual?",
                "FotoPrint", MessageBoxButtons.YesNo, MessageBoxIcon.Question, MessageBoxDefaultButton.Button2) != DialogResult.Yes)
            return;
        Cursor = Cursors.WaitCursor;
        try
        {
            Directory.CreateDirectory(Modelos.Pasta);
            using var mini = MiniaturaDoTrabalho();
            Projeto.Salvar(arquivo, DadosDoProjeto(), _itens, mini);
            Avisar($"Modelo \"{Path.GetFileNameWithoutExtension(arquivo)}\" salvo. Ele está na página inicial (🏠).");
        }
        catch (Exception ex)
        {
            Registro.Erro("Salvar modelo", ex);
            MessageBox.Show(this, "Não foi possível salvar o modelo:\n\n" + ex.Message, "FotoPrint", MessageBoxButtons.OK, MessageBoxIcon.Error);
        }
        finally { Cursor = Cursors.Default; }
    }

    /// <summary>Figurinha da 1ª folha (molduras vazias aparecem) para a página inicial.</summary>
    private Bitmap? MiniaturaDoTrabalho(int largura = 320)
    {
        try
        {
            var fonte = FontePreviaImpressao();
            if (_modoPoster ? _folhasPoster.Count == 0 : _paginas.Count == 0) return null;
            var (l, a) = fonte.Tamanho(0);
            if (l <= 0 || a <= 0) return null;
            int altura = (int)Math.Round(largura * a / l);
            var bmp = new Bitmap(largura, altura);
            using var g = Graphics.FromImage(bmp);
            g.Clear(Color.White);
            g.SmoothingMode = System.Drawing.Drawing2D.SmoothingMode.AntiAlias;
            g.InterpolationMode = System.Drawing.Drawing2D.InterpolationMode.HighQualityBilinear;
            float escala = (float)(largura / l);
            g.ScaleTransform(escala, escala);
            if (_modoPoster) fonte.Desenhar(g, 0, escala);
            else
                Renderizador.DesenharPagina(g, _layout.Papel, CelulasDaPagina(0), _presetEfetivo, _paginas[0],
                    (item, rotacao, pos) =>
                    {
                        double larguraFoto = EncaixeImagem.Girado(item.LarguraPx, item.AlturaPx, rotacao).Largura;
                        double naTela = pos.Destino.Largura * escala * larguraFoto / Math.Max(1e-9, pos.Origem.Largura);
                        return item.ObterPreview(rotacao, naTela);
                    },
                    larguraLinhaCorteMm: Math.Max(0.1f, 1f / escala), linhasAteBorda: _swLinhasBorda.Checked, mostrarCelulasVazias: true,
                    giros: GiroDasPecas(0));
            return bmp;
        }
        catch (Exception ex)
        {
            Registro.Erro("Miniatura do projeto", ex);
            return null;
        }
    }
}

/// <summary>Janelinha que pede um nome (salvar como modelo), nas cores do tema.</summary>
sealed class PedirNome : Form
{
    private readonly TextBox _campo;

    private PedirNome(string titulo, string pergunta, string valor)
    {
        Text = titulo;
        Icon = Tema.Icone;
        FormBorderStyle = FormBorderStyle.FixedDialog;
        MaximizeBox = MinimizeBox = false;
        ShowInTaskbar = false;
        StartPosition = FormStartPosition.CenterParent;
        Font = Tema.Fonte(10);
        ClientSize = new Size(440, 176);
        Padding = new Padding(22, 18, 22, 18);

        var rotulo = new Label { Text = pergunta, Dock = DockStyle.Top, Height = 46, Tag = "secundario" };
        _campo = new TextBox { Text = valor, Dock = DockStyle.Top, Font = Tema.Fonte(11) };
        var botoes = new FlowLayoutPanel { Dock = DockStyle.Bottom, Height = 46, FlowDirection = FlowDirection.RightToLeft, WrapContents = false };
        var ok = new Botao { Text = "💾  Salvar", Width = 120, Height = 40, Estilo = EstiloBotao.Primario, Margin = new Padding(8, 0, 0, 0) };
        var cancelar = new Botao { Text = "Cancelar", Width = 110, Height = 40, Margin = Padding.Empty };
        ok.Click += (_, _) => { DialogResult = DialogResult.OK; Close(); };
        cancelar.Click += (_, _) => { DialogResult = DialogResult.Cancel; Close(); };
        botoes.Controls.AddRange([ok, cancelar]);
        Controls.Add(botoes);
        Controls.Add(_campo);
        Controls.Add(rotulo);
        AcceptButton = null;
        KeyPreview = true;
        KeyDown += (_, e) =>
        {
            if (e.KeyCode == Keys.Enter) { DialogResult = DialogResult.OK; Close(); e.Handled = e.SuppressKeyPress = true; }
            else if (e.KeyCode == Keys.Escape) { DialogResult = DialogResult.Cancel; Close(); e.Handled = e.SuppressKeyPress = true; }
        };
        Shown += (_, _) => { _campo.Focus(); _campo.SelectAll(); };
        Tema.Escalar(this);
        Tema.Aplicar(this);
    }

    public static string? Mostrar(IWin32Window dono, string titulo, string pergunta, string valor)
    {
        using var f = new PedirNome(titulo, pergunta, valor);
        return f.ShowDialog(dono) == DialogResult.OK ? f._campo.Text.Trim() : null;
    }
}
