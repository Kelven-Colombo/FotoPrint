using FotoPrint.Core;

namespace FotoPrint.App;

sealed partial class MainForm
{
    // ---------------- Entre folhas (arrastar / recortar e colar) ----------------

    /// <summary>Mover entre folhas mexe na ordem das peças uma a uma: com multiplicador, cada cópia vira várias.</summary>
    private bool PodeMexerEntreFolhas(bool avisar)
    {
        string? motivo = _frenteVerso ? "No frente e verso as peças ficam presas ao par (frente e verso)."
            : _multiplicador.Value > 1 ? "Com o \"Multiplicar a lista\" acima de ×1, cada cópia vira várias peças.\nVolte para ×1 para levar peças de uma folha para outra."
            : null;
        if (motivo != null && avisar) Avisar(motivo.Replace('\n', ' '), ms: 6000);
        return motivo == null;
    }

    /// <summary>
    /// Refaz a lista a partir da fila de peças (uma entrada por peça, na ordem): peças seguidas da mesma foto voltam
    /// a ser uma linha com N cópias.
    /// </summary>
    private void ListaPelaFila(List<ItemImagem> fila)
    {
        _itens.Clear();
        foreach (var (item, copias) in Fila.Compactar(fila, i => i.CriarCopia()))
        {
            item.Copias = copias;
            _itens.Add(item);
        }
    }

    /// <summary>Peças da folha ativa soltas noutra folha (arrastando, como no Canva).</summary>
    private void MoverEntreFolhas(IReadOnlyList<int> indices, int destino, IReadOnlyList<Retangulo> molduras)
    {
        int origem = _paginaAtual;
        // Modo livre aceita uma folha a mais (nova, no fim: "Enviar para a folha" → "Nova folha").
        if (origem < 0 || origem >= _paginas.Count || destino < 0 || destino > _paginas.Count
            || (destino == _paginas.Count && !_soltas)) return;
        var validos = indices.Select((i, k) => (i, k)).Where(t => t.i >= 0 && t.i < _paginas[origem].Count).ToList();
        if (validos.Count == 0 || !PodeMexerEntreFolhas(avisar: true)) { Recalcular(); return; }

        if (!_soltas)
        {
            // Tamanho pronto (grade): a foto entra na casa onde foi solta e as outras andam uma casa.
            int porFolha = Math.Max(1, _layout.PorFolha);
            var centro = molduras[validos[0].k];
            double cx = centro.X + centro.Largura / 2, cy = centro.Y + centro.Altura / 2;
            var casas = _layout.Celulas;
            int casa = Enumerable.Range(0, casas.Count).MinBy(c =>
                Math.Pow(casas[c].X + casas[c].Largura / 2 - cx, 2) + Math.Pow(casas[c].Y + casas[c].Altura / 2 - cy, 2));
            var fila = Fila.Montar(_itens.Select(i => (i, i.Copias)), 1);
            var globais = validos.Select(t => origem * porFolha + t.i).Where(g => g < fila.Count).OrderBy(g => g).ToList();
            var movidas = globais.Select(g => fila[g]).ToList();
            for (int k = globais.Count - 1; k >= 0; k--) fila.RemoveAt(globais[k]);
            int alvo = Math.Min(destino * porFolha + casa, fila.Count);
            fila.InsertRange(alvo, movidas);
            ListaPelaFila(fila);
            RecriarLinhas();
            _paginaAtual = alvo / porFolha;
            Recalcular();
            return;
        }

        // Modo livre: as folhas viram "manuais" (cada peça fica onde está) e as levadas ficam onde foram soltas.
        var mapa = FixarTodasAsFolhas();
        var area = _layout.AreaUtil;
        var levadas = validos.Select(t => mapa[(origem, t.i)]).ToHashSet();
        var ocupadas = _itens.Where(i => i.FolhaFixa == destino && !levadas.Contains(i))
            .Select(i => EdicaoPagina.EnvolventeGirado(i.MolduraFixa, i.GiroFixo)).ToList();
        ItemImagem? primeira = null;
        foreach (var (i, k) in validos)
        {
            var item = mapa[(origem, i)];
            var moldura = molduras[k];
            var caixa = EdicaoPagina.EnvolventeGirado(moldura, item.GiroFixo);
            if (EdicaoPagina.LugarLivre(caixa, area, ocupadas) is Retangulo livre)
            {
                moldura = moldura with { X = moldura.X + livre.X - caixa.X, Y = moldura.Y + livre.Y - caixa.Y };
                caixa = livre;
            }
            ocupadas.Add(caixa);
            item.FolhaFixa = destino;
            item.MolduraFixa = moldura;
            primeira ??= item;
            // Na lista, vai para o fim (fica por cima das outras peças da folha).
            _itens.Remove(item);
            _itens.Add(item);
        }
        RecriarLinhas();
        Recalcular();
        // A folha de origem pode ter sumido (ficou vazia): procura onde a peça foi parar.
        int nova = _paginas.FindIndex(p => p.Contains(primeira!));
        if (nova >= 0) IrParaPagina(nova);
    }

