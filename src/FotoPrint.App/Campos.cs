using System.Drawing.Drawing2D;
using System.Runtime.InteropServices;

namespace FotoPrint.App;

/// <summary>
/// Visual dos campos padrão do Windows (número, texto e lista suspensa): cantos arredondados, borda do tema e
/// contorno no foco. Número e texto ficam sem borda própria; quem desenha a moldura é o controle de fora (o "pai").
/// </summary>
static class Campos
{
    private static int Folga => Tema.E(5);       // da borda desenhada até o campo, dos lados
    private static int FolgaV => Tema.E(7);      // em cima e embaixo
    private static float Raio => Tema.E(10f);

    private static readonly System.Runtime.CompilerServices.ConditionalWeakTable<Control, object> _prontos = new();

    public static void Vestir(Control c)
    {
        if (c.Parent == null || _prontos.TryGetValue(c, out _)) return;
        _prontos.Add(c, true);
        switch (c)
        {
            case NumericUpDown n:
                n.BorderStyle = BorderStyle.None;
                Emoldurar(n);
                SemRodinha(n);
                if (n.Controls.Count > 0) n.Controls[0].Paint += (s, e) => PintarSetas((Control)s!, e.Graphics, n.Enabled);
                break;
            case TextBox t:
                t.BorderStyle = BorderStyle.None;
                Emoldurar(t);
                break;
            case ComboBox cb:
                _ = new PintorCombo(cb);
                break;
        }
    }

    /// <summary>
    /// A rodinha do mouse em cima de um campo de número NÃO muda o valor (mudava medidas sem querer ao rolar a lista):
    /// ela rola o painel em volta, como se o mouse estivesse no fundo. Mudar o valor: digitar ou as setinhas.
    /// </summary>
    public static void SemRodinha(NumericUpDown n)
    {
        n.MouseWheel += (_, e) =>
        {
            if (e is HandledMouseEventArgs h) h.Handled = true;
            for (var c = n.Parent; c != null; c = c.Parent)
                if (c is ScrollableControl { AutoScroll: true } rolavel && rolavel.VerticalScroll.Visible)
                {
                    SendMessage(rolavel.Handle, 0x020A /* WM_MOUSEWHEEL */, (nint)(e.Delta << 16), 0);
                    break;
                }
        };
    }

    [DllImport("user32.dll")] private static extern IntPtr SendMessage(IntPtr janela, int msg, nint w, nint l);

    /// <summary>Abre espaço para a moldura e pede ao pai para desenhá-la em volta do campo.</summary>
    private static void Emoldurar(Control c)
    {
        var pai = c.Parent!;
        int extra = c is TextBox ? 1 : 0; // o TextBox sem borda é mais baixo que o campo de número
        int lado = c is TextBox ? Tema.E(10) : Folga;
        if (pai is FlowLayoutPanel or TableLayoutPanel)
            c.Margin = new Padding(c.Margin.Left + lado, c.Margin.Top + FolgaV + extra, c.Margin.Right + lado, c.Margin.Bottom + FolgaV + extra);
        else if (c.Dock == DockStyle.None)
        {
            c.Location = new Point(c.Left + Folga, c.Top + FolgaV);
            c.BringToFront(); // rótulo comprido ao lado não cobre o número
        }
        if (c.Dock == DockStyle.None) c.Width -= Folga;

        Rectangle Moldura() => Rectangle.Inflate(c.Bounds, lado, FolgaV + extra);
        var ultima = Moldura();
        void Repintar()
        {
            pai.Invalidate(Rectangle.Inflate(ultima, 2, 2));
            ultima = Moldura();
            pai.Invalidate(Rectangle.Inflate(ultima, 2, 2));
        }
        c.Enter += (_, _) => Repintar();
        c.Leave += (_, _) => Repintar();
        c.LocationChanged += (_, _) => Repintar();
        c.SizeChanged += (_, _) => Repintar();
        c.VisibleChanged += (_, _) => Repintar();
        c.EnabledChanged += (_, _) => Repintar();
        PaintEventHandler pintar = (_, e) =>
        {
            if (c.Visible) PintarFace(e.Graphics, Moldura(), c.ContainsFocus, c.Enabled);
        };
        pai.Paint += pintar;
        c.Disposed += (_, _) => pai.Paint -= pintar;
    }

