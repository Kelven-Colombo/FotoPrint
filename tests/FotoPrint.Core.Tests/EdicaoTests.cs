using FotoPrint.Core;

namespace FotoPrint.Core.Tests;

public class EdicaoTests
{
    private const double Prec = 1e-6;
    private static readonly Retangulo AreaA4 = new(3, 3, 204, 291);

    // ---------- Enquadramento (mover a foto dentro do quadro) ----------

    [Fact]
    public void Enquadramento_ZeroECentralizado_UmMostraABordaDireita()
    {
        var quadro = new Retangulo(0, 0, 100, 100);
        // 4000 × 3000 num quadrado: recorte de 3000 × 3000, sobram 1000 px na horizontal.
        Assert.Equal(500, EncaixeImagem.Calcular(4000, 3000, quadro, Encaixe.Preencher, true).Origem.X, Prec);
        Assert.Equal(0, EncaixeImagem.Calcular(4000, 3000, quadro, Encaixe.Preencher, true, deslocX: -1).Origem.X, Prec);
        Assert.Equal(1000, EncaixeImagem.Calcular(4000, 3000, quadro, Encaixe.Preencher, true, deslocX: 1).Origem.X, Prec);
        Assert.Equal(1000, EncaixeImagem.Calcular(4000, 3000, quadro, Encaixe.Preencher, true, deslocX: 7).Origem.X, Prec); // limitado
    }

    [Fact]
    public void Deslocar_FotoAcompanhaOMouse()
    {
        var quadro = new Retangulo(0, 0, 100, 100); // 30 px da foto por mm
        var (x, y) = EncaixeImagem.Deslocar(4000, 3000, quadro, Encaixe.Preencher, true, 0, 0, arrasteMmX: 10, arrasteMmY: 5);
        // Arrastou 10 mm para a direita: o recorte anda 300 px para a esquerda (de 500 para 200).
        Assert.Equal(200, EncaixeImagem.Calcular(4000, 3000, quadro, Encaixe.Preencher, true, x, y).Origem.X, Prec);
        Assert.Equal(0, y, Prec); // na vertical não sobra nada para mover
    }

    [Fact]
    public void Deslocar_ParaNaBordaDaFoto()
    {
        var quadro = new Retangulo(0, 0, 100, 100);
        var (x, _) = EncaixeImagem.Deslocar(4000, 3000, quadro, Encaixe.Preencher, true, 0, 0, arrasteMmX: 500, arrasteMmY: 0);
        Assert.Equal(-1, x, Prec);
    }

    [Fact]
    public void Deslocar_ImagemInteira_NaoMexe()
    {
        var quadro = new Retangulo(0, 0, 100, 100);
        Assert.Equal((0.3, 0.0), EncaixeImagem.Deslocar(4000, 3000, quadro, Encaixe.Ajustar, true, 0.3, 0, 10, 10));
    }

    // ---------- Mover / redimensionar peças ----------

    [Fact]
    public void Mover_NaoSaiDaAreaUtil()
    {
        var r = new Retangulo(10, 10, 100, 150);
        Assert.Equal(new Retangulo(30, 20, 100, 150), EdicaoPagina.Mover(r, 20, 10, AreaA4));
        Assert.Equal(new Retangulo(3, 3, 100, 150), EdicaoPagina.Mover(r, -50, -50, AreaA4));
        Assert.Equal(new Retangulo(107, 144, 100, 150), EdicaoPagina.Mover(r, 500, 500, AreaA4)); // 207-100, 294-150
    }

    [Fact]
    public void Redimensionar_PeloCantoInferiorDireito_MantemProporcaoECantoOposto()
    {
        var r = new Retangulo(10, 10, 40, 60);
        var novo = EdicaoPagina.Redimensionar(r, Canto.InferiorDireito, 90, 70, AreaA4);
        Assert.Equal(new Retangulo(10, 10, 80, 120), novo); // escala 2 (o maior dos dois lados puxados)
    }

    [Fact]
    public void Redimensionar_PeloCantoSuperiorEsquerdo_AncoraNoInferiorDireito()
    {
        var r = new Retangulo(100, 100, 50, 50);
        var novo = EdicaoPagina.Redimensionar(r, Canto.SuperiorEsquerdo, 125, 125, AreaA4);
        Assert.Equal(new Retangulo(125, 125, 25, 25), novo);
    }

