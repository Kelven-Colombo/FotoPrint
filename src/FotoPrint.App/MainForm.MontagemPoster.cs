using FotoPrint.Core;

namespace FotoPrint.App;

sealed partial class MainForm
{
    // ---------------- Pôster montado à mão (aba Pôster, 22/12/2026) ----------------
    //
    // O pôster inteiro é UMA folha do tamanho das folhas A4 emendadas, com as mesmas ferramentas do Livre (mover,
    // recortar, esticar, girar, camadas, colar...). Na impressão e nas exportações ela é cortada em folhas A4
    // (FolhasDaMontagem). As contas ficam no Core (MontagemPoster).

    /// <summary>Aba Pôster montando à mão. O pôster automático ("cada foto um pôster", só ver) é o <see cref="_modoPoster"/>.</summary>
    private bool _montandoPoster;
    /// <summary>O que a aba Pôster abre: a montagem ou o automático.</summary>
    private bool _posterMontagem;
    private bool AbaPoster => _modoPoster || _montandoPoster;

    /// <summary>Chave das folhas manuais da montagem (as outras são os modos de tamanho, 0 a 3).</summary>
    private const int FixasDaMontagem = 4;

    private PlanoPoster? _gradeMontagem;
    private QuadroPoster? _quadro;
    /// <summary>Opções da lateral com que o quadro foi feito (mudou = o quadro é refeito e as fotos acompanham).</summary>
    private string _opcoesDoQuadro = "";
    /// <summary>Ao começar a montagem: cada foto no seu pôster (senão, todas juntas num só).</summary>
    private bool _umaPorPoster;

    /// <summary>
    /// Como as fotos estavam na montagem e fora dela. Medida, recorte, moldura e giro são de cada lado: mexer no pôster
    /// não muda a folha de fotos, e vice-versa.
    /// </summary>
    private Dictionary<ItemImagem, FotoNaLista>? _fotosNaMontagem, _fotosForaDaMontagem;

    /// <summary>"Multiplicar a lista" não vale na montagem: cada foto do pôster é uma peça só.</summary>
    private int Multiplicador => _montandoPoster ? 1 : (int)_multiplicador.Value;

    private string OpcoesDoPoster =>
        $"{_posterPorTamanho}|{_numColunas.Value}|{_numLinhas.Value}|{_numLarguraFinal.Value}|{_swPosterCortar.Checked}";

    private double? LarguraDaFotoNoPoster => _posterPorTamanho ? Medidas.CmParaMm((double)_numLarguraFinal.Value) : null;

    // ---- Entrar ----

    /// <summary>De onde o pôster parte. ComoEsta = a folha de fotos do jeito que está montada.</summary>
    private enum TipoPoster { Cancelar, Continuar, ComoEsta, CadaImagem, Juntas }

    /// <summary>
    /// Entrando na aba Pôster: uma foto só, em que ninguém mexeu, abre direto (igual ao pôster automático). Senão, pergunta,
    /// e a folha como está montada é a primeira opção. Montagem já começada volta como ficou, a não ser que a folha de
    /// fotos tenha mudado de lá para cá: aí também pergunta. False = a pessoa cancelou.
    /// </summary>
    private bool EscolherTipoDePoster()
    {
        bool temFolha = !_frenteVerso && !AbaPoster && _layout != null && _paginas.Any(p => p.Any(i => !i.Vazia));
        TipoPoster tipo;
        if (_fixasPorModo.TryGetValue(FixasDaMontagem, out var guardada) && guardada.Pecas.Keys.Any(_itens.Contains))
            tipo = temFolha && _folhaDepoisDoPoster is { } antes && antes != AssinaturaDaFolha() ? PerguntarContinuarPoster() : TipoPoster.Continuar;
        else
        {
            int fotos = _itens.Where(i => !i.Vazia).Sum(i => i.Copias) * (int)_multiplicador.Value;
            bool mexida = temFolha && (_itens.Any(i => i.Fixa) || _ajustes.Count + _girosPeca.Count + _folhasEmBranco.Count > 0);
            tipo = fotos <= 1 && !mexida ? TipoPoster.Juntas : PerguntarTipoDePoster(fotos, temFolha);
        }
        if (tipo == TipoPoster.Cancelar) return false;
        PrepararPoster(tipo);
        return true;
    }

