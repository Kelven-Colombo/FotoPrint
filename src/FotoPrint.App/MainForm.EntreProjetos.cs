using FotoPrint.Core;

namespace FotoPrint.App;

/// <summary>Uma foto (ou peça da folha) a caminho de outro projeto, com a aparência que tinha na folha de onde saiu.</summary>
/// <param name="Moldura">Lugar e tamanho na folha de origem; null = não veio de uma folha só (entra pela lista).</param>
sealed record PecaLevada(ItemImagem Item, int Copias, Retangulo? Moldura, double Giro, Encaixe Encaixe, int Rotacao, bool Redonda);

/// <summary>
/// Fotos copiadas ou arrastadas de uma aba para outra (28/12/2026). É um retrato: mexer na origem depois não muda o que
/// vai ser colado. As imagens reduzidas são as da aba de origem até ela fechar (<see cref="SoltarDaOrigem"/>).
/// </summary>
sealed class PecasLevadas(MainForm origem, List<PecaLevada> pecas, double papelL, double papelA)
{
    public MainForm? Origem { get; private set; } = origem;
    public string NomeOrigem { get; } = origem.TituloAba;
    public List<PecaLevada> Pecas { get; private set; } = pecas;
    public (double L, double A) Papel { get; } = (papelL, papelA);
    public int Total => Pecas.Sum(p => p.Copias);

    /// <summary>A aba de origem vai fechar e descartar as imagens dela: fica com cópias próprias.</summary>
    public void SoltarDaOrigem()
    {
        var proprias = Pecas.Select(p => p.Item).Distinct().ToDictionary(i => i, i => i.CriarCopia(independente: true));
        Pecas = Pecas.Select(p => p with { Item = proprias[p.Item] }).ToList();
        Origem = null;
    }
}

sealed partial class MainForm
{
    // ---------------- De um projeto (aba) para outro: copiar, mover e arrastar ----------------

    /// <summary>O último Ctrl+C / Ctrl+X de peças, de qualquer aba.</summary>
    private static PecasLevadas? _levadas;

    /// <summary>Fotos prontas para ir: o retrato delas e como tirá-las daqui (quando é para mover).</summary>
    private sealed record Carga(MainForm Origem, PecasLevadas Pecas, Action Tirar, bool Travada);

    private static bool Copiando => (ModifierKeys & Keys.Control) != 0;

    private static string Fotos(int n) => n == 1 ? "1 foto" : $"{n} fotos";

    /// <summary>Retrato das peças da folha ativa, com o lugar de cada uma.</summary>
    private PecasLevadas Retratar(IReadOnlyList<int> indices) =>
        !_modoPoster && PodeMexerEntreFolhas(avisar: false) && _paginas.Count > 0
            ? RetratarPecas(indices.Order().Select(i => (FolhaAtivaValida, i)))
            : RetratarFotos(PecasPorFoto(indices));

    /// <summary>Retrato de fotos inteiras (com as cópias). Todas numa folha só: vai também o lugar de cada peça.</summary>
    private PecasLevadas Retratar(IReadOnlyCollection<ItemImagem> fotos)
    {
        if (!_modoPoster && PodeMexerEntreFolhas(avisar: false))
        {
            var lugares = _paginas.SelectMany((pg, p) => pg.Select((item, i) => (item, p, i))).Where(t => fotos.Contains(t.item)).ToList();
            if (lugares.Count > 0 && lugares.All(t => t.p == lugares[0].p) && fotos.All(f => lugares.Any(t => t.item == f)))
                return RetratarPecas(lugares.Select(t => (t.p, t.i)));
        }
        return RetratarFotos(_itens.Where(fotos.Contains).Select(i => (i, i.Copias)));
    }

    private PecasLevadas RetratarFotos(IEnumerable<(ItemImagem Item, int Copias)> fotos) =>
        new(this, fotos.Select(f => new PecaLevada(f.Item.CriarCopia(), f.Copias, null, 0, f.Item.EncaixeCom(_presetEfetivo.Encaixe), f.Item.Rotacao, false)).ToList(),
            _layout.Papel.LarguraMm, _layout.Papel.AlturaMm);

