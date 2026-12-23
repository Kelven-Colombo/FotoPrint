using FotoPrint.Core;

namespace FotoPrint.App;

sealed partial class MainForm
{
    // ---------------- Layout e páginas ----------------

    private void Recalcular()
    {
        if (_presetAtual == null) return;
        if (InicioAberto && _itens.Count > 0) EsconderInicio(); // chegou trabalho: sai da página inicial
        TrocarModoDasFixas();
        bool margem = _swMargem.Checked || MarcasAtivas;
        if (_montandoPoster) PrepararMontagem(); // o tamanho escolhido na aba Fotos fica guardado
        else if (ModoLivreElementos || _modoTamanho == ModoElementos)
            _presetAtual = PresetDosElementos();
        else if (_modoTamanho is 1 or 2)
        {
            // Tamanho livre: refaz o preset com a medida/quantidade da tela (no papel do último tamanho pronto).
            var papelLivre = Catalogo.BuscarPapel(_presetPronto.Papel, _papeis);
            _presetAtual = MontarPresetLivre(papelLivre, MargensPara(papelLivre));
        }
        _presetEfetivo = _montandoPoster ? PresetDaMontagem() : PresetEfetivo();
        var papel = _montandoPoster ? PapelDaMontagem : Catalogo.BuscarPapel(_presetEfetivo.Papel, _papeis);
        // O quadro da montagem já é só a parte que imprime (a margem fica em cada folha A4).
        var fisicas = _montandoPoster ? Margens.Nenhuma : MargensPara(papel);
        if (_montandoPoster) margem = false;
        // Pronto "solto": alguma foto com medida própria, ou folhas manuais/em branco (as do pronto).
        _soltas = ModoLivreElementos
                  || ProntoSimples && (_itens.Any(i => i.TemMedidaPronta && i.Copias > 0) || _itens.Any(i => i.Fixa) || _folhasEmBranco.Count > 0);
        if (ModoLivreElementos) MontarFolhasLivres(papel, fisicas, margem);
        else
        {
            _layout = MotorLayout.Calcular(_presetEfetivo, papel, fisicas, margem, ZonasMarcas(papel));
            _moldurasLivres = [];
            _paginaManual = [];
            if (_soltas) MontarFolhasLivres(papel, fisicas, margem, _layout);
        }
        _preview.AvisoNaoCabe = !ModoLivreElementos;
        _preview.MarcasSilhouette = ZonasMarcas(papel) is { } zonas ? (zonas, SilhInsetMm, SilhComprimentoMm) : null;
        _preview.TextoNaoCabe = FaltaMedida ? TextoFaltaMedida : null;
        AtualizarInfoLivre();
        AtualizarResumoOpcoes();

        // Ajustes à mão só valem para a grade em que foram feitos: mudou a grade, começam do zero.
        // (Folhas manuais não entram: as peças delas guardam a posição nelas mesmas. Cada folha leva o número dela.)
        var todas = _soltas
            ? _moldurasLivres.SelectMany((m, p) => PaginaManual(p) ? [] : m.Select(c => (p, c)))
            : _layout.Celulas.Select(c => (p: 0, c));
        var chave = papel.Nome + "|" + string.Join(";", todas.Select(t => $"{t.p}:{t.c.X:0.###},{t.c.Y:0.###},{t.c.Largura:0.###},{t.c.Altura:0.###}"));
        if (chave != _chaveLayout)
        {
            _chaveLayout = chave;
            _ajustes.Clear();
            _girosPeca.Clear();
        }
        _preview.LinhasAteBorda = GuiasAteBorda;
        _preview.GradeMontagem = _montandoPoster ? _gradeMontagem : null;
        // Esticar (deformar) deixa as folhas manuais: só onde dá para mexer entre folhas (não no frente e verso/×N).
        _preview.PermitirEsticar = !_modoPoster && (ModoLivreElementos || ProntoSimples) && PodeMexerEntreFolhas(avisar: false);

        AtualizarCards();

        if (_soltas) { /* folhas já montadas em MontarFolhasLivres */ }
        else if (_frenteVerso)
        {
            // Folhas intercaladas: frente 1, verso 1, frente 2, verso 2... (a ordem que o driver espera).
            _paginas = FrenteVerso.Paginar(ParesFrenteVerso(), _layout.PorFolha, Multiplicador);
            AtualizarInfoFrenteVerso();
        }
        else
        {
            var fila = Fila.Montar(_itens.Select(i => (i, i.Copias)), Multiplicador);
            _paginas = Fila.Paginar(fila, _layout.PorFolha);
        }
        if (_modoPoster) MontarFolhasPoster();
        if (AbaPoster) AtualizarLateralPoster();
        IrParaPagina(_paginaAtual);
        AtualizarResumo();

        _dicaCortar.Text = _swCortar.Checked
            ? "A foto ocupa a peça toda; o que passar da medida é cortado."
            : "A foto sai inteira, na proporção original, sem cortes.";
        _infoMargem.Text = fisicas.Maior < 0.05
            ? "A impressora não informou margem própria."
            : $"A impressora já não imprime nos {Medidas.FormatarCm(fisicas.Maior)} cm da borda. " +
              "Por isso, desligar só faz diferença em impressão sem bordas.";
        _avisoMargem.Visible = !margem;
        _linhaJuntar.Visible = ModoLivreElementos;
        PedirAtualizarPosicao();
        PedirMiniaturas();
        RegistrarEstado(); // toda mudança que passa por aqui entra no Ctrl+Z
        if (_modoRecorte && !_atualizandoRecorte) BeginInvoke(AtualizarBlocoRecorte); // a seleção pode ter mudado de foto (cópias separadas)
    }

