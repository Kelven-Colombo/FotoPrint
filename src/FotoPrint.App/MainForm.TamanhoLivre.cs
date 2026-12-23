using FotoPrint.Core;

namespace FotoPrint.App;

sealed partial class MainForm
{
    // ---------------- Tamanho livre (aba Fotos) ----------------

    /// <summary>0 = Prontos (cards), 1 = Medida em cm, 2 = Quantidade por folha, 3 = Livre (cada foto com a sua medida).</summary>
    private int _modoTamanho;
    /// <summary>Modo livre (padrão ao abrir): cada foto é um elemento com a sua medida, como no Canva.</summary>
    private const int ModoElementos = 3;
    /// <summary>Modos do Layout da folha: Livre | Por medida | Por Quantidade. Num tamanho pronto (cartão), nenhum aceso (-1).</summary>
    private static int SegDoModo(int modo) => modo switch { ModoElementos => 0, 0 => -1, _ => modo };
    private static int ModoDoSeg(int seg) => seg == 0 ? ModoElementos : seg;
    private bool ModoLivreElementos => _montandoPoster || (_modoTamanho == ModoElementos || (_modoTamanho == 1 && !MedidaDefinida)) && !_frenteVerso && !_modoPoster;
    /// <summary>Modo livre: molduras de cada folha (vindas do <see cref="MotorLivre"/>, ou das peças fixas nas folhas manuais).</summary>
    private List<IReadOnlyList<Retangulo>> _moldurasLivres = [];
    /// <summary>Modo livre: folha manual (peças fixas, como no Canva) ou arrumada pelo motor.</summary>
    private List<bool> _paginaManual = [];
    /// <summary>Modo livre: folhas manuais em branco (pelo número da folha), criadas com "Nova folha em branco".</summary>
    private HashSet<int> _folhasEmBranco = [];

    private bool PaginaManual(int pagina) => _soltas && pagina >= 0 && pagina < _paginaManual.Count && _paginaManual[pagina];

    /// <summary>Tamanho pronto (grade, Medida ou Quantidade), fora do frente e verso e do pôster.</summary>
    private bool ProntoSimples => !ModoLivreElementos && !_frenteVerso && !_modoPoster;

    /// <summary>
    /// Folhas montadas peça a peça (<see cref="MotorLivre"/>, folhas manuais, folhas em branco): sempre no modo livre;
    /// no tamanho pronto, quando alguma foto tem medida própria ou há folhas manuais/em branco. Senão, a grade.
    /// Calculado no <see cref="Recalcular"/>.
    /// </summary>
    private bool _soltas;

    /// <summary>
    /// As folhas manuais e em branco são de UMA aba só (Livre, Prontos, Medida ou Por Quantidade: as medidas são outras).
    /// Ao trocar de aba, as da aba que sai ficam guardadas e as da aba que entra voltam (pedido de 11/12/2026: cada aba
    /// guarda o que foi mexido nela, em vez de começar do zero).
    /// </summary>
    private int ChaveFixas => _montandoPoster ? FixasDaMontagem : ModoLivreElementos ? ModoElementos : _modoTamanho;
    private int _modoDasFixas = ModoElementos;
    private sealed record FixasGuardadas(Dictionary<ItemImagem, (int Folha, Retangulo Moldura, double Giro)> Pecas, HashSet<int> Brancas);
    private readonly Dictionary<int, FixasGuardadas> _fixasPorModo = [];

    private FixasGuardadas FotografarFixas() =>
        new(_itens.Where(i => i.Fixa).ToDictionary(i => i, i => (i.FolhaFixa, i.MolduraFixa, i.GiroFixo)), [.. _folhasEmBranco]);

    private void TrocarModoDasFixas()
    {
        int chave = ChaveFixas;
        if (chave == _modoDasFixas) return;
        var atuais = FotografarFixas();
        if (atuais.Pecas.Count + atuais.Brancas.Count > 0) _fixasPorModo[_modoDasFixas] = atuais;
        else _fixasPorModo.Remove(_modoDasFixas);
        if (chave == FixasDaMontagem || _modoDasFixas == FixasDaMontagem) TrocarLadoDasFotos(entrando: chave == FixasDaMontagem);
        foreach (var item in _itens) item.FolhaFixa = -1; // o Grupo fica: volta junto com a folha manual
        _folhasEmBranco = [];
        if (_fixasPorModo.Remove(chave, out var g))
        {
            foreach (var (item, (folha, moldura, giro)) in g.Pecas)
                if (_itens.Contains(item)) (item.FolhaFixa, item.MolduraFixa, item.GiroFixo) = (folha, moldura, giro);
            _folhasEmBranco = [.. g.Brancas];
        }
        _modoDasFixas = chave;
    }

