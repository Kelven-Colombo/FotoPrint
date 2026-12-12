using FotoPrint.Core;

namespace FotoPrint.App;

sealed partial class MainForm
{
    // ---------------- Folhas: nova, duplicar, excluir (como no Canva) ----------------

    /// <summary>A folha ativa, dentro das que existem.</summary>
    private int FolhaAtivaValida => Math.Clamp(_paginaAtual, 0, Math.Max(0, _paginas.Count - 1));

    /// <summary>Modo livre: muda o número das folhas manuais depois de <paramref name="depoisDe"/> (peças e em branco).</summary>
    private void DeslocarFolhasManuais(int depoisDe, int delta)
    {
        foreach (var item in _itens.Where(i => i.Fixa && i.FolhaFixa > depoisDe)) item.FolhaFixa += delta;
        _folhasEmBranco = _folhasEmBranco.Select(f => f > depoisDe ? f + delta : f).ToHashSet();
    }

    /// <summary>Tamanho pronto: os ajustes à mão andam junto com as folhas (folha nova no meio, ou uma folha a menos).</summary>
    private void DeslocarAjustes(int depoisDe, int delta, bool copiarParaAProxima = false)
    {
        Dictionary<(int, int), T> Mover<T>(Dictionary<(int Pagina, int Celula), T> origem)
        {
            var novo = new Dictionary<(int, int), T>();
            foreach (var ((p, c), v) in origem)
            {
                if (delta < 0 && p == depoisDe + 1) continue; // a folha excluída
                if (p > depoisDe) novo[(p + delta, c)] = v;
                else novo[(p, c)] = v;
                if (copiarParaAProxima && p == depoisDe) novo[(p + 1, c)] = v;
            }
            return novo;
        }
        var ajustes = Mover(_ajustes);
        var giros = Mover(_girosPeca);
        _ajustes.Clear();
        foreach (var (k, v) in ajustes) _ajustes[k] = v;
        _girosPeca.Clear();
        foreach (var (k, v) in giros) _girosPeca[k] = v;
    }

    /// <summary>
    /// Ctrl+Enter: folha em branco logo abaixo da ativa. As folhas ficam "manuais" (cada peça onde está), no livre e
    /// também nos tamanhos prontos (lá as peças continuam no tamanho escolhido).
    /// </summary>
    private void NovaFolhaEmBranco()
    {
        if (_modoPoster || !PodeMexerEntreFolhas(avisar: true)) return;
        if (!ModoLivreElementos && !ProntoSimples) return;
        _preview.CancelarRecorte();
        int nova = _paginas.Count == 0 ? 0 : FolhaAtivaValida + 1;
        FixarTodasAsFolhas();
        DeslocarFolhasManuais(nova - 1, +1);
        _folhasEmBranco.Add(nova);
        RecriarLinhas();
        Recalcular();
        IrParaPagina(nova, rolar: true);
    }

    /// <summary>Ctrl+Shift+D: repete a folha ativa logo abaixo dela (no pronto, as mesmas fotos de novo).</summary>
    private void DuplicarFolha()
    {
        if (_modoPoster || _paginas.Count == 0 || !PodeMexerEntreFolhas(avisar: true)) return;
        _preview.CancelarRecorte();
        int p = FolhaAtivaValida;
        if (_soltas)
        {
            var mapa = FixarTodasAsFolhas();
            var pecas = mapa.Where(kv => kv.Key.Pagina == p).OrderBy(kv => kv.Key.Indice).Select(kv => kv.Value).ToList();
            DeslocarFolhasManuais(p, +1);
            if (pecas.Count == 0) _folhasEmBranco.Add(p + 1);
            foreach (var item in pecas)
            {
                var copia = item.CriarCopia();
                copia.Copias = 1;
                copia.FolhaFixa = p + 1;
                copia.MolduraFixa = item.MolduraFixa;
                copia.GiroFixo = item.GiroFixo;
                _itens.Add(copia);
            }
        }
        else
        {
            int porFolha = Math.Max(1, _layout.PorFolha);
            var fila = Fila.Montar(_itens.Select(i => (i, i.Copias)), 1);
            int ini = Math.Min(p * porFolha, fila.Count), fim = Math.Min(fila.Count, ini + porFolha);
            fila.InsertRange(fim, fila.GetRange(ini, fim - ini));
            // Folha cheia: a cópia é uma folha nova, com os mesmos ajustes; as de depois andam uma folha.
            if (fim - ini == porFolha) DeslocarAjustes(p, +1, copiarParaAProxima: true);
            ListaPelaFila(fila);
        }
        RecriarLinhas();
        Recalcular();
        IrParaPagina(Math.Min(p + 1, _paginas.Count - 1), rolar: true);
    }