    /// <summary>Antes de trocar de aba: guarda o que o pôster vai usar da folha de fotos.</summary>
    private void PrepararPoster(TipoPoster tipo)
    {
        _posterMontagem = tipo != TipoPoster.CadaImagem;
        if (tipo is TipoPoster.Continuar or TipoPoster.CadaImagem) return;
        _fixasPorModo.Remove(FixasDaMontagem);
        _fotosNaMontagem = null;
        if (tipo == TipoPoster.ComoEsta) _folhaParaPoster = FotografarFolhas();
    }

    private TipoPoster PerguntarTipoDePoster(int fotos, bool temFolha)
    {
        var folha = new TaskDialogCommandLinkButton("Usar a folha como está montada",
            _paginas.Count > 1 ? $"Cada uma das {_paginas.Count} folhas vira um pôster, com as fotos no mesmo lugar."
                : "A folha inteira é ampliada, com as fotos no mesmo lugar.");
        var cada = fotos == 1
            ? new TaskDialogCommandLinkButton("Só a imagem, do tamanho do pôster", "Começa do zero, sem o que foi arrumado na folha.")
            : new TaskDialogCommandLinkButton("Cada imagem vira um pôster",
                $"{fotos} pôsteres, montados sozinhos. Para mexer nas fotos deles, use \"Mexer nas fotos\" na lateral.");
        var montar = new TaskDialogCommandLinkButton("Montar um pôster com as imagens",
            "Todas no mesmo pôster, arrumadas de novo pelo programa e soltas para mexer.");
        var pagina = new TaskDialogPage
        {
            Caption = "FotoPrint",
            Heading = "Como fazer o pôster?",
            Text = "A folha de fotos não muda: ela continua como está na aba Fotos.",
            Icon = TaskDialogIcon.Information,
            AllowCancel = true,
        };
        if (temFolha) pagina.Buttons.Add(folha);
        pagina.Buttons.Add(cada);
        if (fotos > 1) pagina.Buttons.Add(montar);
        pagina.Buttons.Add(TaskDialogButton.Cancel);
        pagina.DefaultButton = temFolha ? folha : cada;
        var r = TaskDialog.ShowDialog(this, pagina, TaskDialogStartupLocation.CenterOwner);
        return r == folha ? TipoPoster.ComoEsta : r == montar ? TipoPoster.Juntas
            : r == cada ? fotos == 1 ? TipoPoster.Juntas : TipoPoster.CadaImagem : TipoPoster.Cancelar;
    }

    private TipoPoster PerguntarContinuarPoster()
    {
        var folha = new TaskDialogCommandLinkButton("Usar a folha como está agora", "Começa o pôster de novo, com as fotos no lugar em que estão na folha.");
        var continuar = new TaskDialogCommandLinkButton("Continuar o pôster como ficou", "Volta para a montagem que já estava começada.");
        var r = TaskDialog.ShowDialog(this, new TaskDialogPage
        {
            Caption = "FotoPrint",
            Heading = "A folha de fotos mudou",
            Text = "Já havia um pôster começado, feito antes da mudança.",
            Icon = TaskDialogIcon.Information,
            Buttons = { folha, continuar, TaskDialogButton.Cancel },
            DefaultButton = folha,
            AllowCancel = true,
        }, TaskDialogStartupLocation.CenterOwner);
        return r == folha ? TipoPoster.ComoEsta : r == continuar ? TipoPoster.Continuar : TipoPoster.Cancelar;
    }

    // ---- A folha de fotos vira pôster (23/12/2026) ----

    /// <summary>As folhas como estavam na tela ao entrar no pôster: cada peça com a aparência dela, no lugar dela.</summary>
    private sealed record FolhasParaPoster(Retangulo Area, List<List<FotoNaLista>> Folhas);
    private FolhasParaPoster? _folhaParaPoster;
    /// <summary>A forma (mm) da folha de que o pôster partiu: a grade se vira conforme ela, como faria com uma foto.</summary>
    private (double L, double A)? _formaDaFolha;
    /// <summary>Como a folha de fotos ficou ao sair do pôster; se mudar, a próxima entrada pergunta.</summary>
    private string? _folhaDepoisDoPoster;