    private PecasLevadas RetratarPecas(IEnumerable<(int Pagina, int Indice)> pecas)
    {
        var retratos = new Dictionary<ItemImagem, ItemImagem>();
        var preset = _presetEfetivo;
        var lista = new List<PecaLevada>();
        foreach (var (p, i) in pecas)
        {
            var (celulas, giros) = (CelulasDaPagina(p), GiroDasPecas(p));
            if (i < 0 || i >= _paginas[p].Count || i >= celulas.Count) continue;
            var item = _paginas[p][i];
            if (!retratos.TryGetValue(item, out var retrato))
            {
                retratos[item] = retrato = item.CriarCopia();
                retrato.Grupo = item.GrupoNaFolha;
            }
            var encaixe = item.EncaixeCom(preset.Encaixe);
            // O giro automático do tamanho pronto vira giro da foto (numa folha livre ela não deita sozinha).
            var (_, rotacao) = EncaixeImagem.CalcularComRotacao(item.LarguraPx, item.AlturaPx, celulas[i], encaixe,
                preset.GirarImagemAuto, item.Rotacao, item.DeslocX, item.DeslocY);
            lista.Add(new(retrato, 1, celulas[i], giros != null && i < giros.Count ? giros[i] : 0, encaixe, rotacao, preset.Formato == Formato.Circulo));
        }
        return new(this, lista, _layout.Papel.LarguraMm, _layout.Papel.AlturaMm);
    }

    /// <summary>
    /// O que vai para o outro projeto: a linha da lista que está na mão (com as outras escolhidas, se ela for uma delas),
    /// as fotos escolhidas em várias folhas ou as peças selecionadas na folha.
    /// </summary>
    private Carga? PrepararCarga(ItemImagem? linha = null)
    {
        bool espalhadas = EscolhidasForaDaFolha;
        if (linha != null || espalhadas)
        {
            HashSet<ItemImagem> fotos = linha != null && !_escolhidas.Contains(linha) ? [linha] : [.. _escolhidas];
            fotos.IntersectWith(_itens);
            if (fotos.Count == 0) return null;
            return new(this, Retratar(fotos), () => TirarFotos(fotos), ModoLivreElementos && fotos.Any(f => f.BloqueadaNaFolha));
        }
        var indices = _preview.Selecionadas.ToList();
        if (indices.Count == 0) return null;
        var pecas = Retratar(indices);
        return pecas.Pecas.Count == 0 ? null : new(this, pecas, () => RemoverSelecao(indices), TemTravada(indices));
    }

    private void TirarFotos(HashSet<ItemImagem> fotos)
    {
        _preview.CancelarRecorte();
        _preview.LimparSelecao();
        _escolhidas.Clear();
        _itens.RemoveAll(fotos.Contains);
        RecriarLinhas();
        Recalcular();
    }

    /// <summary>Leva as fotos para a aba <paramref name="destino"/> (null = projeto novo) e vai para ela.</summary>
    private static void Levar(Carga carga, MainForm? destino, bool copiar, (int Folha, PointF Mm)? ponto = null)
    {
        if (!copiar && carga.Travada)
        {
            carga.Origem.Avisar("Há foto travada 🔒  ·  destrave para mover, ou leve uma cópia (Ctrl)", ms: 5000);
            return;
        }
        if (destino == null)
        {
            destino = Janelas.Atual.NovaJanela(null, carga.Origem);
            destino._pularInicio = true;
        }
        else Janelas.Atual.MostrarAba(destino);
        // Primeiro entra no destino; só depois sai da origem (um erro no caminho não perde foto).
        destino.ReceberPecas(carga.Pecas, ponto);
        int n = carga.Pecas.Total;
        string fim = n == 1 ? "" : "s";
        if (!copiar)
        {
            carga.Tirar();
            carga.Origem.Avisar($"{Fotos(n)} movida{fim} para \"{destino.TituloAba}\"", desfazer: true);
        }
        destino.Avisar($"{Fotos(n)} {(copiar ? "copiada" : "movida")}{fim} de \"{carga.Pecas.NomeOrigem}\"", desfazer: copiar);
    }