    /// <summary>
    /// Modo livre: deixa todas as folhas "manuais" do jeito que estão na tela (com os ajustes à mão e os giros).
    /// Cada peça vira uma entrada fixa na lista. Devolve (folha, índice na folha) → entrada da peça.
    /// </summary>
    private Dictionary<(int Pagina, int Indice), ItemImagem> FixarTodasAsFolhas()
    {
        var mapa = new Dictionary<(int, int), ItemImagem>();
        for (int p = 0; p < _paginas.Count; p++)
        {
            var pecas = _paginas[p];
            if (PaginaManual(p))
            {
                for (int c = 0; c < pecas.Count; c++) mapa[(p, c)] = pecas[c];
                continue;
            }
            var celulas = CelulasDaPagina(p);
            var giros = GiroDasPecas(p);
            for (int c = 0; c < pecas.Count && c < celulas.Count; c++)
            {
                var item = pecas[c];
                ItemImagem fixa;
                if (!item.Fixa && item.Copias == 1) fixa = item;
                else
                {
                    // Uma cópia sai para uma entrada só dela (as outras continuam onde estão).
                    item.Copias--;
                    fixa = item.CriarCopia();
                    fixa.Copias = 1;
                    _itens.Insert(_itens.IndexOf(item) + 1, fixa);
                }
                fixa.FolhaFixa = p;
                // Tamanho mudado à mão vira a medida da peça (no pronto, a medida própria; senão voltaria à da grade).
                GravarMolduraFixa(fixa, celulas[c]);
                fixa.GiroFixo = giros != null && c < giros.Count ? giros[c] : 0;
                mapa[(p, c)] = fixa;
            }
        }
        // Os ajustes à mão já estão nas peças fixas.
        _ajustes.Clear();
        _girosPeca.Clear();
        return mapa;
    }