    [Fact]
    public void Redimensionar_LimitadoPelaAreaEPeloMinimo()
    {
        var r = new Retangulo(10, 10, 40, 60);
        var grande = EdicaoPagina.Redimensionar(r, Canto.InferiorDireito, 1000, 1000, AreaA4);
        // Livre: 197 mm à direita (×4,93) e 284 mm para baixo (×4,73) → encosta embaixo primeiro.
        Assert.Equal(294, grande.Inferior, Prec);
        Assert.True(grande.Direita <= 207 + Prec);
        Assert.Equal(40.0 / 60.0, grande.Largura / grande.Altura, Prec);

        var pequeno = EdicaoPagina.Redimensionar(r, Canto.InferiorDireito, 0, 0, AreaA4);
        Assert.Equal(5, pequeno.Largura, Prec);            // mínimo de 5 mm no menor lado
        Assert.Equal(10, pequeno.X, Prec);
    }

    // ---------- Girar a peça na folha ----------

    [Fact]
    public void Girar90NoCentro_TrocaLarguraEAlturaMantendoOCentro()
    {
        var r = EdicaoPagina.Girar90NoCentro(new Retangulo(5, 73.5, 100, 150)); // 10×15 em pé, centro (55, 148,5)
        Assert.Equal(new Retangulo(-20, 98.5, 150, 100), r);
    }

    [Theory]
    [InlineData(90, 50, 60, 10, 20)]   // à direita do centro → vai para baixo
    [InlineData(180, 20, 50, 20, 10)]  // → vai para a esquerda, um pouco abaixo
    [InlineData(270, 40, 20, 10, 20)]  // → vai para cima
    [InlineData(0, 60, 40, 20, 10)]
    public void GirarRetangulo_EmVoltaDoCentro(int graus, double x, double y, double l, double a)
    {
        // Centro (50, 50); retângulo (60, 40, 20, 10): à direita do centro, um pouco acima.
        var r = EdicaoPagina.GirarRetangulo(new Retangulo(60, 40, 20, 10), 50, 50, graus);
        Assert.Equal(new Retangulo(x, y, l, a), r);
    }

    [Fact]
    public void EnvolventeGirado_90GrausTrocaOsLados_45GrausFicaMaior()
    {
        var m = new Retangulo(0, 0, 100, 50); // centro (50, 25)
        var e90 = EdicaoPagina.EnvolventeGirado(m, 90);
        Assert.Equal((25.0, -25.0, 50.0, 100.0), (Math.Round(e90.X, 6), Math.Round(e90.Y, 6), Math.Round(e90.Largura, 6), Math.Round(e90.Altura, 6)));
        var e45 = EdicaoPagina.EnvolventeGirado(m, 45);
        Assert.Equal(150 / Math.Sqrt(2), e45.Largura, Prec);
        Assert.Equal(150 / Math.Sqrt(2), e45.Altura, Prec);
        Assert.Equal(50, e45.X + e45.Largura / 2, Prec); // mesmo centro
    }

    [Fact]
    public void PontoDentroGirado()
    {
        var m = new Retangulo(0, 0, 100, 20); // faixa deitada, centro (50, 10)
        Assert.True(EdicaoPagina.PontoDentroGirado(m, 0, 95, 10));
        Assert.False(EdicaoPagina.PontoDentroGirado(m, 90, 95, 10));  // em pé, a ponta direita sumiu
        Assert.True(EdicaoPagina.PontoDentroGirado(m, 90, 50, 55));   // e foi para baixo
    }

    [Fact]
    public void CaberGirado_FolhaInteiraDeitadaDiminuiParaCaber()
    {
        // Folha inteira (204 × 291) girada 90°: 291 de largura não cabe em 204 → diminui na proporção e fica dentro.
        var m = AreaA4;
        var r = EdicaoPagina.CaberGirado(m, 90, AreaA4);
        var env = EdicaoPagina.EnvolventeGirado(r, 90);
        Assert.Equal(204, env.Largura, 3);
        Assert.Equal(204, r.Altura, 3);                              // a altura da peça vira a largura na folha
        Assert.Equal(204.0 * 204.0 / 291.0, r.Largura, 3);           // diminuiu na proporção (×204/291)
        Assert.True(env.X >= AreaA4.X - 1e-6 && env.Direita <= AreaA4.Direita + 1e-6);
        Assert.True(env.Y >= AreaA4.Y - 1e-6 && env.Inferior <= AreaA4.Inferior + 1e-6);
    }