    /// <summary>O desenho da folha em cada cartão de tamanho que está à vista.</summary>
    private void AtualizarCards()
    {
        if (_presetEfetivo == null) return; // ainda montando a tela
        foreach (var card in _cards)
        {
            var p = card.Preset == _presetAtual ? _presetEfetivo : card.Preset;
            var papelCard = Catalogo.BuscarPapel(p.Papel, _papeis);
            card.LayoutFolha = MotorLayout.Calcular(card.Preset == _presetAtual ? p : ComMarcas(p), papelCard, MargensPara(papelCard), _swMargem.Checked, ZonasMarcas(papelCard));
        }
    }

    /// <summary>Folha que aparece no meio da tela (fotos: a tira rola; pôster: a atual).</summary>
    private int PaginaNaTela => _modoPoster || _folhasSeparadas ? _paginaAtual : Math.Clamp(_preview.PaginaVisivel, 0, Math.Max(0, _paginas.Count - 1));

    /// <param name="rolar">Rolar a tira até a folha (◀ ▶, Completar folha). Sem isso, só troca a folha ativa.</param>
    private void IrParaPagina(int indice, bool rolar = false)
    {
        _preview.CancelarRecorte();
        ConferirEscolha();
        if (_modoPoster)
        {
            int totalFolhas = Math.Max(1, _folhasPoster.Count);
            _paginaAtual = Math.Clamp(indice, 0, totalFolhas - 1);
            if (_folhasPoster.Count > 0)
            {
                var (item, plano, folha) = _folhasPoster[_paginaAtual];
                _preview.Poster = new VisaoPoster(plano, folha, item, _visaoGeral, _swEmendas.Checked) { Separadas = _folhasSeparadas ? FolhaDoAutomatico(item, plano) : null };
                _preview.MensagemVazia = null;
                _rotuloPagina.Text = _paginaCurta ? $"{_paginaAtual + 1} / {totalFolhas} · {folha.Nome}" : $"Folha {_paginaAtual + 1} de {totalFolhas}  ·  {folha.Nome}";
            }
            else
            {
                _preview.Poster = null;
                _preview.MensagemVazia = "Adicione uma foto para montar o pôster.\nCada foto da lista vira um pôster.";
                _rotuloPagina.Text = "Nenhuma folha";
            }
            _preview.Invalidate();
            _btnAnterior.Enabled = _paginaAtual > 0;
            _btnProxima.Enabled = _paginaAtual < totalFolhas - 1;
            _btnNovaFolha.Visible = false;
            if (_miniaturas != null) _miniaturas.Ativa = _paginaAtual;
            return;
        }

        _preview.MensagemVazia = null;
        int total = Math.Max(1, _paginas.Count);
        _paginaAtual = Math.Clamp(indice, 0, total - 1);
        _preview.Poster = _montandoPoster && _folhasSeparadas ? VisaoSeparadaDaMontagem(_paginaAtual) : null;
        _preview.LayoutFolha = _layout;
        _preview.Preset = _presetEfetivo;
        _preview.Pecas = _paginas.Count > 0 ? _paginas[_paginaAtual] : [];
        _preview.TotalPaginas = total;
        _preview.PaginaAtiva = _paginaAtual;
        AtualizarCelulasPreview();
        _preview.LimparSelecao();
        if (_escolhidas.Count > 0 && EditandoPagina) _preview.Selecionar(EscolhidasNaFolha()); // escolhidas na lista continuam
        if (rolar) _preview.RolarAte(_paginaAtual);
        _preview.Invalidate();
        AtualizarBarraEdicao();
        AtualizarRotuloPagina();
        PedirAtualizarPosicao();
        if (_miniaturas != null) _miniaturas.Ativa = _paginaAtual;
    }

    private void AtualizarRotuloPagina()
    {
        if (_modoPoster) return; // o pôster escreve o dele
        int total = Math.Max(1, _paginas.Count);
        int pagina = PaginaNaTela;
        string nome = _montandoPoster ? "Pôster" : "Página";
        _rotuloPagina.Text = (_frenteVerso && _paginas.Count > 0, _paginaCurta) switch
        {
            (true, false) => $"Folha {pagina / 2 + 1} de {total / 2}  ·  {(pagina % 2 == 0 ? "FRENTE" : "VERSO")}",
            (true, true) => $"{pagina / 2 + 1} / {total / 2} · {(pagina % 2 == 0 ? "Frente" : "Verso")}",
            (false, false) => $"{nome} {pagina + 1} de {total}",
            (false, true) => $"{pagina + 1} / {total}",
        };
        _btnAnterior.Enabled = pagina > 0;
        _btnProxima.Enabled = pagina < total - 1;
        _btnNovaFolha.Visible = !_frenteVerso;
        _btnNovaFolha.Enabled = ModoLivreElementos || ProntoSimples;
    }