    /// <summary>
    /// "Levar este layout para o Livre": cada foto fica no lugar e no tamanho que tinha no modelo, agora solta (como
    /// elemento do Livre). A aba do modelo guarda o arranjo dela; o que havia no Livre é trocado por este.
    /// </summary>
    private void LevarLayoutParaLivre()
    {
        if (_layout == null || _presetEfetivo == null) return;
        int origem = ChaveFixas;
        var preset = _presetEfetivo;
        // Só guarda o arranjo do modelo se a pessoa mexeu nele; senão ele se arruma sozinho na volta.
        bool mexido = _itens.Any(i => i.Fixa) || _folhasEmBranco.Count + _ajustes.Count + _girosPeca.Count > 0;
        _historicoSuspenso++;
        try
        {
            FixarTodasAsFolhas();
            var doModelo = FotografarFixas();
            foreach (var it in _itens.Where(i => i.Fixa))
            {
                var m = it.MolduraFixa;
                // No Livre a foto não deita/levanta sozinha: o giro automático do modelo vira o giro da foto.
                var (_, rot) = EncaixeImagem.CalcularComRotacao(it.LarguraPx, it.AlturaPx, m, it.EncaixeCom(preset.Encaixe),
                    preset.GirarImagemAuto, it.Rotacao, it.DeslocX, it.DeslocY);
                it.Rotacao = rot;
                (it.LarguraMm, it.AlturaMm) = (m.Largura, m.Altura);
                if (preset.Formato == Formato.Circulo) it.Arredondar = 1; // redondo continua redondo
            }
            if (mexido) _fixasPorModo[origem] = doModelo; else _fixasPorModo.Remove(origem);
            _fixasPorModo.Remove(ModoElementos);
            _carregando = true;
            _modoTamanho = ModoElementos;
            _segTamanho.Selecionado = SegDoModo(ModoElementos);
            _carregando = false;
            _modoDasFixas = ModoElementos; // as folhas manuais de agora passam a ser do Livre
            MostrarModoTamanho();
            RecriarLinhas();
        }
        finally { _historicoSuspenso--; }
        Recalcular();
        Avisar("Layout levado para o Livre: as fotos ficaram soltas, no mesmo lugar", desfazer: true);
    }

    /// <summary>Saindo de um modelo para o Livre: levar o layout do modelo ou voltar ao Livre como estava. 0 = cancelar.</summary>
    private int PerguntarVoltaAoLivre()
    {
        string nome = _modoTamanho switch { 0 => $"\"{_presetAtual.Nome}\"", 1 => "da Medida", _ => "da quantidade por folha" };
        var levar = new TaskDialogCommandLinkButton("Levar este layout para o Livre",
            "Cada foto continua no lugar e no tamanho do modelo, e fica solta para mexer à vontade.");
        var voltar = new TaskDialogCommandLinkButton("Voltar ao Livre como estava",
            "O Livre volta do jeito que você deixou. O modelo guarda o arranjo dele para quando voltar.");
        var pagina = new TaskDialogPage
        {
            Caption = "FotoPrint",
            Heading = "Voltar para o modo Livre",
            Text = $"As fotos estão arrumadas no modelo {nome}.",
            Buttons = { levar, voltar, TaskDialogButton.Cancel },
            DefaultButton = levar,
            Icon = TaskDialogIcon.Information,
        };
        var r = TaskDialog.ShowDialog(this, pagina);
        return r == levar ? 1 : r == voltar ? 2 : 0;
    }