    [Fact]
    public void CaberGirado_SeCabeNaoMudaOTamanho()
    {
        var m = new Retangulo(50, 50, 60, 80);
        var r = EdicaoPagina.CaberGirado(m, 30, AreaA4);
        Assert.Equal(60, r.Largura, Prec);
        Assert.Equal(80, r.Altura, Prec);
    }

    [Fact]
    public void MolduraPelaCaixa_MoveERedimensionaJunto()
    {
        var m = new Retangulo(40, 40, 20, 40);             // peça
        var caixa = EdicaoPagina.EnvolventeGirado(m, 30);   // ocupa isto girada
        var nova = caixa with { X = caixa.X + 10, Largura = caixa.Largura * 2, Altura = caixa.Altura * 2 };
        var r = EdicaoPagina.MolduraPelaCaixa(m, caixa, nova);
        Assert.Equal(40, r.Largura, Prec);
        Assert.Equal(80, r.Altura, Prec);
        Assert.Equal(nova.X + nova.Largura / 2, r.X + r.Largura / 2, Prec);
    }

    [Fact]
    public void LinhasAteABorda_ObstaculoNaoGeraLinhaMasBloqueia()
    {
        var reta = new Retangulo(10, 10, 50, 50);
        var torta = new Retangulo(20, 100, 50, 50); // peça girada em ângulo: só bloqueia
        var s = LinhasCorte.AteABorda(Papel.A4, [reta], [torta]);
        Assert.DoesNotContain(s, x => x.X1 == 20 && x.X2 == 20);           // a torta não gera linha
        var em60 = s.Where(x => x.X1 == 60 && x.X2 == 60).OrderBy(x => x.Y1).ToList();
        // A linha x = 60 (borda da reta) passa por dentro da torta (20 a 70): é interrompida de 100 a 150.
        Assert.Equal(2, em60.Count);
        Assert.Equal((0.0, 100.0), (em60[0].Y1, em60[0].Y2));
        Assert.Equal((150.0, 297.0), (em60[1].Y1, em60[1].Y2));
    }

    // ---------- Grupo e sobreposição ----------

    [Fact]
    public void Sobrepoe_EncostarNaoConta()
    {
        var a = new Retangulo(0, 0, 10, 10);
        Assert.False(EdicaoPagina.Sobrepoe(a, new Retangulo(10, 0, 10, 10))); // lado a lado
        Assert.True(EdicaoPagina.Sobrepoe(a, new Retangulo(9, 9, 10, 10)));
        Assert.False(EdicaoPagina.Sobrepoe(a, new Retangulo(0, 20, 10, 10)));
    }

    [Fact]
    public void MoverGrupo_MantemAFormacaoEParaNaBordaDaArea()
    {
        var grupo = new[] { new Retangulo(10, 10, 20, 20), new Retangulo(40, 10, 20, 20) };
        var movido = EdicaoPagina.MoverGrupo(grupo, -100, 5, AreaA4);
        Assert.Equal(new Retangulo(3, 15, 20, 20), movido[0]);  // o grupo encostou na esquerda
        Assert.Equal(new Retangulo(33, 15, 20, 20), movido[1]); // distância entre eles mantida
    }

    [Fact]
    public void RedimensionarGrupo_EscalaTudoJuntoAPartirDoCantoOposto()
    {
        var grupo = new[] { new Retangulo(10, 10, 20, 20), new Retangulo(40, 10, 20, 20) }; // envolvente 50 × 20
        var novo = EdicaoPagina.RedimensionarGrupo(grupo, Canto.InferiorDireito, 110, 30, AreaA4); // ×2
        Assert.Equal(new Retangulo(10, 10, 40, 40), novo[0]);
        Assert.Equal(new Retangulo(70, 10, 40, 40), novo[1]);
    }

    [Fact]
    public void RedimensionarGrupo_NenhumaPecaMenorQue5mm()
    {
        var grupo = new[] { new Retangulo(10, 10, 10, 10), new Retangulo(100, 10, 50, 50) };
        var novo = EdicaoPagina.RedimensionarGrupo(grupo, Canto.InferiorDireito, 0, 0, AreaA4);
        Assert.Equal(5, novo[0].Largura, Prec);
    }

    [Fact]
    public void SemSobrepor_EncostaEPara()
    {
        var fixa = new Retangulo(50, 0, 20, 20);
        var inicio = new[] { new Retangulo(0, 0, 20, 20) };
        var desejado = new[] { new Retangulo(40, 0, 20, 20) }; // passaria por cima
        var r = EdicaoPagina.SemSobrepor(inicio, desejado, [fixa]);
        Assert.Equal(30, r[0].X, 1); // parou encostada (30 + 20 = 50), com a folga de 0,01 mm
        Assert.False(EdicaoPagina.Sobrepoe(r[0], fixa));
    }