    /// <summary>
    /// Ctrl+V de peças copiadas aqui: entram na folha ATIVA (no fim dela; numa folha manual, no lugar de onde
    /// vieram ou no espaço livre mais perto). False = não deu (frente e verso, pôster, multiplicador): soma cópias.
    /// </summary>
    private bool ColarNaFolhaAtiva()
    {
        if (_modoPoster || _copiadas.Count == 0 || _paginas.Count == 0 || !PodeMexerEntreFolhas(avisar: false)) return false;
        int pagina = Math.Clamp(_paginaAtual, 0, _paginas.Count - 1);
        var novas = _copiadas.SelectMany(c => Enumerable.Repeat(c.Item, Math.Max(0, c.Copias))).ToList();
        if (novas.Count == 0) return false;

        bool manual = PaginaManual(pagina);
        // Como no Canva: colar não rearruma nada. As folhas ficam manuais (cada peça onde está) e as coladas entram
        // na folha ativa, no lugar de onde vieram (ou onde a foto foi solta / no meio da folha).
        if (_soltas && !manual)
        {
            FixarTodasAsFolhas();
            manual = true;
        }
        var coladas = new List<ItemImagem>();
        if (manual)
        {
            var area = _layout.AreaUtil;
            var usadas = new HashSet<ItemImagem>(_itens);
            var ocupadas = _itens.Where(i => i.Fixa && i.FolhaFixa == pagina)
                .Select(i => EdicaoPagina.EnvolventeGirado(i.MolduraFixa, i.GiroFixo)).ToList();
            // Colar num ponto (botão direito no papel): o grupo copiado vai junto para lá, sem desmanchar a formação.
            double gdx = 0, gdy = 0;
            if (_pontoColar is PointF alvo && _posicoesCopiadas.Count > 0)
            {
                var caixas = _posicoesCopiadas.Select(p => EdicaoPagina.EnvolventeGirado(p.Moldura, p.Giro)).ToList();
                double x0 = caixas.Min(c => c.X), y0 = caixas.Min(c => c.Y);
                double x1 = caixas.Max(c => c.Direita), y1 = caixas.Max(c => c.Inferior);
                var grupo = EdicaoPagina.Mover(new Retangulo(alvo.X - (x1 - x0) / 2, alvo.Y - (y1 - y0) / 2, x1 - x0, y1 - y0), 0, 0, area);
                (gdx, gdy) = (grupo.X - x0, grupo.Y - y0);
            }
            for (int k = 0; k < novas.Count; k++)
            {
                var origem = novas[k];
                var (l, a) = MotorLivre.CaberNaArea(TamanhoNaFolha(origem).Largura, TamanhoNaFolha(origem).Altura, area);
                // Sem lugar guardado (foto de fora): no ponto onde foi solta, ou no meio da folha, como no Canva.
                double cx = _pontoColar?.X ?? area.X + area.Largura / 2, cy = _pontoColar?.Y ?? area.Y + area.Altura / 2;
                var (moldura, giro) = k < _posicoesCopiadas.Count ? _posicoesCopiadas[k]
                    : (EdicaoPagina.Mover(new Retangulo(cx - l / 2, cy - a / 2, l, a), 0, 0, area), 0d);
                if (k < _posicoesCopiadas.Count) moldura = moldura with { X = moldura.X + gdx, Y = moldura.Y + gdy };
                var caixa = EdicaoPagina.EnvolventeGirado(moldura, giro);
                if (_preview.PermitirSobrepor)
                {
                    // Colar em cima de uma peça igual (mesmo lugar): desce um pouco, para dar para ver as duas.
                    for (int t = 0; t < 30 && ocupadas.Any(o => Math.Abs(o.X - caixa.X) < 0.5 && Math.Abs(o.Y - caixa.Y) < 0.5); t++)
                    {
                        var (dx, dy) = DeslocamentoCopia(caixa, area);
                        moldura = moldura with { X = moldura.X + dx, Y = moldura.Y + dy };
                        caixa = caixa with { X = caixa.X + dx, Y = caixa.Y + dy };
                    }
                }
                else if (EdicaoPagina.LugarLivre(caixa, area, ocupadas) is Retangulo livre)
                {
                    moldura = moldura with { X = moldura.X + livre.X - caixa.X, Y = moldura.Y + livre.Y - caixa.Y };
                    caixa = livre;
                }
                ocupadas.Add(caixa);
                // Foto que não está na lista (colada de fora, ou recortada com Ctrl+X) entra ela mesma na 1ª vez.
                var nova = usadas.Add(origem) ? origem : origem.CriarCopia();
                nova.Copias = 1;
                nova.FolhaFixa = pagina;
                nova.MolduraFixa = moldura;
                nova.GiroFixo = giro;
                _itens.Add(nova);
                coladas.Add(nova);
            }
        }
        else
        {
            // Grade ou modo livre automático: entram logo depois da última peça da folha ativa.
            var fila = Fila.Montar(_itens.Select(i => (i, i.Copias)), 1);
            int antes = _paginas.Take(pagina + 1).Sum(p => p.Count);
            fila.InsertRange(Math.Min(antes, fila.Count), novas);
            ListaPelaFila(fila);
        }
        RecriarLinhas();
        Recalcular();
        SelecionarItensNaFolha(coladas); // o que foi colado fica selecionado, como no Canva
        return true;
    }

    /// <summary>Ponto (mm) onde fotos soltas na folha devem ficar (arrastar arquivos para a prévia); null = meio da folha.</summary>
    private PointF? _pontoColar;

    /// <summary>Quanto uma cópia anda em relação à original (5 mm para baixo e para a direita; para dentro, na borda).</summary>
    private static (double Dx, double Dy) DeslocamentoCopia(Retangulo caixa, Retangulo area)
    {
        const double passo = 5;
        double dx = caixa.Direita + passo <= area.Direita + 0.01 ? passo : caixa.X - passo >= area.X - 0.01 ? -passo : 0;
        double dy = caixa.Inferior + passo <= area.Inferior + 0.01 ? passo : caixa.Y - passo >= area.Y - 0.01 ? -passo : 0;
        return (dx, dy);
    }