    /// <summary>
    /// "↺ Restaurar" do Tamanho: a aba atual volta ao padrão (as fotos se arrumam sozinhas de novo): tira posições e
    /// tamanhos mudados à mão, giros na folha, grupos, travas e folhas em branco. Recorte, espelho e giro da foto ficam.
    /// </summary>
    private void RestaurarModoAtual()
    {
        bool livre = ModoLivreElementos;
        foreach (var it in _itens)
        {
            it.FolhaFixa = -1;
            it.Grupo = 0;
            it.Bloqueada = false;
            it.GiroFixo = 0;
            if (livre) { it.LarguraMm = it.AlturaMm = 0; it.ProporcaoTravada = true; }
            else it.ProntaLarguraMm = it.ProntaAlturaMm = 0;
        }
        _folhasEmBranco = [];
        _ajustes.Clear();
        _girosPeca.Clear();
        _fixasPorModo.Remove(ChaveFixas);
        _preview.LimparSelecao();
        RecriarLinhas();
        Recalcular();
        Avisar(livre ? "Livre restaurado: cada foto voltou à medida dela" : "Tamanho restaurado: as fotos voltaram ao molde", desfazer: true);
    }

    /// <summary>
    /// Escolheu um tamanho pronto (ou outra quantidade por folha): todas as fotos vão para ele e se arrumam juntas, sem
    /// posição, medida própria ou folha em branco de antes. O que foi arrumado no Livre fica guardado para a volta.
    /// </summary>
    private void ReagruparNoMolde(int molde = 0)
    {
        if (_montandoPoster) return;
        _fixasPorModo.Remove(molde);
        foreach (var it in _itens) it.ProntaLarguraMm = it.ProntaAlturaMm = 0;
        if (ModoLivreElementos) return; // as posições do Livre são guardadas na troca (TrocarModoDasFixas)
        foreach (var it in _itens) { it.FolhaFixa = -1; it.GiroFixo = 0; }
        _folhasEmBranco = [];
        _ajustes.Clear();
        _girosPeca.Clear();
    }

    /// <summary>Tamanho pronto: a medida própria da foto, ou a peça do tamanho escolhido (como fica na folha).</summary>
    private static (double Largura, double Altura) TamanhoPronto(ItemImagem item, LayoutPagina grade) =>
        item.TemMedidaPronta ? (item.ProntaLarguraMm, item.ProntaAlturaMm) : (grade.LarguraPecaMm, grade.AlturaPecaMm);

    private (double Largura, double Altura) TamanhoNaFolha(ItemImagem item) =>
        ModoLivreElementos ? item.Medida(_layout.AreaUtil) : TamanhoPronto(item, _layout);

    /// <summary>A moldura com outro tamanho, no mesmo centro.</summary>
    /// O mesmo tamanho só virado (a grade passou a deitar a peça porque a margem da impressora mudou) não mexe nela.
    private static Retangulo NoTamanho(Retangulo r, (double Largura, double Altura) t) =>
        Math.Abs(r.Largura - t.Largura) < 0.01 && Math.Abs(r.Altura - t.Altura) < 0.01
        || Math.Abs(r.Largura - t.Altura) < 0.01 && Math.Abs(r.Altura - t.Largura) < 0.01 ? r
            : new Retangulo(r.X + (r.Largura - t.Largura) / 2, r.Y + (r.Altura - t.Altura) / 2, t.Largura, t.Altura);

    /// <summary>
    /// Peça de folha manual mudou na tela. No pronto, mudar o tamanho à mão vira a medida própria da foto
    /// (senão o tamanho escolhido a puxaria de volta).
    /// </summary>
    private void GravarMolduraFixa(ItemImagem item, Retangulo r)
    {
        item.MolduraFixa = r;
        // Livre: a medida da foto é a da peça (a lista mostra o tamanho de verdade).
        if (ModoLivreElementos) { (item.LarguraMm, item.AlturaMm) = (r.Largura, r.Altura); return; }
        if (_layout == null) return;
        var (l, a) = TamanhoPronto(item, _layout);
        if (Math.Abs(l - r.Largura) > 0.01 || Math.Abs(a - r.Altura) > 0.01)
            (item.ProntaLarguraMm, item.ProntaAlturaMm) = (r.Largura, r.Altura);
    }

    private Label _dicaElementos = null!;

    // ---- Medida (molde digitado) ----
    /// <summary>Medida do molde em cm (0 = ainda não digitada: cada foto fica com a sua medida).</summary>
    private decimal _medidaL, _medidaA;
    /// <summary>Cadeado do menu Medida: mudar um lado muda o outro na proporção.</summary>
    private bool _medidaTravada = true;
    private bool _digitandoMedida;
    private Botao _btnTravaMedida = null!;
    private ToolTip _dicasMedida = null!;
    private Label _dicaMedida = null!;

