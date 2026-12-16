using FotoPrint.Core;

namespace FotoPrint.App;

sealed partial class MainForm
{
    // ---------------- Projeto (.fotoprint) e PDF ----------------

    /// <summary>Projeto aberto/salvo (null = trabalho avulso, sem arquivo).</summary>
    private string? _arquivoProjeto;
    /// <summary>Como estava a tela da última vez que o projeto foi salvo/aberto (para saber se mudou).</summary>
    private EstadoTela? _estadoSalvo;
    /// <summary>A tela "zerada" logo depois de abrir o programa (o "Novo" volta para ela).</summary>
    private EstadoTela? _estadoInicial;

    private ContextMenuStrip MontarMenuArquivo()
    {
        var menu = new ContextMenuStrip { ShowImageMargin = false, Font = Tema.Fonte(10) };
        void Item(string texto, string atalho, Action acao)
        {
            var mi = new ToolStripMenuItem(texto) { ShortcutKeyDisplayString = atalho };
            mi.Click += (_, _) => acao();
            menu.Items.Add(mi);
        }
        Item("🏠  Página inicial", null, () => { if (!InicioAberto) AlternarInicio(); });
        Item("🗗  Nova aba (outro trabalho)", "Ctrl+T", () => Janelas.Atual?.NovaAba());
        menu.Items.Add(new ToolStripSeparator());
        Item("🗋  Novo", "Ctrl+N", NovoProjeto);
        Item("📂  Abrir projeto…", "Ctrl+O", AbrirProjetoDialogo);
        menu.Items.Add(new ToolStripSeparator());
        Item("💾  Salvar projeto", "Ctrl+S", () => SalvarProjeto(comoNovo: false));
        Item("💾  Salvar projeto como…", "Ctrl+Shift+S", () => SalvarProjeto(comoNovo: true));
        Item("✦  Salvar como modelo…", null, SalvarComoModelo);
        menu.Items.Add(new ToolStripSeparator());
        Item("📄  Exportar PDF (qualidade máxima)…", "Ctrl+E", ExportarPdfDialogo);
        Item("🖼  Exportar PNG (fundo transparente)…", "Ctrl+Shift+E", () => ExportarImagemDialogo(jpeg: false));
        Item("🖼  Exportar JPEG (alta qualidade)…", "Ctrl+Shift+J", () => ExportarImagemDialogo(jpeg: true));
        Item("✂  Exportar para o Silhouette Studio (PNG na medida)…", null, () => ExportarImagemDialogo(jpeg: false, studio: true));
        Item("✂  Exportar para o Silhouette Studio com linhas de corte (DXF + PNG)…", null, () => ExportarImagemDialogo(jpeg: false, dxf: true));
        Item("✂  Exportar SVG (Silhouette Designer, Inkscape)…", null, () => ExportarImagemDialogo(jpeg: false, svg: true));
        Item("⭳  Baixar só o que está selecionado…", "Ctrl+Alt+E", ExportarSelecaoDialogo);
        menu.Opening += (_, _) =>
        {
            var p = Tema.Atual;
            menu.BackColor = p.Superficie;
            foreach (ToolStripItem i in menu.Items) { i.BackColor = p.Superficie; i.ForeColor = p.Texto; }
        };
        return menu;
    }

    private bool ProjetoAlterado => _arquivoProjeto != null && _estadoSalvo != null && !Iguais(_estadoSalvo, CapturarEstado());

    private void AtualizarTitulo()
    {
        Text = _arquivoProjeto != null
            ? $"{Path.GetFileNameWithoutExtension(_arquivoProjeto)}{(ProjetoAlterado ? " •" : "")} — FotoPrint"
            : _nomeModelo != null ? $"{_nomeModelo} (novo, do modelo) — FotoPrint"
            : Vazia ? "FotoPrint — MC Serviços"
            : "Sem título — FotoPrint";
    }

    /// <summary>Se há um projeto aberto com mudanças, pergunta se salva. False = o usuário cancelou.</summary>
    private bool ConfirmarDescartarProjeto()
    {
        if (!ProjetoAlterado) return true;
        var r = MessageBox.Show(this, $"Salvar as alterações em \"{Path.GetFileName(_arquivoProjeto)}\"?", "FotoPrint",
            MessageBoxButtons.YesNoCancel, MessageBoxIcon.Question);
        if (r == DialogResult.Cancel) return false;
        return r == DialogResult.No || SalvarProjeto(comoNovo: false);
    }

