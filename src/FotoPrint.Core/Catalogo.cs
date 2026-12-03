namespace FotoPrint.Core;

/// <summary>Regras para criar, validar, duplicar e importar presets e papéis.</summary>
public static class Catalogo
{
    public const string CategoriaPadrao = "Personalizados";
    public const double TamanhoMaximoMm = 1000;
    public const double EspacamentoMaximoMm = 50;

    private static readonly StringComparer Comparador = StringComparer.OrdinalIgnoreCase;

    public static bool MesmoNome(string? a, string? b) => Comparador.Equals(a?.Trim() ?? "", b?.Trim() ?? "");

    public static bool EhPapelFixo(Papel p) => MesmoNome(p.Nome, Papel.A4.Nome);

    /// <summary>Papel pelo nome; se não existir, A4.</summary>
    public static Papel BuscarPapel(string? nome, IEnumerable<Papel> papeis) =>
        papeis.FirstOrDefault(p => MesmoNome(p.Nome, nome)) ?? Papel.A4;

    /// <summary>Papel sempre guardado em pé (largura ≤ altura). O motor gira as peças sozinho.</summary>
    public static Papel EmRetrato(Papel p) =>
        p.LarguraMm > p.AlturaMm ? p with { LarguraMm = p.AlturaMm, AlturaMm = p.LarguraMm } : p;

    /// <summary>Devolve <paramref name="desejado"/> ou "desejado (2)", "(3)"... se o nome já existir.</summary>
    public static string NomeLivre(string? desejado, IEnumerable<string> existentes)
    {
        var usados = new HashSet<string>(existentes.Select(n => n.Trim()), Comparador);
        var nome = (desejado ?? "").Trim();
        if (nome.Length == 0) nome = "Sem nome";
        if (!usados.Contains(nome)) return nome;
        for (int i = 2; ; i++)
        {
            var candidato = $"{nome} ({i})";
            if (!usados.Contains(candidato)) return candidato;
        }
    }

    public static Preset NovoPreset(IEnumerable<string> nomesExistentes) => new()
    {
        Nome = NomeLivre("Novo preset", nomesExistentes),
        Categoria = CategoriaPadrao,
        LarguraMm = 100,
        AlturaMm = 150,
        Formato = Formato.Retangulo,
        Encaixe = Encaixe.Preencher,
        LinhaCorte = false,
        Orientacao = Orientacao.Automatica,
        Papel = Papel.A4.Nome,
    };

    /// <summary>Cópia editável (nunca protegida) com nome livre.</summary>
    public static Preset Duplicar(Preset original, IEnumerable<string> nomesExistentes)
    {
        var c = original.Clonar();
        c.Protegido = false;
        c.Nome = NomeLivre($"{original.Nome} (cópia)", nomesExistentes);
        if (string.IsNullOrWhiteSpace(c.Categoria)) c.Categoria = CategoriaPadrao;
        return c;
    }

    /// <param name="outros">Todos os presets, menos o que está sendo validado.</param>
    /// <returns>Mensagem de erro para o usuário, ou null se estiver tudo certo.</returns>
    public static string? ValidarPreset(Preset p, IEnumerable<Preset> outros, IEnumerable<Papel> papeis)
    {
        if (string.IsNullOrWhiteSpace(p.Nome))
            return "Digite um nome para o preset.";
        if (outros.Any(o => MesmoNome(o.Nome, p.Nome)))
            return $"Já existe um preset chamado \"{p.Nome.Trim()}\".";
        if (!p.UsarAreaUtil)
        {
            if (p.LarguraMm <= 0 || p.AlturaMm <= 0)
                return "Largura e altura precisam ser maiores que zero.";
            if (p.LarguraMm > TamanhoMaximoMm || p.AlturaMm > TamanhoMaximoMm)
                return $"O tamanho máximo é {Medidas.FormatarCm(TamanhoMaximoMm)} cm.";
        }
        if (p.MargemSegurancaMm is double m && (m < 0 || m > EspacamentoMaximoMm))
            return $"A margem de segurança deve ficar entre 0 e {Medidas.FormatarCm(EspacamentoMaximoMm)} cm.";
        if (p.EspacamentoMm < 0 || p.EspacamentoMm > EspacamentoMaximoMm)
            return $"O espaçamento deve ficar entre 0 e {Medidas.FormatarCm(EspacamentoMaximoMm)} cm.";
        if (!papeis.Any(pp => MesmoNome(pp.Nome, p.Papel)))
            return $"O papel \"{p.Papel}\" não está cadastrado.";
        return null;
    }