    /// <summary>
    /// Terminou de mover/redimensionar/girar na folha. Nas folhas soltas, como no Canva, cada peça passa a guardar o
    /// próprio lugar e tamanho (as folhas ficam manuais): a medida da lista mostra o tamanho de verdade e nada mais
    /// se rearruma depois.
    /// </summary>
    private void AoConcluirEdicao()
    {
        PedirMiniaturas();
        int p = _paginaAtual;
        if (_esticadas is var (pe, esticadas, cortou) && pe == p)
        {
            _esticadas = null;
            MarcarEsticadas(p, esticadas, cortou);
            return;
        }
        _esticadas = null;
        bool mexida = _ajustes.Keys.Any(k => k.Pagina == p) || _girosPeca.Keys.Any(k => k.Pagina == p);
        if (!_soltas || _modoPoster || PaginaManual(p) || !mexida || !PodeMexerEntreFolhas(avisar: false))
        {
            RegistrarEstado();
            return;
        }
        var selecionadas = _preview.Selecionadas;
        var mapa = FixarTodasAsFolhas();
        var itens = selecionadas.Where(i => mapa.ContainsKey((p, i))).Select(i => mapa[(p, i)]).ToList();
        RecriarLinhas();
        Recalcular();
        SelecionarItensNaFolha(itens);
    }

    /// <summary>Peças esticadas pela alça do lado (folha, peça → giro da foto), esperando o fim da edição.</summary>
    private (int Pagina, IReadOnlyDictionary<int, int> Pecas, bool Cortou)? _esticadas;

    /// <summary>Corte seco da última esticada (peça, recorte, giro escolhido), vindo da prévia.</summary>
    private (int Indice, Retangulo Recorte, int Rotacao)? _corteSeco;

    /// <summary>
    /// Terminou de esticar: como no Word, a foto fica deformada (esticada até a peça). As folhas ficam manuais (cada
    /// peça uma entrada) para só aquelas peças mudarem; a foto não gira sozinha depois disso.
    /// </summary>
    /// <param name="cortar">Alça do lado sem Shift (Canva): a foto passa a ser CORTADA para preencher a peça, sem deformar.</param>
    private void MarcarEsticadas(int p, IReadOnlyDictionary<int, int> esticadas, bool cortar = false)
    {
        var selecionadas = _preview.Selecionadas;
        var mapa = PaginaManual(p) ? null : FixarTodasAsFolhas();
        ItemImagem? Peca(int i) => mapa != null ? mapa.GetValueOrDefault((p, i))
            : p < _paginas.Count && i < _paginas[p].Count ? _paginas[p][i] : null;
        foreach (var (i, rot) in esticadas)
        {
            if (Peca(i) is not { } item) continue;
            if (cortar)
            {
                var geral = _swCortar.Checked ? Encaixe.Preencher : Encaixe.Ajustar;
                // Corte seco (Canva): a foto ficou parada; a peça mostra só o pedaço que estava dentro dela.
                if (_corteSeco is { } seco && seco.Indice == i)
                {
                    item.Recorte = seco.Recorte;
                    item.Rotacao = seco.Rotacao;
                    item.DeslocX = item.DeslocY = 0;
                    if (ModoLivreElementos) item.ProporcaoTravada = false;
                    if (item.EncaixeCom(geral) == Encaixe.Esticar) continue; // esticada continua esticada, na mesma escala
                }
                item.EncaixeProprio = geral == Encaixe.Preencher ? null : Encaixe.Preencher;
                if (ModoLivreElementos) item.ProporcaoTravada = false;
                continue;
            }
            item.EncaixeProprio = Encaixe.Esticar;
            item.Rotacao = rot;
            item.DeslocX = item.DeslocY = 0;
            if (ModoLivreElementos) item.ProporcaoTravada = false;
        }
        var itens = selecionadas.Select(Peca).OfType<ItemImagem>().ToList();
        RecriarLinhas();
        Recalcular();
        SelecionarItensNaFolha(itens);
    }

    /// <summary>A linha da foto selecionada na folha fica à vista na lista.</summary>
    private void MostrarLinhaSelecionada()
    {
        var linha = _listaImagens.Controls.OfType<LinhaImagem>().FirstOrDefault(l => l.Selecionada);
        if (linha == null) return;
        var visivel = _listaImagens.ClientRectangle;
        if (linha.Top < 0 || linha.Bottom > visivel.Bottom) _listaImagens.ScrollControlIntoView(linha);
    }

    /// <summary>Clique numa foto da lista: vai até a folha dela e seleciona as peças dela ali (como as camadas do Canva).</summary>
    private void SelecionarFotoNaFolha(ItemImagem item)
    {
        if (_modoPoster) return;
        if (!EditandoPagina) _swEditar.Checked = true;
        SelecionarItensNaFolha([item]);
        _preview.Focus();
    }

    /// <summary>Última linha clicada sem Shift (ponto de partida do Shift + clique).</summary>
    private ItemImagem? _ancoraLista;