    private bool MedidaDefinida => _medidaL > 0 || _medidaA > 0;
    /// <summary>No frente e verso, "Medida" escolhida e nada digitado: ainda não há molde (não é "não cabe").</summary>
    private bool FaltaMedida => _frenteVerso && _modoTamanho == 1 && !MedidaDefinida;

    private static decimal? LerCm(string texto)
    {
        var t = texto.Trim().Replace('.', ',');
        return decimal.TryParse(t, System.Globalization.NumberStyles.Number, new System.Globalization.CultureInfo("pt-BR"), out var v)
               && v >= 0.5m && v <= 100m ? v : null;
    }

    /// <summary>Altura ÷ largura usada pelo cadeado: a da medida atual, ou a da 1ª foto (ou 10 × 15) se ainda não há.</summary>
    private decimal ProporcaoMedida()
    {
        if (_medidaL > 0 && _medidaA > 0) return _medidaA / _medidaL;
        var foto = _itens.FirstOrDefault();
        return foto != null && foto.LarguraGirada > 0 ? (decimal)foto.AlturaGirada / foto.LarguraGirada : 1.5m;
    }

    /// <summary>A pessoa digitou (ou usou as setinhas) num lado: com o cadeado fechado, o outro acompanha.</summary>
    private void MedidaDigitada(bool largura, decimal v)
    {
        if (v <= 0) return;
        bool redondo = _segFormatoLivre.Selecionado == 1;
        decimal proporcao = ProporcaoMedida();
        if (largura)
        {
            _medidaL = v;
            if (redondo) _medidaA = v;
            else if (_medidaTravada || _medidaA <= 0) _medidaA = Math.Clamp(Math.Round(v * proporcao, 2), 0.5m, 100m);
        }
        else
        {
            _medidaA = v;
            if (_medidaTravada || _medidaL <= 0) _medidaL = Math.Clamp(Math.Round(v / proporcao, 2), 0.5m, 100m);
        }
        // Mostra o outro lado (o que está sendo digitado não é mexido, para não atrapalhar).
        _carregando = true;
        Mostrar(largura ? _numLivreAltura : _numLivreLargura, largura ? _medidaA : _medidaL);
        _carregando = false;
        _paginaAtual = 0;
        Recalcular();
    }

    private void MostrarMedidaNosCampos(decimal l, decimal a)
    {
        bool antes = _carregando;
        _carregando = true;
        Mostrar(_numLivreLargura, l);
        Mostrar(_numLivreAltura, a);
        _carregando = antes;
    }

    /// <summary>0 = campo vazio.</summary>
    private static void Mostrar(NumericUpDown campo, decimal v)
    {
        if (v <= 0) { campo.Text = ""; return; }
        campo.Value = Limitar(campo, v);
        campo.Text = campo.Value.ToString("F2");
    }

    private (decimal L, decimal A) MedidaDoMolde()
    {
        decimal p = ProporcaoMedida();
        decimal l = _medidaL > 0 ? _medidaL : _medidaA / p;
        decimal a = _medidaA > 0 ? _medidaA : _medidaL * p;
        return (l, a);
    }

    private void AtualizarCadeadoMedida()
    {
        _btnTravaMedida.Text = _medidaTravada ? "🔒 Travado" : "🔓 Solto";
        _btnTravaMedida.Estilo = _medidaTravada ? EstiloBotao.Secundario : EstiloBotao.Fantasma;
        _dicasMedida.SetToolTip(_btnTravaMedida, _medidaTravada
            ? "Proporção travada: mudar a largura muda a altura junto (e vice-versa). Clique para destravar."
            : "Proporção destravada: largura e altura livres. Clique para travar.");
        _dicaMedida.Text = _medidaTravada
            ? "Travado: digite um lado e o outro acompanha (na proporção da foto)."
            : "Solto: largura e altura independentes (a foto é cortada ou sobra branco, conforme \"Cortar\").";
    }
    /// <summary>Último tamanho pronto escolhido (volta para ele ao clicar em "Prontos").</summary>
    private Preset _presetPronto = null!;

    /// <summary>
    /// Opções do tamanho livre (entram no Ctrl+Z e no projeto).
    /// Largura/Altura 0 = medida ainda não digitada (cada foto fica com a sua).
    /// </summary>
    private readonly record struct ConfigLivre(int Modo, decimal Largura, decimal Altura, decimal Quantidade, bool Redondo, bool Travada = true,
        bool Juntar = false);