    /// <summary>Tira a folha ativa com as peças dela (o Ctrl+Z traz de volta).</summary>
    private void ExcluirFolha()
    {
        if (_modoPoster || _paginas.Count == 0 || !PodeMexerEntreFolhas(avisar: true)) return;
        _preview.CancelarRecorte();
        _preview.LimparSelecao();
        int p = FolhaAtivaValida;
        if (_soltas)
        {
            var mapa = FixarTodasAsFolhas();
            foreach (var (chave, item) in mapa) if (chave.Pagina == p) _itens.Remove(item);
            _folhasEmBranco.Remove(p);
            DeslocarFolhasManuais(p, -1);
        }
        else
        {
            int porFolha = Math.Max(1, _layout.PorFolha);
            var fila = Fila.Montar(_itens.Select(i => (i, i.Copias)), 1);
            int ini = Math.Min(p * porFolha, fila.Count), fim = Math.Min(fila.Count, ini + porFolha);
            fila.RemoveRange(ini, fim - ini);
            DeslocarAjustes(p - 1, -1);
            ListaPelaFila(fila);
        }
        RecriarLinhas();
        Recalcular();
        IrParaPagina(Math.Min(p, Math.Max(0, _paginas.Count - 1)), rolar: true);
        Avisar($"Folha {p + 1} excluída", desfazer: true);
    }

    /// <summary>"Cortar para preencher" só destas fotos; igual ao geral = volta a seguir o geral.</summary>
    /// <summary>"Esticar a foto na peça" do menu: a foto inteira passa a ocupar a peça inteira (deformada).</summary>
    private void EsticarPecas(IReadOnlyList<int> indices)
    {
        if (_presetEfetivo == null) return;
        var celulas = CelulasDaPagina(_paginaAtual);
        var mapa = new Dictionary<int, int>();
        foreach (int i in indices.Where(i => i < _preview.Pecas.Count && i < celulas.Count))
        {
            var item = _preview.Pecas[i];
            mapa[i] = EncaixeImagem.CalcularComRotacao(item.LarguraPx, item.AlturaPx, celulas[i],
                item.EncaixeCom(_presetEfetivo.Encaixe), _presetEfetivo.GirarImagemAuto, item.Rotacao).Rotacao;
        }
        if (mapa.Count > 0) MarcarEsticadas(_paginaAtual, mapa);
    }

    private void DefinirCorteDasFotos(IEnumerable<ItemImagem> fotos, bool cortar)
    {
        var geral = _swCortar.Checked ? Encaixe.Preencher : Encaixe.Ajustar;
        var novo = cortar ? Encaixe.Preencher : Encaixe.Ajustar;
        foreach (var item in fotos) item.EncaixeProprio = novo == geral ? null : novo;
        Recalcular();
    }

    /// <summary>Cantos arredondados destas fotos (0 = retos, 1 = totalmente redondos); vale para todas as cópias.</summary>
    private void ArredondarFotos(IEnumerable<ItemImagem> fotos, double valor)
    {
        var sel = _preview.Selecionadas;
        foreach (var item in fotos) item.Arredondar = Math.Clamp(valor, 0, 1);
        Recalcular();
        _preview.Selecionar(sel);
    }

