using FotoPrint.Core;

namespace FotoPrint.App;

/// <summary>
/// "Traçar" como no Silhouette Studio (12/12/2026): o contorno de corte segue a forma da figura de um PNG sem fundo,
/// afastado à escolha, com borda branca opcional (adesivo). O contorno sai na tela, na impressão, no PDF e como linha
/// de corte em vetor no SVG do Silhouette (o Studio já recebe pronto, sem traçar). Cálculo em <see cref="TracadoPecas"/>.
/// </summary>
public partial class MainForm
{
    /// <summary>Afastamento padrão ao ligar (como o "offset" comum de adesivo).</summary>
    private const double TracadoPadraoMm = 2;

    /// <summary>Janelinha do traçado (✂ da barra, menu da peça). Muda ao vivo; ao fechar vira um passo do Ctrl+Z.</summary>
    private const string DicaLinhaVermelha =
        "O traçado em vermelho, só na tela, para conferir.\nNão sai na impressão nem no PDF: vai como linha de corte para o Silhouette.\n" +
        "O contorno impresso da peça é outra ferramenta (⌗ Linhas impressas).";

    private const string DicaBranco =
        "Pinta de branco o espaço entre a figura e o traçado, como a borda de um adesivo recortado.\n" +
        "Precisa de distância maior que 0. Para ver e cortar a borda, use a \"Linha em volta da borda\" (impressa).";

    private const string DicaLinhaAdesivo =
        "Linha IMPRESSA em volta da borda branca, para cortar na tesoura (branco no papel branco não aparece).\n" +
        "Também faz o \"Traçar\" do Silhouette Studio pegar a borda inteira: ele ignora o branco e só traçaria a figura.\n" +
        "Cinza escuro funciona no Studio; cor muito clara ele também ignora.";

    /// <summary>Linha impressa da borda branca: chave, espessura e cor (valem para todas as fotos com borda branca).</summary>
    private List<Control> ControlesLinhaAdesivo(int largura, ToolTip dicas, Action<bool>? dialogoAberto = null)
    {
        var chave = new Interruptor { Checked = EstiloCorte.AdesivoLinha, Width = Tema.E(44) };
        var linha = LinhaOpcao("Linha em volta da borda (impressa)", chave, null, dicas, DicaLinhaAdesivo);
        linha.Width = largura;
        linha.Height = Tema.E(40);
        var rotuloEsp = new Label { Text = "Espessura da linha da borda", AutoSize = true, Tag = "secundario", Font = Tema.Fonte(9), Margin = new Padding(0, Tema.E(2), 0, Tema.E(4)) };
        // Como no Canva: deslizador + número.
        var espessura = new DeslizadorComNumero(0.05, 1, 0.05, 2, "mm") { Width = largura, Margin = new Padding(0, 0, 0, Tema.E(6)) };
        espessura.Valor = EstiloCorte.AdesivoMm;
        dicas.SetToolTip(espessura.CampoNumero, "Espessura da linha em volta da borda branca (0,2 mm é o padrão).");
        var rotuloCor = new Label { Text = "Cor da linha da borda", AutoSize = true, Tag = "secundario", Font = Tema.Fonte(9), Margin = new Padding(0, 0, 0, Tema.E(2)) };
        var cores = new EscolhaCor { Cor = EstiloCorte.AdesivoCor, Margin = new Padding(0, 0, 0, Tema.E(4)) };
        void Mudou(bool gravar)
        {
            EstiloCorte.Guardar(_config);
            if (gravar) SalvarConfig();
            _preview.Invalidate();
            PedirMiniaturas();
        }
        void Ativos() => espessura.Enabled = cores.Enabled = rotuloEsp.Enabled = rotuloCor.Enabled = chave.Checked;
        chave.CheckedChanged += (_, _) => { EstiloCorte.AdesivoLinha = chave.Checked; Ativos(); Mudou(true); };
        espessura.Mudou += v => { EstiloCorte.AdesivoMm = v; Mudou(false); };
        espessura.Concluiu += (_, _) => Mudou(true);
        cores.Escolheu += c => { EstiloCorte.AdesivoCor = c; Mudou(true); };
        if (dialogoAberto != null) cores.DialogoAberto += dialogoAberto;
        Ativos();
        return [linha, rotuloEsp, espessura, rotuloCor, cores];
    }

