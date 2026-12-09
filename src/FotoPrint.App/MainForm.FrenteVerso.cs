using FotoPrint.Core;

namespace FotoPrint.App;

sealed partial class MainForm
{
    // ---------------- Frente e verso ----------------

    private bool _frenteVerso;
    private UniaoMargem _uniao = UniaoMargem.Longa;
    /// <summary>Inverte a regra automática do verso (para cartões que viram "como calendário").</summary>
    private bool _verso180Manual;
    /// <summary>Versos girados 180° (cópias da foto, uma por verso), reaproveitadas a cada recálculo.</summary>
    private readonly Dictionary<ItemImagem, ItemImagem> _versosGirados = [];
    private FlowLayoutPanel _blocoFrenteVerso = null!;
    private Segmentado _segUniao = null!;
    private Interruptor _swVerso180 = null!;
    private Label _infoCalibracao = null!, _dicaDriverFV = null!;

    private AjusteVerso? AjusteVersoAtual =>
        ImpressoraSelecionada is string imp && _config.AjustesVerso.TryGetValue(ConfigApp.ChaveVerso(imp, _uniao), out var a) ? a : null;

    private FlowLayoutPanel MontarBlocoFrenteVerso()
    {
        var bloco = Bloco(new Padding(16, 14, 16, 16));
        bloco.Margin = new Padding(0, 0, 0, 10);
        bloco.Visible = false;
        var dicas = new ToolTip();
        var explica = DicaBloco();
        explica.Text = "Na lista: 1ª foto = FRENTE, 2ª = VERSO (3ª = frente de outro cartão, e assim por diante). " +
                       "A quantidade é a das cópias da frente. Arraste para trocar a ordem.";
        _segUniao = new Segmentado { Opcoes = ["Margem longa", "Margem curta"], Width = 316, Margin = new Padding(0, 6, 0, 2) };
        dicas.SetToolTip(_segUniao, "A mesma opção escolhida no driver: Impressão frente e verso → Manual (União de margem longa/curta).");
        _dicaDriverFV = DicaBloco();
        _swVerso180 = new Interruptor { Text = "Girar o verso 180°", Margin = new Padding(0, 4, 0, 0) };
        dicas.SetToolTip(_swVerso180, "O verso já sai na posição certa para virar o cartão de lado.\nLigue se o verso deste cartão tiver que ficar de cabeça para baixo.");
        _infoCalibracao = new Label { AutoSize = true, MaximumSize = new Size(330, 0), Font = Tema.Fonte(9.5f, FontStyle.Bold), Margin = new Padding(0, 8, 0, 4) };
        var btnCalibrar = new Botao { Text = "🎯  Calibrar esta impressora…", Width = 316, Height = 42 };
        dicas.SetToolTip(btnCalibrar, "Imprime uma folha de teste e guarda o deslocamento do verso desta impressora.");
        bloco.Controls.AddRange([
            new Label { Text = "Frente e verso", AutoSize = true, Font = Tema.Fonte(11, FontStyle.Bold), Margin = new Padding(0, 0, 0, 2) },
            explica, _segUniao, _dicaDriverFV, _swVerso180, _infoCalibracao, btnCalibrar,
        ]);
        _segUniao.Escolheu += (_, _) => { _uniao = _segUniao.Selecionado == 1 ? UniaoMargem.Curta : UniaoMargem.Longa; Recalcular(); };
        _swVerso180.CheckedChanged += (_, _) => { _verso180Manual = _swVerso180.Checked; if (!_carregando) Recalcular(); };
        btnCalibrar.Click += (_, _) => AbrirCalibracao();
        return bloco;
    }

    private void AtualizarInfoFrenteVerso()
    {
        string uniao = _uniao == UniaoMargem.Longa ? "margem longa" : "margem curta";
        _dicaDriverFV.Text = $"No driver: Impressão frente e verso → Manual (União de {uniao}).";
        if (AjusteVersoAtual is AjusteVerso a)
        {
            _infoCalibracao.ForeColor = Tema.Atual.TextoDestaque;
            _infoCalibracao.Text = $"✔ Verso corrigido nesta impressora ({uniao}): X {a.XMm:+0.##;−0.##;0} mm · Y {a.YMm:+0.##;−0.##;0} mm";
        }
        else
        {
            _infoCalibracao.ForeColor = Tema.Atual.AvisoTexto;
            _infoCalibracao.Text = $"⚠ Esta impressora ainda não foi calibrada para {uniao}: o verso sai sem correção.";
        }
    }

    private void AbrirCalibracao()
    {
        var impressora = ImpressoraSelecionada;
        if (impressora == null) return;
        using var f = new CalibracaoForm(impressora, _uniao, _config, SalvarConfig, dono => AbrirPreferenciasDriver(dono), DevmodeAtual);
        f.ShowDialog(this);
        AtualizarInfoFrenteVerso();
    }

    /// <summary>Pares (frente, verso) da lista: 1ª+2ª, 3ª+4ª... A quantidade é a das cópias da frente.</summary>
    private List<(ItemImagem Frente, ItemImagem Verso, int Copias)> ParesFrenteVerso()
    {
        var pares = new List<(ItemImagem, ItemImagem, int)>();
        if (_layout == null || _layout.PorFolha == 0) return pares;
        for (int i = 0; i + 1 < _itens.Count; i += 2)
            pares.Add((_itens[i], VersoEfetivo(_itens[i], _itens[i + 1]), _itens[i].Copias));
        return pares;
    }