    /// <summary>
    /// Antes de TROCAR o trabalho desta janela por outro (novo, abrir, modelo): projeto salvo com mudanças pergunta se
    /// salva; trabalho que nunca foi salvo (fotos soltas, modelo já mexido) pergunta se quer salvar como projeto.
    /// False = a pessoa cancelou.
    /// </summary>
    private bool ConfirmarDescartarTrabalho()
    {
        if (_arquivoProjeto != null) return ConfirmarDescartarProjeto();
        if (!TrabalhoSemSalvar) return true;
        var r = MessageBox.Show(this, $"Salvar {NomeDoTrabalho} antes de fechar?\n\nSe não salvar, o que está nesta janela se perde.",
            "FotoPrint", MessageBoxButtons.YesNoCancel, MessageBoxIcon.Question);
        if (r == DialogResult.Cancel) return false;
        return r == DialogResult.No || SalvarProjeto(comoNovo: true);
    }

    /// <summary>Tem algo na janela que não está em nenhum arquivo (um modelo aberto e ainda intocado não conta).</summary>
    private bool TrabalhoSemSalvar =>
        _arquivoProjeto == null && (_itens.Count > 0 || _folhasEmBranco.Count > 0)
        && (_estadoDoModelo == null || !Iguais(_estadoDoModelo, CapturarEstado()));

    /// <summary>Como o trabalho aparece nas perguntas: "o projeto X", "o trabalho do modelo X" ou "as fotos desta janela".</summary>
    private string NomeDoTrabalho =>
        _arquivoProjeto != null ? $"o projeto \"{Path.GetFileNameWithoutExtension(_arquivoProjeto)}\""
        : _nomeModelo != null ? $"o trabalho do modelo \"{_nomeModelo}\""
        : "as fotos desta janela";

    /// <summary>Começa do zero (folha inteira, lista vazia) e esquece o projeto aberto.</summary>
    private void NovoProjeto()
    {
        if (!ConfirmarDescartarTrabalho() || _estadoInicial == null) return;
        Restaurar(_estadoInicial with { Itens = [], Fora = null });
        _arquivoProjeto = null;
        _nomeModelo = null;
        _estadoSalvo = null;
        _estadoDoModelo = null;
        ZerarHistorico();
        AtualizarTitulo();
    }

    private void ZerarHistorico()
    {
        _historico.Clear();
        _posHistorico = -1;
        RegistrarEstado();
        AtualizarBarraEdicao();
    }

    /// <returns>True se salvou.</returns>
    private bool SalvarProjeto(bool comoNovo)
    {
        var arquivo = _arquivoProjeto;
        if (arquivo == null || comoNovo)
        {
            using var dlg = new SaveFileDialog
            {
                Title = "Salvar projeto",
                Filter = Projeto.Filtro,
                FileName = arquivo != null ? Path.GetFileName(arquivo) : $"Projeto {DateTime.Now:dd-MM-yyyy HHmm}{Projeto.Extensao}",
                AddExtension = true,
                DefaultExt = Projeto.Extensao,
            };
            if (dlg.ShowDialog(this) != DialogResult.OK) return false;
            arquivo = dlg.FileName;
        }
        Cursor = Cursors.WaitCursor;
        try
        {
            using (var mini = MiniaturaDoTrabalho())
                Projeto.Salvar(arquivo, DadosDoProjeto(), _itens, mini);
            _arquivoProjeto = arquivo;
            _nomeModelo = null;
            AdicionarRecente(arquivo);
            _estadoSalvo = CapturarEstado();
            AtualizarTitulo();
            return true;
        }
        catch (Exception ex)
        {
            MessageBox.Show(this, "Não foi possível salvar o projeto:\n\n" + ex.Message, "FotoPrint", MessageBoxButtons.OK, MessageBoxIcon.Error);
            return false;
        }
        finally { Cursor = Cursors.Default; }
    }