    // ---- Aba Recorte começa com margem de 1,5 cm e espaço de 0,1 cm (pedido de 14/12/2026); ao sair, volta o que era ----
    private (bool Margem, decimal MargemCm, bool Espaco, decimal EspacoCm)? _opcoesAntesDoRecorte;

    private void EntrarNoRecorte()
    {
        if (_opcoesAntesDoRecorte != null) return;
        _opcoesAntesDoRecorte = (_swMargem.Checked, _numMargem.Value, _swEspaco.Checked, _numEspaco.Value);
        _carregando = true;
        try
        {
            _swMargem.Checked = true;
            _numMargem.Value = Math.Clamp(1.6m, _numMargem.Minimum, _numMargem.Maximum);
            _swEspaco.Checked = true;
            _numEspaco.Value = Math.Clamp(0.1m, _numEspaco.Minimum, _numEspaco.Maximum);
        }
        finally { _carregando = false; }
    }

    private void SairDoRecorte()
    {
        if (_opcoesAntesDoRecorte is not { } a) return;
        _opcoesAntesDoRecorte = null;
        _carregando = true;
        try
        {
            _swMargem.Checked = a.Margem;
            _numMargem.Value = a.MargemCm;
            _swEspaco.Checked = a.Espaco;
            _numEspaco.Value = a.EspacoCm;
        }
        finally { _carregando = false; }
    }