    /// <summary>
    /// Clique numa linha da lista de imagens, como numa lista do Windows (11/12/2026): sozinho seleciona só ela;
    /// Ctrl + clique soma/tira; Shift + clique pega da última clicada até esta. As peças são selecionadas na folha
    /// da foto clicada (seleção de várias vale numa folha por vez, como no Canva).
    /// </summary>
    private void CliqueNaLinha(ItemImagem item)
    {
        if (_modoPoster) return;
        if (!EditandoPagina) _swEditar.Checked = true;
        var mod = ModifierKeys;
        var pecas = _preview.Pecas;
        var atuais = _preview.Selecionadas.Where(i => i < pecas.Count).Select(i => pecas[i]).ToHashSet();
        HashSet<ItemImagem> alvo;
        if ((mod & Keys.Shift) != 0 && _ancoraLista != null && _itens.Contains(_ancoraLista) && _itens.Contains(item))
        {
            int a = _itens.IndexOf(_ancoraLista), b = _itens.IndexOf(item);
            alvo = _itens.Skip(Math.Min(a, b)).Take(Math.Abs(a - b) + 1).ToHashSet();
            if ((mod & Keys.Control) != 0) alvo.UnionWith(atuais);
        }
        else if ((mod & Keys.Control) != 0)
        {
            alvo = atuais;
            if (!alvo.Remove(item)) alvo.Add(item);
            _ancoraLista = item;
        }
        else
        {
            alvo = [item];
            _ancoraLista = item;
        }
        if (alvo.Count == 0) { _preview.LimparSelecao(); MarcarLinhasSelecionadas(); return; }
        // Folha: a da foto clicada (se ela ficou na seleção), senão a que já estava.
        int pagina = alvo.Contains(item) ? _paginas.FindIndex(pg => pg.Contains(item)) : -1;
        if (pagina < 0) pagina = _paginas.FindIndex(pg => pg.Any(alvo.Contains));
        if (pagina < 0) return;
        if (pagina != _paginaAtual) IrParaPagina(pagina, rolar: true);
        _preview.Selecionar(_paginas[pagina].Select((it, k) => (it, k)).Where(t => alvo.Contains(t.it)).Select(t => t.k));
        MarcarLinhasSelecionadas();
        if (alvo.Any(i => !_paginas[pagina].Contains(i) && _paginas.Any(pg => pg.Contains(i))))
            Avisar("Só as fotos desta folha entram juntas na seleção (como no Canva)", ms: 3500);
        _preview.Focus();
    }

    /// <summary>A lista acende as fotos que têm peça selecionada na folha.</summary>
    private void MarcarLinhasSelecionadas()
    {
        var pecas = _preview.Pecas;
        var selecionadas = _preview.Selecionadas.Where(i => i < pecas.Count).Select(i => pecas[i]).ToHashSet();
        foreach (var l in _listaImagens.Controls.OfType<LinhaImagem>()) l.Selecionada = selecionadas.Contains(l.Item);
    }

    /// <summary>Seleciona na prévia as peças destas entradas (na folha da primeira), indo até ela.</summary>
    private void SelecionarItensNaFolha(IReadOnlyCollection<ItemImagem> itens)
    {
        if (itens.Count == 0 || _modoPoster || !EditandoPagina) return;
        var conjunto = itens.ToHashSet();
        int pagina = _paginas.FindIndex(pg => pg.Any(conjunto.Contains));
        if (pagina < 0) return;
        if (pagina != _paginaAtual) IrParaPagina(pagina, rolar: true);
        _preview.Selecionar(_paginas[pagina].Select((it, k) => (it, k)).Where(t => conjunto.Contains(t.it)).Select(t => t.k));
        MarcarLinhasSelecionadas(); // a linha acende na hora, sem esperar a prévia repintar
    }

