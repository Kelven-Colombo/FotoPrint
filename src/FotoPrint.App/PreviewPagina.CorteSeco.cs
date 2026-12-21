using System.Drawing.Drawing2D;
using FotoPrint.Core;

namespace FotoPrint.App;

sealed partial class PreviewPagina
{
    // ---------- Corte seco (alça do meio do lado, como no Canva): a foto fica parada, só a borda da peça anda ----------

    private int _secoIndice = -1;
    /// <summary>A foto INTEIRA na folha (mm, já girada como aparece), a área da foto e a caixa da peça ao começar.</summary>
    private Retangulo _secoFotoVis, _secoAreaVis0, _secoCaixa0;
    private int _secoRot, _secoGiro;

    /// <summary>
    /// Resultado do último corte seco: peça, recorte (fração da foto sem o giro escolhido) e o giro escolhido que deixa
    /// a foto como estava. Null se a última esticada não foi um corte seco.
    /// </summary>
    public (int Indice, Retangulo Recorte, int Rotacao)? CorteSeco { get; private set; }

    private void PrepararCorteSeco()
    {
        _secoIndice = -1;
        if (!_esticarCorta || _grupo.Count != 1 || Preset == null) return;
        int i = _grupo[0];
        if (i >= Ocupadas || i >= CelulasAtuais.Count) return;
        var item = Pecas[i];
        var celula = CelulasAtuais[i];
        var area = Molduras.AreaDaFoto(Renderizador.MolduraDe(item), celula);
        var (pos, rot) = EncaixeImagem.CalcularComRotacao(item.LarguraPx, item.AlturaPx, area, item.EncaixeCom(Preset.Encaixe),
            Preset.GirarImagemAuto, item.Rotacao, item.DeslocX, item.DeslocY);
        if (pos.Origem.Largura <= 0 || pos.Origem.Altura <= 0 || pos.Destino.Largura <= 0) return;
        // Onde está a foto INTEIRA (sem o recorte que já tinha) na folha: o corte pode voltar a mostrar o que estava escondido.
        double sx = pos.Destino.Largura / pos.Origem.Largura, sy = pos.Destino.Altura / pos.Origem.Altura;
        var (lt, at) = EncaixeImagem.Girado(item.LarguraTotalPx, item.AlturaTotalPx, rot);
        var rc = Core.Recorte.Girar(item.Recorte ?? Core.Recorte.Inteira, rot);
        double x0 = pos.Destino.X - pos.Origem.X * sx, y0 = pos.Destino.Y - pos.Origem.Y * sy;
        var foto = new Retangulo(x0 - rc.X * lt * sx, y0 - rc.Y * at * sy, lt * sx, at * sy);
        double cx = celula.X + celula.Largura / 2, cy = celula.Y + celula.Altura / 2;
        _secoGiro = EncaixeImagem.Normalizar((int)Math.Round(Giro(i)));
        _secoFotoVis = EdicaoPagina.GirarRetangulo(foto, cx, cy, _secoGiro);
        _secoAreaVis0 = EdicaoPagina.GirarRetangulo(area, cx, cy, _secoGiro);
        _secoCaixa0 = _grupoInicial[0];
        _secoRot = rot;
        _secoIndice = i;
    }

    /// <summary>Até onde a caixa da peça pode ir em cada lado no corte seco (a foto; se a peça já passava, onde ela está).</summary>
    private Retangulo LimiteCorteSeco()
    {
        var c = _secoCaixa0;
        var a = _secoAreaVis0;
        var f = _secoFotoVis;
        double x0 = Math.Min(f.X - (a.X - c.X), c.X), x1 = Math.Max(f.Direita + (c.Direita - a.Direita), c.Direita);
        double y0 = Math.Min(f.Y - (a.Y - c.Y), c.Y), y1 = Math.Max(f.Inferior + (c.Inferior - a.Inferior), c.Inferior);
        return new Retangulo(x0, y0, x1 - x0, y1 - y0);
    }