    private FolhasParaPoster FotografarFolhas()
    {
        // Peças mexidas à mão num tamanho pronto: ficam presas no lugar, senão a folha de fotos perderia isso na volta.
        if (_ajustes.Count + _girosPeca.Count > 0 && PodeMexerEntreFolhas(avisar: false))
        {
            _historicoSuspenso++;
            try { FixarTodasAsFolhas(); RecriarLinhas(); Recalcular(); }
            finally { _historicoSuspenso--; }
        }
        var preset = _presetEfetivo;
        var folhas = new List<List<FotoNaLista>>();
        for (int p = 0; p < _paginas.Count; p++)
        {
            var (celulas, giros) = (CelulasDaPagina(p), GiroDasPecas(p));
            folhas.Add(_paginas[p].Take(celulas.Count).Select((item, i) =>
            {
                var encaixe = item.EncaixeCom(preset.Encaixe);
                // O giro automático do tamanho pronto vira giro da foto (na montagem a foto não deita sozinha).
                var (_, rotacao) = EncaixeImagem.CalcularComRotacao(item.LarguraPx, item.AlturaPx, celulas[i], encaixe,
                    preset.GirarImagemAuto, item.Rotacao, item.DeslocX, item.DeslocY);
                return FotoNaLista.De(item) with
                {
                    Copias = 1, Rotacao = rotacao, Encaixe = encaixe, FolhaFixa = p, MolduraFixa = celulas[i],
                    GiroFixo = giros != null && i < giros.Count ? giros[i] : 0, Grupo = item.GrupoNaFolha, Bloqueada = false,
                    Arredondar = preset.Formato == Formato.Circulo ? 1 : item.Arredondar,
                    Contorno = item.ContornoProprio ?? (preset.LinhaCorte ? true : null),
                };
            }).ToList());
        }
        var caixas = folhas.SelectMany(f => f).Select(f => EdicaoPagina.EnvolventeGirado(f.MolduraFixa, f.GiroFixo));
        return new(MontagemPoster.AreaDaFolha(_layout.AreaUtil, caixas, _layout.Papel.LarguraMm, _layout.Papel.AlturaMm), folhas);
    }

    /// <summary>Cada folha de fotos vira um pôster, com tudo no lugar; bordas de moldura e traçado crescem junto.</summary>
    private void ComecarDaFolha(FolhasParaPoster origem)
    {
        var usadas = new HashSet<ItemImagem>();
        var novas = new List<ItemImagem>();
        for (int p = 0; p < origem.Folhas.Count; p++)
        {
            foreach (var f in origem.Folhas[p])
            {
                var item = f.Item;
                if (!usadas.Add(item))
                {
                    // Cada peça da folha é uma linha própria aqui; na folha de fotos, a cópia nova continua igual à original.
                    item = f.Item.CriarCopia();
                    if (_fotosForaDaMontagem!.TryGetValue(f.Item, out var fora))
                        _fotosForaDaMontagem[item] = fora with { Item = item, FolhaFixa = -1, Grupo = 0, Bloqueada = false };
                }
                var (lugar, s) = MontagemPoster.DaFolha(f.MolduraFixa, origem.Area, _quadro!, LarguraDaFotoNoPoster);
                (f with
                {
                    Item = item, MolduraFixa = lugar, LarguraMm = lugar.Largura, AlturaMm = lugar.Altura, Tracado = f.Tracado * s,
                    MolduraEstilo = f.MolduraEstilo is { } m ? m with { BordaMm = m.BordaMm * s, EspacoMm = m.EspacoMm * s, BaseMm = m.BaseMm * s } : null,
                }).AplicarNoItem();
                novas.Add(item);
            }
            if (origem.Folhas[p].Count == 0) _folhasEmBranco.Add(p);
        }
        var resto = _itens.Where(i => !usadas.Contains(i)).ToList();
        _itens.Clear();
        _itens.AddRange(novas);
        _itens.AddRange(resto);
        // As cópias do "Tudo da lista ×" agora são linhas: a folha de fotos continua com a mesma quantidade.
        bool antes = _carregando;
        _carregando = true;
        _multiplicador.Value = 1;
        _carregando = antes;
        AtualizarRepetir();
        RecriarLinhas();
    }