    private void MostrarPopupTracado(IReadOnlyList<ItemImagem> fotos, Control? ancora)
    {
        fotos = fotos.Where(f => !f.Vazia).Distinct().ToList();
        if (fotos.Count == 0) return;
        var dicas = new ToolTip();
        var col = new FlowLayoutPanel
        {
            FlowDirection = FlowDirection.TopDown, WrapContents = false, AutoSize = true, AutoSizeMode = AutoSizeMode.GrowAndShrink,
            Padding = new Padding(Tema.E(16), Tema.E(12), Tema.E(16), Tema.E(12)), Tag = "superficie",
        };
        var popup = new ToolStripDropDown { Padding = new Padding(1), Renderer = new RenderizadorMenu(), BackColor = Tema.Atual.Superficie };
        var antes = fotos.Select(f => (f.TracadoMm, f.TracadoBranco, f.ContornoProprio)).ToList();
        var sel = _preview.Selecionadas;
        int largura = Tema.E(330);

        col.Controls.Add(new Label
        {
            Text = "Traçado da figura (Silhouette)", AutoSize = true, Font = Tema.Fonte(11f, FontStyle.Bold), Margin = new Padding(0, 0, 0, Tema.E(2)),
        });
        col.Controls.Add(new Label
        {
            Text = "O corte da máquina acompanha a borda do PNG sem fundo. Não imprime e não mexe no contorno da peça.",
            AutoSize = false, Width = largura, Height = Tema.E(36), Tag = "secundario", Font = Tema.Fonte(9), Margin = new Padding(0, 0, 0, Tema.E(6)),
        });

        bool ligado = fotos.All(f => f.TracadoMm != null);
        var chave = new Interruptor { Checked = ligado, Width = Tema.E(44) };
        var linhaChave = LinhaOpcao(fotos.Count == 1 ? "Traçar a figura" : $"Traçar a figura ({fotos.Count} fotos)", chave, null, dicas,
            "Ligado: o corte da Silhouette segue a figura (a parte transparente do PNG fica de fora).\nDesligado: o corte é o formato da peça.");
        linhaChave.Width = largura;
        linhaChave.Height = Tema.E(42);
        linhaChave.Font = Tema.Fonte(10.5f, FontStyle.Bold);
        col.Controls.Add(linhaChave);

        col.Controls.Add(new Label { Text = "Distância do traçado até a figura", AutoSize = true, Tag = "secundario", Font = Tema.Fonte(9), Margin = new Padding(0, Tema.E(4), 0, Tema.E(4)) });
        var distancia = new DeslizadorComNumero(0, 10, 0.1, 1, "mm") { Width = largura, Margin = new Padding(0, 0, 0, Tema.E(6)) };
        distancia.Valor = fotos[0].TracadoMm ?? TracadoPadraoMm;
        dicas.SetToolTip(distancia.CampoNumero, "Quanto o traçado fica afastado da figura (0 = rente). 2 a 3 mm é o comum em adesivos.");
        col.Controls.Add(distancia);

        var chaveBranco = new Interruptor { Checked = fotos.All(f => f.TracadoBranco), Width = Tema.E(44) };
        var linhaBranco = LinhaOpcao("Borda branca (adesivo)", chaveBranco, null, dicas,
            DicaBranco);
        linhaBranco.Width = largura;
        linhaBranco.Height = Tema.E(40);
        col.Controls.Add(linhaBranco);
        foreach (var c in ControlesLinhaAdesivo(largura, dicas, aberto =>
                 {
                     popup.AutoClose = !aberto;
                     if (_popupFiltro != null) _popupFiltro.Pausado = aberto;
                 }))
            col.Controls.Add(c);

        var chaveLinha = new Interruptor { Checked = Renderizador.MostrarTracadoNaTela, Width = Tema.E(44) };
        var linhaLinha = LinhaOpcao("Linha vermelha na tela", chaveLinha, null, dicas, DicaLinhaVermelha);
        linhaLinha.Width = largura;
        linhaLinha.Height = Tema.E(40);
        col.Controls.Add(linhaLinha);

        var aviso = new Label
        {
            AutoSize = false, Width = largura, Height = Tema.E(36), Tag = "aviso", Font = Tema.Fonte(9), Margin = new Padding(0, Tema.E(6), 0, 0),
            Text = "⚠ Sem fundo transparente: o traçado fica no formato da peça. Use um PNG sem fundo.",
            Visible = false,
        };
        col.Controls.Add(aviso);
        // Ver se as fotos têm transparência (lê o arquivo): fora da tela, para a janelinha abrir na hora.
        Task.Run(() => fotos.Any(TracadoPecas.TemTransparencia)).ContinueWith(t =>
        {
            if (!t.IsFaulted && !t.Result && !col.IsDisposed) col.BeginInvoke(() => aviso.Visible = true);
        });

        void Atualizar()
        {
            distancia.Enabled = chaveBranco.Enabled = chave.Checked;
            _preview.Invalidate();
        }
        chave.CheckedChanged += (_, _) =>
        {
            foreach (var f in fotos) f.TracadoMm = chave.Checked ? distancia.Valor : null;
            Atualizar();
        };
        distancia.Mudou += v =>
        {
            if (!chave.Checked) return;
            foreach (var f in fotos) f.TracadoMm = v;
            _preview.Invalidate();
        };
        chaveBranco.CheckedChanged += (_, _) =>
        {
            foreach (var f in fotos) f.TracadoBranco = chaveBranco.Checked;
            _preview.Invalidate();
        };
        chaveLinha.CheckedChanged += (_, _) =>
        {
            Renderizador.MostrarTracadoNaTela = chaveLinha.Checked;
            _preview.Invalidate();
        };
        distancia.CampoNumero.KeyDown += (_, e) => { if (e.KeyCode is Keys.Enter or Keys.Escape) popup.Close(); };
        Atualizar();

        Tema.Aplicar(col);
        col.BackColor = Tema.Atual.Superficie;
        var host = new ToolStripControlHost(col) { AutoSize = false, Margin = Padding.Empty, Padding = Padding.Empty };
        col.PerformLayout();
        host.Size = col.PreferredSize;
        popup.Items.Add(host);
        popup.Closed += (_, _) => BeginInvoke(() =>
        {
            popup.Dispose();
            dicas.Dispose();
            if (fotos.Select(f => (f.TracadoMm, f.TracadoBranco, f.ContornoProprio)).SequenceEqual(antes)) return;
            Recalcular();
            if (EditandoPagina) _preview.Selecionar(sel);
        });
        FecharMenuAberto();
        if (ancora != null) MostrarPopupProtegido(popup, ancora, new Point(0, ancora.Height + 2));
        else MostrarPopupNoMouse(popup);
    }

    // ---------------- Aba "✂ Recorte" (12/12/2026): tudo do traçado e do Silhouette num lugar só ----------------

