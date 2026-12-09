using FotoPrint.Core;

namespace FotoPrint.App;

sealed partial class MainForm
{
    // ---------------- Impressão ----------------

    private ConfirmarImpressaoForm? _confirmacao;
    /// <summary>Folhas escolhidas na confirmação da impressão (a partir de 0), ou null = todas.</summary>
    private List<int>? _folhasEscolhidas;

    /// <summary>Folhas que a pessoa vê numeradas: no frente e verso, folhas de papel (frente + verso = 1).</summary>
    private int TotalFolhasParaEscolher => _modoPoster ? _folhasPoster.Count : _frenteVerso ? _paginas.Count / 2 : _paginas.Count;

    /// <summary>Páginas (índices em <c>_paginas</c>) das folhas escolhidas; no frente e verso, a frente e o verso de cada uma.</summary>
    private List<int> PaginasDasFolhas(List<int>? folhas)
    {
        if (folhas == null) return Enumerable.Range(0, _paginas.Count).ToList();
        return _frenteVerso
            ? folhas.SelectMany(f => new[] { 2 * f, 2 * f + 1 }).Where(p => p < _paginas.Count).ToList()
            : folhas.Where(p => p < _paginas.Count).ToList();
    }

    /// <summary>
    /// Prévia limpa da impressão (ao lado do resumo na confirmação): a folha como sai na impressora, com as mesmas
    /// peças, molduras, giros e linhas de corte, sem guias nem casas vazias.
    /// </summary>
    private PreviaImpressao.Fonte FontePreviaImpressao() => new(
        folhas => _modoPoster
            ? Enumerable.Range(0, _folhasPoster.Count).Where(i => folhas == null || folhas.Contains(i)).ToList()
            : PaginasDasFolhas(folhas),
        p => _modoPoster
            ? p < _folhasPoster.Count ? (_folhasPoster[p].Plano.PapelFolha.LarguraMm, _folhasPoster[p].Plano.PapelFolha.AlturaMm) : (0, 0)
            : (_layout.Papel.LarguraMm, _layout.Papel.AlturaMm),
        (g, p, escala) =>
        {
            if (_modoPoster)
            {
                if (p >= _folhasPoster.Count) return;
                var (item, plano, folha) = _folhasPoster[p];
                RenderizadorPoster.DesenharFolha(g, plano, folha, item.ObterPreview(item.Rotacao), item.LarguraGirada,
                    Math.Max(0.1f, 1f / escala), _swEmendas.Checked);
                return;
            }
            if (p >= _paginas.Count) return;
            Renderizador.DesenharPagina(g, _layout.Papel, CelulasDaPagina(p), _presetEfetivo, _paginas[p],
                (item, rotacao, pos) =>
                {
                    double larguraFoto = EncaixeImagem.Girado(item.LarguraPx, item.AlturaPx, rotacao).Largura;
                    double naTela = pos.Destino.Largura * escala * larguraFoto / Math.Max(1e-9, pos.Origem.Largura);
                    return item.ObterPreview(rotacao, naTela);
                },
                larguraLinhaCorteMm: Math.Max(0.1f, 1f / escala), linhasAteBorda: _swLinhasBorda.Checked, mostrarCelulasVazias: false,
                giros: GiroDasPecas(p));
        },
        p => _modoPoster
            ? p < _folhasPoster.Count ? _folhasPoster[p].Folha.Nome : null
            : _frenteVerso ? $"folha {p / 2 + 1} · {(p % 2 == 0 ? "frente" : "verso")}" : $"folha {p + 1}");

