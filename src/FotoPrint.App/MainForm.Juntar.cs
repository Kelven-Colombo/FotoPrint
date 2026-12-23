using FotoPrint.Core;

namespace FotoPrint.App;

/// <summary>"Juntar tudo na mesma folha" (só no Livre): traz as peças de todas as folhas para uma só.</summary>
sealed partial class MainForm
{
    /// <summary>O que anda junto: uma peça, ou as peças de um grupo.</summary>
    private sealed record BlocoDePecas(List<ItemImagem> Pecas, Retangulo Caixa);

    /// <summary>Botão: junta no tamanho que as fotos têm; se não couber, pergunta se pode diminuir.</summary>
    private void JuntarTudo()
    {
        if (!ModoLivreElementos || AbaPoster || _itens.Count == 0 || !PodeMexerEntreFolhas(avisar: true)) return;
        if (_paginas.Count < 2) { Avisar("Já está tudo na mesma folha."); return; }
        if (_itens.Any(i => i.BloqueadaNaFolha)) { Avisar("Há peça travada 🔒: destrave para juntar tudo", ms: 4500); return; }
        var tamanhos = new List<(double, double)>();
        for (int p = 0; p < _paginas.Count; p++)
        {
            var celulas = CelulasDaPagina(p);
            var giros = GiroDasPecas(p);
            // Um grupo conta como uma peça só, do tamanho da caixa dele.
            var caixas = celulas.Take(_paginas[p].Count).Select((c, i) => (Grupo: _paginas[p][i].GrupoNaFolha, Caixa: EdicaoPagina.EnvolventeGirado(c, giros != null && i < giros.Count ? giros[i] : 0))).ToList();
            tamanhos.AddRange(caixas.Where(c => c.Grupo == 0).Select(c => (c.Caixa.Largura, c.Caixa.Altura)));
            tamanhos.AddRange(caixas.Where(c => c.Grupo != 0).GroupBy(c => c.Grupo).Select(g => Uniao(g.Select(c => c.Caixa))).Select(c => (c.Largura, c.Altura)));
        }
        if (MotorLivre.JuntarNumaFolha(tamanhos, _layout.AreaUtil, _presetEfetivo.EspacamentoMm, ZonasMarcas(_layout.Papel)) is not var (escala, _))
        {
            Avisar("São fotos demais para uma folha só.");
            return;
        }
        if (escala >= 1) { AplicarJuntar(numaSo: true); return; }

        int folhas = MotorLivre.Empacotar(tamanhos, _layout.AreaUtil, _presetEfetivo.EspacamentoMm, null, ZonasMarcas(_layout.Papel)).Count;
        var diminuir = new TaskDialogCommandLinkButton("Diminuir para caber numa folha",
            $"Todas ficam com {Math.Max(1, Math.Floor(escala * 100)):0}% do tamanho de agora, sem deformar.");
        var manter = new TaskDialogCommandLinkButton($"Manter os tamanhos e usar {folhas} folhas", "Junta o que couber em cada folha.");
        var pagina = new TaskDialogPage
        {
            Caption = "FotoPrint",
            Heading = "No tamanho de agora, não cabe tudo numa folha",
            Text = $"As fotos estão em {_paginas.Count} folhas.",
            Icon = TaskDialogIcon.Information,
            Buttons = { diminuir, TaskDialogButton.Cancel },
            DefaultButton = diminuir,
            AllowCancel = true,
        };
        if (folhas < _paginas.Count) pagina.Buttons.Insert(1, manter);
        var r = TaskDialog.ShowDialog(this, pagina);
        if (r == diminuir) AplicarJuntar(numaSo: true);
        else if (r == manter) AplicarJuntar(numaSo: false);
    }

    /// <param name="numaSo">Uma folha só, diminuindo se precisar; senão, no tamanho de agora, em quantas folhas forem precisas.</param>
    private void AplicarJuntar(bool numaSo)
    {
        _preview.CancelarRecorte();
        int antes = _paginas.Count;
        _historicoSuspenso++;
        try
        {
            FixarTodasAsFolhas();
            var blocos = new List<BlocoDePecas>();
            foreach (var folha in _itens.Where(i => i.Fixa && i.Copias > 0).GroupBy(i => i.FolhaFixa).OrderBy(g => g.Key))
                foreach (var g in folha.GroupBy(i => i.Grupo != 0 ? (object)i.Grupo : i))
                    blocos.Add(new([.. g], Uniao(g.Select(i => EdicaoPagina.EnvolventeGirado(i.MolduraFixa, i.GiroFixo)))));
            var tamanhos = blocos.Select(b => (b.Caixa.Largura, b.Caixa.Altura)).ToList();
            var (area, esp, zonas) = (_layout.AreaUtil, _presetEfetivo.EspacamentoMm, ZonasMarcas(_layout.Papel));
            var folhas = !numaSo ? MotorLivre.Empacotar(tamanhos, area, esp, null, zonas)
                : MotorLivre.JuntarNumaFolha(tamanhos, area, esp, zonas) is var (_, unica) ? [unica] : [];
            int grupo = 0;
            for (int f = 0; f < folhas.Count; f++)
                for (int k = 0; k < folhas[f].Indices.Count; k++)
                {
                    var (bloco, lugar) = (blocos[folhas[f].Indices[k]], folhas[f].Molduras[k]);
                    double s = lugar.Largura / bloco.Caixa.Largura;
                    // Dois grupos de folhas diferentes podem ter o mesmo número: numera de novo para não virarem um só.
                    int numero = bloco.Pecas.Count > 1 ? ++grupo : 0;
                    foreach (var item in bloco.Pecas)
                    {
                        var m = item.MolduraFixa;
                        item.FolhaFixa = f;
                        item.Grupo = numero;
                        GravarMolduraFixa(item, new Retangulo(lugar.X + (m.X - bloco.Caixa.X) * s, lugar.Y + (m.Y - bloco.Caixa.Y) * s, m.Largura * s, m.Altura * s));
                    }
                }
            if (folhas.Count > 0) _folhasEmBranco = [];
        }
        finally { _historicoSuspenso--; }
        _preview.LimparSelecao();
        _paginaAtual = 0;
        RecriarLinhas();
        Recalcular();
        IrParaPagina(0, rolar: true);
        Avisar(_paginas.Count == 1 ? $"As fotos de {antes} folhas ficaram juntas numa só" : $"De {antes} para {_paginas.Count} folhas", desfazer: true);
    }

    private static Retangulo Uniao(IEnumerable<Retangulo> caixas)
    {
        var l = caixas.ToList();
        double x = l.Min(c => c.X), y = l.Min(c => c.Y);
        return new Retangulo(x, y, l.Max(c => c.Direita) - x, l.Max(c => c.Inferior) - y);
    }
}