    [Fact]
    public void MoverGrupoSemSobrepor_DeslizaRenteAPecaDoCaminho()
    {
        // Arrasta na diagonal contra uma peça à direita: trava no X, mas continua descendo.
        var fixa = new Retangulo(50, 0, 20, 200);
        var inicial = new[] { new Retangulo(0, 10, 20, 20) };
        var r = EdicaoPagina.MoverGrupoSemSobrepor(inicial, inicial, 40, 30, new Retangulo(0, 0, 210, 297), [fixa]);
        Assert.Equal(30, r[0].X, 1);  // encostou na fixa
        Assert.Equal(40, r[0].Y, 1);  // e desceu tudo o que pediu
    }

    [Fact]
    public void SemSobrepor_SeJaComecouSobreposto_NaoTrava()
    {
        var fixa = new Retangulo(0, 0, 20, 20);
        var inicio = new[] { new Retangulo(10, 10, 20, 20) };   // ajuste antigo, já sobreposto
        var desejado = new[] { new Retangulo(12, 10, 20, 20) };
        Assert.Equal(desejado[0], EdicaoPagina.SemSobrepor(inicio, desejado, [fixa])[0]);
    }

    // ---------- Alinhar / distribuir ----------

    [Fact]
    public void Alinhar_VariasPecas_GrupoVaiJuntoParaABordaDaFolha()
    {
        var sel = new[] { new Retangulo(20, 10, 30, 30), new Retangulo(35, 60, 30, 30) };
        var r = EdicaoPagina.Alinhar(sel, Alinhamento.Esquerda, AreaA4, Papel.A4, [])!;
        Assert.Equal(3, r[0].X, Prec);   // o grupo encostou na margem esquerda
        Assert.Equal(18, r[1].X, Prec);  // e a formação foi junto (15 mm de diferença)
        Assert.Equal(60, r[1].Y, Prec);  // o outro eixo não muda
    }

    [Fact]
    public void Alinhar_VariasPecasNaMesmaLinha_CentralizaOGrupoNaFolha()
    {
        // Três peças lado a lado: centralizar põe o conjunto no meio da folha, sem sobrepor.
        var sel = new[] { new Retangulo(10, 10, 30, 30), new Retangulo(40, 10, 30, 30), new Retangulo(70, 10, 30, 30) };
        var r = EdicaoPagina.Alinhar(sel, Alinhamento.CentroHorizontal, AreaA4, Papel.A4, [])!;
        Assert.Equal(60, r[0].X, Prec); // grupo de 90 mm centralizado em 105
        Assert.Equal(120, r[2].X, Prec);
    }

    [Fact]
    public void Alinhar_UmaPecaSo_CentralizaNaFolha()
    {
        var r = EdicaoPagina.Alinhar([new Retangulo(10, 10, 50, 40)], Alinhamento.CentroHorizontal, AreaA4, Papel.A4, [])!;
        Assert.Equal(80, r[0].X, Prec); // (210 − 50) / 2
        var b = EdicaoPagina.Alinhar([new Retangulo(10, 10, 50, 40)], Alinhamento.Base, AreaA4, Papel.A4, [])!;
        Assert.Equal(294, b[0].Inferior, Prec); // borda de baixo da área útil
    }

    [Fact]
    public void AlinharEntreSi_Esquerda_TodasNaBordaDaPecaMaisAEsquerda()
    {
        var sel = new[] { new Retangulo(20, 10, 30, 30), new Retangulo(45, 60, 40, 30), new Retangulo(80, 120, 10, 10) };
        var r = EdicaoPagina.AlinharEntreSi(sel, Alinhamento.Esquerda, AreaA4, [])!;
        Assert.All(r, p => Assert.Equal(20, p.X, Prec));
        Assert.Equal(60, r[1].Y, Prec); // o outro eixo não muda
    }

    [Fact]
    public void AlinharEntreSi_CentroEBase_PelaSelecaoENaoPelaFolha()
    {
        var sel = new[] { new Retangulo(20, 10, 30, 30), new Retangulo(60, 30, 20, 50) };
        // Envolvente: x 20..80 (centro 50), y 10..80.
        var c = EdicaoPagina.AlinharEntreSi(sel, Alinhamento.CentroHorizontal, AreaA4, [], permitirSobrepor: true)!;
        Assert.Equal(35, c[0].X, Prec);
        Assert.Equal(40, c[1].X, Prec);
        var b = EdicaoPagina.AlinharEntreSi(sel, Alinhamento.Base, AreaA4, [])!;
        Assert.Equal(80, b[0].Inferior, Prec);
        Assert.Equal(80, b[1].Inferior, Prec);
    }

