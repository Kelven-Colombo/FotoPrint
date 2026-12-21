using System.Drawing.Drawing2D;
using FotoPrint.Core;

namespace FotoPrint.App;

sealed partial class PreviewPagina
{
    // ---------------- Ajudantes ----------------

    private void AtualizarCursor(Point px, PointF mm)
    {
        if (Recortando)
        {
            if (NaAlcaGiroRecorte(px)) { Cursor = Cursors.Hand; return; }
            mm = Local(mm);
            Cursor = AlcaRecorteEm(px) switch
            {
                LadosRecorte.Esquerda or LadosRecorte.Direita => Cursors.SizeWE,
                LadosRecorte.Topo or LadosRecorte.Base => Cursors.SizeNS,
                LadosRecorte.Esquerda | LadosRecorte.Topo or LadosRecorte.Direita | LadosRecorte.Base => Cursors.SizeNWSE,
                LadosRecorte.Nenhum => Dentro(_recNaMoldura ? _recFoto : _recSel, mm) ? Cursors.SizeAll : Cursors.Default,
                _ => Cursors.SizeNESW,
            };
            return;
        }
        Cursor = _modo switch
        {
            ModoEdicao.Layout when NaAlcaGiro(px) => Cursors.Hand,
            ModoEdicao.Layout when PodeEsticar && AlcaLadoEm(px) is var b && b != Bordas.Nenhuma =>
                b is Bordas.Esquerda or Bordas.Direita ? Cursors.SizeWE : Cursors.SizeNS,
            ModoEdicao.Layout when _selecao.Count > 0 && AlcaEm(px) is Canto c =>
                c is Canto.SuperiorEsquerdo or Canto.InferiorDireito ? Cursors.SizeNWSE : Cursors.SizeNESW,
            ModoEdicao.Layout when CelulaEm(mm, false) >= 0 => Cursors.SizeAll,
            ModoEdicao.Layout => Cursors.Default, // seta normal (como no Canva), não a cruz
            ModoEdicao.MoverFoto when CelulaEm(mm, true) >= 0 => Cursors.SizeAll,
            _ => _zoom > 1f ? Cursors.Hand : Cursors.Default,
        };
    }

    /// <summary>Índice da célula sob o ponto (a de cima, se houver sobreposição), ou -1.</summary>
    private int CelulaEm(PointF mm, bool soComFoto)
    {
        _ = soComFoto; // casas vazias nunca contam (ver Ocupadas)
        var celulas = CelulasAtuais;
        for (int i = Ocupadas - 1; i >= 0; i--)
            if (EdicaoPagina.PontoDentroGirado(celulas[i], Giro(i), mm.X, mm.Y)) return i;
        return -1;
    }

    /// <summary>Alça branca com sombra suave e contorno cinza fino (como no Canva): se vê sobre qualquer foto.</summary>
    private static void DesenharAlcaBranca(Graphics g, GraphicsPath forma)
    {
        var antes = g.SmoothingMode;
        g.SmoothingMode = SmoothingMode.AntiAlias;
        using (var sombra = (GraphicsPath)forma.Clone())
        {
            using var m = new Matrix();
            m.Translate(0, 1.5f);
            sombra.Transform(m);
            using var pen = new Pen(Color.FromArgb(60, 0, 0, 0), 3f) { LineJoin = LineJoin.Round };
            g.DrawPath(pen, sombra);
        }
        g.FillPath(Brushes.White, forma);
        using (var borda = new Pen(Color.FromArgb(150, 120, 128, 140), 1f)) g.DrawPath(borda, forma);
        g.SmoothingMode = antes;
    }

    /// <summary>Retângulo (em mm) que envolve a seleção (peças já giradas): é nele que ficam as alças.</summary>
    private Retangulo? EnvolventeSelecao()
    {
        var sel = _selecao.Where(i => i < CelulasAtuais.Count).Select(Caixa).ToList();
        return sel.Count == 0 ? null : EdicaoPagina.Envolvente(sel);
    }

    /// <summary>Alça do meio de um lado (esticar), ou Nenhuma.</summary>
    private Bordas AlcaLadoEm(Point px)
    {
        if (EnvolventeSelecao() is not Retangulo env) return Bordas.Nenhuma;
        foreach (var (lado, p) in Lados(ParaTela(env)))
            if (Math.Abs(px.X - p.X) <= TamanhoAlca && Math.Abs(px.Y - p.Y) <= TamanhoAlca) return lado;
        return Bordas.Nenhuma;
    }

    private static IEnumerable<(Bordas, PointF)> Lados(RectangleF r)
    {
        float cx = r.Left + r.Width / 2, cy = r.Top + r.Height / 2;
        // Peça muito pequena na tela: as alças dos lados ficariam em cima das dos cantos.
        if (r.Width >= 3 * TamanhoAlca + 6)
        {
            yield return (Bordas.Cima, new PointF(cx, r.Top));
            yield return (Bordas.Baixo, new PointF(cx, r.Bottom));
        }
        if (r.Height >= 3 * TamanhoAlca + 6)
        {
            yield return (Bordas.Esquerda, new PointF(r.Left, cy));
            yield return (Bordas.Direita, new PointF(r.Right, cy));
        }
    }

    private static Bordas BordasDoCanto(Canto c) => c switch
    {
        Canto.SuperiorEsquerdo => Bordas.Esquerda | Bordas.Cima,
        Canto.SuperiorDireito => Bordas.Direita | Bordas.Cima,
        Canto.InferiorEsquerdo => Bordas.Esquerda | Bordas.Baixo,
        _ => Bordas.Direita | Bordas.Baixo,
    };

    private void IniciarEsticar(Bordas bordas, bool cortar)
    {
        _bordas = bordas;
        _esticarCorta = cortar;
        _esticando.Clear();
        foreach (int i in _selecao.Where(i => i < Ocupadas && i < CelulasAtuais.Count))
        {
            var item = Pecas[i];
            var (_, rot) = EncaixeImagem.CalcularComRotacao(item.LarguraPx, item.AlturaPx, CelulasAtuais[i],
                item.EncaixeCom(Preset!.Encaixe), Preset.GirarImagemAuto, item.Rotacao);
            _esticando[i] = rot;
        }
        IniciarGrupo(Acao.Esticar);
        PrepararCorteSeco();
    }
}