    /// <summary>Confirmação: resumo, preferências e troca de impressora (a mesma escolha do rodapé).</summary>
    private bool ConfirmarImpressao()
    {
        // Outra impressora pode ter outra margem, e mudar a grade apaga os ajustes feitos à mão.
        // Guardados aqui, voltam se a pessoa escolher de novo uma impressora com a mesma grade.
        string chave = _chaveLayout;
        var ajustes = _ajustes.ToList();
        var giros = _girosPeca.ToList();
        bool tinhaAjustes = ajustes.Count + giros.Count > 0;

        void Trocar(string impressora)
        {
            _cmbImpressora.SelectedItem = impressora;
            if (!tinhaAjustes || _chaveLayout != chave || _ajustes.Count + _girosPeca.Count > 0) return;
            foreach (var (k, v) in ajustes) _ajustes[k] = v;
            foreach (var (k, v) in giros) _girosPeca[k] = v;
            AtualizarCelulasPreview();
            RegistrarEstado();
        }

        ResumoImpressao Resumo()
        {
            var r = ResumoImpressao();
            if (DevmodeAtual() != null) r.Linhas.Insert(0, ("Preferências", "Alteradas (diferentes do padrão da impressora)"));
            if (tinhaAjustes && _chaveLayout != chave)
                r.Avisos.Insert(0, "A margem mudou: as peças movidas à mão voltaram para a grade.");
            bool cabe = _modoPoster ? _folhasPoster.Count > 0 : _layout.PorFolha > 0;
            if (!cabe) r.Avisos.Insert(0, "Este tamanho não cabe na folha com a margem desta impressora.");
            return r with { PodeImprimir = cabe };
        }

        using var confirmar = new ConfirmarImpressaoForm(Resumo, AbrirPreferenciasDriver, RestaurarDriverPadrao, () => DevmodeAtual() != null,
            [.. _cmbImpressora.Items.Cast<string>()], () => ImpressoraSelecionada, Trocar, TotalFolhasParaEscolher, FontePreviaImpressao());
        _confirmacao = confirmar;
        try
        {
            bool ok = confirmar.ShowDialog(this) == DialogResult.OK;
            _folhasEscolhidas = confirmar.Folhas;
            return ok;
        }
        finally { _confirmacao = null; }
    }

    private void Imprimir()
    {
        if (_itens.Count == 0)
        {
            MessageBox.Show(this, "Adicione imagens antes de imprimir.", "FotoPrint", MessageBoxButtons.OK, MessageBoxIcon.Information);
            return;
        }
        if (_modoPoster ? _folhasPoster.Count == 0 : _layout.PorFolha == 0)
        {
            MessageBox.Show(this, _modoPoster ? "Não foi possível montar o pôster com essas opções."
                : FaltaMedida ? TextoFaltaMedida : "Este tamanho não cabe na folha.",
                "FotoPrint", MessageBoxButtons.OK, MessageBoxIcon.Warning);
            return;
        }
        var impressora = ImpressoraSelecionada;
        if (impressora == null)
        {
            MessageBox.Show(this, "Nenhuma impressora encontrada.", "FotoPrint", MessageBoxButtons.OK, MessageBoxIcon.Warning);
            return;
        }

        // Confirmação: mostra o resumo e deixa abrir as preferências da impressora antes.
        if (!ConfirmarImpressao()) return;
        impressora = ImpressoraSelecionada!;

        _btnImprimir.Enabled = false;
        Cursor = Cursors.WaitCursor;
        try
        {
            var escolhidas = _folhasEscolhidas;
            if (_modoPoster)
                Impressao.ImprimirPoster(impressora, Papel.A4,
                    _folhasPoster.Where((_, i) => escolhidas == null || escolhidas.Contains(i)).ToList(), _swEmendas.Checked, DevmodeAtual());
            else
            {
                // Só as folhas escolhidas ("1-3, 5"); cada uma com as suas peças, ajustes e giros.
                var idx = PaginasDasFolhas(escolhidas);
                // Frente e verso: as folhas do verso saem deslocadas pela calibração desta impressora.
                var ajuste = _frenteVerso ? AjusteVersoAtual : null;
                Impressao.Imprimir(impressora, _layout.Papel, _presetEfetivo, idx.Select(i => _paginas[i]).ToList(),
                    j => CelulasDaPagina(idx[j]), _swLinhasBorda.Checked, DevmodeAtual(), j => GiroDasPecas(idx[j]),
                    ajuste is AjusteVerso a ? j => idx[j] % 2 == 1 ? (a.XMm, a.YMm) : (0, 0) : null);
            }
        }
        catch (Exception ex)
        {
            MessageBox.Show(this, "Erro ao imprimir:\n\n" + ex.Message, "FotoPrint", MessageBoxButtons.OK, MessageBoxIcon.Error);
        }
        finally
        {
            Cursor = Cursors.Default;
            _btnImprimir.Enabled = true;
        }
    }

