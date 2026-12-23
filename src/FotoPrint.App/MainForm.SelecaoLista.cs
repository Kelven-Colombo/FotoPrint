using FotoPrint.Core;

namespace FotoPrint.App;

/// <summary>
/// Fotos escolhidas na lista da esquerda (clique, Ctrl, Shift), que podem estar em folhas diferentes. A folha na tela só
/// seleciona as peças dela; esta lista guarda a escolha inteira, sobrevive a recalcular e a rolar, e é nela que a aba
/// Foto e as ferramentas mexem. Escolher outra coisa na própria folha desfaz a escolha da lista.
/// </summary>
sealed partial class MainForm
{
    private readonly HashSet<ItemImagem> _escolhidas = [];
    /// <summary>Última linha clicada sem Shift (ponto de partida do Shift + clique).</summary>
    private ItemImagem? _ancoraLista;
    private bool _emVariasFolhas;

    /// <summary>Peças da folha ativa que são das fotos escolhidas na lista (com o grupo delas).</summary>
    private HashSet<int> EscolhidasNaFolha()
    {
        var pecas = _preview.Pecas;
        int n = Math.Min(pecas.Count, _preview.Celulas?.Count ?? pecas.Count);
        return Enumerable.Range(0, n).Where(i => _escolhidas.Contains(pecas[i])).SelectMany(_preview.ComGrupo).ToHashSet();
    }

    /// <summary>A seleção da folha não bate mais com a da lista (a pessoa escolheu outra coisa na folha): vale a da folha.</summary>
    private void ConferirEscolha()
    {
        if (_escolhidas.Count == 0 || _emVariasFolhas) return;
        _escolhidas.IntersectWith(_itens);
        if (_modoPoster || !EditandoPagina) return;
        if (!EscolhidasNaFolha().SetEquals(_preview.Selecionadas)) _escolhidas.Clear();
    }

    /// <summary>
    /// Clique numa linha da lista de imagens, como numa lista do Windows: sozinho escolhe só ela; Ctrl + clique soma ou
    /// tira; Shift + clique pega da última clicada até esta. Vale para fotos de folhas diferentes (22/12/2026).
    /// </summary>
    private void CliqueNaLinha(ItemImagem item, Keys mod = Keys.None)
    {
        if (_modoPoster) { Escolher([item], item); return; }
        ConferirEscolha();
        var atuais = _escolhidas.Count > 0 ? _escolhidas.ToHashSet() : FotosSelecionadas().ToHashSet();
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
        Escolher(alvo, item);
    }

    /// <summary>Escolhe estas fotos e mostra a folha da <paramref name="foco"/> (se ela ficou na escolha).</summary>
    private void Escolher(HashSet<ItemImagem> alvo, ItemImagem foco)
    {
        _escolhidas.Clear();
        if (alvo.Count == 0)
        {
            _preview.LimparSelecao();
            MarcarLinhasSelecionadas();
            PedirAtualizarPosicao();
            return;
        }
        if (!_modoPoster)
        {
            if (!EditandoPagina) _swEditar.Checked = true;
            // A tela só anda quando a foto clicada entrou na escolha; tirar uma da escolha não mexe na folha.
            int pagina = alvo.Contains(foco) ? _paginas.FindIndex(pg => pg.Contains(foco)) : -1;
            if (pagina >= 0 && !(_paginaAtual < _paginas.Count && _paginas[_paginaAtual].Contains(foco))) IrParaPagina(pagina, rolar: true);
        }
        _escolhidas.UnionWith(alvo);
        if (EditandoPagina)
        {
            var indices = EscolhidasNaFolha();
            // Uma peça de um grupo traz o grupo: as outras fotos dele também ficam escolhidas.
            foreach (var i in indices) _escolhidas.Add(_preview.Pecas[i]);
            _preview.Selecionar(indices);
        }
        AbrirFotoNoPainel(alvo.Contains(foco) ? foco : _itens.First(alvo.Contains));
        MarcarLinhasSelecionadas();
        _preview.Focus();
    }

