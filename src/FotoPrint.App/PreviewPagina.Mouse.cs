using System.Drawing.Drawing2D;
using FotoPrint.Core;

namespace FotoPrint.App;

sealed partial class PreviewPagina
{
    // ---------------- Mouse ----------------

    protected override void OnMouseWheel(MouseEventArgs e)
    {
        base.OnMouseWheel(e);
        if (ModifierKeys.HasFlag(Keys.Control))
        {
            DefinirZoom(e.Delta > 0 ? _zoom * 1.2f : _zoom / 1.2f, e.Location);
            return;
        }
        // Pôster sem zoom: a rodinha troca de folha. Fotos: a tira de folhas rola (como no Canva).
        if (_zoom > 1f || N > 1 || Poster == null)
        {
            if (_zoom <= 1f && N <= 1) { RolarPagina?.Invoke(e.Delta < 0 ? 1 : -1); return; }
            float passo = e.Delta * 0.6f;
            _pan = ModifierKeys.HasFlag(Keys.Shift) ? new PointF(_pan.X + passo, _pan.Y) : new PointF(_pan.X, _pan.Y + passo);
            LimitarPan();
            Invalidate();
            AtualizarPaginaVisivel(ativar: true);
            return;
        }
        RolarPagina?.Invoke(e.Delta < 0 ? 1 : -1);
    }

    /// <summary>Peça sob o mouse (contorno de "passar o mouse", como no Canva); -1 = nenhuma.</summary>
    private int _sobMouse = -1;

    protected override void OnMouseLeave(EventArgs e)
    {
        base.OnMouseLeave(e);
        if (_controleSob != null) { _controleSob = null; _dicaBarra.Hide(this); Invalidate(); }
        if (_sobMouse >= 0) { _sobMouse = -1; Invalidate(); }
        if (_botaoSob >= 0) { _botaoSob = -1; _dicaBarra.Hide(this); Invalidate(); }
    }

    /// <summary>A seleção mudou (clique, laço, Ctrl+A, Esc...). Avisado depois de pintar.</summary>
    public event Action? SelecaoMudou;
    private string _ultimaSelecao = "";

    /// <summary>A pessoa clicou numa foto da folha (número da peça) ou no vazio (-1): o painel acompanha.</summary>
    public event Action<int>? ClicouNaPeca;

    protected override void OnMouseDown(MouseEventArgs e)
    {
        if (e.Button == MouseButtons.Left && BotaoBarraEm(e.Location) == null && ControleDaFolhaEm(e.Location) is { } cf)
        {
            Focus();
            if (cf.Ativo) AcaoNaFolha?.Invoke(cf.Id, cf.Folha);
            return;
        }
        bool conta = e.Button == MouseButtons.Left && LayoutFolha != null && Poster == null && !Recortando && BotaoBarraEm(e.Location) == null;
        TratarMouseDown(e);
        if (!conta || Recortando || LayoutFolha == null) return;
        if (_acao == Acao.Laco) { if (_selecao.Count == 0) ClicouNaPeca?.Invoke(-1); return; }
        int i = CelulaEm(ParaMm(e.Location), soComFoto: true);
        if (i >= 0) ClicouNaPeca?.Invoke(i);
        else if (_modo == ModoEdicao.MoverFoto) ClicouNaPeca?.Invoke(-1);
    }