    private ProjetoDados DadosDoProjeto() => new()
    {
        Preset = _presetAtual,
        PresetDeFabrica = _presetAtual.Protegido,
        Cortar = _swCortar.Checked,
        Contorno = _swContorno.Checked,
        Espaco = _swEspaco.Checked,
        EspacoCm = _numEspaco.Value,
        LinhasBorda = _swLinhasBorda.Checked,
        Margem = _swMargem.Checked,
        MargemCm = _numMargem.Value,
        Multiplicador = _multiplicador.Value,
        Ajustes = _ajustes.Select(kv => new AjusteProjeto
        {
            Pagina = kv.Key.Pagina,
            Celula = kv.Key.Celula,
            X = kv.Value.X,
            Y = kv.Value.Y,
            Largura = kv.Value.Largura,
            Altura = kv.Value.Altura,
            Giro = _girosPeca.TryGetValue(kv.Key, out var g) ? g : 0,
        }).ToList(),
        ModoPoster = _modoPoster,
        Colunas = _numColunas.Value,
        Linhas = _numLinhas.Value,
        PorTamanho = _posterPorTamanho,
        LarguraFinal = _numLarguraFinal.Value,
        PosterCortar = _swPosterCortar.Checked,
        Emendas = _swEmendas.Checked,
        LivreModo = _modoTamanho,
        LivreLargura = _medidaL,
        LivreAltura = _medidaA,
        LivreTravada = _medidaTravada,
        LivreJuntar = _swJuntar.Checked,
        FolhasEmBranco = _folhasEmBranco.Count > 0 ? [.. _folhasEmBranco.Order()] : null,
        LivreQuantidade = _numLivreQtd.Value,
        LivreRedondo = _segFormatoLivre.Selecionado == 1,
        FrenteVerso = _frenteVerso,
        MargemCurta = _uniao == UniaoMargem.Curta,
        Verso180 = _verso180Manual,
    };

    private void AbrirProjetoDialogo()
    {
        using var dlg = new OpenFileDialog { Title = "Abrir projeto", Filter = Projeto.Filtro };
        if (dlg.ShowDialog(this) != DialogResult.OK) return;
        AbrirProjetoPerguntando(dlg.FileName);
    }

    /// <summary>Com trabalho nesta aba, pergunta: aba nova (padrão) ou substituir (perguntando se salva).</summary>
    private void AbrirProjetoPerguntando(string arquivo)
    {
        var nome = $"o projeto \"{Path.GetFileNameWithoutExtension(arquivo)}\"";
        switch (PerguntarOnde(nome, Substituir(nome)))
        {
            case Destino.NovaJanela: ComecarEmJanelaNova(j => _ = j.AbrirProjeto(arquivo)); break;
            case Destino.Aqui: EsconderInicio(); _ = AbrirProjeto(arquivo); break;
        }
    }

    /// <summary>Roda na janela (a tela só pode ser mexida por ela), venha de onde vier a chamada.</summary>
    private void NaTela(Action acao)
    {
        if (IsDisposed) return;
        if (InvokeRequired) Invoke(acao); else acao();
    }

    /// <summary>Parte pesada de abrir um projeto (sem mexer na tela): tira as fotos do pacote e carrega cada uma.</summary>
    private static (ProjetoDados Dados, List<FotoNaLista> Itens)
        CarregarProjeto(string arquivo)
    {
        var (dados, pasta) = Projeto.Abrir(arquivo);
        // Cada arquivo do pacote é carregado uma vez; as outras entradas usam a mesma foto.
        var carregadas = new Dictionary<string, ItemImagem>(StringComparer.OrdinalIgnoreCase);
        var itens = new List<FotoNaLista>();
        foreach (var f in dados.Fotos)
        {
            ItemImagem item;
            if (carregadas.TryGetValue(f.Arquivo, out var primeira)) item = primeira.CriarCopia();
            else
            {
                var caminho = Path.Combine(pasta, f.Arquivo.Replace('/', Path.DirectorySeparatorChar));
                if (!File.Exists(caminho)) continue;
                item = ItemImagem.Carregar(caminho);
                carregadas[f.Arquivo] = item;
            }
            item.NomeOriginal = f.NomeOriginal;
            item.Vazia = f.Vazia;
            item.NaMoldura = f.NaMoldura && !f.Vazia;
            if (f.DpiMedida > 0) item.DpiDaMedida = f.DpiMedida;
            item.PaginaPdf = f.PaginaPdf;
            Retangulo? recorte = f.Recorte is [var x, var y, var l, var a] ? new Retangulo(x, y, l, a) : null;
            var moldura = f.Moldura is [var mx, var my, var ml, var ma] ? new Retangulo(mx, my, ml, ma) : default;
            int folha = f.Folha is int n && n >= 0 && f.Moldura != null ? n : -1;
            itens.Add(new FotoNaLista(item, Math.Max(1, f.Copias), f.DeslocX, f.DeslocY, EncaixeImagem.Normalizar(f.Rotacao),
                f.LarguraMm, f.AlturaMm, f.Travada, recorte, folha, moldura, folha >= 0 ? f.Giro : 0, f.EspelharH, f.EspelharV,
                f.ProntaLarguraMm, f.ProntaAlturaMm, f.Encaixe, folha >= 0 ? f.Grupo : 0, Math.Clamp(f.Arredondar, 0, 1), folha >= 0 && f.Bloqueada,
                f.MolduraEstilo is { Vazia: false } mol ? mol : null, f.Contorno,
                f.Tracado is double t ? Math.Clamp(t, 0, 20) : null, f.TracadoBranco, f.NaMoldura && !f.Vazia));
        }
        return (dados, itens);
    }

