using System;
using Microsoft.Win32;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Ink;
using System.Windows.Input;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Threading;
using System.Runtime.InteropServices;
using Forms = System.Windows.Forms;
using Gdi = System.Drawing;

sealed class Board : Window {
    [DllImport("user32.dll")] static extern bool RegisterHotKey(IntPtr h,int id,uint mods,uint vk);
    [DllImport("user32.dll")] static extern bool UnregisterHotKey(IntPtr h,int id);
    [DllImport("user32.dll")] static extern bool SetWindowPos(IntPtr h,IntPtr order,int x,int y,int w,int height,uint flags);
    [DllImport("user32.dll")] static extern short GetAsyncKeyState(int key);
    [DllImport("user32.dll")] static extern int GetWindowLong(IntPtr h,int index);
    [DllImport("user32.dll")] static extern int SetWindowLong(IntPtr h,int index,int value);
    [DllImport("user32.dll")] static extern bool DestroyIcon(IntPtr icon);

    readonly InkCanvas ink = new InkCanvas();
    readonly Color[] colors = { Colors.Red, Color.FromRgb(28,127,255), Color.FromRgb(0,195,100), Colors.White, Colors.Black };
    readonly DispatcherTimer passTimer = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(25) };
    readonly IntPtr hwnd;
    static Forms.NotifyIcon tray;
    static HwndSource listener;
    static Board active;
    bool passing;
    int normalStyle;
    static string shortcut;

    readonly Gdi.Rectangle area;

    Board(Gdi.Rectangle screen) {
        area = screen;

        Title = "临时白板";
        WindowStyle = WindowStyle.None;
        ResizeMode = ResizeMode.NoResize;
        ShowInTaskbar = false;
        AllowsTransparency = true;
        Topmost = true;
        Background = Brushes.Transparent;
        // A nonzero alpha lets Windows route input through empty areas to the canvas.
        ink.Background = new SolidColorBrush(Color.FromArgb(1,0,0,0));
        ink.EraserShape = new EllipseStylusShape(30,30);
        ink.EditingModeInverted = InkCanvasEditingMode.EraseByPoint;
        Stylus.SetIsPressAndHoldEnabled(ink,false);
        Stylus.SetIsFlicksEnabled(ink,false);
        Content = ink;
        ResetPen();
        hwnd = new WindowInteropHelper(this).EnsureHandle();
        InputMethod.SetIsInputMethodEnabled(this,false);
        InputMethod.SetIsInputMethodEnabled(ink,false);
        InputMethod.SetIsInputMethodSuspended(ink,true);
        PreviewKeyDown += Down;
        PreviewKeyUp += delegate(object sender, KeyEventArgs e) {
            if (e.Key == Key.E || e.Key == Key.LeftCtrl || e.Key == Key.RightCtrl) { Erase(false); e.Handled = true; }
        };
        Deactivated += delegate { Erase(false); };
        PreviewMouseWheel += delegate(object sender, MouseWheelEventArgs e) {
            var pen = ink.DefaultDrawingAttributes;
            pen.Width = pen.Height = Math.Max(1,Math.Min(32,pen.Width + Math.Sign(e.Delta)));
            e.Handled = true;
        };
        passTimer.Tick += delegate {
            if (GetAsyncKeyState(32) >= 0) { EndPass(); Activate(); ink.Focus(); }
        };
        Closed += delegate {
            EndPass();

            if (active == this) active = null;

        };
    }
    void ResetPen() {
        ink.DefaultDrawingAttributes = new DrawingAttributes { Color = colors[0], Width = 4, Height = 4, IgnorePressure = false };
        Erase(false);
    }
    void Erase(bool on) {
        ink.EditingMode = on ? InkCanvasEditingMode.EraseByPoint : InkCanvasEditingMode.Ink;
    }
    void EndPass() {
        passTimer.Stop();
        if (passing) SetWindowLong(hwnd,-20,normalStyle);
        passing = false;
    }
    void Down(object sender, KeyEventArgs e) {
        e.Handled = true;
        if (e.Key == Key.Escape) { Dismiss(); return; }
        if (passing) return;
        if (e.Key == Key.E) { if (!e.IsRepeat) Erase(true); }
        else if (e.Key >= Key.D1 && e.Key <= Key.D5)
            ink.DefaultDrawingAttributes.Color = colors[e.Key-Key.D1];

        else if (e.Key == Key.C && Keyboard.Modifiers == (ModifierKeys.Control | ModifierKeys.Shift)) Snapshot();
        else if (e.Key == Key.Delete) ink.Strokes.Clear();
        else if (e.Key == Key.Z && Keyboard.Modifiers == ModifierKeys.Control) {
            if (ink.Strokes.Count > 0) ink.Strokes.RemoveAt(ink.Strokes.Count-1);
        } else if (e.Key == Key.Space && !e.IsRepeat) {
            Erase(false);
            normalStyle = GetWindowLong(hwnd,-20);
            SetWindowLong(hwnd,-20,normalStyle | 0x20);
            passing = true;
            passTimer.Start();
        } else e.Handled = false;
    }
    [DllImport("user32.dll")] static extern IntPtr GetDC(IntPtr h);
    [DllImport("user32.dll")] static extern int ReleaseDC(IntPtr h,IntPtr dc);
    [DllImport("gdi32.dll",SetLastError=true)] static extern bool BitBlt(IntPtr dest,int x,int y,int w,int h,IntPtr src,int sx,int sy,uint op);
    static Gdi.Bitmap Capture(Gdi.Rectangle r) { var bitmap = new Gdi.Bitmap(r.Width,r.Height,Gdi.Imaging.PixelFormat.Format24bppRgb);
        try {
            using (var g = Gdi.Graphics.FromImage(bitmap)) {
                var dest = g.GetHdc();
                var src = GetDC(IntPtr.Zero);
                try {
                    // SRCCOPY | CAPTUREBLT includes layered windows, including our ink.
                    if (!BitBlt(dest,0,0,r.Width,r.Height,src,r.X,r.Y,0x40CC0020))
                        throw new System.ComponentModel.Win32Exception();
                } finally {
                    ReleaseDC(IntPtr.Zero,src);
                    g.ReleaseHdc(dest);
                }
            }
            return bitmap;
        } catch { bitmap.Dispose(); throw; }
    }
    void Snapshot() {
        if (active != this || passing) return;
        try {
            using (var image = Capture(area)) Forms.Clipboard.SetImage(image);
        } catch (Exception ex) {
            MessageBox.Show(this,"截图未复制，已保留笔迹。\n"+ex.Message,"临时白板");
            return;
        }

        Dismiss();
    }
    void Dismiss() {
        EndPass();
        ink.EditingMode = InkCanvasEditingMode.None;
        ink.Strokes.Clear();
        Close();
    }
    static void Toggle() {
        if (active != null) { active.Dismiss(); return; }
        var screen = Forms.Screen.FromPoint(Forms.Cursor.Position).Bounds;
        active = new Board(screen);
        active.OpenBoard();
    }
    void OpenBoard() {
        var r = area;
        var order = new IntPtr(-1);
        SetWindowPos(hwnd,order,r.Left,r.Top,r.Width,r.Height,0x10);
        Show();
        SetWindowPos(hwnd,order,r.Left,r.Top,r.Width,r.Height,0);
        Activate();
        ink.Focus();
        // Only register these while the board exists. Closing the HWND releases them.
        HwndSource.FromHwnd(hwnd).AddHook(BoardMessage);
        RegisterHotKey(hwnd,2,0x4000,27);
        RegisterHotKey(hwnd,3,0x4006,67);
    }
    IntPtr BoardMessage(IntPtr h,int msg,IntPtr w,IntPtr l,ref bool handled) {
        if (msg==0x312 && active==this) {
            handled=true;
            if(w.ToInt32()==2) Dismiss();
            else if(w.ToInt32()==3) Snapshot();
        }
        return IntPtr.Zero;
    }
    static IntPtr Message(IntPtr h,int msg,IntPtr w,IntPtr l,ref bool handled) {
        if (msg == 0x312 && w.ToInt32() == 1) { handled = true; Toggle(); }
        return IntPtr.Zero;
    }
    static Gdi.Icon PenIcon() {
        using (var b = new Gdi.Bitmap(32,32))
        using (var g = Gdi.Graphics.FromImage(b)) {
            g.SmoothingMode = Gdi.Drawing2D.SmoothingMode.AntiAlias;
            g.FillEllipse(Gdi.Brushes.Crimson,0,0,32,32);
            g.FillPolygon(Gdi.Brushes.White,new Gdi.Point[] {new Gdi.Point(7,25),new Gdi.Point(9,18),new Gdi.Point(21,6),new Gdi.Point(26,11),new Gdi.Point(14,23)});
            IntPtr p = b.GetHicon();
            try { return (Gdi.Icon)Gdi.Icon.FromHandle(p).Clone(); }
            finally { DestroyIcon(p); }
        }
    }