    [Fact]
    public void AlinharEntreSi_QueSobreporia_SoComPermissao()
    {
        // Lado a lado: alinhar à esquerda empilharia uma sobre a outra.
        var sel = new[] { new Retangulo(10, 10, 30, 30), new Retangulo(50, 10, 30, 30) };
        Assert.Null(EdicaoPagina.AlinharEntreSi(sel, Alinhamento.Esquerda, AreaA4, []));
        Assert.NotNull(EdicaoPagina.AlinharEntreSi(sel, Alinhamento.Esquerda, AreaA4, [], permitirSobrepor: true));
        Assert.NotNull(EdicaoPagina.Alinhar([new Retangulo(100, 60, 30, 30)], Alinhamento.Topo, AreaA4, Papel.A4,
            [new Retangulo(100, 10, 30, 30)], permitirSobrepor: true));
    }

    [Fact]
    public void DistribuirEntreSi_PontasFicamEOMeioGanhaEspacosIguais()
    {
        // 10..30, 35..55, 110..130: entre a 1ª e a última sobram 120 − 60 = 60 → 30 mm entre cada uma.
        var sel = new[] { new Retangulo(10, 10, 20, 20), new Retangulo(110, 10, 20, 20), new Retangulo(35, 10, 20, 20) };
        var r = EdicaoPagina.AlinharEntreSi(sel, Alinhamento.DistribuirHorizontal, AreaA4, [])!;
        Assert.Equal(10, r[0].X, Prec);
        Assert.Equal(110, r[1].X, Prec);
        Assert.Equal(60, r[2].X, Prec);
    }

    [Fact]
    public void Alinhar_QueCobririaOutraPeca_NaoAplica()
    {
        var fixa = new Retangulo(100, 10, 30, 30);
        Assert.Null(EdicaoPagina.Alinhar([new Retangulo(100, 60, 30, 30)], Alinhamento.Topo, AreaA4, Papel.A4, [fixa]));
    }

    [Fact]
    public void Distribuir_EspacosIguaisAteAsBordasDaFolha()
    {
        // 3 peças de 20 mm em 204 mm úteis: (204 − 60) / 4 = 36 mm entre elas e até as bordas.
        var sel = new[] { new Retangulo(10, 10, 20, 20), new Retangulo(35, 10, 20, 20), new Retangulo(110, 10, 20, 20) };
        var r = EdicaoPagina.Alinhar(sel, Alinhamento.DistribuirHorizontal, AreaA4, Papel.A4, [])!;
        Assert.Equal(39, r[0].X, Prec);
        Assert.Equal(95, r[1].X, Prec);
        Assert.Equal(151, r[2].X, Prec);
    }

    [Fact]
    public void Distribuir_NaoCabe_NaoAplica()
    {
        var sel = new[] { new Retangulo(10, 10, 120, 20), new Retangulo(10, 40, 120, 20) }; // 240 mm > 204
        Assert.Null(EdicaoPagina.Alinhar(sel, Alinhamento.DistribuirHorizontal, AreaA4, Papel.A4, []));
    }

    // ---------- Guias de alinhamento ----------

    [Fact]
    public void Guias_GrudaNaBordaDaOutraPecaDentroDoLimiar()
    {
        var outra = new Retangulo(100, 50, 40, 100);
        var movendo = new Retangulo(20, 52.8, 30, 30); // topo a 2,8 mm do topo da outra
        var (dx, dy, linhas) = Guias.Alinhar(movendo, [outra], AreaA4, Papel.A4, limiarMm: 3);
        Assert.Equal(-2.8, dy, Prec);
        Assert.Contains(new Guia(false, 50), linhas);
        Assert.Equal(0, dx, Prec); // na horizontal nada perto
    }

    [Fact]
    public void Guias_ForaDoLimiar_NaoGruda()
    {
        var outra = new Retangulo(100, 50, 40, 100);
        var movendo = new Retangulo(20, 60, 30, 30);
        var (dx, dy, linhas) = Guias.Alinhar(movendo, [outra], AreaA4, Papel.A4, limiarMm: 3);
        Assert.Equal((0.0, 0.0), (dx, dy));
        Assert.Empty(linhas);
    }