    /// <param name="modelo">Nome do modelo: abre como trabalho NOVO (sem nome de arquivo; salvar pede um).</param>
    private async Task AbrirProjeto(string arquivo, string? modelo = null)
    {
        if (!ConfirmarDescartarTrabalho()) return;
        Cursor = Cursors.WaitCursor;
        try
        {
            var (dados, itens) = await Task.Run(() => CarregarProjeto(arquivo));
            NaTela(() =>
            {
                AplicarProjeto(arquivo, dados, itens);
                if (modelo != null)
                {
                    _arquivoProjeto = null;
                    _estadoSalvo = null;
                    _nomeModelo = modelo;
                    _estadoDoModelo = CapturarEstado();
                    AtualizarTitulo();
                    Avisar("Modelo aberto. Arraste as fotos da lista (ou do Windows) para dentro das molduras.", ms: 6000);
                }
                else { _estadoDoModelo = null; AdicionarRecente(arquivo); }
            });
        }
        catch (Exception ex)
        {
            Registro.Erro("Abrir projeto", ex);
            NaTela(() => MessageBox.Show(this, "Não foi possível abrir o projeto:\n\n" + ex.Message, "FotoPrint",
                MessageBoxButtons.OK, MessageBoxIcon.Error));
        }
        finally { NaTela(() => Cursor = Cursors.Default); }
    }

    /// <summary>Parte de abrir o projeto que mexe na tela (sempre na janela).</summary>
    private void AplicarProjeto(string arquivo, ProjetoDados dados,
        List<FotoNaLista> itens)
    {
        _foraDasFolhas.Clear();
        {
            // Tamanho: o de fábrica pelo nome; um personalizado igual, se existir aqui; senão o que veio no projeto.
            var salvo = dados.Preset ?? _presetAtual;
            var preset = _presets.FirstOrDefault(p => p.Protegido == dados.PresetDeFabrica && Catalogo.MesmoNome(p.Nome, salvo.Nome)
                             && (p.UsarAreaUtil || (Math.Abs(p.LarguraMm - salvo.LarguraMm) < 0.01 && Math.Abs(p.AlturaMm - salvo.AlturaMm) < 0.01)))
                         ?? salvo;

            var ajustes = dados.Ajustes.ToDictionary(a => (a.Pagina, a.Celula), a => new Retangulo(a.X, a.Y, a.Largura, a.Altura));
            var giros = dados.Ajustes.Where(a => a.Giro != 0).ToDictionary(a => (a.Pagina, a.Celula), a => a.Giro);
            var estado = new EstadoTela(itens, preset,
                dados.Cortar, dados.Contorno, dados.Espaco, Limitar(_numEspaco, dados.EspacoCm), dados.LinhasBorda,
                dados.Margem, Limitar(_numMargem, dados.MargemCm), Limitar(_multiplicador, dados.Multiplicador),
                ajustes, giros, "",
                dados.ModoPoster, Limitar(_numColunas, dados.Colunas), Limitar(_numLinhas, dados.Linhas), dados.PorTamanho,
                Limitar(_numLarguraFinal, dados.LarguraFinal), dados.PosterCortar, dados.Emendas,
                new ConfigLivre(Math.Clamp(dados.LivreModo, 0, 3), dados.LivreLargura, dados.LivreAltura, dados.LivreQuantidade, dados.LivreRedondo, dados.LivreTravada, dados.LivreJuntar),
                dados.FrenteVerso, dados.MargemCurta, dados.Verso180, dados.FolhasEmBranco);
            Restaurar(estado);
            // O Restaurar recalcula a grade (pode ter apagado os ajustes): devolve as peças para onde estavam.
            foreach (var (chave, r) in ajustes) _ajustes[chave] = r;
            foreach (var (chave, g) in giros) _girosPeca[chave] = g;
            AtualizarCelulasPreview();
            _preview.Invalidate();

            _arquivoProjeto = arquivo;
            ZerarHistorico();
            _estadoSalvo = CapturarEstado();
            AtualizarTitulo();
        }
    }

    private static decimal Limitar(NumericUpDown n, decimal v) => Math.Clamp(v, n.Minimum, n.Maximum);

