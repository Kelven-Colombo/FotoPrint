using FotoPrint.Core;

namespace FotoPrint.App;

sealed partial class MainForm
{
    // ---------------- Copiar / colar ----------------

    /// <summary>Peças copiadas com Ctrl+C (foto + quantas cópias).</summary>
    private List<(ItemImagem Item, int Copias)> _copiadas = [];
    /// <summary>Marca na área de transferência do Windows: "o último Ctrl+C foi de peças do FotoPrint".</summary>
    private const string FormatoPecas = "FotoPrint.Pecas";

    /// <summary>Onde estavam as peças copiadas (moldura e giro), para colar no mesmo lugar numa folha manual.</summary>
    private List<(Retangulo Moldura, double Giro)> _posicoesCopiadas = [];

    private void CopiarPecas(List<(ItemImagem Item, int Copias)> alvo, IReadOnlyList<int>? indices = null)
    {
        if (alvo.Count == 0) return;
        _copiadas = [.. alvo];
        var celulas = CelulasDaPagina(_paginaAtual);
        var giros = GiroDasPecas(_paginaAtual);
        _posicoesCopiadas = (indices ?? []).Where(i => i >= 0 && i < celulas.Count)
            .Select(i => (celulas[i], giros != null && i < giros.Count ? giros[i] : 0)).ToList();
        try
        {
            var dados = new DataObject();
            dados.SetData(FormatoPecas, "1");
            Clipboard.SetDataObject(dados, copy: false);
        }
        catch (System.Runtime.InteropServices.ExternalException) { /* área de transferência ocupada: segue só com a cópia interna */ }
    }

    private bool PodeColar()
    {
        try
        {
            return _copiadas.Count > 0 || Clipboard.ContainsFileDropList() || Clipboard.ContainsImage();
        }
        catch (System.Runtime.InteropServices.ExternalException) { return _copiadas.Count > 0; }
    }

    /// <summary>
    /// Ctrl+V: peças copiadas aqui viram mais cópias; arquivos copiados no Explorador e imagens copiadas
    /// (ex.: um print) entram na lista.
    /// </summary>
    /// <param name="ponto">Ponto na tela da prévia (botão direito no papel): o que for colado vai para lá.</param>
    private async void Colar(Point? ponto = null)
    {
        if (ponto is Point p && _preview.PontoNaFolha(p) is var (folha, mm)) { _paginaAtual = folha; _pontoColar = mm; }
        try { await ColarDaAreaDeTransferencia(); }
        finally { _pontoColar = null; }
    }

    private async Task ColarDaAreaDeTransferencia()
    {
        try
        {
            if (Clipboard.ContainsData(FormatoPecas) && _copiadas.Count > 0) { ColarPecas(); return; }
            if (Clipboard.ContainsFileDropList())
            {
                await AdicionarNaFolhaAtiva(Clipboard.GetFileDropList().Cast<string>().ToList());
                return;
            }
            if (Clipboard.ContainsImage())
            {
                using var imagem = Clipboard.GetImage();
                if (imagem != null)
                {
                    var pasta = Path.Combine(Path.GetTempPath(), "FotoPrint");
                    Directory.CreateDirectory(pasta);
                    var arquivo = Path.Combine(pasta, $"colada-{DateTime.Now:yyyyMMdd-HHmmss}.png");
                    imagem.Save(arquivo, System.Drawing.Imaging.ImageFormat.Png);
                    await AdicionarNaFolhaAtiva([arquivo]);
                    return;
                }
            }
        }
        catch (System.Runtime.InteropServices.ExternalException) { /* área de transferência ocupada */ }
        if (_copiadas.Count > 0) ColarPecas();
    }

    /// <summary>
    /// Colar arquivos ou imagem de fora (Ctrl+V ou botão direito na folha): as fotos entram na folha ATIVA, como as
    /// peças copiadas aqui. Sem folha ainda (ou no pôster / frente e verso), só entram na lista. Um passo no Ctrl+Z.
    /// </summary>
    private async Task AdicionarNaFolhaAtiva(List<string> arquivos)
    {
        var antes = _itens.ToHashSet();
        int pagina = _paginaAtual;
        // No pôster vazio, a foto ocupa o pôster (não importa o ponto onde foi solta).
        bool tinhaFolhas = !(_montandoPoster && antes.Count == 0) && (_paginas.Count > 0 && _itens.Count > 0 || _folhasEmBranco.Count > 0);
        _historicoSuspenso++;
        try
        {
            await AdicionarArquivos(arquivos);
            if (IsDisposed) return;
            var novos = _itens.Where(i => !antes.Contains(i)).ToList();
            if (!tinhaFolhas || novos.Count == 0 || _modoPoster || !PodeMexerEntreFolhas(avisar: false)) return;
            _itens.RemoveAll(novos.Contains);
            RecriarLinhas();
            Recalcular();
            var (copiadas, posicoes) = (_copiadas, _posicoesCopiadas);
            _copiadas = novos.Select(i => (i, i.Copias)).ToList();
            _posicoesCopiadas = [];
            _paginaAtual = Math.Clamp(pagina, 0, Math.Max(0, _paginas.Count - 1));
            if (!ColarNaFolhaAtiva())
            {
                _itens.AddRange(novos);
                RecriarLinhas();
                Recalcular();
            }
            (_copiadas, _posicoesCopiadas) = (copiadas, posicoes);
        }
        finally
        {
            _historicoSuspenso--;
            if (!IsDisposed) RegistrarEstado();
        }
    }

    /// <summary>Ctrl+X: copia e tira as peças; o Ctrl+V põe na folha que estiver ativa (para levar de uma folha a outra).</summary>
    private void RecortarPecas(IReadOnlyList<int> indices)
    {
        if (ImpedidoPelaTrava(indices)) return;
        var alvo = PecasPorFoto(indices);
        if (alvo.Count == 0) return;
        CopiarPecas(alvo, indices);
        RemoverSelecao(indices);
    }

    private void ColarPecas()
    {
        if (ColarNaFolhaAtiva()) return;
        foreach (var (item, copias) in _copiadas)
        {
            if (_itens.Contains(item)) item.Copias = Math.Min(999, item.Copias + copias);
            else
            {
                // A foto foi removida depois de copiar: volta para a lista.
                item.Copias = copias;
                _itens.Add(item);
            }
        }
        RecriarLinhas();
        Recalcular();
    }
}