    private ConfigLivre LivreAtual() => new(_modoTamanho, _medidaL, _medidaA, _numLivreQtd.Value, _segFormatoLivre.Selecionado == 1, _medidaTravada,
        _swJuntar.Checked);

    private void AplicarLivre(ConfigLivre c)
    {
        _modoTamanho = c.Modo;
        _segTamanho.Selecionado = SegDoModo(c.Modo);
        _medidaL = c.Largura;
        _medidaA = c.Altura;
        _medidaTravada = c.Travada;
        _swJuntar.Checked = c.Juntar;
        MostrarMedidaNosCampos(_medidaL, _medidaA);
        AtualizarCadeadoMedida();
        _numLivreQtd.Value = Limitar(_numLivreQtd, c.Quantidade);
        _segFormatoLivre.Selecionado = c.Redondo ? 1 : 0;
        _numLivreAltura.Enabled = _btnTravaMedida.Enabled = !c.Redondo;
        MostrarModoTamanho();
    }

    private void MostrarModoTamanho()
    {
        _painelLivre.Visible = _modoTamanho is 1 or 2;
        _dicaElementos.Visible = _modoTamanho == ModoElementos;
        _grupoMedida.Visible = _modoTamanho == 1;
        _grupoQuantidade.Visible = _modoTamanho == 2;
        foreach (var card in _cards) card.Selecionado = _modoTamanho == 0 && card.Preset == _presetAtual;
    }

    /// <summary>Troca entre Prontos / Medida / Quantidade. A medida começa do tamanho que estava escolhido.</summary>
    private void EscolherModoTamanho(int modo)
    {
        if (modo == _modoTamanho) return;
        if (modo == ModoElementos && _frenteVerso)
        {
            MessageBox.Show(this, "No frente e verso as fotos usam um molde: escolha um tamanho pronto, uma medida ou uma quantidade.",
                "FotoPrint", MessageBoxButtons.OK, MessageBoxIcon.Information);
            _segTamanho.Selecionado = SegDoModo(_modoTamanho);
            return;
        }
        // Saindo de um modelo para o Livre: perguntar se leva o layout junto (11/12/2026).
        if (modo == ModoElementos && !ModoLivreElementos && _itens.Count > 0 && !_carregando && !_restaurando && _layout != null)
        {
            switch (PerguntarVoltaAoLivre())
            {
                case 0: _segTamanho.Selecionado = SegDoModo(_modoTamanho); return;
                case 1: LevarLayoutParaLivre(); return;
            }
        }
        if (ModoLivreElementos && modo != ModoElementos && !_carregando && !_restaurando) FixarCortesDoLivre();
        _carregando = true;
        // Cada aba guarda o que foi escolhido nela (a medida digitada, a quantidade por folha): nada recomeça do zero.
        _modoTamanho = modo;
        _segTamanho.Selecionado = SegDoModo(modo);
        if (modo == 0) _presetAtual = _presetPronto;
        _carregando = false;
        MostrarModoTamanho();
        _paginaAtual = 0;
        Recalcular();
        // Os campos da medida ficam embaixo dos cartões: traz para a parte visível.
        if (modo is 1 or 2 && _conteudoFotos is RolagemFina rolagem) rolagem.Conteudo.ScrollControlIntoView(_painelLivre);
    }

    /// <summary>Monta o preset do tamanho livre com o que está na tela (a quantidade depende da área útil e da 1ª foto).</summary>
    private const string TextoFaltaMedida = "Digite a largura ou a altura.";