    /// <summary>Resumo do que está nas folhas (fotos, lugares e aparência), para saber se mudou.</summary>
    private string AssinaturaDaFolha()
    {
        var s = new System.Text.StringBuilder();
        for (int p = 0; p < _paginas.Count; p++)
        {
            var (celulas, giros) = (CelulasDaPagina(p), GiroDasPecas(p));
            s.Append('#');
            for (int i = 0; i < Math.Min(_paginas[p].Count, celulas.Count); i++)
            {
                var (item, c) = (_paginas[p][i], celulas[i]);
                s.Append($"{item.Caminho}|{c.X:0.0};{c.Y:0.0};{c.Largura:0.0};{c.Altura:0.0}|{(giros != null && i < giros.Count ? giros[i] : 0):0.0}|")
                 .Append(FotoNaLista.De(item) with { Item = null!, Copias = 0, FolhaFixa = 0, MolduraFixa = default, GiroFixo = 0, LarguraMm = 0, AlturaMm = 0, Grupo = 0 })
                 .Append('\n');
            }
        }
        return s.ToString();
    }

    /// <summary>Lateral: troca entre o automático e a montagem (cada um continua do jeito que ficou).</summary>
    private void TrocarTipoDePoster(bool montar)
    {
        if (_posterMontagem == montar && _montandoPoster == montar) return;
        _posterMontagem = montar;
        AplicarModo(2);
        _preview.DefinirZoom(1f);
        _paginaAtual = 0;
        Recalcular();
        AtualizarBarraEdicao();
    }

    /// <summary>"Mexer nas fotos" do automático: os mesmos pôsteres (um por foto), agora na montagem.</summary>
    private void MontarOsPosteresDaTela()
    {
        bool multiplicada = _multiplicador.Value > 1;
        _fixasPorModo.Remove(FixasDaMontagem);
        _fotosNaMontagem = null;
        _umaPorPoster = true;
        try { TrocarTipoDePoster(montar: true); }
        finally { _umaPorPoster = false; }
        if (multiplicada) Avisar("\"Multiplicar a lista\" não vale na montagem: aqui cada foto conta uma vez (ou as cópias dela).", ms: 7000);
    }

    /// <summary>Várias fotos chegaram juntas numa montagem vazia: vale a mesma pergunta da entrada.</summary>
    private void PerguntarSeChegaramVarias(int fotosNovas, bool estavaVazia)
    {
        if (!_montandoPoster || !estavaVazia || fotosNovas <= 1) return;
        if (PerguntarTipoDePoster(fotosNovas, temFolha: false) != TipoPoster.CadaImagem) { ArrumarMontagemDeNovo(); return; }
        // Sem nada guardado da montagem: da próxima vez que entrar na aba, pergunta de novo.
        foreach (var item in _itens) SoltarDaMontagem(item);
        _folhasEmBranco = [];
        TrocarTipoDePoster(montar: false);
    }

    /// <summary>Volta ao arranjo inicial: todas as fotos juntas, arrumadas pelo programa, no primeiro pôster.</summary>
    private void ArrumarMontagemDeNovo()
    {
        foreach (var item in _itens) SoltarDaMontagem(item);
        _folhasEmBranco = [];
        _preview.LimparSelecao();
        _paginaAtual = 0;
        RecriarLinhas();
        Recalcular();
    }

    /// <summary>Tira a posição, a medida e o enquadramento da foto, para o programa arrumá-la de novo.</summary>
    private static void SoltarDaMontagem(ItemImagem item)
    {
        item.FolhaFixa = -1;
        item.GiroFixo = item.DeslocX = item.DeslocY = item.LarguraMm = item.AlturaMm = 0;
        item.Grupo = 0;
        item.Bloqueada = false;
        item.ProporcaoTravada = true;
        item.EncaixeProprio = null;
    }

    /// <summary>
    /// Entrou ou saiu da montagem: guarda como as fotos estavam no lado que sai e devolve como estavam no que entra.
    /// Chamado antes de <c>_modoDasFixas</c> mudar; as folhas manuais são trocadas logo depois, por quem chama.
    /// </summary>
    private void TrocarLadoDasFotos(bool entrando)
    {
        var atuais = _itens.ToDictionary(i => i, FotoNaLista.De);
        Dictionary<ItemImagem, FotoNaLista>? doOutro;
        if (entrando) (_fotosForaDaMontagem, doOutro) = (atuais, _fotosNaMontagem);
        else (_fotosNaMontagem, doOutro) = (atuais, _fotosForaDaMontagem);
        foreach (var item in _itens)
        {
            if (doOutro == null || !doOutro.TryGetValue(item, out var f))
            {
                // Primeira vez deste lado: só a foto (giro, recorte e espelho ficam). A moldura vazia é a própria peça.
                SoltarDaMontagem(item);
                item.ContornoProprio = null;
                item.TracadoMm = null;
                item.TracadoBranco = false;
                item.Arredondar = 0;
                if (item.Vazia) continue;
                item.MolduraEstilo = null;
                item.NaMoldura = false;
                continue;
            }
            int copias = item.Copias; // cópias e fotos são do trabalho, não do lado
            f.AplicarNoItem();
            item.Copias = copias;
        }
        RecriarLinhas(); // miniaturas e cadeados da lista
    }