    private void ExportarPdfDialogo()
    {
        if (_itens.Count == 0)
        {
            MessageBox.Show(this, "Adicione imagens antes de exportar.", "FotoPrint", MessageBoxButtons.OK, MessageBoxIcon.Information);
            return;
        }
        if (_modoPoster ? _folhasPoster.Count == 0 : _layout.PorFolha == 0) return;
        if (!EscolherFolhas("Exportar PDF", out var escolhidas)) return;
        var nomeBase = _arquivoProjeto != null ? Path.GetFileNameWithoutExtension(_arquivoProjeto) : $"FotoPrint {DateTime.Now:dd-MM-yyyy HHmm}";
        using var dlg = new SaveFileDialog
        {
            Title = "Exportar PDF",
            Filter = "PDF (*.pdf)|*.pdf",
            FileName = nomeBase + ".pdf",
            AddExtension = true,
            DefaultExt = ".pdf",
        };
        if (dlg.ShowDialog(this) != DialogResult.OK) return;

        Cursor = Cursors.WaitCursor;
        int paginas;
        try
        {
            if (_modoPoster)
            {
                var folhas = _folhasPoster.Where((_, i) => escolhidas == null || escolhidas.Contains(i)).ToList();
                ExportarPdf.Poster(dlg.FileName, folhas, _swEmendas.Checked);
                paginas = folhas.Count;
            }
            else
            {
                var idx = PaginasDasFolhas(escolhidas);
                ExportarPdf.Fotos(dlg.FileName, _layout.Papel, _presetEfetivo, idx.Select(i => _paginas[i]).ToList(),
                    j => CelulasDaPagina(idx[j]), j => GiroDasPecas(idx[j]), _swLinhasBorda.Checked);
                paginas = idx.Count;
            }
        }
        catch (Exception ex)
        {
            MessageBox.Show(this, "Não foi possível criar o PDF:\n\n" + ex.Message, "FotoPrint", MessageBoxButtons.OK, MessageBoxIcon.Error);
            return;
        }
        finally { Cursor = Cursors.Default; }

        if (MessageBox.Show(this, $"PDF salvo com {paginas} página(s), em qualidade máxima:\n{dlg.FileName}\n\nAbrir agora?",
                "FotoPrint", MessageBoxButtons.YesNo, MessageBoxIcon.Information) == DialogResult.Yes)
        {
            try { System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo(dlg.FileName) { UseShellExecute = true }); }
            catch { /* sem leitor de PDF instalado */ }
        }
    }

    /// <summary>
    /// Pergunta quais folhas (como no Canva: todas, ou "1-3, 5"). Com uma folha só, nem pergunta.
    /// False = cancelou. <paramref name="folhas"/> null = todas (números da tela, a partir de 0).
    /// </summary>
    private bool EscolherFolhas(string titulo, out List<int>? folhas)
    {
        folhas = null;
        int total = TotalFolhasParaEscolher;
        if (total <= 1) return true;
        using var f = new Form
        {
            Text = titulo + " — FotoPrint",
            Font = Tema.Fonte(10),
            FormBorderStyle = FormBorderStyle.FixedDialog,
            StartPosition = FormStartPosition.CenterParent,
            ShowInTaskbar = false,
            MinimizeBox = false,
            MaximizeBox = false,
            AutoSize = true,
            AutoSizeMode = AutoSizeMode.GrowAndShrink,
        };
        var raiz = new FlowLayoutPanel { AutoSize = true, FlowDirection = FlowDirection.TopDown, WrapContents = false, Padding = new Padding(22, 18, 22, 16) };
        raiz.Controls.Add(new Label { Text = titulo, AutoSize = true, Font = Tema.Fonte(14, FontStyle.Bold), Margin = new Padding(0, 0, 0, 10) });
        raiz.Controls.Add(new Label { Text = "Quais folhas? Deixe vazio para todas, ou digite, por exemplo, 1-3, 5, 8.", AutoSize = true, Tag = "secundario", Margin = new Padding(0, 0, 0, 4) });
        var seletor = new SeletorFolhas(300) { Total = total };
        raiz.Controls.Add(seletor);
        var botoes = new FlowLayoutPanel { AutoSize = true, FlowDirection = FlowDirection.RightToLeft, WrapContents = false, Width = 420, Margin = new Padding(0, 10, 0, 0) };
        var ok = new Botao { Text = "Continuar", Width = 150, Height = 44, Estilo = EstiloBotao.Primario, DialogResult = DialogResult.OK };
        var cancelar = new Botao { Text = "Cancelar", Width = 116, Height = 44, DialogResult = DialogResult.Cancel, Margin = new Padding(0, 0, 8, 0) };
        botoes.Controls.AddRange([ok, cancelar]);
        raiz.Controls.Add(botoes);
        f.Controls.Add(raiz);
        f.AcceptButton = ok;
        f.CancelButton = cancelar;
        seletor.Mudou += (_, _) => ok.Enabled = seletor.Valido;
        f.Shown += (_, _) => seletor.Focar();
        Tema.Escalar(f);
        Tema.Aplicar(f);
        if (f.ShowDialog(this) != DialogResult.OK || !seletor.Valido) return false;
        folhas = seletor.Todas ? null : seletor.Folhas;
        return true;
    }

    /// <summary>
    /// Cada folha vira uma imagem a 600 DPI no tamanho exato do papel: PNG com fundo transparente, ou JPEG em alta
    /// qualidade (qualidade 100, papel branco).
    /// </summary>
    private async void ExportarImagemDialogo(bool jpeg, bool svg = false, bool dxf = false, bool studio = false)
    {
        if (_itens.Count == 0)
        {
            MessageBox.Show(this, "Adicione imagens antes de exportar.", "FotoPrint", MessageBoxButtons.OK, MessageBoxIcon.Information);
            return;
        }
        if (_modoPoster ? _folhasPoster.Count == 0 : _layout.PorFolha == 0) return;
        if ((svg || dxf || studio) && _modoPoster)
        {
            Avisar("A exportação para o Silhouette é só para as folhas de fotos (não para o pôster).");
            return;
        }
        string formato = studio ? "PNG para o Silhouette Studio" : dxf ? "DXF" : svg ? "SVG" : jpeg ? "JPEG" : "PNG", ext = studio ? ".png" : dxf ? ".dxf" : svg ? ".svg" : jpeg ? ".jpg" : ".png";
        if (!EscolherFolhas("Exportar " + formato, out var escolhidas)) return;
        // Números das folhas (a partir de 0) como aparecem na tela: o arquivo leva o número dela ("folha 03").
        var numeros = escolhidas ?? Enumerable.Range(0, TotalFolhasParaEscolher).ToList();
        int folhas = _modoPoster ? numeros.Count : PaginasDasFolhas(escolhidas).Count;
        var nomeBase = _arquivoProjeto != null ? Path.GetFileNameWithoutExtension(_arquivoProjeto) : $"FotoPrint {DateTime.Now:dd-MM-yyyy HHmm}";
        using var dlg = new SaveFileDialog
        {
            Title = folhas > 1 ? $"Exportar {formato} ({folhas} folhas: um arquivo por folha)" : "Exportar " + formato,
            Filter = studio ? "Silhouette Studio: folha em PNG na medida (*.png)|*.png" : dxf ? "Silhouette Studio: linhas de corte (*.dxf) + folha (*.png)|*.dxf" : svg ? "SVG para o Silhouette Studio (*.svg)|*.svg" : jpeg ? "Imagem JPEG (*.jpg)|*.jpg;*.jpeg" : "Imagem PNG (*.png)|*.png",
            FileName = nomeBase + ext,
            AddExtension = true,
            DefaultExt = ext,
        };
        if (dlg.ShowDialog(this) != DialogResult.OK) return;

        // Tudo que a exportação precisa é copiado aqui; o desenho roda fora da tela (folhas grandes demoram).
        var arquivo = dlg.FileName;
        bool emendas = _swEmendas.Checked, linhasBorda = _swLinhasBorda.Checked;
        var folhasPoster = _folhasPoster.Where((_, i) => numeros.Contains(i)).ToList();
        var papel = _layout.Papel;
        var preset = _presetEfetivo;
        var idx = _modoPoster ? [] : PaginasDasFolhas(escolhidas);
        var paginas = idx.Select(i => _paginas[i].ToList()).ToList();
        var celulas = idx.Select(CelulasDaPagina).ToList();
        var giros = idx.Select(GiroDasPecas).ToList();
        bool poster = _modoPoster;
        // Nome de cada arquivo com o número da folha na tela (no frente e verso, a página: frente 1 = 1, verso 1 = 2...).
        var numerosArquivo = poster ? numeros : idx;
        int totalNumeros = poster ? _folhasPoster.Count : _paginas.Count;

        Cursor = Cursors.WaitCursor;
        _resumoLista.Text = $"Exportando {folhas} folha(s) em {formato}...";
        List<string> criados;
        try
        {
            criados = await Task.Run(() => studio || dxf
                ? ExportarPng.Silhouette(arquivo, papel, preset, paginas, celulas, giros, numerosArquivo, totalNumeros, comDxf: dxf)
                : svg
                ? ExportarPng.Svg(arquivo, papel, preset, paginas, celulas, giros, numerosArquivo, totalNumeros)
                : poster
                ? ExportarPng.Poster(arquivo, folhasPoster, emendas, jpeg, numerosArquivo, totalNumeros)
                : ExportarPng.Fotos(arquivo, papel, preset, paginas, celulas, giros, linhasBorda, jpeg, numerosArquivo, totalNumeros));
        }
        catch (Exception ex)
        {
            Registro.Erro("Exportar " + formato, ex);
            MessageBox.Show(this, $"Não foi possível criar o {formato}:\n\n" + ex.Message, "FotoPrint", MessageBoxButtons.OK, MessageBoxIcon.Error);
            return;
        }
        finally
        {
            Cursor = Cursors.Default;
            AtualizarResumo();
        }

        string onde = criados.Count == 1 ? criados[0] : $"{criados.Count} arquivos em {Path.GetDirectoryName(arquivo)}\n({Path.GetFileName(criados[0])}, ...)";
        if (studio)
        {
            if (MessageBox.Show(this,
                    $"{criados.Count} folha(s) em PNG para o Silhouette Studio:\n{onde}\n\n" +
                    $"Cada PNG tem o tamanho exato da folha ({papel.LarguraMm / 10:0.#} × {papel.AlturaMm / 10:0.#} cm, 300 DPI, fundo transparente).\n\n" +
                    "No Silhouette Studio:\n1. Arquivo → Abrir (ou Mesclar) o .png.\n" +
                    $"2. Ele entra com {papel.LarguraMm / 10:0.#} × {papel.AlturaMm / 10:0.#} cm em X 0 / Y 0, com as fotos no mesmo lugar do FotoPrint.\n" +
                    "3. Trace (Traçar → borda externa) e envie.\n\nAbrir a pasta?",
                    "FotoPrint", MessageBoxButtons.YesNo, MessageBoxIcon.Information) == DialogResult.Yes)
            {
                try { System.Diagnostics.Process.Start("explorer.exe", $"/select,\"{criados[0]}\""); }
                catch { /* sem Explorer: ignora */ }
            }
            return;
        }
        if (dxf)
        {
            int n = criados.Count / 2;
            string pasta = Path.GetDirectoryName(arquivo) ?? "";
            if (MessageBox.Show(this,
                    $"{n} folha(s) para o Silhouette Studio salvas em:\n{pasta}\n\n" +
                    "Cada folha tem 2 arquivos com o mesmo nome:\n• .dxf = as linhas de corte (e o contorno da folha)\n• .png = as fotos, sem fundo\n\n" +
                    "No Silhouette Studio:\n" +
                    "0. Só na 1ª vez: Preferências → Importar → abrir DXF \"Como está\" (e não \"Ajustar à página\", que encolhe tudo).\n" +
                    "1. Arquivo → Abrir: o .dxf (as linhas na medida, no lugar certo da folha).\n" +
                    "2. Arquivo → Mesclar: o .png da mesma folha. Ele entra com 21 × 29,7 cm em X 0 / Y 0, já em cima das linhas.\n" +
                    "3. Apague o retângulo da folha (ou deixe-o sem corte) e envie.\n\n" +
                    "Se as linhas vierem menores: selecione tudo do .dxf, agrupe, trave a proporção e ponha L = 21 cm, X = 0 e Y = 0.\n\nAbrir a pasta?",
                    "FotoPrint", MessageBoxButtons.YesNo, MessageBoxIcon.Information) == DialogResult.Yes)
            {
                try { System.Diagnostics.Process.Start("explorer.exe", $"/select,\"{criados[0]}\""); }
                catch { /* sem Explorer: ignora */ }
            }
            return;
        }
        string descricao = svg ? $"SVG para o Silhouette ({papel.LarguraMm / 10:0.#} × {papel.AlturaMm / 10:0.#} cm, linhas de corte em vetor)"
            : jpeg ? $"JPEG em alta qualidade ({ExportarPng.Dpi} DPI)" : $"PNG com fundo transparente ({ExportarPng.Dpi} DPI)";
        if (MessageBox.Show(this, $"{descricao} salvo:\n{onde}\n\nAbrir a pasta?",
                "FotoPrint", MessageBoxButtons.YesNo, MessageBoxIcon.Information) == DialogResult.Yes)
        {
            try { System.Diagnostics.Process.Start("explorer.exe", $"/select,\"{criados[0]}\""); }
            catch { /* sem Explorer: ignora */ }
        }
    }

    /// <summary>
    /// "Baixar seleção" do Canva: só as peças selecionadas, numa imagem/página do tamanho delas (o espaço que elas
    /// ocupam, já giradas). PNG (fundo transparente), JPEG (fundo branco) ou PDF, na mesma qualidade das folhas.
    /// </summary>
    private async void ExportarSelecaoDialogo()
    {
        var sel = _preview.Selecionadas.Where(i => i < _preview.Pecas.Count).Order().ToList();
        if (_modoPoster || !EditandoPagina || sel.Count == 0 || _presetEfetivo == null)
        {
            Avisar("Selecione uma ou mais fotos na folha para baixar só elas.");
            return;
        }
        var celulasFolha = CelulasDaPagina(_paginaAtual);
        var girosFolha = GiroDasPecas(_paginaAtual);
        sel = sel.Where(i => i < celulasFolha.Count).ToList();
        if (sel.Count == 0) return;
        double Giro(int i) => girosFolha != null && i < girosFolha.Count ? girosFolha[i] : 0;
        var env = EdicaoPagina.Envolvente(sel.Select(i => EdicaoPagina.EnvolventeGirado(celulasFolha[i], Giro(i))).ToList());
        var papel = new Papel("Seleção", env.Largura, env.Altura);
        var pecas = sel.Select(i => _preview.Pecas[i]).ToList();
        var celulas = sel.Select(i => celulasFolha[i] with { X = celulasFolha[i].X - env.X, Y = celulasFolha[i].Y - env.Y }).ToList();
        var giros = sel.Select(Giro).ToList();
        var preset = _presetEfetivo;

        var nomeBase = (_arquivoProjeto != null ? Path.GetFileNameWithoutExtension(_arquivoProjeto) : "FotoPrint")
            + (sel.Count == 1 ? " - " + Path.GetFileNameWithoutExtension(pecas[0].Nome) : " - seleção");
        using var dlg = new SaveFileDialog
        {
            Title = sel.Count == 1 ? "Baixar a foto selecionada" : $"Baixar as {sel.Count} peças selecionadas",
            Filter = "PNG com fundo transparente (*.png)|*.png|JPEG em alta qualidade (*.jpg)|*.jpg|PDF (*.pdf)|*.pdf",
            FileName = nomeBase,
            AddExtension = true,
        };
        if (dlg.ShowDialog(this) != DialogResult.OK) return;
        string arquivo = dlg.FileName;
        int tipo = dlg.FilterIndex; // 1 PNG, 2 JPEG, 3 PDF
        Cursor = Cursors.WaitCursor;
        try
        {
            await Task.Run(() =>
            {
                if (tipo == 3) ExportarPdf.Fotos(arquivo, papel, preset, [pecas], _ => celulas, _ => giros, false);
                else ExportarPng.Fotos(arquivo, papel, preset, [pecas], [celulas], [giros], false, jpeg: tipo == 2);
            });
        }
        catch (Exception ex)
        {
            Registro.Erro("Baixar seleção", ex);
            MessageBox.Show(this, "Não foi possível salvar:\n\n" + ex.Message, "FotoPrint", MessageBoxButtons.OK, MessageBoxIcon.Error);
            return;
        }
        finally { Cursor = Cursors.Default; }
        Avisar($"Salvo ({Medidas.FormatarCm(env.Largura)} × {Medidas.FormatarCm(env.Altura)} cm): {Path.GetFileName(arquivo)}");
    }

    private bool _fecharSemPerguntar;

    internal bool PodeFecharParaAtualizar()
    {
        if (TemTrabalho) TrazerParaFrente();
        return ConfirmarDescartarTrabalho();
    }

    internal void FecharSemPerguntar()
    {
        _fecharSemPerguntar = true;
        Close();
    }

    protected override void OnFormClosing(FormClosingEventArgs e)
    {
        // X da janela (ou Alt+F4) com várias abas: fecha todas (confirma uma vez), como no navegador.
        if (!_fecharSemPerguntar && e.CloseReason == CloseReason.UserClosing && Janelas.Atual is { } janelas && janelas.Todas.Count > 1)
        {
            e.Cancel = true;
            BeginInvoke(() => janelas.FecharTodas(this));
            return;
        }
        if (!_fecharSemPerguntar && !ConfirmarDescartarProjeto()) e.Cancel = true;
        base.OnFormClosing(e);
    }

    protected override void OnFormClosed(FormClosedEventArgs e)
    {
        foreach (var item in _todasAsFotos) item.Dispose();
        foreach (var copia in _versosGirados.Values) copia.Dispose();
        base.OnFormClosed(e);
    }
}