    [Fact]
    public void Guias_CentroNoCentroDaFolha()
    {
        var movendo = new Retangulo(88, 200, 30, 30); // centro em 103; o da folha é 105
        var (dx, _, linhas) = Guias.Alinhar(movendo, [], AreaA4, Papel.A4, limiarMm: 3);
        Assert.Equal(2, dx, Prec);
        Assert.Contains(new Guia(true, 105), linhas);
    }

    // ---------- Linhas de corte até a borda ----------

    [Fact]
    public void LinhasAteABorda_Grade10x15_LinhasInteirasNasBordasDasPecas()
    {
        var pecas = new[] { new Retangulo(5, 73.5, 100, 150), new Retangulo(105, 73.5, 100, 150) };
        var s = LinhasCorte.AteABorda(Papel.A4, pecas);

        var verticais = s.Where(x => x.X1 == x.X2).ToList();
        var horizontais = s.Where(x => x.Y1 == x.Y2).ToList();
        Assert.Equal([5.0, 105.0, 205.0], verticais.Select(v => v.X1).ToArray());
        Assert.All(verticais, v => { Assert.Equal(0, v.Y1, Prec); Assert.Equal(297, v.Y2, Prec); });
        Assert.Equal([73.5, 223.5], horizontais.Select(h => h.Y1).ToArray());
        Assert.All(horizontais, h => { Assert.Equal(0, h.X1, Prec); Assert.Equal(210, h.X2, Prec); });
    }

    [Fact]
    public void LinhasAteABorda_NuncaPassamPorCimaDeUmaPeca()
    {
        // B está deslocada: a reta x = 30 (borda de B) cruzaria A, então é interrompida em cima de A.
        var a = new Retangulo(10, 10, 50, 50);
        var b = new Retangulo(30, 100, 50, 50);
        var s = LinhasCorte.AteABorda(Papel.A4, [a, b]);

        var em30 = s.Where(x => x.X1 == 30 && x.X2 == 30).OrderBy(x => x.Y1).ToList();
        Assert.Equal(2, em30.Count);
        Assert.Equal((0.0, 10.0), (em30[0].Y1, em30[0].Y2));
        Assert.Equal((60.0, 297.0), (em30[1].Y1, em30[1].Y2));

        foreach (var seg in s)
            foreach (var p in new[] { a, b })
            {
                // nenhum segmento atravessa o interior de uma peça
                bool vertical = seg.X1 == seg.X2;
                bool dentro = vertical
                    ? seg.X1 > p.X + 0.01 && seg.X1 < p.Direita - 0.01 && seg.Y1 < p.Inferior - 0.01 && seg.Y2 > p.Y + 0.01
                    : seg.Y1 > p.Y + 0.01 && seg.Y1 < p.Inferior - 0.01 && seg.X1 < p.Direita - 0.01 && seg.X2 > p.X + 0.01;
                Assert.False(dentro);
            }
    }

    [Fact]
    public void LinhasAteABorda_SemPecas_Nada() => Assert.Empty(LinhasCorte.AteABorda(Papel.A4, []));
}

public class ImasTests
{
    private static readonly Papel A4 = new("A4", 210, 297);
    private static readonly Retangulo Area = new(3, 3, 204, 291);

    [Fact]
    public void MargemPuxaDeMaisLongeQueAsPecas()
    {
        // A 4 mm da margem: com 2 mm para peças e 5 mm para a margem, gruda na margem.
        var (dx, _, _) = Guias.Alinhar(new Retangulo(7, 100, 50, 50), [], Area, A4, 2, 5);
        Assert.Equal(-4, dx, 6);
        var (dx2, _, _) = Guias.Alinhar(new Retangulo(7, 100, 50, 50), [], Area, A4, 2);
        Assert.Equal(0, dx2, 6);
    }

    [Fact]
    public void CantoGrudaSoNoEixoMaisPerto()
    {
        var (x, y) = Guias.GrudarCanto(205, 290, [], Area, A4, 3, 3);
        Assert.Equal(207, x, 6); Assert.Equal(290, y, 6);
    }

    [Fact]
    public void EstiloMolduraVaiParaOJsonSemCiclo()
    {
        var json = System.Text.Json.JsonSerializer.Serialize(new EstiloMoldura { Nome = "Polaroid", EspacoMm = 3 });
        Assert.DoesNotContain("SemNome", json);
        var volta = System.Text.Json.JsonSerializer.Deserialize<EstiloMoldura>(json)!;
        Assert.Equal("Polaroid", volta.Nome);
    }
}