    // ---- O quadro ----

    /// <summary>Chamado pelo <see cref="Recalcular"/>: quadro em dia com as opções e a impressora, e toda foto num pôster.</summary>
    private void PrepararMontagem()
    {
        bool comecando = _folhasEmBranco.Count == 0 && !_itens.Any(i => i.Fixa);
        bool refazer = comecando || _quadro == null || _opcoesDoQuadro != OpcoesDoPoster;
        var grade = refazer && !comecando && ArranjoDeOrigem() is { } origem && origem.Opcoes == OpcoesDoPoster
            ? GradeA4(origem.Quadro.Colunas, origem.Quadro.Linhas, origem.Quadro.FolhaDeitada) // voltou às opções de antes
            : refazer ? GradeDasOpcoes(comecando) : GradeA4(_quadro!.Colunas, _quadro.Linhas, _quadro.FolhaDeitada);
        // Margem maior que a folha não existe numa impressora de verdade; ainda assim, nunca fica sem quadro.
        grade ??= MontagemPoster.Grade(Papel.A4, Margens.Nenhuma, (int)_numColunas.Value, (int)_numLinhas.Value, false)!;
        TrocarQuadro(grade);
        _opcoesDoQuadro = OpcoesDoPoster;
        if (comecando) ComecarMontagem();
        else AcomodarNaMontagem();
    }

    private PlanoPoster? GradeA4(int colunas, int linhas, bool deitada) =>
        MontagemPoster.Grade(Papel.A4, MargensPara(Papel.A4), colunas, linhas, deitada);

    /// <summary>
    /// Uma foto (ou um pôster por foto, ou a folha montada): a grade se vira conforme a forma dela, como no automático. Várias juntas: a grade é
    /// exatamente a escolhida ("2 na largura × 1 na altura").
    /// </summary>
    private PlanoPoster? GradeDasOpcoes(bool comecando)
    {
        if (comecando) _formaDaFolha = _folhaParaPoster is { } f ? (f.Area.Largura, f.Area.Altura) : null;
        if (_formaDaFolha is var (l, a))
            return PlanoPara((int)Math.Round(l * 10), (int)Math.Round(a * 10)) is { } daFolha ? GradeA4(daFolha.Colunas, daFolha.Linhas, daFolha.FolhaDeitada) : null;
        var fotos = _itens.Where(i => !i.Vazia).ToList();
        bool juntas = !(comecando && _umaPorPoster) && fotos.Sum(i => i.Copias) > 1;
        if (juntas && !_posterPorTamanho)
            return GradeA4((int)_numColunas.Value, (int)_numLinhas.Value, !comecando && _quadro?.FolhaDeitada == true);
        var primeira = fotos.FirstOrDefault();
        if (primeira == null && !_posterPorTamanho) return GradeA4((int)_numColunas.Value, (int)_numLinhas.Value, false);
        var plano = PlanoPara(primeira?.LarguraGirada ?? 3000, primeira?.AlturaGirada ?? 4000);
        if (plano == null) return null;
        if (!_posterPorTamanho || juntas) return GradeA4(plano.Colunas, plano.Linhas, plano.FolhaDeitada);
        // Pela largura em cm, um pôster por foto: o quadro precisa caber a mais alta (todas têm a mesma largura).
        double largura = LarguraDaFotoNoPoster!.Value;
        double altura = fotos.Select(i => largura * i.AlturaGirada / i.LarguraGirada).DefaultIfEmpty(plano.AreaImagem.Altura).Max();
        return MontagemPoster.GradeQueCaiba(Papel.A4, MargensPara(Papel.A4), plano.FolhaDeitada, largura, altura);
    }

