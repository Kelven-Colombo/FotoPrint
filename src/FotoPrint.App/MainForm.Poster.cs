using FotoPrint.Core;

namespace FotoPrint.App;

sealed partial class MainForm
{
    /// <summary>Como esta foto vira pôster com as opções da aba Pôster (sem sobreposição: padrão Epson).</summary>
    private PlanoPoster? PlanoPara(int larguraPx, int alturaPx)
    {
        var papel = Papel.A4;
        var fisicas = MargensPara(papel);
        if (_posterPorTamanho)
            return MotorPoster.PorTamanho(larguraPx, alturaPx, papel, fisicas, Medidas.CmParaMm((double)_numLarguraFinal.Value), 0);
        return MotorPoster.PlanejarAutomatico(larguraPx, alturaPx, papel, fisicas,
            (int)_numColunas.Value, (int)_numLinhas.Value, 0, _swPosterCortar.Checked ? Encaixe.Preencher : Encaixe.Ajustar);
    }

    /// <summary>Cada foto da lista (com cópias e multiplicador) vira um pôster; junta todas as folhas em ordem.</summary>
    private void MontarFolhasPoster()
    {
        _folhasPoster.Clear();
        var fila = Fila.Montar(_itens.Select(i => (i, i.Copias)), Multiplicador);
        var planos = new Dictionary<ItemImagem, PlanoPoster?>();
        foreach (var item in fila)
        {
            if (item.Vazia) continue; // moldura vazia não vira pôster
            if (!planos.TryGetValue(item, out var plano)) planos[item] = plano = PlanoPara(item.LarguraGirada, item.AlturaGirada);
            if (plano == null) continue;
            foreach (var folha in plano.Folhas) _folhasPoster.Add((item, plano, folha));
        }
    }

    // ---- "Folhas separadas": cada folha com a margem dela, como sai da impressora (só ver) ----

    private bool _folhasSeparadas;

    private void MostrarVisaoPoster(bool inteiro, bool separadas)
    {
        int pagina = PaginaNaTela;
        (_visaoGeral, _folhasSeparadas) = (inteiro, separadas);
        _preview.DefinirZoom(1f);
        IrParaPagina(pagina, rolar: true);
        AtualizarBotoesVisao();
        AtualizarModo();
        AtualizarLateralPoster();
    }

    private Action<Graphics, FolhaPoster, float> FolhaDoAutomatico(ItemImagem item, PlanoPoster plano) => (g, folha, escala) =>
        RenderizadorPoster.DesenharFolha(g, plano, folha, item.ObterPreview(item.Rotacao), item.LarguraGirada, 1.5f / escala, _swEmendas.Checked);

    private VisaoPoster? VisaoSeparadaDaMontagem(int poster)
    {
        if (_gradeMontagem is not { } grade) return null;
        var folhas = FolhasDaMontagem().Where(f => f.Poster == poster).ToDictionary(f => f.Folha);
        return new VisaoPoster(grade, grade.Folhas[0], null!, VisaoGeral: true, _swEmendas.Checked)
        {
            Separadas = (g, folha, escala) =>
            {
                if (folhas.TryGetValue(folha, out var f))
                    RenderizadorPoster.DesenharFolhaMontada(g, f, Renderizador.PreviewNaEscala(escala), 1.5f / escala, _swEmendas.Checked);
            },
        };
    }

    /// <summary>Lateral da aba Pôster (automático e montagem): cards, dicas e o resumo do tamanho.</summary>
    private void AtualizarLateralPoster()
    {
        _segTipoPoster.Selecionado = _montandoPoster ? 1 : 0;
        _dicaTipoPoster.Text = _montandoPoster && _folhasSeparadas
            ? "Como cada folha sai da impressora. A faixa listrada é a margem em branco: corte antes de emendar."
            : _montandoPoster
            ? "Clique na foto para mover, puxe os cantos para aumentar, os lados para cortar (com Shift, esticar). Duplo clique ajusta a foto."
            : "Cada foto da lista vira um pôster, montado sozinho.";
        _btnMexerPoster.Visible = !_montandoPoster && _folhasPoster.Count > 0;
        _btnMaisFotosPoster.Visible = _btnVirarFolhas.Visible = _btnArrumarPoster.Visible = _montandoPoster && !_folhasSeparadas;

        // Cards e resumo usam a primeira foto (ou uma foto 3:4 em pé, se a lista estiver vazia).
        var referencia = _itens.FirstOrDefault();
        int rl = referencia?.LarguraGirada ?? 3000, ra = referencia?.AlturaGirada ?? 4000;
        var fisicas = MargensPara(Papel.A4);
        var encaixe = _swPosterCortar.Checked ? Encaixe.Preencher : Encaixe.Ajustar;
        foreach (var card in _cardsPoster)
        {
            card.Plano = MotorPoster.PlanejarAutomatico(rl, ra, Papel.A4, fisicas, card.Preset.Colunas, card.Preset.Linhas, 0, encaixe);
            card.Selecionado = !_posterPorTamanho
                && ((card.Preset.Colunas == _numColunas.Value && card.Preset.Linhas == _numLinhas.Value)
                    || (card.Preset.Colunas == _numLinhas.Value && card.Preset.Linhas == _numColunas.Value));
        }

        double largura = (double)_numLarguraFinal.Value;
        _dicaAlturaPoster.Text = referencia == null
            ? "A altura segue a proporção da foto."
            : $"Altura: {Medidas.FormatarCm(Medidas.CmParaMm(largura) * ra / rl)} cm (segue a proporção da foto).";
        _dicaCortarPoster.Text = _swPosterCortar.Checked
            ? "A foto cobre todas as folhas; o que sobrar é cortado."
            : "A foto sai inteira; pode sobrar branco nas pontas.";

        if (_montandoPoster && _gradeMontagem is { } g)
        {
            _infoPoster.ForeColor = Tema.Atual.TextoDestaque;
            _infoPoster.Text = $"Pôster de {Medidas.FormatarTamanhoCm(g.LarguraMm, g.AlturaMm)}\n" +
                $"{g.Folhas.Count} folhas A4 {(g.FolhaDeitada ? "deitadas" : "em pé")} ({g.Colunas} na largura × {g.Linhas} na altura)" +
                (_paginas.Count > 1 ? $"\n{_paginas.Count} pôsteres: {TotalFolhasDaMontagem} folhas" : "");
            return;
        }
        var p = PlanoPara(rl, ra);
        _infoPoster.ForeColor = p == null ? Tema.Atual.Perigo : Tema.Atual.TextoDestaque;
        _infoPoster.Text = p == null
            ? "Não foi possível montar o pôster."
            : $"{(referencia == null ? "Ex.: foto 3:4 → " : "")}Pôster de {Medidas.FormatarTamanhoCm(p.AreaImagem.Largura, p.AreaImagem.Altura)}\n" +
              $"{p.Folhas.Count} folhas A4 {(p.FolhaDeitada ? "deitadas" : "em pé")} ({p.Colunas} na largura × {p.Linhas} na altura)" +
              (p.Colunas > 10 || p.Linhas > 10 ? "\n⚠ Muitas folhas: confira o tamanho." : "");
    }
}