    private void TratarMouseDown(MouseEventArgs e)
    {
        base.OnMouseDown(e);
        Focus();
        if (LayoutFolha == null || Preset == null) return;
        if (N > 1 && !Recortando && e.Button != MouseButtons.Middle && FolhaEm(e.Location) is int folha && folha >= 0 && folha != PaginaAtiva)
            PaginaAtivada?.Invoke(folha); // troca as peças/molduras para as desta folha antes de tratar o clique
        _ultimoPx = e.Location;
        var mm = ParaMm(e.Location);
        _inicioMm = _ultimoMm = mm;

        if (e.Button == MouseButtons.Middle) { _acao = Acao.Pan; return; }
        if (Recortando)
        {
            if (e.Button != MouseButtons.Left) return;
            // O recorte trabalha "dentro" da peça: com a peça girada na folha, o mouse é girado ao contrário.
            if (BotaoRecorteEm(e.Location) is { } br)
            {
                ClicouBarraRecorte(br.Id, new Point((int)br.R.Left, (int)br.R.Bottom + 6));
                return;
            }
            var local = Local(mm);
            _recInicioLocal = local;
            _recSelInicial = _recSel;
            _recFotoInicial = _recFoto;
            if (NaAlcaGiroRecorte(e.Location))
            {
                _recAnguloInicio = _recAngulo;
                _recAnguloMouse = AnguloAte(_recCentro, mm);
                _acao = Acao.RecorteGirar;
                return;
            }
            _recLados = AlcaRecorteEm(e.Location);
            if (_recLados != LadosRecorte.Nenhum) _acao = Acao.RecorteAlca;
            else if (Dentro(_recNaMoldura ? _recFoto : _recSel, local)) _acao = Acao.RecorteMover;
            else if (!Dentro(_recFoto, local)) AplicarRecorte(); // clicou fora da foto: termina, como no Word
            return;
        }
        if (e.Button == MouseButtons.Right)
        {
            // Botão direito numa foto: menu Girar / Duplicar / Remover (em qualquer modo, menos no pôster).
            int i = Poster == null ? CelulaEm(mm, soComFoto: true) : -1;
            if (i < 0)
            {
                // Papel (fora das peças): colar e mexer na folha.
                if (Poster == null && FolhaEm(e.Location) >= 0) MenuFolha?.Invoke(e.Location);
                return;
            }
            List<int> alvo;
            if (_modo == ModoEdicao.Layout && _selecao.Contains(i)) alvo = [.. _selecao];
            else
            {
                alvo = [i];
                if (_modo == ModoEdicao.Layout) { _selecao.Clear(); _selecao.Add(i); Invalidate(); }
            }
            MenuPeca?.Invoke(alvo, e.Location);
            return;
        }
        if (e.Button != MouseButtons.Left) return;
        bool ctrl = ModifierKeys.HasFlag(Keys.Control);
        // Como no Canva: Shift + clique também soma/tira da seleção (só ao clicar numa peça; nas alças o Shift é outra coisa).
        bool somar = ctrl || ModifierKeys.HasFlag(Keys.Shift);

        if (_modo == ModoEdicao.MoverFoto)
        {
            int i = CelulaEm(mm, soComFoto: true);
            if (i >= 0)
            {
                _acao = Acao.Foto;
                _indiceFoto = i;
                EdicaoIniciada?.Invoke();
                return;
            }
        }
        else if (_modo == ModoEdicao.Layout)
        {
            // Barra flutuante em cima da seleção (Duplicar, Excluir, Posição, ⋯).
            if (e.Button == MouseButtons.Left && BotaoBarraEm(e.Location) is { } achado)
            {
                BarraClicada?.Invoke(achado.B.Id, new Point((int)achado.R.Left, (int)achado.R.Bottom + 6));
                return;
            }
            // Alça ↻ (uma peça selecionada): girar livremente, como no Word/Canva.
            if (_selecao.Count == 1 && !ctrl && !SelecaoBloqueada && NaAlcaGiro(e.Location))
            {
                _indiceGiro = _selecao.Min;
                _molduraGiro = CelulasAtuais[_indiceGiro];
                _giroInicial = _giroAtual = Giro(_indiceGiro);
                _anguloInicial = AnguloAte(_molduraGiro, mm);
                _acao = Acao.Girar;
                EdicaoIniciada?.Invoke();
                return;
            }
            if (PodeEsticar && !SelecaoBloqueada && AlcaLadoEm(e.Location) is var lado && lado != Bordas.Nenhuma)
            {
                // Como no Canva: a alça do lado corta a foto; com Shift, deforma (estica). Ctrl (pode já vir apertado):
                // o lado oposto anda junto.
                IniciarEsticar(lado, cortar: !ModifierKeys.HasFlag(Keys.Shift));
                return;
            }
            if (_selecao.Count > 0 && !ctrl && !SelecaoBloqueada && AlcaEm(e.Location) is Canto canto)
            {
                // Shift num canto: estica sem manter a proporção (deforma), como no Word.
                if (ModifierKeys.HasFlag(Keys.Shift) && PodeEsticar) { IniciarEsticar(BordasDoCanto(canto), cortar: false); return; }
                _canto = canto;
                IniciarGrupo(Acao.Redimensionar);
                return;
            }
            int i = CelulaEm(mm, soComFoto: false);
            if (i >= 0)
            {
                var membros = ComGrupo(i).ToList();
                if (somar)
                {
                    if (_selecao.Contains(i)) _selecao.ExceptWith(membros); else _selecao.UnionWith(membros);
                    Invalidate();
                    if (!_selecao.Contains(i)) return; // tirou da seleção: não arrasta
                }
                else if (!_selecao.Contains(i))
                {
                    _selecao.Clear();
                    _selecao.UnionWith(membros);
                }
                if (SelecaoBloqueada) { Invalidate(); return; } // travada: só seleciona
                IniciarGrupo(Acao.Mover);
                return;
            }
            // Fundo: laço de seleção (com Ctrl, soma à seleção atual).
            if (!ctrl) _selecao.Clear();
            _lacoSoma = ctrl;
            _acao = Acao.Laco;
            Invalidate();
            return;
        }
        if (_zoom > 1f || N > 1) _acao = Acao.Pan;
    }