    /// <summary>
    /// Fotos de outro projeto entram neste. Vindo de uma folha só, ficam no mesmo lugar e tamanho (ou em volta do
    /// <paramref name="ponto"/>), dentro do papel daqui; num tamanho pronto, seguem a grade. Um passo do Ctrl+Z.
    /// </summary>
    private void ReceberPecas(PecasLevadas levadas, (int Folha, PointF Mm)? ponto)
    {
        if (levadas.Pecas.Count == 0) return;
        EsconderInicio();
        _preview.CancelarRecorte();
        var (copiadas, posicoes) = (_copiadas, _posicoesCopiadas);
        _historicoSuspenso++;
        try
        {
            bool temLugar = levadas.Pecas.All(p => p.Moldura != null);
            // Projeto vazio no Livre: abre a primeira folha, para as peças ficarem onde estavam.
            if (temLugar && _itens.Count == 0 && _folhasEmBranco.Count == 0 && ModoLivreElementos && !_montandoPoster)
            {
                _folhasEmBranco.Add(0);
                Recalcular();
            }
            double escala = 1;
            List<(Retangulo Moldura, double Giro)> lugares = temLugar ? NoPapelDaqui(levadas, out escala) : [];
            var novas = new List<(ItemImagem Item, int Copias)>();
            var grupos = new List<int>();
            var feitas = new Dictionary<(ItemImagem, double, double), ItemImagem>();
            var donas = new Dictionary<ItemImagem, ItemImagem>(); // uma imagem própria por foto; as repetidas dividem
            for (int k = 0; k < levadas.Pecas.Count; k++)
            {
                var p = levadas.Pecas[k];
                var chave = temLugar ? (p.Item, Math.Round(lugares[k].Moldura.Largura, 2), Math.Round(lugares[k].Moldura.Altura, 2)) : (p.Item, 0, 0);
                if (!feitas.TryGetValue(chave, out var nova))
                {
                    if (donas.TryGetValue(p.Item, out var dona)) nova = dona.CriarCopia();
                    else donas[p.Item] = nova = p.Item.CriarCopia(independente: true);
                    feitas[chave] = nova;
                    _todasAsFotos.Add(nova);
                    nova.Copias = 0;
                    nova.ProntaLarguraMm = nova.ProntaAlturaMm = 0; // a medida própria era do tamanho escolhido lá
                    if (temLugar && _soltas) VestirComoEstava(nova, p, lugares[k].Moldura, escala);
                }
                nova.Copias += p.Copias;
                novas.Add((nova, p.Copias));
                grupos.Add(p.Item.Grupo);
            }

            var unicas = novas.Select(n => n.Item).Distinct().ToList();
            // Uma foto solta em cima de uma moldura vazia entra nela.
            if (ponto is var (fv, mv) && unicas.Count == 1 && !unicas[0].Vazia && MolduraVaziaEm(fv, mv) is { } vazia)
            {
                PreencherMoldura(vazia, unicas[0]);
                return;
            }
            bool posterVazio = _montandoPoster && _itens.Count == 0;
            bool naFolha = false;
            if (!posterVazio && (temLugar || ponto != null))
            {
                (_copiadas, _posicoesCopiadas) = (novas, lugares);
                if (ponto is var (folha, mm)) { _paginaAtual = folha; _pontoColar = mm; }
                naFolha = ColarNaFolhaAtiva();
                if (naFolha) RefazerGrupos(grupos);
            }
            if (naFolha) return;
            // Pela lista: frente e verso, pôster automático, "Multiplicar a lista" ou fotos vindas de várias folhas.
            foreach (var u in unicas) u.Copias = Math.Clamp(novas.Where(n => n.Item == u).Sum(n => n.Copias), 1, 999);
            _itens.AddRange(unicas);
            RecriarLinhas();
            Recalcular();
            int pagina = _modoPoster ? -1 : _paginas.FindIndex(pg => pg.Any(unicas.Contains));
            if (pagina >= 0) IrParaPagina(pagina, rolar: true);
        }
        finally
        {
            (_copiadas, _posicoesCopiadas) = (copiadas, posicoes);
            _pontoColar = null;
            _historicoSuspenso--;
            RegistrarEstado();
        }
    }

