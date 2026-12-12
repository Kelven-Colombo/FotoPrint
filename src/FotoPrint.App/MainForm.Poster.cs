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
        var fila = Fila.Montar(_itens.Select(i => (i, i.Copias)), (int)_multiplicador.Value);
        var planos = new Dictionary<ItemImagem, PlanoPoster?>();
        foreach (var item in fila)
        {
            if (item.Vazia) continue; // moldura vazia não vira pôster
            if (!planos.TryGetValue(item, out var plano)) planos[item] = plano = PlanoPara(item.LarguraGirada, item.AlturaGirada);
            if (plano == null) continue;
            foreach (var folha in plano.Folhas) _folhasPoster.Add((item, plano, folha));
        }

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

        var p = PlanoPara(rl, ra);
        _infoPoster.ForeColor = p == null ? Tema.Atual.Perigo : Tema.Atual.TextoDestaque;
        _infoPoster.Text = p == null
            ? "Não foi possível montar o pôster."
            : $"{(referencia == null ? "Ex.: foto 3:4 → " : "")}Pôster de {Medidas.FormatarTamanhoCm(p.AreaImagem.Largura, p.AreaImagem.Altura)}\n" +
              $"{p.Folhas.Count} folhas A4 {(p.FolhaDeitada ? "deitadas" : "em pé")} ({p.Colunas} na largura × {p.Linhas} na altura)" +
              (p.Colunas > 10 || p.Linhas > 10 ? "\n⚠ Muitas folhas: confira o tamanho." : "");
    }
}