    private void IniciarGrupo(Acao acao)
    {
        var celulas = CelulasAtuais;
        _grupo = _selecao.Where(i => i < celulas.Count).ToList();
        if (_grupo.Count == 0) return;
        _moldurasIniciais = _grupo.Select(i => celulas[i]).ToList();
        _grupoInicial = _grupo.Select(Caixa).ToList();
        _grupoUltimo = [.. _grupoInicial];
        _fixos = Enumerable.Range(0, Ocupadas).Where(i => !_selecao.Contains(i)).Select(Caixa).ToList();
        _acao = acao;
        Invalidate();
        EdicaoIniciada?.Invoke();
    }

    protected override void OnMouseMove(MouseEventArgs e)
    {
        base.OnMouseMove(e);
        _mouseAgora = e.Location;
        if (LayoutFolha == null || Preset == null) return;
        if (_acao == Acao.Nenhuma && AtualizarControleSob(e.Location))
        {
            if (_sobMouse >= 0) { _sobMouse = -1; Invalidate(); }
            Cursor = Cursors.Hand;
            return;
        }
        // Em cima da aba de outro projeto: as peças voltam ao lugar e quem cuida é a janela.
        if (_acao == Acao.Mover && ArrastouPara?.Invoke(PointToScreen(e.Location)) == true)
        {
            _rolagemAuto.Stop();
            if (!_foraDaPrevia)
            {
                _foraDaPrevia = true;
                VoltarGrupo();
            }
            return;
        }
        _foraDaPrevia = false;
        var mm = ParaMm(e.Location);
        if (_acao is Acao.Mover or Acao.Laco && N > 1)
        {
            _mouseArraste = e.Location;
            if (!_rolagemAuto.Enabled) _rolagemAuto.Start();
        }

        switch (_acao)
        {
            case Acao.Pan:
                _pan = new PointF(_pan.X + e.X - _ultimoPx.X, _pan.Y + e.Y - _ultimoPx.Y);
                LimitarPan();
                Invalidate();
                AtualizarPaginaVisivel(ativar: true);
                break;

            case Acao.Foto when _indiceFoto < Pecas.Count:
                var item = Pecas[_indiceFoto];
                // Peça girada na folha: o arraste vira o movimento "dentro" da peça (gira o arraste ao contrário).
                double rad = Giro(_indiceFoto) * Math.PI / 180;
                double mx = mm.X - _ultimoMm.X, my = mm.Y - _ultimoMm.Y;
                double ax = mx * Math.Cos(rad) + my * Math.Sin(rad);
                double ay = -mx * Math.Sin(rad) + my * Math.Cos(rad);
                (item.DeslocX, item.DeslocY) = EncaixeImagem.DeslocarComRotacao(item.LarguraPx, item.AlturaPx,
                    CelulasAtuais[_indiceFoto], item.EncaixeCom(Preset.Encaixe), Preset.GirarImagemAuto, item.Rotacao,
                    item.DeslocX, item.DeslocY, ax, ay);
                Invalidate();
                break;

            case Acao.Mover when N > 1 && FolhaEm(e.Location) is int outra && outra >= 0 && outra != PaginaAtiva:
            {
                // Arrastando para outra folha: as peças voltam ao lugar e um "fantasma" mostra onde vão cair.
                if (_destinoFolha < 0) AplicarGrupo(_grupoInicial);
                _destinoFolha = outra;
                _guias = [];
                _espacos = [];
                double dx = mm.X - _inicioMm.X, dy = mm.Y - _inicioMm.Y - (outra - PaginaAtiva) * PassoFolhaMm;
                var caixas = EdicaoPagina.MoverGrupo(_grupoInicial, dx, dy, Livre);
                _fantasmas = caixas;
                Invalidate();
                break;
            }

            case Acao.Mover:
            {
                if (_destinoFolha >= 0) { _destinoFolha = -1; _fantasmas = []; Invalidate(); }
                // Uma foto levada para cima de uma moldura vazia: destaca a moldura (soltando, a foto entra nela).
                _vaziaSobMouse = -1;
                if (_grupo.Count == 1 && _grupo[0] < Pecas.Count && !Pecas[_grupo[0]].Vazia)
                    for (int j = Ocupadas - 1; j >= 0; j--)
                    {
                        if (j == _grupo[0] || !EdicaoPagina.PontoDentroGirado(CelulasAtuais[j], Giro(j), mm.X, mm.Y)) continue;
                        if (Pecas[j].Vazia) _vaziaSobMouse = j;
                        break;
                    }
                MostrarMolduraAlvo(PaginaAtiva, _vaziaSobMouse >= 0 ? CelulasAtuais[_vaziaSobMouse] : null,
                    _vaziaSobMouse >= 0 ? Giro(_vaziaSobMouse) : 0, _vaziaSobMouse >= 0 ? FormaDaPeca(_vaziaSobMouse) : FormaMoldura.Retangulo);
                double dx = mm.X - _inicioMm.X, dy = mm.Y - _inicioMm.Y;
                var area = LayoutFolha.AreaUtil;
                // Guias "imã" (como no Canva). Segurando Alt, move livre.
                if (!ModifierKeys.HasFlag(Keys.Alt))
                {
                    var (escala, _, _) = Transformacao();
                    var envolvente = EdicaoPagina.Mover(EdicaoPagina.Envolvente(_grupoInicial), dx, dy, Livre);
                    var (gx, gy, _) = Guias.Alinhar(envolvente, _fixos, area, LayoutFolha.Papel, LimiarGuiaPx / escala, LimiarMargemPx / escala);
                    // Onde a guia de borda/centro não pegou, gruda no espaço igual (fileiras com o mesmo espaço).
                    var guiado = envolvente with { X = envolvente.X + gx, Y = envolvente.Y + gy };
                    var (ex, ey, _) = Espacos.Igualar(guiado, _fixos, LimiarGuiaPx / escala, Math.Abs(gx) < 1e-9, Math.Abs(gy) < 1e-9);
                    dx = guiado.X + ex - EdicaoPagina.Envolvente(_grupoInicial).X;
                    dy = guiado.Y + ey - EdicaoPagina.Envolvente(_grupoInicial).Y;
                }
                // Como no Canva, a peça vai para onde o mouse levar, até para fora do papel (a margem só "puxa" pelo imã).
                var novos = PermitirSobrepor ? EdicaoPagina.MoverGrupo(_grupoInicial, dx, dy, Livre)
                    : EdicaoPagina.MoverGrupoSemSobrepor(_grupoInicial, _grupoUltimo, dx, dy, Livre, _fixos);
                // Guias que valem na posição final (depois de encostar em outra peça, pode ter mudado).
                _guias = ModifierKeys.HasFlag(Keys.Alt) ? []
                    : Guias.Alinhar(EdicaoPagina.Envolvente(novos), _fixos, area, LayoutFolha.Papel, 0.02).Linhas;
                _espacos = ModifierKeys.HasFlag(Keys.Alt) ? [] : Espacos.Igualar(EdicaoPagina.Envolvente(novos), _fixos, 0).Marcas;
                AplicarGrupo(novos);
                break;
            }

            case Acao.Redimensionar:
                // Imã também ao redimensionar (como no Canva): o canto puxado gruda nas bordas das outras peças e na margem.
                if (!ModifierKeys.HasFlag(Keys.Alt))
                {
                    var (escalaR, _, _) = Transformacao();
                    var (cx, cy) = Guias.GrudarCanto(mm.X, mm.Y, _fixos, LayoutFolha.AreaUtil, LayoutFolha.Papel,
                        LimiarGuiaPx / escalaR, LimiarMargemPx / escalaR);
                    mm = new PointF((float)cx, (float)cy);
                }
                var desejado = EdicaoPagina.RedimensionarGrupo(_grupoInicial, _canto, mm.X, mm.Y, Livre);
                var redimensionados = PermitirSobrepor ? desejado.ToList() : EdicaoPagina.SemSobrepor(_grupoUltimo, desejado, _fixos);
                _guias = ModifierKeys.HasFlag(Keys.Alt) ? []
                    : Guias.Alinhar(EdicaoPagina.Envolvente(redimensionados), _fixos, LayoutFolha.AreaUtil, LayoutFolha.Papel, 0.02).Linhas;
                AplicarGrupo(redimensionados);
                break;

            case Acao.Esticar:
            {
                var (ex, ey) = _secoIndice >= 0 ? LimitarCorteSeco(mm.X, mm.Y) : (mm.X, mm.Y);
                // Ctrl no corte seco: o lado oposto anda junto (o centro fica), sem passar da foto dos dois lados.
                var esticado = _secoIndice >= 0 && ModifierKeys.HasFlag(Keys.Control)
                    ? [EdicaoPagina.EsticarSimetrico(_secoCaixa0, _bordas, mm.X, mm.Y, LimiteCorteSeco())]
                    : EdicaoPagina.EsticarGrupo(_grupoInicial, _bordas, ex, ey, Livre);
                var novos = PermitirSobrepor ? esticado : EdicaoPagina.SemSobrepor(_grupoUltimo, esticado, _fixos);
                _grupoUltimo = novos;
                var mudancas = new Dictionary<int, Retangulo>();
                for (int k = 0; k < _grupo.Count; k++)
                    mudancas[_grupo[k]] = EdicaoPagina.MolduraPelaCaixaEsticada(_moldurasIniciais[k], Giro(_grupo[k]), _grupoInicial[k], novos[k]);
                CelulasAlteradas?.Invoke(mudancas);
                break;
            }

            case Acao.Laco:
                Invalidate();
                break;

            case Acao.RecorteAlca:
            {
                var local = Local(mm);
                double travada = RazaoRecorte();
                if (_recNaMoldura)
                    _recFoto = Core.Recorte.EscalarFoto(_recFotoInicial, _recSel, _recLados,
                        local.X - _recInicioLocal.X, local.Y - _recInicioLocal.Y, esticar: ModifierKeys.HasFlag(Keys.Shift));
                else if (travada > 0)
                    // Proporção pronta escolhida: qualquer alça mantém a proporção.
                    _recSel = Core.Recorte.ArrastarAlcaTravada(_recSelInicial, _recFoto, _recLados,
                        local.X - _recInicioLocal.X, local.Y - _recInicioLocal.Y, minimo: 2, travada);
                else
                {
                    // Shift num canto: mantém a proporção do recorte.
                    double prop = ModifierKeys.HasFlag(Keys.Shift) ? _recSelInicial.Largura / _recSelInicial.Altura : 0;
                    _recSel = Core.Recorte.ArrastarAlca(_recSelInicial, _recFoto, _recLados,
                        local.X - _recInicioLocal.X, local.Y - _recInicioLocal.Y, minimo: 2, prop);
                }
                Invalidate();
                break;
            }

            case Acao.RecorteMover:
            {
                var local = Local(mm);
                if (_recNaMoldura)
                    _recFoto = Core.Recorte.MoverFoto(_recFotoInicial, _recSel, local.X - _recInicioLocal.X, local.Y - _recInicioLocal.Y);
                else
                    _recSel = Core.Recorte.Mover(_recSelInicial, _recFoto, local.X - _recInicioLocal.X, local.Y - _recInicioLocal.Y);
                Invalidate();
                break;
            }

            case Acao.RecorteGirar:
                _recAngulo = AjustarGiro(_recAnguloInicio + AnguloAte(_recCentro, mm) - _recAnguloMouse);
                Invalidate();
                break;

            case Acao.Girar:
            {
                double giro = AjustarGiro(_giroInicial + AnguloAte(_molduraGiro, mm) - _anguloInicial);
                _giroAtual = giro;
                // Gira no lugar (pode passar da margem, como no Canva).
                var moldura = EdicaoPagina.CaberGirado(_molduraGiro, giro, Livre);
                GiroAlterado?.Invoke(_indiceGiro, giro, moldura);
                break;
            }

            default:
                AtualizarCursor(e.Location, mm);
                if (AtualizarBotaoSob(e.Location)) { Cursor = Cursors.Hand; break; }
                if (AtualizarBotaoRecorteSob(e.Location)) { Cursor = Cursors.Hand; break; }
                // Como no Canva: a peça sob o mouse ganha um contorno.
                int sob = _modo == ModoEdicao.Layout && !Recortando && Poster == null ? CelulaEm(mm, soComFoto: true) : -1;
                if (sob != _sobMouse) { _sobMouse = sob; Invalidate(); }
                break;
        }
        _ultimoPx = e.Location;
        _ultimoMm = mm;
    }

