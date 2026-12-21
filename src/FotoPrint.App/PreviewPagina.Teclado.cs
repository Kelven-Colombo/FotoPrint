using System.Drawing.Drawing2D;
using FotoPrint.Core;

namespace FotoPrint.App;

sealed partial class PreviewPagina
{
    // ---------------- Teclado ----------------

    protected override bool IsInputKey(Keys keyData) =>
        (keyData & Keys.KeyCode) is Keys.Left or Keys.Right or Keys.Up or Keys.Down || base.IsInputKey(keyData);

    protected override void OnKeyDown(KeyEventArgs e)
    {
        base.OnKeyDown(e);
        if (_modo != ModoEdicao.Layout || LayoutFolha == null) return;

        if (e.Control && e.KeyCode == Keys.A)
        {
            for (int i = 0; i < Ocupadas; i++) _selecao.Add(i);
            Invalidate();
            e.Handled = true;
            return;
        }
        if (e.KeyCode == Keys.Escape)
        {
            LimparSelecao();
            e.Handled = true;
            return;
        }

        if (Empurrar(e.KeyCode, e.Shift)) e.Handled = true;
    }

    /// <summary>
    /// Setas: empurrinho de 0,5 mm (com Shift, 5 mm) nas peças selecionadas. Público para a janela usar as setas
    /// mesmo com o foco em outro lugar (como no Canva, vale para o que está selecionado).
    /// </summary>
    public bool Empurrar(Keys tecla, bool grande)
    {
        if (_modo != ModoEdicao.Layout || LayoutFolha == null || Recortando) return false;
        if (SelecaoBloqueada) return true; // travada: as setas não mexem
        double passo = grande ? 5 : 0.5;
        (double dx, double dy) = tecla switch
        {
            Keys.Left => (-passo, 0d),
            Keys.Right => (passo, 0d),
            Keys.Up => (0d, -passo),
            Keys.Down => (0d, passo),
            _ => (0d, 0d),
        };
        if ((dx == 0 && dy == 0) || _selecao.Count == 0) return false;
        IniciarGrupo(Acao.Nenhuma);
        AplicarGrupo(PermitirSobrepor ? EdicaoPagina.MoverGrupo(_grupoInicial, dx, dy, Livre)
            : EdicaoPagina.MoverGrupoSemSobrepor(_grupoInicial, _grupoInicial, dx, dy, Livre, _fixos));
        _acao = Acao.Nenhuma;
        EdicaoConcluida?.Invoke();
        return true;
    }
}