    /// <summary>
    /// Ctrl+D / Duplicar. Folhas soltas (livre, ou pronto com medida própria/folhas manuais): como no Canva, a cópia
    /// aparece logo ao lado da original (5 mm para baixo e para a direita), por cima, já selecionada, e nada mais se
    /// mexe. Grade dos tamanhos prontos: mais uma cópia, na casa seguinte.
    /// </summary>
    private void DuplicarSelecao(IReadOnlyList<int> indices)
    {
        if (!_soltas || _modoPoster || !PodeMexerEntreFolhas(avisar: false)) { DuplicarPecas(PecasPorFoto(indices)); return; }
        _preview.CancelarRecorte();
        int p = FolhaAtivaValida;
        var mapa = FixarTodasAsFolhas();
        var area = _layout.AreaUtil;
        var originais = indices.Order().Where(i => mapa.ContainsKey((p, i))).Select(i => mapa[(p, i)]).ToList();
        if (originais.Count == 0) { Recalcular(); return; }
        // O grupo anda junto (a formação não muda).
        Retangulo Caixa(IEnumerable<ItemImagem> its) =>
            EdicaoPagina.Envolvente(its.Select(o => EdicaoPagina.EnvolventeGirado(o.MolduraFixa, o.GiroFixo)).ToList());
        var envolvente = Caixa(originais);
        var (dx, dy) = DeslocamentoCopia(envolvente, area);
        // Como no Canva: duplicou, levou a cópia para outro lugar e duplicou de novo = a próxima cópia repete o
        // mesmo movimento (a distância entre a original e a cópia), para fazer fileiras com espaço igual.
        if (_ultimaDuplicacao is var (origens, copias) && copias.Count == originais.Count && copias.All(originais.Contains)
            && origens.All(o => _itens.Contains(o) && o.Fixa && o.FolhaFixa == p))
        {
            var antes = Caixa(origens);
            double mx = envolvente.X - antes.X, my = envolvente.Y - antes.Y;
            if (Math.Abs(mx) > 0.01 || Math.Abs(my) > 0.01)
            {
                var destino = EdicaoPagina.Mover(envolvente, mx, my, area);
                (dx, dy) = (destino.X - envolvente.X, destino.Y - envolvente.Y);
            }
        }
        var novos = new List<ItemImagem>();
        // Grupo duplicado vira um grupo novo (as cópias andam juntas, separadas das originais).
        var novosGrupos = new Dictionary<int, int>();
        int proximoGrupo = _itens.Max(i => i.Grupo) + 1;
        foreach (var orig in originais)
        {
            var copia = orig.CriarCopia();
            copia.Copias = 1;
            copia.FolhaFixa = p;
            copia.MolduraFixa = orig.MolduraFixa with { X = orig.MolduraFixa.X + dx, Y = orig.MolduraFixa.Y + dy };
            copia.GiroFixo = orig.GiroFixo;
            if (orig.Grupo != 0)
            {
                if (!novosGrupos.TryGetValue(orig.Grupo, out int g)) novosGrupos[orig.Grupo] = g = proximoGrupo++;
                copia.Grupo = g;
            }
            _itens.Add(copia);
            novos.Add(copia);
        }
        _ultimaDuplicacao = (originais, novos);
        RecriarLinhas();
        Recalcular();
        SelecionarItensNaFolha(novos);
    }

    /// <summary>Ctrl+G: as peças selecionadas viram um grupo (selecionam e se mexem juntas). As folhas ficam manuais.</summary>
    private void AgruparSelecao(IReadOnlyList<int> indices)
    {
        if (_modoPoster || indices.Count < 2 || !PodeMexerEntreFolhas(avisar: true)) return;
        _preview.CancelarRecorte();
        int p = FolhaAtivaValida;
        var mapa = FixarTodasAsFolhas();
        var itens = indices.Select(i => mapa.GetValueOrDefault((p, i))).OfType<ItemImagem>().ToList();
        if (itens.Count >= 2)
        {
            int novo = _itens.Max(i => i.Grupo) + 1;
            foreach (var it in itens) it.Grupo = novo;
        }
        RecriarLinhas();
        Recalcular();
        SelecionarItensNaFolha(itens);
    }

    /// <summary>Ctrl+Shift+G: desfaz os grupos das peças selecionadas (continuam selecionadas, cada uma solta).</summary>
    private void DesagruparSelecao(IReadOnlyList<int> indices)
    {
        var pecas = _preview.Pecas;
        var itens = indices.Where(i => i < pecas.Count).Select(i => pecas[i]).Where(i => i.Grupo != 0).ToList();
        if (itens.Count == 0) return;
        foreach (var it in itens) it.Grupo = 0;
        Recalcular();
        SelecionarItensNaFolha(itens);
    }

    /// <summary>Alguma das peças está travada (🔒).</summary>
    private bool TemTravada(IReadOnlyList<int> indices) =>
        indices.Any(_preview.Bloqueada);

    /// <summary>Travar só existe no modo livre (nos tamanhos prontos a grade arruma as peças sozinha).</summary>
    private bool PodeTravar => ModoLivreElementos && PodeMexerEntreFolhas(avisar: false);