    /// <summary>Arrastando peças: a janela responde True quando o ponto (na tela) é a aba de outro projeto.</summary>
    public Func<Point, bool>? ArrastouPara { get; set; }
    /// <summary>Soltou o botão em cima da aba de outro projeto? (True = a janela já cuidou.)</summary>
    public Func<bool>? SoltouFora { get; set; }
    private bool _foraDaPrevia;

    private void VoltarGrupo()
    {
        AplicarGrupo(_grupoInicial);
        _destinoFolha = -1;
        _fantasmas = [];
        _guias = [];
        _espacos = [];
        _vaziaSobMouse = -1;
        _alvoMoldura = null;
        Invalidate();
    }

    /// <summary>Larga o arraste no meio: as peças voltam para onde estavam. False = não havia arraste.</summary>
    public bool DesistirDoArraste()
    {
        if (_acao != Acao.Mover) return false;
        _rolagemAuto.Stop();
        VoltarGrupo();
        _acao = Acao.Nenhuma;
        _foraDaPrevia = false;
        return true;
    }

    /// <summary>Recebe as novas CAIXAS do grupo e devolve as molduras correspondentes (mesmo giro).</summary>
    private void AplicarGrupo(List<Retangulo> novos)
    {
        _grupoUltimo = novos;
        var mudancas = new Dictionary<int, Retangulo>();
        for (int k = 0; k < _grupo.Count; k++)
            mudancas[_grupo[k]] = EdicaoPagina.MolduraPelaCaixa(_moldurasIniciais[k], _grupoInicial[k], novos[k]);
        CelulasAlteradas?.Invoke(mudancas);
    }