    /// <summary>Aba Recorte: igual à de Fotos (mesma folha e tamanhos), com o bloco do traçado em cima.</summary>
    private bool _modoRecorte;
    private FlowLayoutPanel _blocoRecorte = null!;
    private Interruptor? _swTracar, _swTracarBranco, _swTracarLinha;
    private DeslizadorComNumero? _distTracar;
    private Label? _alvoTracar, _avisoTracar;
    private bool _atualizandoRecorte;

    /// <summary>O bloco nasce vazio (com a janela, antes da escala) e é preenchido na primeira vez que a aba abre.</summary>
    private FlowLayoutPanel MontarBlocoRecorte()
    {
        var bloco = Bloco(new Padding(16, 14, 16, 16));
        bloco.Margin = new Padding(0, 0, 0, 10);
        bloco.Visible = false;
        return bloco;
    }

    private void PreencherBlocoRecorte()
    {
        if (_swTracar != null) return;
        var dicas = new ToolTip();
        int largura = Tema.E(316);
        Label Texto(string t, bool forte = false, int alto = 0) => new()
        {
            Text = t, AutoSize = alto == 0, Width = largura, Height = alto == 0 ? 0 : Tema.E(alto), MaximumSize = new Size(largura, 0),
            Font = forte ? Tema.Fonte(11, FontStyle.Bold) : Tema.Fonte(9), Tag = forte ? null : "secundario",
            Margin = new Padding(0, 0, 0, Tema.E(forte ? 2 : 6)),
        };
        TableLayoutPanel Linha(string nome, Interruptor chave, string dica)
        {
            var l = LinhaOpcao(nome, chave, null, dicas, dica);
            l.Width = largura;
            l.Height = Tema.E(40);
            return l;
        }
        _swTracar = new Interruptor { Width = Tema.E(44) };
        _swTracarBranco = new Interruptor { Width = Tema.E(44) };
        _swTracarLinha = new Interruptor { Width = Tema.E(44) };
        _distTracar = new DeslizadorComNumero(0, 10, 0.1, 1, "mm") { Width = largura, Margin = new Padding(0, 0, 0, Tema.E(4)) };
        _distTracar.Valor = TracadoPadraoMm;
        dicas.SetToolTip(_distTracar.CampoNumero, "Quanto o traçado fica afastado da figura (0 = rente). 2 a 3 mm é o comum em adesivos.");
        _alvoTracar = new Label { AutoSize = true, Font = Tema.Fonte(9, FontStyle.Bold), Tag = "ok", Margin = new Padding(0, Tema.E(2), 0, Tema.E(4)) };
        _avisoTracar = new Label
        {
            AutoSize = true, MaximumSize = new Size(largura, 0), Tag = "aviso", Font = Tema.Fonte(9), Visible = false,
            Text = "⚠ Estas fotos não têm fundo transparente: o traçado fica no formato da peça. Use PNG sem fundo.",
            Margin = new Padding(0, Tema.E(4), 0, Tema.E(4)),
        };
        var btnStudio = new Botao { Text = "✂  Exportar para o Silhouette Studio", Estilo = EstiloBotao.Primario, Width = largura, Height = Tema.E(42), Margin = new Padding(0, Tema.E(10), 0, Tema.E(4)) };
        dicas.SetToolTip(btnStudio, "Um PNG por folha, no tamanho exato da folha (300 DPI, sem fundo).\nNo Studio ele entra em X 0 / Y 0 com as fotos no mesmo lugar do FotoPrint.");
        btnStudio.Click += (_, _) => ExportarImagemDialogo(jpeg: false, studio: true);
        var btnDxf = new Botao { Text = "⭳  PNG + linhas de corte prontas (DXF)", Estilo = EstiloBotao.Fantasma, Width = largura, Height = Tema.E(36) };
        dicas.SetToolTip(btnDxf, "O mesmo PNG e um .dxf com o corte feito aqui (sem traçar no Studio).\nNo Studio: abrir DXF \"Como está\" e mesclar o PNG.");
        btnDxf.Click += (_, _) => ExportarImagemDialogo(jpeg: false, dxf: true);
        var btnSvg = new Botao { Text = "⭳  SVG (Silhouette Designer, Inkscape)", Estilo = EstiloBotao.Fantasma, Width = largura, Height = Tema.E(36) };
        dicas.SetToolTip(btnSvg, "Um arquivo só por folha, com as fotos e as linhas de corte. O Silhouette Studio só abre SVG na Designer Edition.");
        btnSvg.Click += (_, _) => ExportarImagemDialogo(jpeg: false, svg: true);

        // Margem da folha: a das marcas do Print & Cut do Studio (padrão) ou a normal (retângulo).
        var segMargem = new Segmentado { Opcoes = ["Marcas do Silhouette", "Normal"], Width = largura, Height = Tema.E(34),
            Selecionado = _config.RecorteMargemNormal ? 1 : 0, Font = Tema.Fonte(9.5f), Margin = new Padding(0, Tema.E(2), 0, Tema.E(6)) };
        dicas.SetToolTip(segMargem, "Marcas do Silhouette: o formato da margem do Print & Cut do Studio (1 cm em volta e os 3 cantos das marcas).\n" +
            "As fotos aproveitam o espaço ao lado das marcas. Normal: a margem de segurança comum, em retângulo.");
        var rotInset = Texto("Distância da borda (\"Inserir\" no Studio)");
        var distInset = new DeslizadorComNumero(0.5, 3, 0.05, 2, "cm") { Width = largura, Margin = new Padding(0, 0, 0, Tema.E(4)), Valor = SilhInsetMm / 10 };
        var rotComp = Texto("Tamanho das marcas (\"Comprimento\" no Studio)");
        var distComp = new DeslizadorComNumero(0.5, 3, 0.05, 2, "cm") { Width = largura, Margin = new Padding(0, 0, 0, Tema.E(8)), Valor = SilhComprimentoMm / 10 };
        dicas.SetToolTip(distInset.CampoNumero, "Use o mesmo valor do Studio (Print & Cut → Inserir). Padrão: 1 cm.");
        dicas.SetToolTip(distComp.CampoNumero, "Use o mesmo valor do Studio (Print & Cut → Comprimento). Padrão: 2 cm.");
        void MostrarMedidasMarcas() { rotInset.Visible = distInset.Visible = rotComp.Visible = distComp.Visible = !_config.RecorteMargemNormal; }
        MostrarMedidasMarcas();
        segMargem.Escolheu += (_, _) =>
        {
            _config.RecorteMargemNormal = segMargem.Selecionado == 1;
            MostrarMedidasMarcas();
            SalvarConfig();
            Recalcular();
        };
        distInset.Mudou += v => { _config.SilhInsetMm = v * 10; Recalcular(); };
        distComp.Mudou += v => { _config.SilhComprimentoMm = v * 10; Recalcular(); };
        distInset.Concluiu += (_, _) => SalvarConfig();
        distComp.Concluiu += (_, _) => SalvarConfig();

        _blocoRecorte.Controls.AddRange([
            Texto("Margem da folha", forte: true),
            segMargem, rotInset, distInset, rotComp, distComp,
            Texto("Corte da Silhouette", forte: true),
            Texto("O corte da máquina, como o \"Traçar\" do Studio: acompanha a borda das figuras de PNG sem fundo. Não sai na impressão."),
            _alvoTracar,
            Linha("Traçar a figura", _swTracar, "Ligado: o corte segue a figura (a parte transparente do PNG fica de fora).\nDesligado: o corte é a peça."),
            Texto("Distância do traçado até a figura"),
            _distTracar,
            Linha("Borda branca (adesivo)", _swTracarBranco, DicaBranco),
            .. ControlesLinhaAdesivo(largura, dicas),
            Linha("Ver o corte na tela (vermelho)", _swTracarLinha, DicaLinhaVermelha),
            _avisoTracar, btnStudio, btnDxf, btnSvg,
        ]);

        _swTracar.CheckedChanged += (_, _) =>
        {
            if (_atualizandoRecorte) return;
            var alvo = AlvoParaMudar();
            foreach (var f in alvo)
            {
                f.TracadoMm = _swTracar.Checked ? _distTracar.Valor : null;
            }
            ConcluirRecorte();
        };
        _distTracar.Mudou += v =>
        {
            if (_atualizandoRecorte || !_swTracar.Checked) return;
            foreach (var f in AlvoParaMudar()) f.TracadoMm = v;
            _preview.Invalidate();
        };
        _distTracar.Concluiu += (_, _) => { if (!_atualizandoRecorte && _swTracar.Checked) ConcluirRecorte(); };
        _swTracarBranco.CheckedChanged += (_, _) =>
        {
            if (_atualizandoRecorte) return;
            foreach (var f in AlvoParaMudar()) f.TracadoBranco = _swTracarBranco.Checked;
            ConcluirRecorte();
        };
        _swTracarLinha.CheckedChanged += (_, _) =>
        {
            if (_atualizandoRecorte) return;
            Renderizador.MostrarTracadoNaTela = _swTracarLinha.Checked;
            _preview.Invalidate();
        };
        Tema.Aplicar(_blocoRecorte);
        AtualizarBlocoRecorte();
    }