    /// <summary>
    /// Camadas, como no Canva: muda qual peça fica por cima. A ordem das peças de uma folha é a ordem de desenho
    /// (a última fica por cima), então as folhas ficam "manuais" (cada peça onde está) e só a ordem muda.
    /// <paramref name="modo"/>: 1 = uma para a frente, -1 = uma para trás, 2 = à frente de todas, -2 = atrás de todas.
    /// </summary>
    private void MudarCamada(IReadOnlyList<int> indices, int modo)
    {
        if (_modoPoster || _paginas.Count == 0 || indices.Count == 0 || !PodeMexerEntreFolhas(avisar: true)) return;
        _preview.CancelarRecorte();
        int p = FolhaAtivaValida;
        if (_paginas[p].Count < 2) return;
        var mapa = FixarTodasAsFolhas();
        var ordem = mapa.Where(kv => kv.Key.Pagina == p).OrderBy(kv => kv.Key.Indice).Select(kv => kv.Value).ToList();
        var sel = indices.Where(i => mapa.ContainsKey((p, i))).Select(i => mapa[(p, i)]).ToHashSet();
        var nova = modo switch
        {
            2 => [.. ordem.Where(i => !sel.Contains(i)), .. ordem.Where(sel.Contains)],
            -2 => [.. ordem.Where(sel.Contains), .. ordem.Where(i => !sel.Contains(i))],
            _ => ordem.ToList(),
        };
        if (modo == 1)
            for (int k = nova.Count - 2; k >= 0; k--)
                if (sel.Contains(nova[k]) && !sel.Contains(nova[k + 1])) (nova[k], nova[k + 1]) = (nova[k + 1], nova[k]);
        if (modo == -1)
            for (int k = 1; k < nova.Count; k++)
                if (sel.Contains(nova[k]) && !sel.Contains(nova[k - 1])) (nova[k], nova[k - 1]) = (nova[k - 1], nova[k]);
        AplicarOrdemDaFolha(ordem, nova, sel);
    }

    /// <summary>
    /// Painel Camadas: leva a peça <paramref name="indice"/> da folha ativa para a posição <paramref name="posicao"/>
    /// da ordem de desenho (0 = fundo). Peças do mesmo grupo vão juntas.
    /// </summary>
    private void MoverCamadaPara(int indice, int posicao)
    {
        if (_modoPoster || _paginas.Count == 0 || !PodeMexerEntreFolhas(avisar: true)) return;
        _preview.CancelarRecorte();
        int p = FolhaAtivaValida;
        if (_paginas[p].Count < 2 || indice < 0 || indice >= _paginas[p].Count) return;
        var mapa = FixarTodasAsFolhas();
        var ordem = mapa.Where(kv => kv.Key.Pagina == p).OrderBy(kv => kv.Key.Indice).Select(kv => kv.Value).ToList();
        if (!mapa.TryGetValue((p, indice), out var alvo)) return;
        var sel = alvo.Grupo != 0 ? ordem.Where(i => i.Grupo == alvo.Grupo).ToHashSet() : new HashSet<ItemImagem> { alvo };
        // A posição é o lugar final da peça na ordem de desenho (0 = fundo); as outras andam para abrir espaço.
        int antes = Math.Clamp(posicao, 0, ordem.Count - sel.Count);
        var resto = ordem.Where(i => !sel.Contains(i)).ToList();
        resto.InsertRange(antes, ordem.Where(sel.Contains));
        if (resto.SequenceEqual(ordem)) { RecriarLinhas(); Recalcular(); return; }
        AplicarOrdemDaFolha(ordem, resto, sel);
    }