    /// <summary>
    /// O arranjo como a pessoa deixou, antes das trocas de quadro. Enquanto ela não mexe nas fotos, toda troca parte dele:
    /// passar por 3 × 1 e voltar para 2 × 1 devolve exatamente o que era, sem ir encolhendo.
    /// </summary>
    private sealed record Arranjo(string Opcoes, QuadroPoster Quadro, Dictionary<ItemImagem, Retangulo> Lugares, Dictionary<ItemImagem, Retangulo> Depois);
    private Arranjo? _arranjo;

    private Dictionary<ItemImagem, Retangulo> LugaresNaMontagem() => _itens.Where(i => i.Fixa).ToDictionary(i => i, i => i.MolduraFixa);

    /// <summary>O arranjo de origem, se ninguém mexeu nas fotos desde a última troca de quadro.</summary>
    private Arranjo? ArranjoDeOrigem()
    {
        if (_arranjo is not { } a) return null;
        var agora = LugaresNaMontagem();
        return agora.Count == a.Depois.Count && agora.All(p => a.Depois.TryGetValue(p.Key, out var r) && r == p.Value) ? a : null;
    }

    /// <summary>
    /// Troca o quadro levando as fotos junto: a que ninguém mexeu vai para o lugar inicial do quadro novo; os arranjos
    /// feitos à mão crescem ou diminuem inteiros.
    /// </summary>
    private void TrocarQuadro(PlanoPoster grade)
    {
        var novo = QuadroPoster.De(grade);
        _gradeMontagem = grade;
        if (_quadro is { } antigo && (antigo != novo || _opcoesDoQuadro != OpcoesDoPoster))
        {
            var origem = ArranjoDeOrigem() ?? new Arranjo(_opcoesDoQuadro, antigo, LugaresNaMontagem(), []);
            foreach (var poster in _itens.Where(i => i.Fixa).GroupBy(i => i.FolhaFixa))
            {
                var unica = poster.Count() == 1 ? poster.First() : null;
                if (unica is { Vazia: false, GiroFixo: 0 }
                    && MontagemPoster.EhLugarDaFoto(unica.MolduraFixa, antigo, unica.LarguraGirada, unica.AlturaGirada, _posterPorTamanho))
                    GravarMolduraFixa(unica, LugarInicial(unica, novo));
                else if (antigo != novo)
                    foreach (var item in poster)
                        GravarMolduraFixa(item, origem.Quadro == novo ? origem.Lugares[item] : MontagemPoster.Reencaixar(origem.Lugares[item], origem.Quadro, novo));
            }
            _arranjo = origem with { Depois = LugaresNaMontagem() };
        }
        _quadro = novo;
    }

    private Retangulo LugarInicial(ItemImagem item, QuadroPoster quadro) =>
        MontagemPoster.LugarDaFoto(quadro, item.LarguraGirada, item.AlturaGirada, _swPosterCortar.Checked, LarguraDaFotoNoPoster);

    /// <summary>"Virar as folhas": as mesmas folhas, em pé ↔ deitadas.</summary>
    private void VirarFolhasDaMontagem()
    {
        if (!_montandoPoster || _quadro == null) return;
        if (GradeA4(_quadro.Colunas, _quadro.Linhas, !_quadro.FolhaDeitada) is { } grade) TrocarQuadro(grade);
        Recalcular();
    }

    // ---- As fotos no quadro ----

    /// <summary>Primeiro arranjo: todas juntas no primeiro pôster, ou cada uma no seu.</summary>
    private void ComecarMontagem()
    {
        if (_folhaParaPoster is { } folhas) { _folhaParaPoster = null; ComecarDaFolha(folhas); return; }
        var pecas = _itens.Where(i => !i.Vazia && i.Copias > 0).ToList();
        if (pecas.Count == 0) return;
        foreach (var item in pecas) SepararCopias(item);
        pecas = _itens.Where(i => !i.Vazia && i.Copias > 0).ToList();
        if (_umaPorPoster)
            for (int k = 0; k < pecas.Count; k++) ColocarComoNoAutomatico(pecas[k], k);
        else if (pecas.Count == 1) PorNoPoster(pecas[0], 0, LugarInicial(pecas[0], _quadro!));
        else
        {
            var lugares = MontagemPoster.Arrumar(pecas.Select(i => ((double)i.LarguraGirada, (double)i.AlturaGirada)).ToList(), _quadro!);
            for (int k = 0; k < pecas.Count; k++) PorNoPoster(pecas[k], 0, lugares[k]);
        }
        RecriarLinhas();
    }