    /// <summary>As fotos selecionadas na folha; sem seleção, todas.</summary>
    private List<ItemImagem> AlvoTracado()
    {
        var sel = EditandoPagina ? PecasPorFoto(_preview.Selecionadas).Select(a => a.Item).Where(i => !i.Vazia).Distinct().ToList() : [];
        return sel.Count > 0 ? sel : _itens.Where(i => !i.Vazia).ToList();
    }

    /// <summary>Para MUDAR: com peças selecionadas, só elas (separa das outras cópias da mesma foto, se preciso).</summary>
    private List<ItemImagem> AlvoParaMudar()
    {
        if (!EditandoPagina || _preview.Selecionadas.Count == 0) return AlvoTracado();
        int antes = _itens.Count;
        var sel = FotosSoDasPecas(_preview.Selecionadas.ToList());
        if (_itens.Count != antes) { Recalcular(); SelecionarItensNaFolha(sel); }
        return sel.Where(i => !i.Vazia).ToList();
    }

    /// <summary>Uma mudança da aba Recorte: um passo do Ctrl+Z, a seleção continua.</summary>
    private void ConcluirRecorte()
    {
        var sel = _preview.Selecionadas.ToList();
        Recalcular();
        if (EditandoPagina && sel.Count > 0) _preview.Selecionar(sel);
        AtualizarBlocoRecorte();
    }