    /// <summary>
    /// Os lugares da folha de origem, no papel daqui. Papel igual: os mesmos. Papel diferente: o grupo encolhe se não
    /// couber na área útil e entra inteiro nela, sem desmanchar a formação.
    /// </summary>
    private List<(Retangulo Moldura, double Giro)> NoPapelDaqui(PecasLevadas levadas, out double escala)
    {
        var lugares = levadas.Pecas.Select(p => (p.Moldura!.Value, p.Giro)).ToList();
        escala = 1;
        if (Math.Abs(levadas.Papel.L - _layout.Papel.LarguraMm) < 0.1 && Math.Abs(levadas.Papel.A - _layout.Papel.AlturaMm) < 0.1) return lugares;
        var area = _layout.AreaUtil;
        var caixa = EdicaoPagina.Envolvente(lugares.Select(l => EdicaoPagina.EnvolventeGirado(l.Value, l.Giro)).ToList());
        double s = escala = Math.Min(1, Math.Min(area.Largura / caixa.Largura, area.Altura / caixa.Altura));
        var destino = EdicaoPagina.Mover(caixa with { Largura = caixa.Largura * s, Altura = caixa.Altura * s }, 0, 0, area);
        return lugares.Select(l => (new Retangulo(destino.X + (l.Value.X - caixa.X) * s, destino.Y + (l.Value.Y - caixa.Y) * s,
            l.Value.Largura * s, l.Value.Altura * s), l.Giro)).ToList();
    }

    /// <summary>Folha montada peça a peça: a foto fica com o tamanho, o encaixe e a forma que tinha na folha de origem.</summary>
    private void VestirComoEstava(ItemImagem nova, PecaLevada p, Retangulo moldura, double escala)
    {
        GravarMolduraFixa(nova, moldura);
        nova.Rotacao = p.Rotacao;
        nova.EncaixeProprio = p.Encaixe == (_swCortar.Checked ? Encaixe.Preencher : Encaixe.Ajustar) ? null : p.Encaixe;
        if (p.Redonda) nova.Arredondar = 1;
        if (escala == 1) return;
        nova.TracadoMm *= escala;
        if (nova.MolduraEstilo is { } m)
            nova.MolduraEstilo = m with { BordaMm = m.BordaMm * escala, EspacoMm = m.EspacoMm * escala, BaseMm = m.BaseMm * escala };
    }

    /// <summary>As peças que eram um grupo lá continuam um grupo aqui (com número novo).</summary>
    private void RefazerGrupos(List<int> grupos)
    {
        if (grupos.All(g => g == 0) || _itens.Count < grupos.Count) return;
        var coladas = _itens.TakeLast(grupos.Count).ToList();
        if (!coladas.All(c => c.Fixa)) return;
        int proximo = _itens.Max(i => i.Grupo) + 1;
        var novos = new Dictionary<int, int>();
        for (int k = 0; k < coladas.Count; k++)
        {
            if (grupos[k] == 0) continue;
            if (!novos.TryGetValue(grupos[k], out int g)) novos[grupos[k]] = g = proximo++;
            coladas[k].Grupo = g;
        }
        Recalcular();
        SelecionarItensNaFolha(coladas);
    }

    // ---- Menu ----

    /// <summary>"Levar para outro projeto ▸": copiar ou mover para cada aba aberta, ou para um projeto novo.</summary>
    private void MenuOutroProjeto(MenuCanva m, ItemImagem? linha = null)
    {
        if (Janelas.Atual == null) return;
        var sub = m.Sub("➜", "Levar para outro projeto");
        var outras = Janelas.Atual.Todas.Where(j => j != this && !j.IsDisposed && !j.AbaVazia).ToList();
        foreach (bool copiar in new[] { true, false })
        {
            string verbo = copiar ? "Copiar para" : "Mover para";
            foreach (var destino in outras.Cast<MainForm?>().Append(null))
                m.Item(copiar ? "⧉" : "➜", destino == null ? $"{verbo} um projeto novo" : $"{verbo} \"{destino.TituloAba}\"", () =>
                {
                    if (PrepararCarga(linha) is { } carga) Levar(carga, destino, copiar);
                }, em: sub);
            if (copiar) m.Linha(sub);
        }
    }

    /// <summary>A mesma escolha, aberta pela busca (Ctrl+K).</summary>
    private void MostrarMenuOutroProjeto()
    {
        var m = new MenuCanva();
        MenuOutroProjeto(m);
        if (m.Menu.Items.Count == 0) return;
        MostrarMenu(m.Pronto(), _preview, new Point(_preview.Width / 2, Tema.E(60)));
    }

    // ---- Arrastar até a aba ----
    //
    // 1. Ainda na aba de origem, o arraste comum (peça da folha ou linha da lista) passa pela faixa de abas: a aba sob o
    //    mouse acende. Soltar ali já leva. 2. Parar um instante em cima abre a aba, com as fotos na mão
    //    (_cargaNaMao, nesta altura já na MainForm de destino), para soltar no ponto certo da folha.