    /// <summary>
    /// Um pôster por foto: a foto que no automático usaria a grade virada (deitada entre fotos em pé) entra girada 90°,
    /// que no papel dá o mesmo pôster.
    /// </summary>
    private void ColocarComoNoAutomatico(ItemImagem item, int poster)
    {
        var q = _quadro!;
        var plano = _posterPorTamanho ? null : PlanoPara(item.LarguraGirada, item.AlturaGirada);
        bool virada = plano != null && plano.FolhaDeitada != q.FolhaDeitada && plano.Colunas == q.Linhas && plano.Linhas == q.Colunas;
        if (!virada) { PorNoPoster(item, poster, LugarInicial(item, q)); return; }
        // O lugar no quadro virado, com o mesmo centro do quadro da tela (o giro da peça é em volta do centro dela).
        var r = LugarInicial(item, q with { LarguraMm = q.AlturaMm, AlturaMm = q.LarguraMm });
        PorNoPoster(item, poster, r with { X = (q.LarguraMm - r.Largura) / 2, Y = (q.AlturaMm - r.Altura) / 2 });
        item.GiroFixo = 90;
    }

    private void PorNoPoster(ItemImagem item, int poster, Retangulo lugar)
    {
        item.FolhaFixa = poster;
        item.GiroFixo = 0;
        GravarMolduraFixa(item, lugar);
        _folhasEmBranco.Remove(poster);
    }

    /// <summary>Fotos novas (ou mais cópias pedidas na lista) entram no pôster que está na tela, sem mexer nas outras.</summary>
    private void AcomodarNaMontagem()
    {
        var chegando = _itens.Where(i => i.Copias > 0 && !(i.Vazia && !i.Fixa) && (!i.Fixa || i.Copias > 1)).ToList();
        if (chegando.Count == 0) return;
        int ultimo = _itens.Where(i => i.Fixa).Select(i => i.FolhaFixa).Concat(_folhasEmBranco).DefaultIfEmpty(0).Max();
        int ativo = Math.Clamp(_paginaAtual, 0, ultimo);
        foreach (var item in chegando)
        {
            if (!item.Fixa)
            {
                int jaTem = _itens.Count(i => i.FolhaFixa == ativo);
                PorNoPoster(item, ativo, jaTem == 0 ? LugarInicial(item, _quadro!)
                    : MontagemPoster.LugarParaMaisUma(_quadro!, item.LarguraGirada, item.AlturaGirada, jaTem));
            }
            var area = new Retangulo(0, 0, _quadro!.LarguraMm, _quadro.AlturaMm);
            var anterior = item;
            foreach (var copia in SepararCopias(item))
            {
                var (dx, dy) = DeslocamentoCopia(EdicaoPagina.EnvolventeGirado(anterior.MolduraFixa, anterior.GiroFixo), area);
                PorNoPoster(copia, item.FolhaFixa, anterior.MolduraFixa with { X = anterior.MolduraFixa.X + dx, Y = anterior.MolduraFixa.Y + dy });
                copia.GiroFixo = item.GiroFixo;
                anterior = copia;
            }
        }
        RecriarLinhas();
    }

    /// <summary>Na montagem cada peça é uma linha da lista: as cópias a mais viram entradas próprias (devolvidas).</summary>
    private List<ItemImagem> SepararCopias(ItemImagem item)
    {
        var copias = new List<ItemImagem>();
        int onde = _itens.IndexOf(item);
        for (; item.Copias > 1; item.Copias--)
        {
            var copia = item.CriarCopia();
            copia.Copias = 1;
            copia.Grupo = 0;
            _itens.Insert(++onde, copia);
            copias.Add(copia);
        }
        return copias;
    }

    // ---- Tela, impressão e exportação ----

    /// <summary>A montagem: foto sempre preenche a peça (como a peça tem a forma da foto, só corta o que a pessoa cortar).</summary>
    private static Preset PresetDaMontagem() => new()
    {
        Nome = "Pôster",
        Categoria = "Pôster",
        Papel = Papel.A4.Nome,
        Formato = Formato.Retangulo,
        Encaixe = Encaixe.Preencher,
        GirarImagemAuto = false,
        MargemSegurancaMm = 0,
    };