    private static void PintarFace(Graphics g, Rectangle r, bool foco, bool ativo)
    {
        var p = Tema.Atual;
        var antes = g.SmoothingMode;
        g.SmoothingMode = SmoothingMode.AntiAlias;
        float w = foco ? 2 : 1;
        using var path = Tema.Arredondado(new RectangleF(r.X + w / 2, r.Y + w / 2, r.Width - w, r.Height - w), Raio);
        using var fundo = new SolidBrush(p.Entrada);
        using var pen = new Pen(foco ? p.Foco : ativo ? p.Borda : Tema.Misturar(p.Borda, p.Superficie, 0.4f), w);
        g.FillPath(fundo, path);
        g.DrawPath(pen, path);
        g.SmoothingMode = antes;
    }

    /// <summary>Setinhas do campo de número (as do Windows ficam claras no tema escuro).</summary>
    private static void PintarSetas(Control c, Graphics g, bool ativo)
    {
        var p = Tema.Atual;
        g.Clear(p.Entrada);
        int meio = c.Height / 2;
        var mouse = c.PointToClient(Cursor.Position);
        if (ativo && c.ClientRectangle.Contains(mouse))
        {
            bool emCima = mouse.Y < meio;
            using var b = new SolidBrush(p.SuperficieHover);
            g.FillRectangle(b, 0, emCima ? 0 : meio, c.Width, emCima ? meio : c.Height - meio);
        }
        g.SmoothingMode = SmoothingMode.AntiAlias;
        var cor = ativo ? p.TextoSecundario : p.Desligado;
        Seta(g, c.Width / 2f, meio / 2f + 0.5f, Tema.E(3.2f), -1, cor);
        Seta(g, c.Width / 2f, meio + meio / 2f - 0.5f, Tema.E(3.2f), 1, cor);
    }

    private static void Seta(Graphics g, float x, float y, float l, int sentido, Color cor)
    {
        using var pen = new Pen(cor, 1.6f) { StartCap = LineCap.Round, EndCap = LineCap.Round, LineJoin = LineJoin.Round };
        g.DrawLines(pen, [new PointF(x - l, y - sentido * l / 2), new PointF(x, y + sentido * l / 2), new PointF(x + l, y - sentido * l / 2)]);
    }

    /// <summary>Desenha a lista suspensa fechada no visual do tema.</summary>
    private sealed class PintorCombo : NativeWindow
    {
        private const int WM_PAINT = 0x000F, WM_CTLCOLORSTATIC = 0x0138;
        private IntPtr _pincel;
        private int _corPincel;
        private readonly ComboBox _cb;

        public PintorCombo(ComboBox cb)
        {
            _cb = cb;
            // Altura de botão e itens desenhados por nós (o destaque do Windows é azul forte).
            cb.DrawMode = DrawMode.OwnerDrawFixed;
            cb.ItemHeight = Tema.E(28);
            cb.DrawItem += PintarItem;
            // Campo de digitação da lista: o texto não encosta na borda.
            void Recuar() => SendMessage(FindWindowEx(cb.Handle, IntPtr.Zero, "Edit", null), 0xD3 /* EM_SETMARGINS */, 1, Tema.E(8));
            if (cb.IsHandleCreated) Recuar();
            cb.HandleCreated += (_, _) => { if (cb.DropDownStyle == ComboBoxStyle.DropDown) Recuar(); };
            cb.FontChanged += (_, _) => { if (cb.IsHandleCreated) Recuar(); };
            if (cb.IsHandleCreated) AssignHandle(cb.Handle);
            cb.HandleCreated += (_, _) => { ReleaseHandle(); AssignHandle(cb.Handle); };
            void Repintar(object? s, EventArgs e) => cb.Invalidate();
            cb.SelectedIndexChanged += Repintar;
            cb.Enter += Repintar;
            cb.Leave += Repintar;
            cb.DropDown += Repintar;
            cb.DropDownClosed += Repintar;
            cb.EnabledChanged += Repintar;
            cb.SizeChanged += Repintar;
            cb.MouseEnter += Repintar;
            cb.MouseLeave += Repintar;
            cb.Disposed += (_, _) => { if (_pincel != IntPtr.Zero) DeleteObject(_pincel); _pincel = IntPtr.Zero; };
            cb.MouseUp += (_, _) => cb.Invalidate();
        }

