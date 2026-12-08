namespace FotoPrint.Core;

/// <summary>
/// Como desenhar uma imagem dentro de uma peça.
/// <see cref="Origem"/> é o trecho da imagem em pixels (já girada, se <see cref="Girar90"/>);
/// <see cref="Destino"/> é onde ele vai no papel, em mm.
/// </summary>
public readonly record struct PosicaoImagem(bool Girar90, Retangulo Origem, Retangulo Destino);

public static class EncaixeImagem
{
    /// <summary>Abaixo disso a foto pode sair borrada: mostra alerta (não bloqueia).</summary>
    public const double DpiMinimoRecomendado = 150;

    public static bool ResolucaoBaixa(double dpiEfetivo) => dpiEfetivo > 0 && dpiEfetivo < DpiMinimoRecomendado;

    /// <summary>Gira quando a imagem é deitada e a peça em pé (ou vice-versa). Quadrados nunca giram.</summary>
    public static bool PrecisaGirar(int larguraPx, int alturaPx, Retangulo celula, bool girarAuto)
    {
        if (!girarAuto || larguraPx == alturaPx) return false;
        if (Math.Abs(celula.Largura - celula.Altura) < Medidas.Tolerancia) return false;
        return (larguraPx > alturaPx) != (celula.Largura > celula.Altura);
    }

    /// <param name="deslocX">
    /// Enquadramento no modo Preencher, de -1 a 1: 0 = centralizado; -1 = mostra a borda esquerda da foto;
    /// 1 = mostra a borda direita. Idem <paramref name="deslocY"/> (cima/baixo). Sem efeito no modo Ajustar.
    /// </param>
    public static PosicaoImagem Calcular(int larguraPx, int alturaPx, Retangulo celula, Encaixe encaixe, bool girarAuto,
        double deslocX = 0, double deslocY = 0)
    {
        bool girar = PrecisaGirar(larguraPx, alturaPx, celula, girarAuto);
        double w = girar ? alturaPx : larguraPx;
        double h = girar ? larguraPx : alturaPx;

        if (w <= 0 || h <= 0 || celula.Largura <= 0 || celula.Altura <= 0)
            return new PosicaoImagem(girar, new Retangulo(0, 0, w, h), celula);

        if (encaixe == Encaixe.Esticar)
            return new PosicaoImagem(girar, new Retangulo(0, 0, w, h), celula); // foto inteira na peça inteira

        if (encaixe == Encaixe.Preencher)
        {
            // A imagem cobre a peça inteira; corta o excesso (centralizado, ou onde o usuário arrastou).
            // A peça não muda de tamanho.
            double escala = Math.Max(celula.Largura / w, celula.Altura / h);
            double origemL = celula.Largura / escala;
            double origemA = celula.Altura / escala;
            double x = (w - origemL) / 2 * (1 + Math.Clamp(deslocX, -1, 1));
            double y = (h - origemA) / 2 * (1 + Math.Clamp(deslocY, -1, 1));
            var origem = new Retangulo(x, y, origemL, origemA);
            return new PosicaoImagem(girar, origem, celula);
        }
        else
        {
            double escala = Math.Min(celula.Largura / w, celula.Altura / h);
            double dl = w * escala, da = h * escala;
            var destino = new Retangulo(
                celula.X + (celula.Largura - dl) / 2,
                celula.Y + (celula.Altura - da) / 2,
                dl, da);
            return new PosicaoImagem(girar, new Retangulo(0, 0, w, h), destino);
        }
    }