    private Preset MontarPresetLivre(Papel papel, Margens fisicas)
    {
        bool redondo = _segFormatoLivre.Selecionado == 1;
        var p = new Preset
        {
            Categoria = "Tamanho livre",
            Papel = papel.Nome,
            Formato = redondo ? Formato.Circulo : Formato.Retangulo,
            Encaixe = _swCortar.Checked ? Encaixe.Preencher : Encaixe.Ajustar,
            LinhaCorte = _swContorno.Checked,
            MargemSegurancaMm = Medidas.CmParaMm((double)_numMargem.Value),
            Orientacao = Orientacao.Automatica,
            GirarImagemAuto = true,
        };
        if (_modoTamanho == 1)
        {
            var (l, a) = MedidaDoMolde();
            p.LarguraMm = Medidas.CmParaMm((double)l);
            p.AlturaMm = redondo ? p.LarguraMm : Medidas.CmParaMm((double)a);
        }
        else
        {
            var foto = _itens.FirstOrDefault();
            double proporcao = redondo ? 1 : foto != null ? (double)foto.LarguraGirada / foto.AlturaGirada : 0.75;
            var area = MotorLayout.CalcularAreaUtil(papel, fisicas, _swMargem.Checked, Medidas.CmParaMm((double)_numMargem.Value));
            double esp = _swEspaco.Checked ? Medidas.CmParaMm((double)_numEspaco.Value) : 0;
            var r = TamanhoLivre.PorQuantidade(area, (int)_numLivreQtd.Value, proporcao, esp);
            (p.LarguraMm, p.AlturaMm) = r is ResultadoLivre ok ? (ok.LarguraMm, ok.AlturaMm) : (0, 0);
            _dicaQtd.Text = redondo ? "Fotos redondas, do maior tamanho que cabe."
                : foto != null ? $"Na proporção da 1ª foto da lista ({(foto.LarguraGirada >= foto.AlturaGirada ? "deitada" : "em pé")})."
                : "Sem fotos na lista: usa a proporção 3 × 4 (em pé).";
        }
        p.Nome = redondo ? $"Redondo {Medidas.FormatarCm(p.LarguraMm)} cm" : Medidas.FormatarTamanhoCm(p.LarguraMm, p.AlturaMm);
        return p;
    }

    /// <summary>Texto do resultado do tamanho livre ("6 por folha" ou "Cada foto: 9,8 × 13,1 cm").</summary>
    private void AtualizarInfoLivre()
    {
        if (_modoTamanho is 0 or ModoElementos) return;
        if (_modoTamanho == 1 && !MedidaDefinida)
        {
            _infoLivre.ForeColor = Tema.Atual.TextoSecundario;
            _infoLivre.Text = "Digite a largura ou a altura para encaixar todas as fotos nessa medida.";
            _btnSalvarLivre.Enabled = false;
            return;
        }
        int n = _layout.PorFolha;
        bool cabe = n > 0 && _presetAtual.LarguraMm > 0;
        _infoLivre.ForeColor = cabe ? Tema.Atual.TextoDestaque : Tema.Atual.Perigo;
        _btnSalvarLivre.Enabled = cabe;
        string grade = $"{_layout.Colunas} × {_layout.Linhas}";
        if (!cabe)
            _infoLivre.Text = _modoTamanho == 2 ? "Não cabe tudo isso na folha.\nDiminua a quantidade." : "Não cabe na folha.";
        else if (_modoTamanho == 1)
            _infoLivre.Text = $"→ {n} por folha ({grade})";
        else
        {
            string medida = _presetAtual.Formato == Formato.Circulo
                ? $"{Medidas.FormatarCm(_presetAtual.LarguraMm)} cm de diâmetro"
                : Medidas.FormatarTamanhoCm(_presetAtual.LarguraMm, _presetAtual.AlturaMm);
            _infoLivre.Text = $"→ Cada foto: {medida}" + (n > (int)_numLivreQtd.Value ? $"\n(cabem {n} por folha)" : "");
        }
    }

    /// <summary>Guarda o tamanho livre como preset pronto (categoria "Meus tamanhos") e passa a usá-lo.</summary>
    private void SalvarTamanhoLivre()
    {
        if (_modoTamanho == 0 || _presetAtual.LarguraMm <= 0) return;
        var novo = _presetAtual.Clonar();
        novo.Categoria = "Meus tamanhos";
        novo.Protegido = false;
        novo.Nome = Catalogo.NomeLivre(novo.Nome, _presets.Select(p => p.Nome));
        _presets.Add(novo);
        try { _arm.SalvarPresets(_presets.Where(p => !p.Protegido)); }
        catch (Exception ex)
        {
            _presets.Remove(novo);
            MessageBox.Show(this, "Não foi possível salvar o tamanho:\n\n" + ex.Message, "FotoPrint", MessageBoxButtons.OK, MessageBoxIcon.Error);
            return;
        }
        MontarCardsPresets();
        _carregando = true;
        _modoTamanho = 0;
        _segTamanho.Selecionado = SegDoModo(0);
        _carregando = false;
        SelecionarPreset(novo);
        MostrarModoTamanho();
        MessageBox.Show(this, $"\"{novo.Nome}\" foi salvo nos tamanhos prontos (em \"Meus tamanhos\").", "FotoPrint",
            MessageBoxButtons.OK, MessageBoxIcon.Information);
    }
}