        protected override void WndProc(ref Message m)
        {
            if (m.Msg == WM_CTLCOLORSTATIC && _cb.DropDownStyle == ComboBoxStyle.DropDown)
            {
                // Campo de digitação desativado: o Windows pintaria de branco mesmo no tema escuro.
                base.WndProc(ref m);
                int cor = ColorTranslator.ToWin32(Tema.Atual.Entrada);
                SetBkColor(m.WParam, cor);
                if (_pincel == IntPtr.Zero || cor != _corPincel)
                {
                    if (_pincel != IntPtr.Zero) DeleteObject(_pincel);
                    _pincel = CreateSolidBrush(cor);
                    _corPincel = cor;
                }
                m.Result = _pincel;
                return;
            }
            if (m.Msg != WM_PAINT) { base.WndProc(ref m); return; }
            if (_cb.DropDownStyle == ComboBoxStyle.DropDownList)
            {
                // Desenho todo nosso (sem piscar).
                var hdc = BeginPaint(Handle, out var ps);
                try
                {
                    using var destino = Graphics.FromHdc(hdc);
                    if (_cb.ClientRectangle is { Width: > 0, Height: > 0 } area)
                    {
                        using var buffer = BufferedGraphicsManager.Current.Allocate(destino, area);
                        Pintar(buffer.Graphics, comTexto: true);
                        buffer.Render(destino);
                    }
                }
                finally { EndPaint(Handle, ref ps); }
                return;
            }
            // Com digitação: o Windows desenha o campo de texto; nós, a moldura e a seta.
            base.WndProc(ref m);
            using var g = Graphics.FromHwnd(Handle);
            int seta = SystemInformation.VerticalScrollBarWidth + 3;
            g.ExcludeClip(new Rectangle(4, 3, Math.Max(0, _cb.Width - seta - 4), _cb.Height - 6));
            Pintar(g, comTexto: false);
        }

        private void Pintar(Graphics g, bool comTexto)
        {
            var p = Tema.Atual;
            g.Clear(_cb.Parent?.BackColor ?? p.Fundo);
            PintarFace(g, _cb.ClientRectangle, _cb.ContainsFocus, _cb.Enabled);
            if (comTexto)
                TextRenderer.DrawText(g, _cb.GetItemText(_cb.SelectedItem), _cb.Font, new Rectangle(Tema.E(10), 0, _cb.Width - Tema.E(38), _cb.Height),
                    _cb.Enabled ? p.Texto : p.Desligado,
                    TextFormatFlags.Left | TextFormatFlags.VerticalCenter | TextFormatFlags.SingleLine | TextFormatFlags.EndEllipsis | TextFormatFlags.NoPrefix);
            g.SmoothingMode = SmoothingMode.AntiAlias;
            Seta(g, _cb.Width - Tema.E(16), _cb.Height / 2f, Tema.E(4.5f), 1, _cb.Enabled ? p.TextoSecundario : p.Desligado);
        }

        private void PintarItem(object? s, DrawItemEventArgs e)
        {
            var p = Tema.Atual;
            bool sobre = (e.State & DrawItemState.Selected) != 0;
            using (var b = new SolidBrush(sobre && (e.State & DrawItemState.ComboBoxEdit) == 0 ? p.SuperficieHover : p.Entrada))
                e.Graphics.FillRectangle(b, e.Bounds);
            if (e.Index < 0) return;
            var r = e.Bounds;
            r.X += Tema.E(10);
            r.Width -= Tema.E(12);
            TextRenderer.DrawText(e.Graphics, _cb.GetItemText(_cb.Items[e.Index]), _cb.Font, r, p.Texto,
                TextFormatFlags.Left | TextFormatFlags.VerticalCenter | TextFormatFlags.SingleLine | TextFormatFlags.EndEllipsis | TextFormatFlags.NoPrefix);
        }

        [StructLayout(LayoutKind.Sequential)]
        private struct PAINTSTRUCT
        {
            public IntPtr hdc;
            public int fErase, left, top, right, bottom, fRestore, fIncUpdate;
            [MarshalAs(UnmanagedType.ByValArray, SizeConst = 32)] public byte[] reservado;
        }

        [DllImport("user32.dll", CharSet = CharSet.Unicode)] private static extern IntPtr FindWindowEx(IntPtr pai, IntPtr depois, string classe, string? titulo);
        [DllImport("user32.dll")] private static extern IntPtr SendMessage(IntPtr janela, int msg, nint w, nint l);
        [DllImport("gdi32.dll")] private static extern IntPtr CreateSolidBrush(int cor);
        [DllImport("gdi32.dll")] private static extern int SetBkColor(IntPtr hdc, int cor);
        [DllImport("gdi32.dll")] private static extern bool DeleteObject(IntPtr objeto);
        [DllImport("user32.dll")] private static extern IntPtr BeginPaint(IntPtr hwnd, out PAINTSTRUCT ps);
        [DllImport("user32.dll")] private static extern bool EndPaint(IntPtr hwnd, ref PAINTSTRUCT ps);
    }
}