    private ResumoImpressao ResumoFrenteVerso()
    {
        string uniao = _uniao == UniaoMargem.Longa ? "margem longa" : "margem curta";
        var ajuste = AjusteVersoAtual;
        var linhas = new List<(string, string)>
        {
            ("Modo", $"Frente e verso manual  ·  união de {uniao}"),
            ("Tamanho", $"{_presetAtual.Nome}  ·  {_presetAtual.DescricaoTamanho}"),
            ("Cartões", $"{PecasFrente()}  ({_itens.Count / 2} modelo(s))"),
            ("Folhas", $"{_paginas.Count / 2} folha(s) = {_paginas.Count} páginas (frente e verso)"),
            ("Correção do verso", ajuste is AjusteVerso a ? $"X {a.XMm:+0.##;−0.##;0} mm · Y {a.YMm:+0.##;−0.##;0} mm" : "Sem calibração"),
        };
        var avisos = new List<string>
        {
            $"Nas Preferências, escolha \"Impressão frente e verso: Manual (União de {uniao})\". Quando o driver pedir, vire a folha para a direita e devolva à bandeja.",
        };
        if (ajuste == null) avisos.Add($"Esta impressora ainda não foi calibrada para {uniao}: o verso pode sair deslocado (Frente e verso → Calibrar).");
        if (_itens.Count % 2 == 1) avisos.Add("A última foto da lista está sem verso e fica de fora.");
        int baixas = _listaImagens.Controls.OfType<LinhaImagem>().Count(l => l.AlertaResolucao);
        if (baixas > 0) avisos.Add($"{baixas} foto(s) com resolução baixa: podem sair borradas.");
        int faltam = Fila.PecasFaltando(PecasFrente(), _layout.PorFolha);
        if (faltam > 0) avisos.Add($"A última folha não está cheia (cabem mais {faltam} cartões).");
        return new ResumoImpressao(linhas, avisos);
    }

    private ResumoImpressao ResumoPoster()
    {
        var planos = _folhasPoster.Select(f => f.Plano).Distinct().ToList();
        var primeiro = planos.FirstOrDefault();
        bool todosIguais = planos.All(p => primeiro != null
            && Math.Abs(p.AreaImagem.Largura - primeiro.AreaImagem.Largura) < 1
            && Math.Abs(p.AreaImagem.Altura - primeiro.AreaImagem.Altura) < 1 && p.Folhas.Count == primeiro.Folhas.Count);
        string tamanho = primeiro == null ? "-"
            : todosIguais ? Medidas.FormatarTamanhoCm(primeiro.AreaImagem.Largura, primeiro.AreaImagem.Altura)
            : "Varia conforme a foto";
        string grade = primeiro == null ? "-"
            : todosIguais ? $"{primeiro.Colunas} × {primeiro.Linhas} folhas {(primeiro.FolhaDeitada ? "deitadas" : "em pé")}"
            : "Varia conforme a foto";
        var linhas = new List<(string, string)>
        {
            ("Modo", $"Pôster  ·  {planos.Count} pôster(es)"),
            ("Tamanho final", tamanho),
            ("Grade", grade),
            ("Folhas", $"{_folhasPoster.Count} folha(s) A4"),
            ("Foto", _posterPorTamanho ? $"Largura de {_numLarguraFinal.Value:0.#} cm" : _swPosterCortar.Checked ? "Cortar para preencher" : "Imagem inteira (sem cortes)"),
            ("Emendas", _swEmendas.Checked ? "Com linhas de corte" : "Sem linhas"),
        };
        var avisos = new List<string>();
        int baixas = _listaImagens.Controls.OfType<LinhaImagem>().Count(l => l.AlertaResolucao);
        if (baixas > 0) avisos.Add($"{baixas} foto(s) com resolução baixa para esse tamanho: podem sair borradas.");
        if (_folhasPoster.Count > 20) avisos.Add($"São {_folhasPoster.Count} folhas: confira o tamanho antes de imprimir.");
        return new ResumoImpressao(linhas, avisos);
    }