    private const int EsperaParaAbrirAba = 600;
    private FantasmaLevado? _fantasma;
    private int _abaAlvo = -1;
    private ItemImagem? _linhaNaMao;
    private Carga? _cargaNaMao;
    private System.Windows.Forms.Timer? _relogioAba;
    /// <summary>As posições à mão como estavam antes do arraste (levar para outra aba não mexe na folha).</summary>
    private Dictionary<(int Pagina, int Indice), Retangulo> _ajustesAntesDoArraste = [];

    private void LigarArrasteEntreAbas()
    {
        _preview.EdicaoIniciada += () => _ajustesAntesDoArraste = new(_ajustes);
        _preview.ArrastouPara = tela => SobreAsAbas(tela, null);
        _preview.SoltouFora = () => SoltarNaAba();
        _abas.MoveuLevando += MoverCarga;
        _abas.SoltouLevando += SoltarCarga;
        _abas.PerdeuLevando += CancelarCarga;
    }

    private static string? NomeDoAlvo(int alvo) =>
        alvo < 0 || Janelas.Atual == null ? null : alvo < Janelas.Atual.Todas.Count ? $"\"{Janelas.Atual.Todas[alvo].TituloAba}\"" : "um projeto novo";

    /// <summary>Arrastando na aba de origem: True = o mouse está em cima de outra aba (ou do ＋).</summary>
    private bool SobreAsAbas(Point tela, ItemImagem? linha)
    {
        int alvo = _abas.AlvoEm(tela);
        if (alvo < 0) { SairDasAbas(); return false; }
        if (_fantasma == null)
        {
            var fotos = linha != null ? (_escolhidas.Contains(linha) ? [.. _escolhidas] : new HashSet<ItemImagem> { linha }) : null;
            var primeira = linha ?? _preview.Selecionadas.Select(i => _preview.Pecas[i]).FirstOrDefault();
            _fantasma = new FantasmaLevado(primeira?.ObterMiniatura(), fotos?.Sum(f => f.Copias) ?? _preview.Selecionadas.Count);
        }
        _linhaNaMao = linha;
        MarcarAlvo(alvo);
        _fantasma.Seguir(tela, (Copiando ? "Copiar para " : "Mover para ") + NomeDoAlvo(alvo) + (Copiando ? "" : "  ·  Ctrl copia"));
        return true;
    }

    /// <summary>Acende a aba e começa a contar para abri-la (o ＋ só recebe ao soltar).</summary>
    private void MarcarAlvo(int alvo)
    {
        if (alvo == _abaAlvo) return;
        _abaAlvo = alvo;
        _abas.Alvo = alvo;
        if (_relogioAba == null)
        {
            _relogioAba = new System.Windows.Forms.Timer { Interval = EsperaParaAbrirAba };
            _relogioAba.Tick += (_, _) => AbrirAbaComCarga();
            FormClosed += (_, _) => _relogioAba.Dispose();
        }
        _relogioAba.Stop();
        if (alvo >= 0 && alvo < Janelas.Atual.Todas.Count) _relogioAba.Start();
    }

    private void SairDasAbas(bool guardarFantasma = false)
    {
        if (_abaAlvo >= 0) MarcarAlvo(-1);
        if (guardarFantasma) return;
        _fantasma?.Dispose();
        _fantasma = null;
    }

    /// <summary>Soltou o botão com o mouse em cima de outra aba.</summary>
    private bool SoltarNaAba()
    {
        if (_abaAlvo < 0) return false;
        int alvo = _abaAlvo;
        bool copiar = Copiando;
        var linha = _linhaNaMao;
        SairDasAbas();
        DesistirDoArraste();
        BeginInvoke(() => { if (PrepararCarga(linha) is { } carga) Levar(carga, AbaNumero(alvo), copiar); });
        return true;
    }

    private static MainForm? AbaNumero(int alvo) => alvo < Janelas.Atual.Todas.Count ? Janelas.Atual.Todas[alvo] : null;

    /// <summary>Esc com as fotos em cima de outra aba: larga tudo (tirar o mouse de quem o segura encerra o arraste da linha).</summary>
    private void LargarNaAba()
    {
        SairDasAbas();
        DesistirDoArraste();
        _arrasteLista?.Cancelar();
        _abas.Capture = true;
        _abas.Capture = false;
    }