    /// <summary>A borda puxada não passa da foto (se a peça já passava, não cresce mais para aquele lado).</summary>
    private (double X, double Y) LimitarCorteSeco(double x, double y)
    {
        var c = _secoCaixa0;
        var a = _secoAreaVis0;
        var f = _secoFotoVis;
        if (_bordas.HasFlag(Bordas.Esquerda)) x = Math.Max(x, Math.Min(f.X - (a.X - c.X), c.X));
        if (_bordas.HasFlag(Bordas.Direita)) x = Math.Min(x, Math.Max(f.Direita + (c.Direita - a.Direita), c.Direita));
        if (_bordas.HasFlag(Bordas.Cima)) y = Math.Max(y, Math.Min(f.Y - (a.Y - c.Y), c.Y));
        if (_bordas.HasFlag(Bordas.Baixo)) y = Math.Min(y, Math.Max(f.Inferior + (c.Inferior - a.Inferior), c.Inferior));
        return (x, y);
    }

    /// <summary>A foto inteira na moldura (reta) de agora: no mesmo lugar e na mesma escala de quando começou.</summary>
    private Retangulo FotoNaMolduraSeco(Retangulo moldura) => EdicaoPagina.GirarRetangulo(_secoFotoVis,
        moldura.X + moldura.Largura / 2, moldura.Y + moldura.Altura / 2, EncaixeImagem.Normalizar(360 - _secoGiro));

    private (Bitmap Imagem, Retangulo Destino)? FotoFixaDoCorteSeco(int i, Retangulo moldura) =>
        i == _secoIndice && i < Ocupadas ? (Pecas[i].ObterPreviewInteira(_secoRot), FotoNaMolduraSeco(moldura)) : null;

    private (int, Retangulo, int)? CalcularCorteSeco()
    {
        int i = _secoIndice;
        if (i < 0 || i >= Ocupadas || Preset == null || _grupoUltimo.Count == 0) return null;
        var item = Pecas[i];
        var moldura = EdicaoPagina.MolduraPelaCaixaEsticada(_moldurasIniciais[0], Giro(i), _grupoInicial[0], _grupoUltimo[0]);
        var area = Molduras.AreaDaFoto(Renderizador.MolduraDe(item), moldura);
        var foto = FotoNaMolduraSeco(moldura);
        double ix0 = Math.Max(area.X, foto.X), iy0 = Math.Max(area.Y, foto.Y);
        double ix1 = Math.Min(area.Direita, foto.Direita), iy1 = Math.Min(area.Inferior, foto.Inferior);
        if (ix1 - ix0 < 0.5 || iy1 - iy0 < 0.5) return null;
        var visivel = new Retangulo(ix0, iy0, ix1 - ix0, iy1 - iy0);
        var recorte = Core.Recorte.Desgirar(Core.Recorte.Limitar(Core.Recorte.EmFracao(visivel, foto)), _secoRot);
        var (_, _, pl, pa) = Core.Recorte.EmPixels(recorte, item.LarguraTotalPx, item.AlturaTotalPx);
        bool esticada = item.EncaixeCom(Preset.Encaixe) == Encaixe.Esticar;
        int auto = EncaixeImagem.RotacaoTotal(pl, pa, area, Preset.GirarImagemAuto && !esticada, 0);
        return (i, recorte, EncaixeImagem.Normalizar(_secoRot - auto));
    }

    private Canto? AlcaEm(Point px)
    {
        if (EnvolventeSelecao() is not Retangulo env) return null;
        foreach (var (canto, p) in Cantos(ParaTela(env)))
            if (Math.Abs(px.X - p.X) <= TamanhoAlca && Math.Abs(px.Y - p.Y) <= TamanhoAlca) return canto;
        return null;
    }

    private static IEnumerable<(Canto, PointF)> Cantos(RectangleF r)
    {
        yield return (Canto.SuperiorEsquerdo, new PointF(r.Left, r.Top));
        yield return (Canto.SuperiorDireito, new PointF(r.Right, r.Top));
        yield return (Canto.InferiorEsquerdo, new PointF(r.Left, r.Bottom));
        yield return (Canto.InferiorDireito, new PointF(r.Right, r.Bottom));
    }
}