    /// <summary>O que vai ser impresso, para a janela de confirmação (lida de novo depois das preferências).</summary>
    private ResumoImpressao ResumoImpressao()
    {
        if (_modoPoster) return ResumoPoster();
        if (_frenteVerso) return ResumoFrenteVerso();
        int pecas = _paginas.Sum(p => p.Count);
        int mult = (int)_multiplicador.Value;
        var papel = _layout.Papel;
        var linhas = new List<(string, string)>
        {
            ("Tamanho", ModoLivreElementos ? "Livre  ·  cada foto com a sua medida" : $"{_presetAtual.Nome}  ·  {_presetAtual.DescricaoTamanho}"),
            ("Papel", papel.Descricao),
            ("Folhas", _paginas.Count.ToString()),
            ("Peças", $"{pecas}  ({_itens.Count} foto(s){(mult > 1 ? $", multiplicado ×{mult}" : "")})"),
            ("Foto no quadro", _swCortar.Checked ? "Cortar para preencher" : "Imagem inteira (sem cortes)"),
            ("Espaço entre fotos", _swEspaco.Checked ? $"{_numEspaco.Value:0.0} cm" : "Sem espaço"),
            ("Margem de segurança", _swMargem.Checked ? $"{_numMargem.Value:0.0} cm" : "Desligada"),
            ("Linhas de corte", (_presetEfetivo.LinhaCorte, _swLinhasBorda.Checked) switch
            {
                (true, true) => "Em volta das fotos e até a borda da folha",
                (true, false) => "Em volta de cada foto",
                (false, true) => "Só até a borda da folha (sem contorno nas fotos)",
                _ => "Sem linhas",
            }),
        };

        var avisos = new List<string>();
        if (!_swMargem.Checked) avisos.Add("Margem de segurança desligada.");
        int baixas = _listaImagens.Controls.OfType<LinhaImagem>().Count(l => l.AlertaResolucao);
        if (baixas > 0) avisos.Add($"{baixas} foto(s) com resolução baixa: podem sair borradas.");
        int folhasAjustadas = _ajustes.Keys.Select(k => k.Pagina).Distinct().Count(p => p < _paginas.Count);
        if (folhasAjustadas > 0) avisos.Add($"{folhasAjustadas} folha(s) com peças movidas ou redimensionadas à mão.");
        int faltam = Fila.PecasFaltando(pecas, _layout.PorFolha);
        if (faltam > 0) avisos.Add($"A última folha não está cheia (cabem mais {faltam}).");
        // Peças levadas além da margem (como no Canva, elas podem): a parte de fora sai cortada.
        int passam = 0;
        var area = _layout.AreaUtil;
        for (int p = 0; p < _paginas.Count; p++)
        {
            var celulas = CelulasDaPagina(p);
            var giros = GiroDasPecas(p);
            for (int i = 0; i < celulas.Count && i < _paginas[p].Count; i++)
            {
                var c = EdicaoPagina.EnvolventeGirado(celulas[i], Renderizador.GiroDaPeca(giros, i));
                if (c.X < area.X - 0.05 || c.Y < area.Y - 0.05 || c.Direita > area.Direita + 0.05 || c.Inferior > area.Inferior + 0.05) passam++;
            }
        }
        if (passam > 0) avisos.Add($"{passam} foto(s) passam da margem: a parte de fora pode sair cortada.");
        if (_foraDasFolhas.Count > 0) avisos.Add($"{_foraDasFolhas.Count} foto(s) fora das folhas (em Organizar → Camadas) não vão ser impressas.");
        return new ResumoImpressao(linhas, avisos);
    }
}
