namespace FotoPrint.App;

sealed partial class MainForm
{
    // ---------------- Abas (cada trabalho é uma aba; quem troca/fecha é o Janelas) ----------------

    private BarraAbas _abas = null!;
    /// <summary>A aba está sendo fechada pelo ✕/Ctrl+W/Fechar todas (não é o X da janela).</summary>
    private bool _fechandoAba;

    /// <summary>Aba sem nenhum trabalho (é a "página inicial").</summary>
    internal bool AbaVazia => Vazia;
    internal bool AbaDeModelo => _arquivoProjeto == null && _nomeModelo != null;
    internal bool AbaComProjeto => _arquivoProjeto != null;
    internal bool AbaNaoSalva => ProjetoAlterado || TrabalhoSemSalvar;

    internal string TituloAba =>
        _arquivoProjeto != null ? Path.GetFileNameWithoutExtension(_arquivoProjeto)
        : _nomeModelo != null ? $"{_nomeModelo} (novo)"
        : Vazia ? "Início"
        : "Sem título";

    internal string DicaAba =>
        _arquivoProjeto != null ? $"{_arquivoProjeto}{(ProjetoAlterado ? "\nAlterações não salvas" : "")}"
        : _nomeModelo != null ? $"Trabalho novo do modelo \"{_nomeModelo}\" (ainda não salvo)"
        : Vazia ? "Página inicial: comece um trabalho aqui"
        : "Trabalho ainda não salvo (Ctrl+S para salvar como projeto)";

    /// <summary>Fechar a aba vai perguntar algo (então ela vem para a frente antes).</summary>
    internal bool PrecisaPerguntarAoFechar => ProjetoAlterado || TrabalhoSemSalvar;

    /// <summary>✕ da aba: pergunta se salva (projeto com mudanças ou trabalho nunca salvo). False = cancelou.</summary>
    internal bool PodeFecharAba() => ConfirmarDescartarTrabalho();

    internal void RepintarAbas()
    {
        if (_abas != null && !_abas.IsDisposed) _abas.Invalidate();
    }

    internal void SairDaTelaCheia()
    {
        if (_telaCheia) AlternarTelaCheia();
    }

    /// <summary>Aba vazia que virou a da frente pelo 🏠 de outra aba: mostra a página inicial nela.</summary>
    internal void MostrarInicioDaAba()
    {
        if (!InicioAberto) MostrarInicio();
    }

    private void MontarAbas()
    {
        _abas = new BarraAbas(this) { Dock = DockStyle.Top };
        Controls.Add(_abas);
    }
}