    /// <summary>Ângulo (graus) do centro da moldura até o ponto.</summary>
    /// <summary>Como o Print &amp; Cut do Studio: cantos das marcas hachurados e as marcas (só na tela; o Studio imprime as dele).</summary>
    private static void DesenharMarcasSilhouette(Graphics g, Papel papel,
        (IReadOnlyList<Retangulo> Zonas, double InsetMm, double ComprimentoMm) m, float escala)
    {
        using (var hachura = new HatchBrush(HatchStyle.DiagonalCross, Color.FromArgb(110, 150, 150, 160), Color.FromArgb(30, 220, 120, 120)))
            foreach (var z in m.Zonas)
                g.FillRectangle(hachura, (float)z.X, (float)z.Y, (float)z.Largura, (float)z.Altura);
        var (quadrado, linhas) = FotoPrint.Core.MarcasSilhouette.Desenho(papel, m.InsetMm, m.ComprimentoMm);
        using var tinta = new SolidBrush(Color.FromArgb(200, 30, 30, 30));
        g.FillRectangle(tinta, (float)quadrado.X, (float)quadrado.Y, (float)quadrado.Largura, (float)quadrado.Altura);
        using var caneta = new Pen(Color.FromArgb(200, 30, 30, 30), Math.Max(0.5f, 2f / escala));
        foreach (var (x1, y1, x2, y2) in linhas) g.DrawLine(caneta, (float)x1, (float)y1, (float)x2, (float)y2);
    }