    private Papel PapelDaMontagem => new("Pôster", _quadro!.LarguraMm, _quadro.AlturaMm);

    /// <summary>Todas as folhas A4 da montagem, na ordem: pôster 1 (A1, A2, B1...), pôster 2...</summary>
    private List<FolhaMontada> FolhasDaMontagem()
    {
        var folhas = new List<FolhaMontada>();
        if (!_montandoPoster || _gradeMontagem is not { } grade) return folhas;
        for (int p = 0; p < _paginas.Count; p++)
        {
            var celulas = CelulasDaPagina(p);
            var giros = GiroDasPecas(p);
            foreach (var folha in grade.Folhas)
                folhas.Add(FolhaMontada.De(grade, folha, _presetEfetivo, _paginas[p], celulas, giros, p));
        }
        return folhas;
    }

    private int TotalFolhasDaMontagem => _paginas.Count * (_gradeMontagem?.Folhas.Count ?? 0);

    /// <summary>Tem alguma foto para imprimir em algum pôster da montagem.</summary>
    private bool MontagemTemFoto => _paginas.Any(p => p.Any(i => !i.Vazia));

    private PreviaImpressao.Fonte FonteDaMontagem()
    {
        // Lida de novo a cada vez: trocar de impressora na confirmação muda a margem (e o quadro).
        FolhaMontada? Folha(int p) => FolhasDaMontagem().ElementAtOrDefault(p);
        return new(
            escolhidas => Enumerable.Range(0, TotalFolhasDaMontagem).Where(i => escolhidas == null || escolhidas.Contains(i)).ToList(),
            p => p < TotalFolhasDaMontagem ? (_gradeMontagem!.PapelFolha.LarguraMm, _gradeMontagem.PapelFolha.AlturaMm) : (0, 0),
            (g, p, escala) =>
            {
                if (Folha(p) is { } f)
                    RenderizadorPoster.DesenharFolhaMontada(g, f, Renderizador.PreviewNaEscala(escala), Math.Max(0.1f, 1f / escala), _swEmendas.Checked);
            },
            p => Folha(p) is { } f ? NomeDaFolhaMontada(f) : null,
            () => Driver.PretoEBranco(DevmodeAtual()) == true);
    }

    private string NomeDaFolhaMontada(FolhaMontada f) =>
        _paginas.Count > 1 ? $"pôster {f.Poster + 1} · {f.Folha.Nome}" : f.Folha.Nome;

    private ResumoImpressao ResumoDaMontagem()
    {
        var g = _gradeMontagem!;
        int pecas = _paginas.Sum(p => p.Count), total = TotalFolhasDaMontagem;
        var linhas = new List<(string, string)>
        {
            ("Modo", $"Pôster montado à mão  ·  {_paginas.Count} pôster(es)"),
            ("Tamanho final", Medidas.FormatarTamanhoCm(g.LarguraMm, g.AlturaMm)),
            ("Grade", $"{g.Colunas} × {g.Linhas} folhas {(g.FolhaDeitada ? "deitadas" : "em pé")}"),
            ("Folhas", $"{total} folha(s) A4"),
            ("Fotos", $"{pecas} no(s) pôster(es)"),
            ("Emendas", _swEmendas.Checked ? "Com linhas de corte" : "Sem linhas"),
        };
        var avisos = new List<string>();
        var emBranco = FolhasDaMontagem().Where(f => f.Pecas.All(i => i.Vazia)).ToList();
        if (emBranco.Count > 0 && emBranco.Count < total)
            avisos.Add($"{emBranco.Count} folha(s) sairiam em branco ({string.Join(", ", emBranco.Take(6).Select(NomeDaFolhaMontada))}{(emBranco.Count > 6 ? "..." : "")}): dá para escolher só as outras.");
        int baixas = _listaImagens.Controls.OfType<LinhaImagem>().Count(l => l.AlertaResolucao);
        if (baixas > 0) avisos.Add($"{baixas} foto(s) com resolução baixa para esse tamanho: podem sair borradas.");
        if (total > 20) avisos.Add($"São {total} folhas: confira o tamanho antes de imprimir.");
        if (_foraDasFolhas.Count > 0) avisos.Add($"{_foraDasFolhas.Count} foto(s) fora do pôster (no pé do painel Camadas) não vão ser impressas.");
        return new ResumoImpressao(linhas, avisos);
    }
}