    private void AplicarOrdemDaFolha(List<ItemImagem> ordem, List<ItemImagem> nova, HashSet<ItemImagem> sel)
    {
        // Na lista, as peças desta folha ocupam os mesmos lugares, na ordem nova (a de baixo da lista fica por cima).
        var lugares = ordem.Select(i => _itens.IndexOf(i)).Where(i => i >= 0).Order().ToList();
        // Segurança: só troca se todas as peças estão na lista (senão alguma sumiria).
        if (lugares.Count != nova.Count || nova.Distinct().Count() != nova.Count) { RecriarLinhas(); Recalcular(); return; }
        for (int k = 0; k < lugares.Count && k < nova.Count; k++) _itens[lugares[k]] = nova[k];
        RecriarLinhas();
        Recalcular();
        int pagina = _paginas.FindIndex(pg => pg.Any(sel.Contains));
        if (pagina >= 0)
        {
            IrParaPagina(pagina);
            _preview.Selecionar(_paginas[pagina].Select((it, k) => (it, k)).Where(t => sel.Contains(t.it)).Select(t => t.k));
        }
    }

    /// <summary>"Enviar para a folha": como arrastar até a outra folha, mantendo o lugar na folha.</summary>
    private void EnviarParaFolha(IReadOnlyList<int> indices, int destino)
    {
        var celulas = CelulasDaPagina(_paginaAtual);
        var validos = indices.Where(i => i >= 0 && i < celulas.Count).ToList();
        if (validos.Count == 0) return;
        MoverEntreFolhas(validos, destino, validos.Select(i => celulas[i]).ToList());
        IrParaPagina(_paginaAtual, rolar: true);
    }

    /// <summary>
    /// Espelha a foto das peças (todas as cópias, como o ⟳). A foto é espelhada antes do giro: com ela deitada na tela
    /// (90° ou 270°), espelhar "na horizontal" da tela é espelhar na vertical da foto.
    /// </summary>
    private void EspelharPecas(IReadOnlyList<int> indices, bool horizontal)
    {
        var celulas = CelulasDaPagina(_paginaAtual);
        var feitas = new HashSet<ItemImagem>();
        foreach (var i in indices)
        {
            if (i < 0 || i >= _preview.Pecas.Count || i >= celulas.Count) continue;
            var item = _preview.Pecas[i];
            if (!feitas.Add(item)) continue;
            int rot = EncaixeImagem.RotacaoTotal(item.LarguraPx, item.AlturaPx, celulas[i], _preview.Preset?.GirarImagemAuto ?? false, item.Rotacao);
            if (horizontal == (rot % 180 == 0)) item.EspelharH = !item.EspelharH;
            else item.EspelharV = !item.EspelharV;
        }
        RecriarLinhas();
        Recalcular();
    }

    /// <summary>
    /// Recorte confirmado na prévia (vale para todas as cópias da foto). No modo livre, a peça fica do tamanho
    /// do recorte, como no Word (a foto não muda de escala); num tamanho pronto, a peça continua do mesmo tamanho.
    /// </summary>
    private void AplicarRecorte(int indice, Retangulo recorte, Retangulo naFolha, int rotacaoUsuario, double giro)
    {
        if (indice < 0 || indice >= _preview.Pecas.Count) return;
        int pagina = _paginaAtual;
        var item = _preview.Pecas[indice];
        bool livre = ModoLivreElementos;
        giro = ((giro % 360) + 360) % 360;
        if (giro < 0.01 || giro > 359.99) giro = 0;
        var giros = GiroDasPecas(pagina);
        double giroAntes = giros != null && indice < giros.Count ? giros[indice] : 0;

        // Modo livre com peças arrumadas à mão (movidas ou giradas): o recorte muda o tamanho da peça e o motor
        // arrumaria as folhas de novo, desfazendo o que foi feito. Então as folhas ficam como estão (manuais).
        if (livre && !PaginaManual(pagina) && (_ajustes.Count > 0 || _girosPeca.Count > 0 || giro != 0)
            && PodeMexerEntreFolhas(avisar: false) && FixarTodasAsFolhas().TryGetValue((pagina, indice), out var fixa))
            item = fixa;

        item.Recorte = recorte;
        item.Rotacao = rotacaoUsuario;
        if (_preview.RecorteEsticou)
        {
            // "Ajustar na moldura" com Shift: a foto fica esticada na peça (como o esticar das alças).
            item.EncaixeProprio = Encaixe.Esticar;
            if (livre) item.ProporcaoTravada = false;
        }
        item.DeslocX = item.DeslocY = 0;
        if (livre) (item.LarguraMm, item.AlturaMm) = (naFolha.Largura, naFolha.Altura);
        if (livre && item.Fixa)
        {
            item.MolduraFixa = giro == 0 ? naFolha : EdicaoPagina.CaberGirado(naFolha, giro, EdicaoPagina.SemLimite);
            item.GiroFixo = giro;
        }
        else if (!livre && Math.Abs(giro - giroAntes) > 0.01)
        {
            // Tamanho pronto: a casa não muda de tamanho com o recorte; só o giro feito na alça ↻ do recorte.
            var celulas = CelulasDaPagina(pagina);
            if (indice < celulas.Count) DefinirGiro(pagina, indice, giro, EdicaoPagina.CaberGirado(celulas[indice], giro, EdicaoPagina.SemLimite));
        }
        RecriarLinhas();
        Recalcular();
    }