    /// <summary>
    /// Novo enquadramento depois de arrastar a foto <paramref name="arrasteMmX"/>/<paramref name="arrasteMmY"/> mm
    /// sobre a peça. A foto acompanha o mouse e para quando a borda dela encosta na borda da peça.
    /// </summary>
    public static (double X, double Y) Deslocar(int larguraPx, int alturaPx, Retangulo celula, Encaixe encaixe,
        bool girarAuto, double deslocX, double deslocY, double arrasteMmX, double arrasteMmY)
    {
        if (encaixe != Encaixe.Preencher || celula.Largura <= 0 || celula.Altura <= 0) return (deslocX, deslocY);
        var pos = Calcular(larguraPx, alturaPx, celula, encaixe, girarAuto, deslocX, deslocY);
        double w = pos.Girar90 ? alturaPx : larguraPx;
        double h = pos.Girar90 ? larguraPx : alturaPx;
        double pxPorMm = pos.Origem.Largura / celula.Largura;
        double meiaFolgaX = (w - pos.Origem.Largura) / 2;
        double meiaFolgaY = (h - pos.Origem.Altura) / 2;
        // Arrastar a foto para a direita revela a parte esquerda: o recorte anda para a esquerda.
        double nx = meiaFolgaX > 1e-9 ? deslocX - arrasteMmX * pxPorMm / meiaFolgaX : 0;
        double ny = meiaFolgaY > 1e-9 ? deslocY - arrasteMmY * pxPorMm / meiaFolgaY : 0;
        return (Math.Clamp(nx, -1, 1), Math.Clamp(ny, -1, 1));
    }

    // ---------------- Rotação escolhida pelo usuário ----------------

    /// <summary>
    /// Rotação final da foto na peça, em graus no sentido horário (0, 90, 180, 270):
    /// a automática (deitar/levantar para caber) + a que o usuário escolheu no botão ⟳.
    /// Assim cada clique gira mais 90° a partir do que aparece na tela.
    /// </summary>
    public static int RotacaoTotal(int larguraPx, int alturaPx, Retangulo celula, bool girarAuto, int rotacaoUsuario) =>
        Normalizar((PrecisaGirar(larguraPx, alturaPx, celula, girarAuto) ? 90 : 0) + rotacaoUsuario);

    public static int Normalizar(int graus) => ((graus % 360) + 360) % 360 / 90 * 90;

    /// <summary>Largura × altura da foto depois de girada.</summary>
    public static (int Largura, int Altura) Girado(int larguraPx, int alturaPx, int rotacao) =>
        Normalizar(rotacao) % 180 == 0 ? (larguraPx, alturaPx) : (alturaPx, larguraPx);

    /// <summary>
    /// Como <see cref="Calcular"/>, mas com a rotação do usuário. A <c>Origem</c> fica em pixels da foto JÁ GIRADA
    /// por <c>Rotacao</c> (quem desenha gira o bitmap por esse ângulo).
    /// </summary>
    public static (PosicaoImagem Pos, int Rotacao) CalcularComRotacao(int larguraPx, int alturaPx, Retangulo celula,
        Encaixe encaixe, bool girarAuto, int rotacaoUsuario, double deslocX = 0, double deslocY = 0)
    {
        // Esticada: a foto nunca gira sozinha (puxar a peça para deitada não pode virar a foto).
        int rot = RotacaoTotal(larguraPx, alturaPx, celula, girarAuto && encaixe != Encaixe.Esticar, rotacaoUsuario);
        var (l, a) = Girado(larguraPx, alturaPx, rot);
        return (Calcular(l, a, celula, encaixe, girarAuto: false, deslocX, deslocY), rot);
    }

    /// <summary>Como <see cref="Deslocar"/>, considerando a rotação (o arraste segue o que se vê na tela).</summary>
    public static (double X, double Y) DeslocarComRotacao(int larguraPx, int alturaPx, Retangulo celula, Encaixe encaixe,
        bool girarAuto, int rotacaoUsuario, double deslocX, double deslocY, double arrasteMmX, double arrasteMmY)
    {
        int rot = RotacaoTotal(larguraPx, alturaPx, celula, girarAuto, rotacaoUsuario);
        var (l, a) = Girado(larguraPx, alturaPx, rot);
        return Deslocar(l, a, celula, encaixe, girarAuto: false, deslocX, deslocY, arrasteMmX, arrasteMmY);
    }

    /// <summary>DPI efetivo da imagem no tamanho de impressão (o menor entre horizontal e vertical).</summary>
    public static double DpiEfetivo(PosicaoImagem p)
    {
        if (p.Destino.Largura <= 0 || p.Destino.Altura <= 0) return 0;
        double dpiX = p.Origem.Largura / Medidas.MmParaPolegadas(p.Destino.Largura);
        double dpiY = p.Origem.Altura / Medidas.MmParaPolegadas(p.Destino.Altura);
        return Math.Min(dpiX, dpiY);
    }
}