    /// <summary>
    /// Travar / destravar (Alt+Shift+L, como no Canva). Travar deixa as folhas manuais (a posição fica guardada na peça).
    /// Se alguma estiver travada, destrava todas; senão, trava todas.
    /// </summary>
    private void AlternarTrava(IReadOnlyList<int> indices)
    {
        if (_modoPoster || indices.Count == 0) return;
        bool destravar = TemTravada(indices);
        if (!destravar && !ModoLivreElementos) { Avisar("Travar só vale no modo livre (sem tamanho pronto escolhido)."); return; }
        if (!PodeMexerEntreFolhas(avisar: true)) return;
        _preview.CancelarRecorte();
        int p = FolhaAtivaValida;
        List<ItemImagem> itens;
        if (destravar)
            itens = indices.Where(i => i < _preview.Pecas.Count).Select(i => _preview.Pecas[i]).ToList();
        else
        {
            var mapa = FixarTodasAsFolhas();
            itens = indices.Select(i => mapa.GetValueOrDefault((p, i))).OfType<ItemImagem>().ToList();
        }
        foreach (var it in itens) it.Bloqueada = !destravar;
        RecriarLinhas();
        Recalcular();
        SelecionarItensNaFolha(itens);
        Avisar(destravar ? (itens.Count == 1 ? "Peça destravada" : $"{itens.Count} peças destravadas")
            : (itens.Count == 1 ? "Peça travada: não sai do lugar" : $"{itens.Count} peças travadas: não saem do lugar"), desfazer: true);
    }

    /// <summary>Peça travada não sai, não é excluída nem recortada: avisa e diz como destravar. True = impediu.</summary>
    private bool ImpedidoPelaTrava(IReadOnlyList<int> indices)
    {
        if (!TemTravada(indices)) return false;
        Avisar("Peça travada 🔒  ·  destrave primeiro (Alt+Shift+L ou o cadeado da barra)", ms: 4500);
        return true;
    }

    /// <summary>Tem grupo entre as peças selecionadas (para mostrar "Desagrupar").</summary>
    private bool TemGrupo(IReadOnlyList<int> indices) =>
        indices.Any(i => i < _preview.Pecas.Count && _preview.Pecas[i].GrupoNaFolha != 0);

    /// <summary>Última duplicação (originais → cópias): o próximo Ctrl+D nas cópias repete o movimento.</summary>
    private (List<ItemImagem> Origens, List<ItemImagem> Copias)? _ultimaDuplicacao;

    /// <summary>
    /// Delete / Remover. Folhas soltas: tira só estas peças e nada mais se mexe (a folha fica, mesmo vazia, como no
    /// Canva). Grade dos tamanhos prontos: uma cópia a menos (as outras andam).
    /// </summary>
    private void RemoverSelecao(IReadOnlyList<int> indices)
    {
        if (ImpedidoPelaTrava(indices)) return;
        if (EsvaziarMolduras(indices)) return; // foto numa moldura: sai só a foto (como no Canva)
        if (!_soltas || _modoPoster || !PodeMexerEntreFolhas(avisar: false)) { RemoverPecas(PecasPorFoto(indices)); return; }
        _preview.CancelarRecorte();
        int p = FolhaAtivaValida;
        var mapa = FixarTodasAsFolhas();
        foreach (var i in indices)
            if (mapa.TryGetValue((p, i), out var item)) _itens.Remove(item); // continua guardada para o Ctrl+Z
        if (!_itens.Any(i => i.Fixa && i.FolhaFixa == p)) _folhasEmBranco.Add(p);
        _preview.LimparSelecao();
        RecriarLinhas();
        Recalcular();
        Avisar(indices.Count == 1 ? "Foto excluída" : $"{indices.Count} fotos excluídas", desfazer: true);
    }

    private void DuplicarPecas(List<(ItemImagem Item, int Copias)> alvo)
    {
        foreach (var (item, copias) in alvo) item.Copias = Math.Min(999, item.Copias + copias);
        RecriarLinhas();
        Recalcular();
    }

    private void RemoverPecas(List<(ItemImagem Item, int Copias)> alvo)
    {
        foreach (var (item, copias) in alvo)
        {
            item.Copias -= copias;
            if (item.Copias <= 0) _itens.Remove(item); // a foto continua guardada para o Ctrl+Z
        }
        _preview.LimparSelecao();
        RecriarLinhas();
        Recalcular();
        int tiradas = alvo.Sum(a => a.Copias);
        Avisar(tiradas == 1 ? "Foto excluída" : $"{tiradas} fotos excluídas", desfazer: true);
    }