    private void TirarRecorte(ItemImagem item)
    {
        item.Recorte = null;
        item.DeslocX = item.DeslocY = 0;
        item.LarguraMm = item.AlturaMm = 0; // modo livre: volta à medida natural da foto inteira
        RecriarLinhas();
        Recalcular();
    }

    /// <summary>
    /// Gira as peças. Se a foto tem outras cópias e o pedido é "só esta", as cópias clicadas viram uma
    /// entrada nova na lista (mesma foto, girada), logo abaixo da original.
    /// </summary>
    private void GirarPecas(List<(ItemImagem Item, int Copias)> alvo, bool todasAsCopias)
    {
        foreach (var (item, copias) in alvo)
        {
            if (todasAsCopias || copias >= item.Copias)
            {
                item.Rotacao = (item.Rotacao + 90) % 360;
                item.DeslocX = item.DeslocY = 0;
                continue;
            }
            var girada = item.CriarCopia();
            girada.Copias = copias;
            girada.Rotacao = (item.Rotacao + 90) % 360;
            girada.DeslocX = girada.DeslocY = 0;
            item.Copias -= copias;
            _itens.Insert(_itens.IndexOf(item) + 1, girada);
        }
        RecriarLinhas();
        Recalcular();
    }

    /// <summary>
    /// Gira só a peça clicada, sem tirá-la do lugar: a foto vira até três entradas na lista
    /// (cópias antes dela, ela girada, cópias depois), na mesma ordem em que aparecem na folha.
    /// </summary>
    private void GirarUmaPeca(int indiceNaFolha)
    {
        var item = _preview.Pecas[indiceNaFolha];
        // Quantas cópias desta foto vêm antes da peça clicada na fila de impressão.
        int global = _paginaAtual * Math.Max(1, _layout.PorFolha) + indiceNaFolha;
        var fila = Fila.Montar(_itens.Select(i => (i, i.Copias)), 1);
        int antes = fila.Take(global).Count(i => ReferenceEquals(i, item));
        int depois = item.Copias - antes - 1;

        var girada = item.CriarCopia();
        girada.Copias = 1;
        girada.Rotacao = (item.Rotacao + 90) % 360;
        girada.DeslocX = girada.DeslocY = 0;

        int pos = _itens.IndexOf(item);
        var partes = new List<ItemImagem>();
        if (antes > 0) { item.Copias = antes; partes.Add(item); }
        partes.Add(girada);
        if (depois > 0)
        {
            var resto = antes > 0 ? item.CriarCopia() : item; // reaproveita a entrada original se ela sobrou
            resto.Copias = depois;
            partes.Add(resto);
        }
        _itens.RemoveAt(pos);
        _itens.InsertRange(pos, partes);
        RecriarLinhas();
        Recalcular();
    }