    private void AtualizarResumo()
    {
        if (_modoPoster)
        {
            _resumoLista.Text = _itens.Count == 0
                ? "Nenhuma imagem"
                : $"{_itens.Count} foto(s) → {_folhasPoster.Count} folha(s) de pôster";
            // Alerta de resolução no tamanho do pôster.
            foreach (var linha in _listaImagens.Controls.OfType<LinhaImagem>())
            {
                var plano = PlanoPara(linha.Item.LarguraGirada, linha.Item.AlturaGirada);
                double dpi = plano == null ? 0 : EncaixeImagem.DpiEfetivo(plano.Imagem);
                linha.MostrarAlertaResolucao(EncaixeImagem.ResolucaoBaixa(dpi) ? dpi : null);
                linha.MostrarMedida(null);
            }
            int baixasPoster = _listaImagens.Controls.OfType<LinhaImagem>().Count(l => l.AlertaResolucao);
            if (baixasPoster > 0) _resumoLista.Text += $"\n⚠ {baixasPoster} com resolução baixa para esse tamanho";
            return;
        }

        // Frente e verso: etiqueta FRENTE / VERSO em cada linha da lista.
        var linhas = _listaImagens.Controls.OfType<LinhaImagem>().ToList();
        for (int i = 0; i < linhas.Count; i++)
            linhas[i].DefinirPapel(!_frenteVerso ? null
                : i % 2 == 0 ? (i + 1 < linhas.Count ? $"FRENTE {i / 2 + 1}" : "SEM VERSO") : $"VERSO {i / 2 + 1}");

        bool livre = ModoLivreElementos;
        // Medida de cada foto: no livre, a dela; num tamanho pronto, a do tamanho escolhido ou a própria da foto.
        bool comMedida = livre || ProntoSimples;
        foreach (var l in linhas)
        {
            if (comMedida && _layout != null && TamanhoNaFolha(l.Item) is { Largura: > 0 } m) l.MostrarMedida(m.Largura, m.Altura);
            else l.MostrarMedida(null);
        }
        AtualizarRepetir();

        int pecas = _frenteVerso ? PecasFrente() : _paginas.Sum(p => p.Count);
        _resumoLista.Text = _itens.Count == 0 ? "Nenhuma imagem"
            : _montandoPoster ? $"{pecas} foto(s) em {_paginas.Count} pôster(es) · {TotalFolhasDaMontagem} folha(s) A4"
            : _frenteVerso
                ? $"{pecas} cartão(ões) · {_paginas.Count / 2} folha(s) frente e verso" +
                  (_itens.Count % 2 == 1 ? "\n⚠ A última foto está sem verso (fica de fora)" : _itens.Count < 2 ? "\nAdicione a foto do verso" : "")
                : $"{_itens.Count} imagem(ns) · {pecas} peça(s) · {_paginas.Count} folha(s)";

        if (_btnCompletar == null || _layout == null) return; // ainda montando a tela
        int faltam = Fila.PecasFaltando(pecas, _layout.PorFolha);
        _btnCompletar.Enabled = _itens.Count > 0 && faltam > 0;
        _btnCompletar.Text = _itens.Count == 0 ? "Completar folha"
            : faltam > 0 ? $"Completar folha (faltam {faltam})"
            : "✔ Folha completa";

        // Alerta de resolução: todas as células têm o mesmo tamanho, basta a primeira.
        foreach (var linha in _listaImagens.Controls.OfType<LinhaImagem>())
        {
            double? alerta = null;
            // Modo livre: cada foto na sua medida; com molde: todas as células têm o mesmo tamanho (basta a primeira).
            Retangulo? celula = livre || (ProntoSimples && linha.Item.TemMedidaPronta)
                ? (TamanhoNaFolha(linha.Item) is var (ml, ma) && ml > 0 ? new Retangulo(0, 0, ml, ma) : null)
                : _layout.PorFolha > 0 ? _layout.Celulas[0] : null;
            if (celula is Retangulo cel)
            {
                var (pos, _) = EncaixeImagem.CalcularComRotacao(linha.Item.LarguraPx, linha.Item.AlturaPx, cel,
                    linha.Item.EncaixeCom(_presetEfetivo.Encaixe), _presetEfetivo.GirarImagemAuto, linha.Item.Rotacao);
                double dpi = EncaixeImagem.DpiEfetivo(pos);
                if (EncaixeImagem.ResolucaoBaixa(dpi)) alerta = dpi;
            }
            linha.MostrarAlertaResolucao(alerta);
        }
        int baixas = _listaImagens.Controls.OfType<LinhaImagem>().Count(l => l.AlertaResolucao);
        if (baixas > 0) _resumoLista.Text += $"\n⚠ {baixas} com resolução baixa (passe o mouse no ⚠)";
    }
}
