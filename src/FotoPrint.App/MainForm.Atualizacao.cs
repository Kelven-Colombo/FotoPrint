namespace FotoPrint.App;

sealed partial class MainForm
{
    // ---------------- Atualização com um clique (lógica em Atualizacao.cs) ----------------

    private Botao _btnAtualizar = null!;
    private ToolTip _dicaAtualizar = null!;
    private NovaVersao? _novaVersao;

    /// <summary>Ao abrir: confere no GitHub (uma vez por programa aberto, em segundo plano) e mostra o botão se houver versão nova.</summary>
    private async Task ProcurarAtualizacao()
    {
        if (_config.SemProcurarAtualizacao) return;
        await Task.Delay(2500); // deixa a janela abrir primeiro
        var nova = await Atualizacao.ProcurarUmaVez();
        if (IsDisposed) return;
        if (nova == null) { Atualizacao.LimparDownloads(); return; }
        MostrarNovaVersao(nova);
    }

    internal void MostrarNovaVersao(NovaVersao nova)
    {
        _novaVersao = nova;
        _btnAtualizar.Text = $"⭳  Atualizar para {nova.Texto}";
        _btnAtualizar.Width = Math.Max(Med(150), TextRenderer.MeasureText(_btnAtualizar.Text, _btnAtualizar.Font).Width + Med(48));
        _dicaAtualizar.SetToolTip(_btnAtualizar, $"Versão {nova.Texto} do FotoPrint disponível: baixa, fecha e abre de novo já atualizado");
        _btnAtualizar.Visible = true;
        if (Janelas.Atual?.Todas.FirstOrDefault() == this)
            Avisar($"Versão {nova.Texto} do FotoPrint disponível. Clique em \"Atualizar\" no alto quando puder.", ms: 7000);
    }
}
