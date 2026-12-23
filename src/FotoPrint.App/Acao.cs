namespace FotoPrint.App;

/// <summary>
/// Uma ferramenta do programa, no catálogo único (<c>MainForm.Acoes.cs</c>). O "Procurar" (Ctrl+K), o Exportar e o "⋯"
/// leem daqui: função nova entra no catálogo e aparece neles sozinha.
/// </summary>
/// <param name="Id">Nome interno, usado para montar os menus.</param>
/// <param name="Onde">Onde ela mora na tela ("Folha › Margem e espaço"): ensina o caminho a quem procura.</param>
/// <param name="Palavras">Outros nomes pelos quais a pessoa pode procurar.</param>
/// <param name="Falta">Por que não dá para usar agora ("Clique numa foto da folha primeiro."); null = dá.</param>
sealed record Acao(string Id, string Icone, string Nome, string Onde, string Palavras, Action Fazer,
    string? Atalho = null, Func<string?>? Falta = null);