    /// <summary>
    /// Deixa a lista da esquerda igual a <see cref="_itens"/> (ordem, cópias, miniaturas). Reaproveita as linhas que
    /// já existem (só cria as das fotos novas e tira as que saíram), então a rolagem fica onde estava.
    /// </summary>
    private void RecriarLinhas()
    {
        var rolagem = _listaImagens.AutoScrollPosition;
        _listaImagens.SuspendLayout();
        try
        {
            var existentes = new Dictionary<ItemImagem, LinhaImagem>();
            foreach (var linha in _listaImagens.Controls.OfType<LinhaImagem>().ToList())
            {
                if (_itens.Contains(linha.Item) && existentes.TryAdd(linha.Item, linha)) continue;
                _listaImagens.Controls.Remove(linha);
                linha.Dispose();
            }
            int base_ = _listaImagens.Controls.Contains(_dicaVazia) ? 1 : 0;
            for (int k = 0; k < _itens.Count; k++)
            {
                var item = _itens[k];
                if (existentes.TryGetValue(item, out var linha)) linha.Sincronizar();
                else
                {
                    AdicionarLinha(item);
                    linha = _listaImagens.Controls.OfType<LinhaImagem>().Last(l => l.Item == item);
                }
                if (_listaImagens.Controls.GetChildIndex(linha) != base_ + k) _listaImagens.Controls.SetChildIndex(linha, base_ + k);
            }
            _dicaVazia.Visible = _itens.Count == 0;
        }
        finally { _listaImagens.ResumeLayout(); }
        _listaImagens.AutoScrollPosition = new Point(-rolagem.X, -rolagem.Y);
        MarcarLinhasSelecionadas();
    }

    private void AdicionarLinha(ItemImagem item)
    {
        var linha = new LinhaImagem(item);
        linha.CopiasAlteradas += (_, _) => Recalcular();
        linha.CorteAlterado += (_, _) => Recalcular();
        linha.Clicada += (_, _) => CliqueNaLinha(item);
        linha.ArrasteComecou += ComecarArrasteLinha;
        linha.ArrasteMoveu += tela => MoverArrasteLinha(linha, tela);
        linha.ArrasteTerminou += SoltarArrasteLinha;
        linha.MenuPedido += (l, ponto) =>
        {
            // Seleciona as peças desta foto na folha e abre o mesmo menu da peça ali na linha.
            SelecionarFotoNaFolha(item);
            var sel = _preview.Selecionadas;
            if (sel.Count > 0) MostrarMenu(MontarMenuPeca(sel), l, ponto);
        };
        linha.MedidaAlterada += (_, _) =>
        {
            // Peça fixa numa folha manual: muda a moldura dela (o canto de cima fica no lugar).
            if (item.Fixa && ModoLivreElementos)
                item.MolduraFixa = item.MolduraFixa with { Largura = item.LarguraMm, Altura = item.AlturaMm };
            Recalcular();
        };
        linha.GirarClicado += (_, _) =>
        {
            item.Rotacao = (item.Rotacao + 90) % 360;
            // Modo livre: a moldura acompanha a foto (deitada ↔ em pé).
            if (ModoLivreElementos && item.LarguraMm > 0)
            {
                (item.LarguraMm, item.AlturaMm) = (item.AlturaMm, item.LarguraMm);
                if (item.Fixa) item.MolduraFixa = item.MolduraFixa with { Largura = item.LarguraMm, Altura = item.AlturaMm };
            }
            item.DeslocX = item.DeslocY = 0; // o enquadramento antigo não vale para a foto girada
            linha.AtualizarMiniatura();
            Recalcular(); // redesenha e entra no Ctrl+Z
        };
        linha.RemoverClicado += (_, _) =>
        {
            _itens.Remove(item);
            _listaImagens.Controls.Remove(linha);
            linha.Dispose();
            // A foto não é descartada aqui: o Ctrl+Z pode trazê-la de volta (descarta ao fechar o programa).
            _dicaVazia.Visible = _itens.Count == 0;
            Recalcular();
        };
        _todasAsFotos.Add(item);
        _dicaVazia.Visible = false;
        _listaImagens.Controls.Add(linha);
        Tema.Aplicar(linha);
        AjustarLarguraLinhas();
    }

    private void AjustarLarguraLinhas()
    {
        if (_rolagemLista == null) return; // ainda montando a tela
        int largura = _rolagemLista.LarguraUtil;
        foreach (Control c in _listaImagens.Controls) c.Width = largura;
    }
}
