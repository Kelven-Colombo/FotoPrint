using System.Drawing.Drawing2D;
using FotoPrint.Core;

namespace FotoPrint.App;

/// <summary>Um modelo: um projeto .fotoprint que abre como trabalho NOVO (sem nome), para só trocar as fotos.</summary>
sealed record Modelo(string Nome, string Arquivo, bool DeFabrica, string Descricao);

/// <summary>
/// Modelos da página inicial. Os de fábrica vêm dentro do .exe (pasta "Modelos" do projeto, recurso "Modelo.*") e
/// são tirados para %TEMP% na 1ª vez; os da pessoa ficam em %AppData%\FotoPrint2\Modelos.
/// </summary>
static class Modelos
{
    public static string Pasta => Path.Combine(Armazenamento.PastaPadrao, "Modelos");

    /// <summary>Nome e descrição na tela de cada modelo de fábrica (pelo nome do arquivo).</summary>
    private static readonly Dictionary<string, (string Nome, string Descricao)> Fabrica = new(StringComparer.OrdinalIgnoreCase)
    {
        ["Foto 3x4"] = ("Foto 3×4", "6 molduras prontas"),
        ["Foto passaporte"] = ("Foto Passaporte Brasileiro", "4 molduras prontas"),
        ["Cartao de visita"] = ("Cartão de Visita Padrão", "10 molduras prontas"),
        ["Polaroid"] = ("Polaroid", "6 molduras prontas"),
    };

    /// <summary>Ordem dos modelos de fábrica na página inicial (os que não estão aqui vão para o fim).</summary>
    private static readonly string[] OrdemFabrica = ["Foto 3x4", "Foto passaporte", "Cartao de visita", "Polaroid"];

    public static List<Modelo> Listar()
    {
        var lista = new List<Modelo>();
        var asm = typeof(Modelos).Assembly;
        foreach (var recurso in asm.GetManifestResourceNames().Where(n => n.StartsWith("Modelo.", StringComparison.Ordinal))
                     .OrderBy(n => Array.FindIndex(OrdemFabrica, o => string.Equals("Modelo." + o, n, StringComparison.OrdinalIgnoreCase)) is var i and >= 0 ? i : int.MaxValue)
                     .ThenBy(n => n, StringComparer.Ordinal))
        {
            string chave = recurso["Modelo.".Length..];
            try
            {
                var pasta = Path.Combine(Path.GetTempPath(), "FotoPrint", "modelos");
                Directory.CreateDirectory(pasta);
                var destino = Path.Combine(pasta, chave + Projeto.Extensao);
                using (var r = asm.GetManifestResourceStream(recurso)!)
                {
                    if (!File.Exists(destino) || new FileInfo(destino).Length != r.Length)
                    {
                        using var f = File.Create(destino);
                        r.CopyTo(f);
                    }
                }
                var (nome, desc) = Fabrica.TryGetValue(chave, out var x) ? x : (chave, "Modelo do FotoPrint");
                lista.Add(new Modelo(nome, destino, true, desc));
            }
            catch (Exception ex) { Registro.Erro("Modelo de fábrica " + chave, ex); }
        }
        try
        {
            if (Directory.Exists(Pasta))
                foreach (var arq in Directory.EnumerateFiles(Pasta, "*" + Projeto.Extensao).OrderBy(a => Path.GetFileName(a), StringComparer.CurrentCultureIgnoreCase))
                    // Cópia igual a um modelo de fábrica (mesmo nome e mesmo arquivo; ex.: os que viraram de fábrica na 1.9.0)
                    // não aparece duas vezes. Se a pessoa mudou o dela, os dois aparecem.
                    if (!lista.Any(m => m.DeFabrica && string.Equals(m.Nome, Path.GetFileNameWithoutExtension(arq), StringComparison.CurrentCultureIgnoreCase)
                            && File.ReadAllBytes(m.Arquivo).AsSpan().SequenceEqual(File.ReadAllBytes(arq))))
                    lista.Add(new Modelo(Path.GetFileNameWithoutExtension(arq), arq, false, "Seu modelo"));
        }
        catch (Exception ex) { Registro.Erro("Listar modelos", ex); }
        return lista;
    }

    /// <summary>Nome de arquivo seguro para o modelo (tira caracteres que o Windows não aceita).</summary>
    public static string ArquivoPara(string nome)
    {
        var limpo = new string(nome.Trim().Select(c => Path.GetInvalidFileNameChars().Contains(c) ? '-' : c).ToArray()).Trim('.', ' ');
        if (limpo.Length == 0) limpo = "Modelo";
        return Path.Combine(Pasta, limpo + Projeto.Extensao);
    }

    /// <summary>
    /// Figurinha de um projeto/modelo: a miniatura guardada nele ou, se não houver (modelos de fábrica, projetos
    /// antigos), um desenho da 1ª folha com as molduras das peças arrumadas à mão.
    /// </summary>
    public static Bitmap? Figurinha(string arquivo, int largura)
    {
        var mini = Projeto.LerMiniatura(arquivo);
        if (mini != null) return mini;
        var dados = Projeto.LerDados(arquivo);
        if (dados == null) return null;
        return Esquema(dados, largura);
    }

    private static Bitmap? Esquema(ProjetoDados dados, int largura)
    {
        var pecas = dados.Fotos.Where(f => f.Folha == 0 && f.Moldura is { Length: 4 }).ToList();
        if (pecas.Count == 0) return null;
        double lPapel = 210, aPapel = 297; // só a figurinha: papel personalizado (sem o catálogo aqui) aparece como A4
        int altura = (int)Math.Round(largura * aPapel / lPapel);
        var bmp = new Bitmap(largura, altura);
        using var g = Graphics.FromImage(bmp);
        g.SmoothingMode = SmoothingMode.AntiAlias;
        g.Clear(Color.White);
        float k = (float)(largura / lPapel);
        using var fundo = new SolidBrush(Color.FromArgb(0xE6, 0xEA, 0xF0));
        using var borda = new Pen(Color.FromArgb(0xB4, 0xBC, 0xC9), 1f) { DashStyle = DashStyle.Dash };
        var corIcone = Color.FromArgb(0x98, 0xA1, 0xB0);
        foreach (var f in pecas)
        {
            var m = f.Moldura!;
            var r = new RectangleF((float)(m[0] * k), (float)(m[1] * k), (float)(m[2] * k), (float)(m[3] * k));
            var estado = g.Save();
            if (f.Giro != 0)
            {
                g.TranslateTransform(r.X + r.Width / 2, r.Y + r.Height / 2);
                g.RotateTransform((float)f.Giro);
                g.TranslateTransform(-(r.X + r.Width / 2), -(r.Y + r.Height / 2));
            }
            g.FillRectangle(fundo, r);
            g.DrawRectangle(borda, r.X, r.Y, r.Width, r.Height);
            float lado = Math.Min(r.Width, r.Height) * 0.55f;
            if (lado >= 6)
                Icones.Desenhar(g, "🖼", new RectangleF(r.X + (r.Width - lado) / 2, r.Y + (r.Height - lado) / 2, lado, lado), corIcone, Math.Max(0.8f, lado / 16f));
            g.Restore(estado);
        }
        return bmp;
    }
}