    // ---------------- Miniaturas das folhas (faixa embaixo da prévia) ----------------

    private MiniaturasFolhas _miniaturas = null!;
    private Botao _btnMiniaturas = null!;
    private readonly System.Windows.Forms.Timer _timerMiniaturas = new() { Interval = 250 };

    private void MontarMiniaturas()
    {
        _miniaturas.Quantidade = () => _modoPoster ? _folhasPoster.Count : _paginas.Count;
        _miniaturas.Tamanho = p => FontePreviaImpressao().Tamanho(p);
        _miniaturas.Desenhar = (g, p, escala) => FontePreviaImpressao().Desenhar(g, p, escala);
        _miniaturas.PodeReordenar = () => !_modoPoster && PodeMexerEntreFolhas(avisar: false);
        _miniaturas.Escolheu += p => IrParaPagina(p, rolar: true);
        _miniaturas.Reordenou += ReordenarFolha;
        _timerMiniaturas.Tick += (_, _) =>
        {
            _timerMiniaturas.Stop();
            if (_miniaturas.Visible) { _miniaturas.Atualizar(); _miniaturas.Ativa = _paginaAtual; }
        };
        AtualizarBotaoMiniaturas();
    }

    /// <summary>As folhas mudaram: refaz as miniaturas logo depois (uma vez só, mesmo com várias mudanças seguidas).</summary>
    private void PedirMiniaturas()
    {
        if (_miniaturas == null || !_miniaturas.Visible) return;
        _miniaturas.Ativa = _paginaAtual;
        _timerMiniaturas.Stop();
        _timerMiniaturas.Start();
    }

    private void AlternarMiniaturas()
    {
        _miniaturas.Visible = !_miniaturas.Visible;
        _config.MiniaturasAbertas = _miniaturas.Visible;
        SalvarConfig();
        AtualizarBotaoMiniaturas();
        PedirMiniaturas();
    }

    private void AtualizarBotaoMiniaturas() =>
        _btnMiniaturas.Estilo = _miniaturas.Visible ? EstiloBotao.Ligado : EstiloBotao.Fantasma;

    /// <summary>
    /// Arrastou a miniatura da folha <paramref name="de"/> para a posição <paramref name="para"/>: as folhas ficam
    /// manuais (cada peça onde está) e trocam de número; a lista de fotos segue a ordem nova das folhas.
    /// </summary>
    private void ReordenarFolha(int de, int para)
    {
        if (_modoPoster || de == para || de < 0 || de >= _paginas.Count || !PodeMexerEntreFolhas(avisar: true)) return;
        _preview.CancelarRecorte();
        FixarTodasAsFolhas();
        int n = _paginas.Count;
        var ordem = Enumerable.Range(0, n).ToList();
        ordem.RemoveAt(de);
        ordem.Insert(Math.Clamp(para, 0, n - 1), de);
        var novo = new int[n];
        for (int k = 0; k < n; k++) novo[ordem[k]] = k;
        foreach (var item in _itens.Where(i => i.Fixa && i.FolhaFixa < n)) item.FolhaFixa = novo[item.FolhaFixa];
        _folhasEmBranco = _folhasEmBranco.Select(f => f < n ? novo[f] : f).ToHashSet();
        // A lista acompanha as folhas (a ordem dentro de cada folha, que é a das camadas, não muda).
        var ordenados = _itens.Select((it, k) => (it, k)).OrderBy(t => t.it.Fixa ? t.it.FolhaFixa : int.MaxValue).ThenBy(t => t.k)
            .Select(t => t.it).ToList();
        _itens.Clear();
        _itens.AddRange(ordenados);
        _preview.LimparSelecao();
        RecriarLinhas();
        _paginaAtual = novo[de];
        Recalcular();
        IrParaPagina(novo[de], rolar: true);
        Avisar($"Folha {de + 1} agora é a folha {novo[de] + 1}", desfazer: true);
    }
}