#if TEST
    const string Settings = @"Software\TempWhiteboardTest_7f36";
    const string Startup = Settings;
#else
    const string Settings = @"Software\TempWhiteboard";
    const string Startup = @"Software\Microsoft\Windows\CurrentVersion\Run";
#endif
    static bool ReadOption(bool startup) {
        using (var key=Registry.CurrentUser.OpenSubKey(startup ? Startup : Settings)) {
            if (startup) return key!=null && String.Equals(key.GetValue("TempWhiteboard") as string,
                "\""+Forms.Application.ExecutablePath+"\"",StringComparison.OrdinalIgnoreCase);
            return key==null || !Equals(key.GetValue("Silent"),0);
        }
    }
    static Forms.ToolStripMenuItem Option(string label,bool startup) {
        var item=new Forms.ToolStripMenuItem(label);
        Action refresh=delegate {
            try { item.Checked=ReadOption(startup); item.Enabled=true; }
            catch { item.Enabled=false; }
        };
        refresh();
        item.Click+=delegate {
            try {
                using(var key=Registry.CurrentUser.CreateSubKey(startup ? Startup : Settings)) {
                    if (!startup) key.SetValue("Silent",item.Checked ? 0 : 1);
                    else if (item.Checked) key.DeleteValue("TempWhiteboard",false);
                    else key.SetValue("TempWhiteboard","\""+Forms.Application.ExecutablePath+"\"");
                }
            } catch(Exception ex) { MessageBox.Show("无法保存设置\n"+ex.Message,"临时白板"); }
            refresh();
        };
        return item;
    }
    static void StartTray() {
        if (RegisterHotKey(listener.Handle,1,0x4003,68)) shortcut = "Ctrl+Alt+D";
        else if (RegisterHotKey(listener.Handle,1,0x4003,87)) shortcut = "Ctrl+Alt+W";
        else shortcut = "双击托盘图标";
        var menu = new Forms.ContextMenuStrip();
        menu.Items.Add("开关白板    " + shortcut,null,delegate { Toggle(); });
        menu.Items.Add("快捷键说明",null,delegate {
            MessageBox.Show(shortcut+"   开关白板\nEsc   关闭并清空\n按住 Ctrl+E   擦除，松开恢复画笔\n1–5   红、蓝、绿、白、黑\n滚轮   调整粗细\nCtrl+Z   删除最后一笔\nDelete   清空\nCtrl+Shift+C   复制整屏并收起\n按住空格   操作下方窗口","临时白板");
        });
        menu.Items.Add(new Forms.ToolStripSeparator());
        var startup=Option("开机自启",true);
        var silent=Option("静默启动",false);
        menu.Items.Add(startup);
        menu.Items.Add(silent);
        menu.Items.Add(new Forms.ToolStripSeparator());
        menu.Items.Add("退出程序",null,delegate { Application.Current.Shutdown(); });
        tray = new Forms.NotifyIcon { Icon=PenIcon(), Text="临时白板 · "+shortcut, ContextMenuStrip=menu, Visible=true };
        tray.MouseDoubleClick += delegate(object s,Forms.MouseEventArgs e) { if(e.Button==Forms.MouseButtons.Left) Toggle(); };
        if (silent.Enabled && !silent.Checked) tray.ShowBalloonTip(3500,"临时白板已就绪",shortcut+" 开关白板，按住 Ctrl+E 擦除，Esc 清空退出。",Forms.ToolTipIcon.None);
    }
    static void Cleanup() {
        UnregisterHotKey(listener.Handle,1);
        if (tray != null) {
            tray.Visible=false;
            tray.Icon.Dispose();
            tray.ContextMenuStrip.Dispose();
            tray.Dispose();
            tray=null;
        }
    }
    [STAThread] static int Main() {

        bool first;
        using (var mutex = new System.Threading.Mutex(false,"Local\\TempBoard20241",out first)) {
#if !TEST
            if (!first) return 0;
#endif
            var app = new Application { ShutdownMode = ShutdownMode.OnExplicitShutdown };

#if TEST
            {
                foreach(bool auto in new bool[]{true,false}) {
                    var item=Option("test",auto);
                    bool before=item.Checked;
                    item.PerformClick();
                    if(ReadOption(auto)==before || item.Checked==before) return 6;
                    item.PerformClick();
                    if(ReadOption(auto)!=before) return 7;
                }
                Toggle();
                var board = active;
                board.ink.Strokes.Add(new Stroke(new StylusPointCollection { new StylusPoint(40,40), new StylusPoint(60,60) },board.ink.DefaultDrawingAttributes.Clone()));
                if (!board.AllowsTransparency || !board.Topmost || (GetWindowLong(board.hwnd,-20) & 8)==0) return 4;
                var frame = new DispatcherFrame();
                var wait = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(550) };
                wait.Tick += delegate { wait.Stop(); frame.Continue=false; };
                wait.Start();
                Dispatcher.PushFrame(frame);
                var point = board.ink.PointToScreen(new Point(50,50));
                var bounds = Forms.Screen.FromHandle(board.hwnd).Bounds;
                using (var image = Capture(board.area)) {
                    var pixel = image.GetPixel((int)point.X-bounds.X,(int)point.Y-bounds.Y);
                    if (pixel.R<200 || pixel.G>85 || pixel.B>85) return 5;
                }
                board.Erase(true);
                if (!board.IsVisible || board.ink.EditingMode != InkCanvasEditingMode.EraseByPoint) return 2;
                board.Erase(false);
                Toggle();
                Toggle();
                bool clean = active != board && active.hwnd != board.hwnd &&
                    active.ink.Strokes.Count == 0 && !InputMethod.GetIsInputMethodEnabled(active.ink);
                Toggle(); return clean ? 0 : 3;
            }
#else
            var options = new HwndSourceParameters("WhiteboardHotkeys");
            options.ParentWindow = new IntPtr(-3);
            options.WindowStyle = 0;
            listener = new HwndSource(options);
            listener.AddHook(Message);
            StartTray();
            app.Exit += delegate { Cleanup(); listener.Dispose(); };
            return app.Run();
#endif
        }
    }
}