    /// <summary>As peças voltam para onde estavam na folha de origem.</summary>
    private void DesistirDoArraste()
    {
        if (!_preview.DesistirDoArraste()) return;
        _ajustes.Clear();
        foreach (var (chave, r) in _ajustesAntesDoArraste) _ajustes[chave] = r;
        AtualizarCelulasPreview();
        _preview.Invalidate();
    }

    /// <summary>Parou em cima da aba: ela abre e as fotos continuam na mão, agora nela.</summary>
    private void AbrirAbaComCarga()
    {
        _relogioAba?.Stop();
        if (_abaAlvo >= 0 && AbaNumero(_abaAlvo) is { } destino && (MouseButtons & MouseButtons.Left) != 0) LevarNaMao(destino);
    }

    private void LevarNaMao(MainForm destino)
    {
        var fantasma = _fantasma;
        SairDasAbas(guardarFantasma: true);
        _fantasma = null;
        var carga = _cargaNaMao;
        if (carga != null) { _cargaNaMao = null; _abas.Levando = false; _preview.MostrarFotoChegando(-1, null); }
        else
        {
            _arrasteLista?.Cancelar();
            DesistirDoArraste();
            carga = PrepararCarga(_linhaNaMao);
        }
        if (carga == null) { fantasma?.Dispose(); return; }
        Janelas.Atual.MostrarAba(destino);
        destino._cargaNaMao = carga;
        destino._fantasma = fantasma;
        destino._abas.Levando = true;
        destino.MoverCarga(Cursor.Position);
    }

    /// <summary>Onde as fotos na mão cairiam se fossem soltas agora (null = fora das folhas).</summary>
    private (int Folha, PointF Mm)? PontoDaCarga(Point tela)
    {
        var p = _preview.PointToClient(tela);
        return InicioAberto || _modoPoster || !_preview.Visible || !_preview.ClientRectangle.Contains(p) ? null : _preview.PontoNaFolha(p);
    }

    private void MoverCarga(Point tela)
    {
        if (_cargaNaMao is not { } carga) return;
        int alvo = _abas.AlvoEm(tela);
        MarcarAlvo(alvo);
        var ponto = alvo < 0 && carga.Origem != this ? PontoDaCarga(tela) : null;
        if (ponto is var (folha, mm))
        {
            double l, a;
            if (carga.Pecas.Pecas.All(p => p.Moldura != null))
            {
                var caixa = EdicaoPagina.Envolvente(NoPapelDaqui(carga.Pecas, out _).Select(x => EdicaoPagina.EnvolventeGirado(x.Moldura, x.Giro)).ToList());
                (l, a) = (caixa.Largura, caixa.Altura);
            }
            else (l, a) = TamanhoNaFolha(carga.Pecas.Pecas[0].Item);
            (l, a) = MotorLivre.CaberNaArea(l, a, _layout.AreaUtil);
            _preview.MostrarFotoChegando(folha, new Retangulo(mm.X - l / 2, mm.Y - a / 2, l, a));
        }
        else _preview.MostrarFotoChegando(-1, null);
        string verbo = Copiando ? "Copiar" : "Mover";
        _fantasma?.Seguir(tela, alvo >= 0 ? $"{verbo} para {NomeDoAlvo(alvo)}"
            : carga.Origem == this ? "Soltar aqui não muda nada"
            : verbo + " para cá" + (Copiando ? "" : "  ·  Ctrl copia"));
    }

    private void SoltarCarga(Point tela)
    {
        if (_cargaNaMao is not { } carga) return;
        int alvo = _abas.AlvoEm(tela);
        bool copiar = Copiando;
        var ponto = alvo < 0 ? PontoDaCarga(tela) : null;
        bool foraDaJanela = !Bounds.Contains(tela);
        CancelarCarga();
        var destino = alvo >= 0 ? AbaNumero(alvo) : this;
        if (alvo < 0 && foraDaJanela || destino == carga.Origem) return;
        BeginInvoke(() => Levar(carga, destino, copiar, ponto));
    }

    /// <summary>Esc, ou perdeu o mouse: nada muda em nenhum dos dois projetos.</summary>
    private void CancelarCarga()
    {
        _cargaNaMao = null;
        _abas.Levando = false;
        _preview.MostrarFotoChegando(-1, null);
        SairDasAbas();
    }
}