    /// <summary>O verso como vai para a folha: girado 180° quando a folha vira "por cima" do cartão (ou se pedido).</summary>
    private ItemImagem VersoEfetivo(ItemImagem frente, ItemImagem verso)
    {
        var (_, rotFrente) = EncaixeImagem.CalcularComRotacao(frente.LarguraPx, frente.AlturaPx, _layout.Celulas[0],
            frente.EncaixeCom(_presetEfetivo.Encaixe), _presetEfetivo.GirarImagemAuto, frente.Rotacao);
        bool girar = FrenteVerso.VersoPrecisaGirar180(rotFrente, _uniao) ^ _verso180Manual;
        if (!girar) return verso;
        if (!_versosGirados.TryGetValue(verso, out var copia))
            _versosGirados[verso] = copia = verso.CriarCopia();
        copia.Rotacao = (verso.Rotacao + 180) % 360;
        copia.DeslocX = -verso.DeslocX;
        copia.DeslocY = -verso.DeslocY;
        return copia;
    }

    /// <summary>Modo livre: "preset" só com as opções da tela (cortar, contorno, margem); a medida é de cada foto.</summary>
    private Preset PresetDosElementos() => new()
    {
        Nome = "Livre",
        Categoria = "Livre",
        Papel = _presetPronto.Papel,
        Formato = Formato.Retangulo,
        Encaixe = _swCortar.Checked ? Encaixe.Preencher : Encaixe.Ajustar,
        LinhaCorte = _swContorno.Checked,
        MargemSegurancaMm = Medidas.CmParaMm((double)_numMargem.Value),
        Orientacao = Orientacao.Automatica,
        // A moldura já tem a proporção da foto: não gira a foto sozinha (gira com o ⟳, como no Canva).
        GirarImagemAuto = false,
    };

    /// <summary>
    /// Modo livre: cada foto (× cópias × multiplicador) vira uma peça na SUA medida; o <see cref="MotorLivre"/>
    /// arruma em linhas e abre folhas novas quando precisa.
    /// Tamanho pronto "solto" (<paramref name="grade"/> não nulo): o mesmo motor, com cada peça no tamanho escolhido
    /// ou na medida própria da foto; peças iguais saem na mesma grade do tamanho pronto.
    /// </summary>
    private void MontarFolhasLivres(Papel papel, Margens fisicas, bool margem, LayoutPagina? grade = null)
    {
        var area = grade?.AreaUtil ?? MotorLayout.CalcularAreaUtil(papel, fisicas, margem, _presetEfetivo.MargemSegurancaEfetivaMm);
        // Foto nova ganha a medida natural (300 DPI, sem passar da folha) e passa a ter medida própria.
        if (grade == null)
            foreach (var item in _itens)
                if (item.LarguraMm <= 0 || item.AlturaMm <= 0)
                    (item.LarguraMm, item.AlturaMm) = item.MedidaNatural(area);
        (double, double) Tamanho(ItemImagem i) => grade != null ? TamanhoPronto(i, grade) : i.Medida(area);
        int mult = (int)_multiplicador.Value;
        // Peças fixas (folhas manuais) vêm primeiro, na ordem das folhas; o resto o motor arruma em folhas novas depois delas.
        // Uma foto fixa com mais cópias: a 1ª fica fixa e as outras são arrumadas sozinhas.
        var fila = Fila.Montar(_itens.Select(i => (i, i.Fixa ? i.Copias - 1 : i.Copias)), mult);
        bool juntar = _swJuntar.Checked || grade != null;
        var folhas = MotorLivre.Empacotar(fila.Select(Tamanho).ToList(), area, _presetEfetivo.EspacamentoMm,
            juntar ? null : fila.Select(i => i.PaginaPdf).ToList());
        _paginas = [];
        _moldurasLivres = [];
        _paginaManual = [];
        int novaFolha = 0;
        // Folhas manuais: as que têm peças fixas e as em branco ("Nova folha"), na ordem do número.
        var fixas = _itens.Where(i => i.Fixa && i.Copias > 0).ToList();
        var grupos = fixas.Select(i => i.FolhaFixa).Concat(_folhasEmBranco).Distinct().Order()
            .Select(k => fixas.Where(i => i.FolhaFixa == k).ToList()).ToList();
        var brancas = new HashSet<int>();
        foreach (var grupo in grupos)
        {
            // Numera as folhas manuais sem buracos (uma que ficou vazia some, menos as em branco de propósito).
            foreach (var item in grupo) item.FolhaFixa = novaFolha;
            if (grupo.Count == 0) brancas.Add(novaFolha);
            novaFolha++;
            _paginas.Add(grupo);
            // Pronto: a peça fixa segue o tamanho (o escolhido ou o próprio da foto), com o centro no mesmo lugar.
            // Nunca empurra para dentro da área útil: a peça fica onde a pessoa pôs (a margem da impressora pode mudar
            // depois, ao abrir a impressão ou as preferências do driver, e isso não pode mexer no que foi arrumado).
            _moldurasLivres.Add(grupo.Select(i => grade == null ? i.MolduraFixa : NoTamanho(i.MolduraFixa, Tamanho(i))).ToList());
            _paginaManual.Add(true);
        }
        _folhasEmBranco = brancas;
        foreach (var f in folhas)
        {
            _paginas.Add(f.Indices.Select(k => fila[k]).ToList());
            _moldurasLivres.Add(f.Molduras);
            _paginaManual.Add(false);
        }
        if (grade != null) return; // pronto: a grade continua sendo o layout (papel, área, tamanho da peça)
        _layout = new LayoutPagina
        {
            Papel = papel,
            AreaUtil = area,
            Colunas = 0,
            Linhas = 0,
            LarguraPecaMm = 0,
            AlturaPecaMm = 0,
            PecaGirada = false,
            Celulas = _moldurasLivres.FirstOrDefault() ?? [],
        };
    }

    private void AtualizarBotoesVisao()
    {
        _segVisao.Visible = _modoPoster;
        _segVisao.Selecionado = _visaoGeral ? 0 : 1;
    }
}