    /// <param name="outros">Todos os papéis, menos o que está sendo validado.</param>
    public static string? ValidarPapel(Papel p, IEnumerable<Papel> outros)
    {
        if (string.IsNullOrWhiteSpace(p.Nome))
            return "Digite um nome para o papel.";
        if (outros.Any(o => MesmoNome(o.Nome, p.Nome)))
            return $"Já existe um papel chamado \"{p.Nome.Trim()}\".";
        if (p.LarguraMm <= 0 || p.AlturaMm <= 0)
            return "Largura e altura precisam ser maiores que zero.";
        if (p.LarguraMm > TamanhoMaximoMm || p.AlturaMm > TamanhoMaximoMm)
            return $"O tamanho máximo é {Medidas.FormatarCm(TamanhoMaximoMm)} cm.";
        return null;
    }

    public sealed record ResultadoImportacao(int Presets, int Papeis, Preset? UltimoPreset);

    /// <summary>
    /// Junta um arquivo importado às listas atuais (alterando as listas).
    /// Nomes repetidos ganham "(2)"; um papel com o mesmo nome e tamanho diferente é renomeado
    /// e os presets importados passam a apontar para o novo nome.
    /// </summary>
    public static ResultadoImportacao Mesclar(List<Preset> presets, List<Papel> papeis, PacotePresets pacote)
    {
        var renomeados = new Dictionary<string, string>(Comparador);
        int novosPapeis = 0;
        foreach (var original in pacote.Papeis ?? [])
        {
            if (original == null || string.IsNullOrWhiteSpace(original.Nome)) continue;
            var papel = EmRetrato(original with { Nome = original.Nome.Trim() });
            if (ValidarPapel(papel, []) != null) continue;

            var existente = papeis.FirstOrDefault(p => MesmoNome(p.Nome, papel.Nome));
            if (existente != null)
            {
                bool mesmoTamanho = Math.Abs(existente.LarguraMm - papel.LarguraMm) < Medidas.Tolerancia
                                 && Math.Abs(existente.AlturaMm - papel.AlturaMm) < Medidas.Tolerancia;
                if (mesmoTamanho) continue;
                var novoNome = NomeLivre(papel.Nome, papeis.Select(p => p.Nome));
                renomeados[papel.Nome] = novoNome;
                papel = papel with { Nome = novoNome };
            }
            papeis.Add(papel);
            novosPapeis++;
        }

        int novosPresets = 0;
        Preset? ultimo = null;
        foreach (var importado in pacote.Presets ?? [])
        {
            if (importado == null) continue;
            var p = importado.Clonar();
            p.Protegido = false;
            p.Nome = NomeLivre(p.Nome, presets.Select(x => x.Nome));
            if (string.IsNullOrWhiteSpace(p.Categoria)) p.Categoria = CategoriaPadrao;
            if (p.Papel != null && renomeados.TryGetValue(p.Papel.Trim(), out var novo)) p.Papel = novo;
            if (!papeis.Any(pp => MesmoNome(pp.Nome, p.Papel))) p.Papel = Papel.A4.Nome;
            if (ValidarPreset(p, presets, papeis) != null) continue;
            presets.Add(p);
            novosPresets++;
            ultimo = p;
        }
        return new ResultadoImportacao(novosPresets, novosPapeis, ultimo);
    }
}