    private static double AnguloAte(Retangulo moldura, PointF mm) =>
        AnguloAte(new PointF((float)(moldura.X + moldura.Largura / 2), (float)(moldura.Y + moldura.Altura / 2)), mm);

    private static double AnguloAte(PointF centro, PointF mm) => Math.Atan2(mm.Y - centro.Y, mm.X - centro.X) * 180 / Math.PI;

    /// <summary>Giro arrastado na alça ↻: de 0 a 360, "imã" de 3° em 0/45/90... e, com Shift, de 15 em 15°.</summary>
    private static double AjustarGiro(double giro)
    {
        giro = ((giro % 360) + 360) % 360;
        if (ModifierKeys.HasFlag(Keys.Shift)) giro = Math.Round(giro / 15) * 15;
        else
        {
            double perto45 = Math.Round(giro / 45) * 45;
            if (Math.Abs(giro - perto45) < 3) giro = perto45;
        }
        return giro % 360;
    }

    /// <summary>Onde fica a alça ↻ na tela (embaixo da peça selecionada), ou null.</summary>
    private PointF? PosicaoAlcaGiro()
    {
        if (_modo != ModoEdicao.Layout || _selecao.Count != 1 || _selecao.Min >= Ocupadas || SelecaoBloqueada) return null;
        var caixa = ParaTela(Caixa(_selecao.Min));
        return new PointF(caixa.X + caixa.Width / 2, caixa.Bottom + DistanciaAlcaGiro);
    }