    /// <summary>A lista acende as fotos escolhidas nela e as que têm peça selecionada na folha.</summary>
    private void MarcarLinhasSelecionadas()
    {
        ConferirEscolha();
        var acesas = FotosSelecionadas().Concat(_escolhidas).ToHashSet();
        foreach (var l in _listaImagens.Controls.OfType<LinhaImagem>()) l.Selecionada = acesas.Contains(l.Item);
        _preview.Invalidate(); // as escolhidas das outras folhas também ficam contornadas
    }

    /// <summary>A foto selecionada na folha fica à vista na lista (se nenhuma das acesas já está).</summary>
    private void MostrarLinhaSelecionada()
    {
        if (_escolhidas.Count > 0) return; // a escolha veio da lista: ela não anda sozinha
        var acesas = _listaImagens.Controls.OfType<LinhaImagem>().Where(l => l.Selecionada).ToList();
        int baixo = _listaImagens.ClientRectangle.Bottom;
        if (acesas.Count > 0 && acesas.All(l => l.Top < 0 || l.Bottom > baixo)) _listaImagens.ScrollControlIntoView(acesas[0]);
    }

    /// <summary>Há foto escolhida na lista que não está na folha da tela.</summary>
    private bool EscolhidasForaDaFolha
    {
        get
        {
            ConferirEscolha();
            return _escolhidas.Any(i => !_preview.Pecas.Contains(i));
        }
    }

    /// <summary>
    /// Fotos escolhidas em folhas diferentes: faz a ação folha por folha (as ações trabalham na folha da tela), num passo
    /// só do Ctrl+Z. False = a escolha está toda nesta folha e a ação segue normalmente.
    /// </summary>
    private bool EmVariasFolhas(IReadOnlyList<int> indices, Action<IReadOnlyList<int>> acao)
    {
        if (_emVariasFolhas || !EscolhidasForaDaFolha || !indices.ToHashSet().SetEquals(_preview.Selecionadas)) return false;
        int volta = _paginaAtual;
        var feitas = new HashSet<ItemImagem>();
        var folhas = Enumerable.Range(0, _paginas.Count).Where(p => _paginas[p].Any(_escolhidas.Contains)).ToList();
        _emVariasFolhas = true;
        _historicoSuspenso++;
        try
        {
            foreach (int p in folhas.Where(p => p < _paginas.Count))
            {
                IrParaPagina(p);
                // Cada foto uma vez só, mesmo com cópias em mais de uma folha.
                var sel = EscolhidasNaFolha().Where(i => !feitas.Contains(_preview.Pecas[i])).Order().ToList();
                feitas.UnionWith(sel.Select(i => _preview.Pecas[i]));
                if (sel.Count > 0) acao(sel);
            }
        }
        finally { _historicoSuspenso--; _emVariasFolhas = false; }
        _preview.LimparSelecao();
        var escolha = _escolhidas.Where(_itens.Contains).ToHashSet();
        _escolhidas.Clear();
        _paginaAtual = volta;
        Recalcular();
        _escolhidas.UnionWith(escolha);
        _preview.Selecionar(EscolhidasNaFolha());
        MarcarLinhasSelecionadas();
        return true;
    }

    /// <summary>Delete com fotos de várias folhas escolhidas: saem todas (com as cópias). Um passo do Ctrl+Z.</summary>
    private void RemoverEscolhidas()
    {
        var alvo = _itens.Where(_escolhidas.Contains).ToList();
        if (alvo.Count == 0) return;
        if (ModoLivreElementos && alvo.Any(i => i.BloqueadaNaFolha)) { Avisar("Há foto travada na escolha: destrave antes de excluir."); return; }
        _escolhidas.Clear();
        _preview.CancelarRecorte();
        _preview.LimparSelecao();
        foreach (var item in alvo) _itens.Remove(item);
        RecriarLinhas();
        Recalcular();
        Avisar(alvo.Count == 1 ? "Foto excluída" : $"{alvo.Count} fotos excluídas", desfazer: true);
    }
}