    /// <summary>Mostra no bloco como estão as fotos do alvo (seleção ou todas).</summary>
    private void AtualizarBlocoRecorte()
    {
        if (!_modoRecorte || _swTracar == null) return;
        _atualizandoRecorte = true;
        try
        {
            var alvo = AlvoTracado();
            bool selecao = EditandoPagina && _preview.Selecionadas.Count > 0;
            _alvoTracar!.Text = alvo.Count == 0 ? "Adicione fotos (PNG sem fundo) para traçar."
                : selecao ? (_preview.Selecionadas.Count == 1 ? "Vale só para a peça selecionada" : $"Vale só para as {_preview.Selecionadas.Count} peças selecionadas")
                : alvo.Count == 1 ? "Vale para a foto da lista" : $"Vale para todas as {alvo.Count} fotos (selecione para mudar só algumas)";
            bool ligado = alvo.Count > 0 && alvo.All(f => f.TracadoMm != null);
            _swTracar.Checked = ligado;
            if (alvo.FirstOrDefault(f => f.TracadoMm != null)?.TracadoMm is double d) _distTracar!.Valor = d;
            _distTracar!.Enabled = _swTracarBranco!.Enabled = ligado;
            _swTracarBranco.Checked = alvo.Count > 0 && alvo.All(f => f.TracadoBranco);
            _swTracarLinha!.Checked = Renderizador.MostrarTracadoNaTela;
            _swTracar.Enabled = alvo.Count > 0;
        }
        finally { _atualizandoRecorte = false; }
        // Aviso de "sem fundo transparente" (lê os arquivos): fora da tela.
        var fotos = AlvoTracado();
        Task.Run(() => fotos.Count == 0 || fotos.Any(TracadoPecas.TemTransparencia)).ContinueWith(t =>
        {
            if (!t.IsFaulted && _avisoTracar is { IsDisposed: false } aviso)
                aviso.BeginInvoke(() => aviso.Visible = !t.Result);
        });
    }
}