    private bool NaAlcaGiro(Point px) =>
        PosicaoAlcaGiro() is PointF p && Math.Abs(px.X - p.X) <= 12 && Math.Abs(px.Y - p.Y) <= 12;

    protected override void OnMouseUp(MouseEventArgs e)
    {
        base.OnMouseUp(e);
        _rolagemAuto.Stop();
        if (_acao == Acao.Mover && SoltouFora?.Invoke() == true) return;
        if (_acao == Acao.Mover && _vaziaSobMouse >= 0 && _grupo.Count == 1)
        {
            // Soltou a foto em cima de uma moldura vazia: a peça volta ao lugar e a foto entra na moldura.
            int origem = _grupo[0], vazia = _vaziaSobMouse;
            AplicarGrupo(_grupoInicial);
            _vaziaSobMouse = -1;
            _alvoMoldura = null;
            _acao = Acao.Nenhuma;
            _guias = [];
            _espacos = [];
            Invalidate();
            SoltouNaMoldura?.Invoke(origem, vazia);
            return;
        }
        _vaziaSobMouse = -1;
        if (_alvoMoldura != null) { _alvoMoldura = null; Invalidate(); }
        if (_acao == Acao.Mover && _destinoFolha >= 0)
        {
            int destino = _destinoFolha;
            var grupo = _grupo.ToList();
            var molduras = _fantasmas.Select((c, k) => EdicaoPagina.MolduraPelaCaixa(_moldurasIniciais[k], _grupoInicial[k], c)).ToList();
            _destinoFolha = -1;
            _fantasmas = [];
            _acao = Acao.Nenhuma;
            _selecao.Clear();
            Invalidate();
            MoverParaFolha?.Invoke(grupo, destino, molduras);
            return;
        }
        switch (_acao)
        {
            case Acao.Laco:
                var laco = RetanguloLaco();
                if (laco.Largura > 0.5 || laco.Altura > 0.5)
                {
                    for (int i = 0; i < Ocupadas; i++)
                        if (!Bloqueada(i) && EdicaoPagina.Sobrepoe(laco, Caixa(i))) _selecao.UnionWith(ComGrupo(i));
                }
                Invalidate();
                if (_selecao.Count > 0) ClicouNaPeca?.Invoke(_selecao.Min);
                break;
            case Acao.Esticar:
                _acao = Acao.Nenhuma;
                var esticadas = new Dictionary<int, int>(_esticando);
                CorteSeco = _secoIndice >= 0 ? CalcularCorteSeco() : null;
                _secoIndice = -1;
                _esticando.Clear();
                Esticou?.Invoke(esticadas, _esticarCorta);
                EdicaoConcluida?.Invoke();
                break;
            case Acao.Mover when ForaDoPapel() is { Count: > 0 } fora:
            {
                // Soltou fora do papel: essas saem da folha (as outras do grupo ficam onde foram soltas).
                var saem = fora.Select(i => (i, _moldurasIniciais[_grupo.IndexOf(i)], Giro(i))).ToList();
                _acao = Acao.Nenhuma;
                _selecao.ExceptWith(fora);
                Invalidate();
                SairamDaFolha?.Invoke(saem);
                break;
            }
            case Acao.Foto:
            case Acao.Mover:
            case Acao.Redimensionar:
            case Acao.Girar:
                EdicaoConcluida?.Invoke();
                break;
        }
        _acao = Acao.Nenhuma;
        _indiceFoto = -1;
        if (_guias.Count > 0 || _espacos.Count > 0) { _guias = []; _espacos = []; Invalidate(); }
    }

    private Retangulo RetanguloLaco()
    {
        double x = Math.Min(_inicioMm.X, _ultimoMm.X), y = Math.Min(_inicioMm.Y, _ultimoMm.Y);
        return new Retangulo(x, y, Math.Abs(_ultimoMm.X - _inicioMm.X), Math.Abs(_ultimoMm.Y - _inicioMm.Y));
    }
}
