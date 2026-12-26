using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Windows.Forms;

namespace AudioTray
{
    internal sealed class AudioControlPage : Panel
    {
        private readonly bool input;
        private readonly bool compact;
        private readonly TrayAppContext context;
        private readonly ThemedScrollPanel scroll = new ThemedScrollPanel { Dock = DockStyle.Fill };
        private readonly Label message = new Label { Dock = DockStyle.Bottom, Height = 30, Visible = false, AutoEllipsis = true };
        private readonly Label empty = new Label { Height = 52, TextAlign = ContentAlignment.MiddleLeft };
        private readonly Timer refreshTimer = new Timer { Interval = 1800 };
        private readonly Dictionary<string, Control> rows = new Dictionary<string, Control>(StringComparer.OrdinalIgnoreCase);
        private readonly HiddenSectionHeader hiddenHeader;
        private readonly VolumeRow inputVolume;
        private string defaultInputId;
        private bool dark;
        private bool hiddenExpanded;

        public event EventHandler PreferredHeightChanged;

        public AudioControlPage(bool input, TrayAppContext context, bool compact = false)
        {
            this.input = input;
            this.compact = compact;
            this.context = context;
            Dock = DockStyle.Fill;
            Padding = compact ? new Padding(Dpi.S(12), Dpi.S(2), Dpi.S(12), Dpi.S(6)) : new Padding(27, 0, 27, 23);
            if (compact)
            {
                empty.Font = new Font("Microsoft YaHei UI", Dpi.Sf(11.5F), FontStyle.Regular, GraphicsUnit.Pixel);
                empty.Height = Dpi.S(40);
                empty.Padding = new Padding(Dpi.S(4), 0, Dpi.S(4), 0);
                message.Font = new Font("Microsoft YaHei UI", Dpi.Sf(11F), FontStyle.Regular, GraphicsUnit.Pixel);
                message.Height = Dpi.S(22);
            }
            Controls.Add(scroll);
            if (input)
            {
                inputVolume = new VolumeRow(true, compact, true) { Dock = DockStyle.Top };
                inputVolume.VolumeCommitted += value => ChangeDefaultInput(id => AudioControls.SetInputVolume(id, value));
                inputVolume.MuteClicked += muted => ChangeDefaultInput(id => AudioControls.SetInputMute(id, muted));
                Controls.Add(inputVolume);
                UpdateInputVolume(null);
            }
            else if (!compact)
            {
                hiddenHeader = new HiddenSectionHeader();
                hiddenHeader.Click += delegate
                {
                    hiddenExpanded = !hiddenExpanded;
                    hiddenHeader.Expanded = hiddenExpanded;
                    RefreshValues(false);
                };
            }
            Controls.Add(message);
            scroll.Content.Padding = new Padding(0, compact ? Dpi.S(4) : 12, 0, compact ? Dpi.S(2) : 0);
            scroll.Content.Resize += delegate { ResizeRows(); };
            refreshTimer.Tick += delegate { RefreshValues(); };
        }

        public int GetPreferredHeight()
        {
            var total = Padding.Vertical + scroll.RequiredContentHeight;
            if (input && inputVolume != null) total += inputVolume.Height;
            if (message.Visible) total += message.Height;
            return total;
        }

        public void RefreshNow(bool notifyHeight = true)
        {
            RefreshValues(notifyHeight);
        }

        protected override void OnVisibleChanged(EventArgs e)
        {
            base.OnVisibleChanged(e);
            if (refreshTimer == null || Disposing || IsDisposed) return;
            refreshTimer.Enabled = Visible;
            if (Visible && !compact) RefreshValues(true);
        }

        protected override void Dispose(bool disposing)
        {
            if (disposing)
            {
                refreshTimer.Dispose();
                if (empty.Parent == null) empty.Dispose();
                if (hiddenHeader != null && hiddenHeader.Parent == null) hiddenHeader.Dispose();
                foreach (var row in rows.Values)
                {
                    if (row.Parent == null) row.Dispose();
                }
            }
            base.Dispose(disposing);
        }

        public void ApplyTheme(bool dark)
        {
            this.dark = dark;
            var surface = compact
                ? (dark ? Color.FromArgb(34, 34, 36) : Color.FromArgb(247, 247, 249))
                : (dark ? Color.FromArgb(38, 38, 38) : Color.FromArgb(246, 246, 246));
            scroll.ApplyTheme(dark, surface);
            BackColor = surface;
            message.ForeColor = empty.ForeColor = dark ? Color.FromArgb(158, 158, 166) : Color.FromArgb(108, 108, 114);
            if (input)
            {
                inputVolume.ApplyTheme(dark);
                foreach (InputDeviceRow row in rows.Values) row.ApplyTheme(dark);
            }
            else
            {
                if (hiddenHeader != null) hiddenHeader.ApplyTheme(dark);
                foreach (VolumeRow row in rows.Values) row.ApplyTheme(dark);
            }
        }

        private void RefreshValues(bool notifyHeight = true)
        {
            // Keep the slider and its row alive until the mouse gesture ends.
            if (input ? inputVolume.Dragging : rows.Values.Cast<VolumeRow>().Any(row => row.Dragging)) return;

            var previousCount = rows.Count;
            var hadEmpty = empty.Parent != null;
            try
            {
                var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
                if (input)
                {
                    var index = 0;
                    var inputs = AudioControls.GetInputs();
                    UpdateInputVolume(inputs.FirstOrDefault(item => item.IsDefault));
                    foreach (var item in inputs.OrderBy(item => item.Name, StringComparer.CurrentCultureIgnoreCase).ThenBy(item => item.Id, StringComparer.Ordinal))
                    {
                        seen.Add(item.Id);
                        var row = GetInputRow(item.Id);
                        row.UpdateState(item.Name, item.IsDefault, context.IsInputCycleDevice(item.Id));
                        MoveRow(row, index++);
                    }
                }
                else
                {
                    var allApps = AudioControls.GetApplications()
                        .OrderBy(item => item.Name, StringComparer.CurrentCultureIgnoreCase)
                        .ThenBy(item => item.Id, StringComparer.Ordinal)
                        .ToList();
                    var visibleList = new List<ApplicationVolumeState>();
                    var hiddenList = new List<ApplicationVolumeState>();
                    foreach (var item in allApps)
                    {
                        seen.Add(item.Id);
                        if (!compact && context.IsMixerAppHidden(item.Id)) hiddenList.Add(item);
                        else visibleList.Add(item);
                    }

                    var index = 0;
                    foreach (var item in visibleList)
                    {
                        var row = GetApplicationRow(item.Id);
                        row.UpdateValues(item.Name, item.MinVolume, item.MaxVolume, item.Muted, true, item.MixedMute);
                        row.SetHiddenState(false);
                        row.SetApplicationIcon(item.ExecutablePath);
                        EnsureRowAttached(row);
                        MoveRow(row, index++);
                    }

                    if (hiddenHeader != null)
                    {
                        if (hiddenList.Count > 0)
                        {
                            hiddenHeader.SetState(hiddenList.Count, hiddenExpanded);
                            hiddenHeader.Width = RowWidth;
                            if (hiddenHeader.Parent == null) scroll.Content.Controls.Add(hiddenHeader);
                            MoveRow(hiddenHeader, index++);

                            foreach (var item in hiddenList)
                            {
                                var row = GetApplicationRow(item.Id);
                                row.UpdateValues(item.Name, item.MinVolume, item.MaxVolume, item.Muted, true, item.MixedMute);
                                row.SetHiddenState(true);
                                row.SetApplicationIcon(item.ExecutablePath);
                                if (hiddenExpanded)
                                {
                                    EnsureRowAttached(row);
                                    MoveRow(row, index++);
                                }
                                else if (row.Parent != null)
                                {
                                    scroll.Content.Controls.Remove(row);
                                }
                            }
                        }
                        else if (hiddenHeader.Parent != null)
                        {
                            scroll.Content.Controls.Remove(hiddenHeader);
                        }
                    }
                }

                foreach (var id in rows.Keys.Where(id => !seen.Contains(id)).ToArray())
                {
                    var row = rows[id];
                    scroll.Content.Controls.Remove(row);
                    row.Dispose();
                    rows.Remove(id);
                }

                if (rows.Count == 0)
                {
                    ShowEmpty(input ? "未找到可用的输入设备" : "暂无应用音频会话");
                }
                else if (empty.Parent != null)
                {
                    scroll.Content.Controls.Remove(empty);
                }
            }
            catch (COMException)
            {
                if (input) UpdateInputVolume(null);
                if (rows.Count == 0) ShowEmpty("暂时无法读取 Windows 音频设备");
            }

            if (compact && notifyHeight && (rows.Count != previousCount || hadEmpty != (empty.Parent != null)))
            {
                NotifyHeightChanged();
            }
        }

        private void NotifyHeightChanged()
        {
            if (PreferredHeightChanged != null) PreferredHeightChanged(this, EventArgs.Empty);
        }

        private void ShowEmpty(string text)
        {
            empty.Text = text;
            if (empty.Parent == null) scroll.Content.Controls.Add(empty);
            ResizeRows();
        }

        private void UpdateInputVolume(InputDeviceState device)
        {
            defaultInputId = device == null ? null : device.Id;
            if (device == null)
            {
                inputVolume.UpdateValues("输入音量", 0, 0, false, false, false);
                inputVolume.SetInputVolumeTarget("未找到默认输入设备");
                return;
            }
            var title = compact && !string.IsNullOrEmpty(device.Name) ? device.Name : "输入音量";
            inputVolume.UpdateValues(title, device.Volume, device.Volume, device.Muted, device.CanAdjust, false);
            inputVolume.SetInputVolumeTarget(device.Name);
        }

        private void ChangeDefaultInput(Action<string> change)
        {
            var id = defaultInputId;
            RunChange(delegate
            {
                if (id == null || !string.Equals(id, AudioManager.GetDefaultDeviceId(EDataFlow.ECapture), StringComparison.OrdinalIgnoreCase))
                    throw new InvalidOperationException("默认输入设备已改变，请重试。");
                change(id);
            });
        }

        private InputDeviceRow GetInputRow(string id)
        {
            Control existing;
            if (rows.TryGetValue(id, out existing)) return (InputDeviceRow)existing;

            var row = new InputDeviceRow(compact);
            row.DeviceClicked += delegate { RunChange(delegate { context.SelectInputDevice(id); }); };
            row.CycleChanged += delegate(bool enabled)
            {
                RunChange(delegate { context.ToggleInputCycleDevice(id, enabled); });
            };
            row.ApplyTheme(dark);
            AddRow(id, row);
            return row;
        }

        private VolumeRow GetApplicationRow(string id)
        {
            Control existing;
            if (rows.TryGetValue(id, out existing)) return (VolumeRow)existing;

            var row = new VolumeRow(false, compact, false);
            row.VolumeCommitted += value => RunChange(delegate { AudioControls.SetApplicationVolume(id, value); });
            row.MuteClicked += muted => RunChange(delegate { AudioControls.SetApplicationMute(id, muted); });
            row.HideToggled += hidden => RunChange(delegate { context.SetMixerAppHidden(id, hidden); });
            row.ApplyTheme(dark);
            AddRow(id, row);
            return row;
        }

        private void EnsureRowAttached(Control row)
        {
            row.Width = RowWidth;
            if (row.Parent == null) scroll.Content.Controls.Add(row);
        }

        private void AddRow(string id, Control row)
        {
            rows.Add(id, row);
            row.Width = RowWidth;
            scroll.Content.Controls.Add(row);
        }

        private void RunChange(Action change)
        {
            try
            {
                change();
                message.Visible = false;
            }
            catch (COMException)
            {
                ShowChangeError("无法应用更改。设备或应用可能已经断开。");
            }
            catch (InvalidOperationException ex)
            {
                ShowChangeError(ex.Message);
            }
            // Let the control finish dispatching before refreshing its row.
            BeginInvoke((MethodInvoker)delegate
            {
                if (!IsDisposed && Visible) RefreshValues();
            });
        }

        private void ShowChangeError(string text)
        {
            message.Text = text;
            message.Visible = true;
            message.BringToFront();
            if (compact) NotifyHeightChanged();
        }

        private void MoveRow(Control row, int index)
        {
            if (scroll.Content.Controls.GetChildIndex(row) != index) scroll.Content.Controls.SetChildIndex(row, index);
        }

        private int RowWidth { get { return Math.Max(1, scroll.Content.ClientSize.Width - 2); } }

        private void ResizeRows()
        {
            foreach (Control row in scroll.Content.Controls) row.Width = RowWidth;
        }
    }

    internal sealed class OutputVolumePanel : Panel
    {
        private readonly bool compact;
        private readonly VolumeRow volume;
        private readonly Timer refreshTimer = new Timer { Interval = 1800 };
        private string defaultOutputId;

        public OutputVolumePanel(bool compact = false)
        {
            this.compact = compact;
            volume = new VolumeRow(true, compact, false) { Dock = DockStyle.Fill, Margin = Padding.Empty };
            Dock = DockStyle.Top;
            Height = volume.Height;
            Controls.Add(volume);
            volume.VolumeCommitted += value => ChangeDefaultOutput(id => AudioControls.SetOutputVolume(id, value));
            volume.MuteClicked += muted => ChangeDefaultOutput(id => AudioControls.SetOutputMute(id, muted));
            refreshTimer.Tick += delegate { RefreshValues(); };
        }

        protected override void OnVisibleChanged(EventArgs e)
        {
            base.OnVisibleChanged(e);
            if (refreshTimer == null || Disposing || IsDisposed) return;
            refreshTimer.Enabled = Visible;
            if (Visible) RefreshValues();
        }

        protected override void Dispose(bool disposing)
        {
            if (disposing) refreshTimer.Dispose();
            base.Dispose(disposing);
        }

        public void ApplyTheme(bool dark)
        {
            BackColor = compact
                ? (dark ? Color.FromArgb(34, 34, 36) : Color.FromArgb(247, 247, 249))
                : (dark ? Color.FromArgb(48, 48, 48) : Color.White);
            volume.ApplyTheme(dark);
        }

        public void RefreshValues()
        {
            if (volume.Dragging || Disposing || IsDisposed) return;
            try
            {
                UpdateOutputVolume(AudioControls.GetDefaultOutput());
            }
            catch (COMException)
            {
                UpdateUnavailable("暂时无法读取默认输出设备");
            }
        }

        private void UpdateOutputVolume(OutputDeviceState device)
        {
            if (device == null)
            {
                UpdateUnavailable("未找到默认输出设备");
                return;
            }

            defaultOutputId = device.CanAdjust ? device.Id : null;
            var title = compact && !string.IsNullOrEmpty(device.Name) ? device.Name : "输出音量";
            volume.UpdateValues(title, device.Volume, device.Volume, device.Muted, device.CanAdjust, false);
            volume.SetVolumeTarget(string.IsNullOrEmpty(device.Name) ? "默认输出设备不可用" : device.Name);
        }

        private void UpdateUnavailable(string target)
        {
            defaultOutputId = null;
            volume.UpdateValues("输出音量", 0, 0, false, false, false);
            volume.SetVolumeTarget(target);
        }

        private void ChangeDefaultOutput(Action<string> change)
        {
            var id = defaultOutputId;
            try
            {
                if (id == null || !string.Equals(id, AudioManager.GetDefaultDeviceId(EDataFlow.ERender), StringComparison.OrdinalIgnoreCase))
                    throw new InvalidOperationException("默认输出设备已改变，请重试。");
                change(id);
            }
            catch (COMException)
            {
                UpdateUnavailable("暂时无法读取默认输出设备");
            }
            catch (InvalidOperationException)
            {
                // The device may have changed or disappeared during the write.
            }
            QueueRefresh();
        }

        private void QueueRefresh()
        {
            if (Disposing || IsDisposed) return;
            if (!IsHandleCreated)
            {
                RefreshValues();
                return;
            }
            BeginInvoke((MethodInvoker)delegate
            {
                if (!IsDisposed && Visible) RefreshValues();
            });
        }
    }

    internal sealed class InputDeviceRow : DeviceRowPanel
    {
        private static readonly Font InputTitleFont = new Font("Microsoft YaHei UI", 8.25F, FontStyle.Regular, GraphicsUnit.Point);
        private readonly CheckTile cycle;
        private readonly MultilineCenterLabel title;
        private readonly bool compact;
        private bool updating;

        public event EventHandler DeviceClicked;
        public event Action<bool> CycleChanged;

        public InputDeviceRow(bool compact = false)
        {
            this.compact = compact;
            CompactList = compact;
            ShowCurrentIndicator = compact;
            cycle = new CheckTile
            {
                Size = compact ? new Size(Dpi.S(18), Dpi.S(18)) : new Size(24, 24),
                CompactBox = compact
            };
            title = new MultilineCenterLabel
            {
                Font = compact ? new Font("Microsoft YaHei UI", Dpi.Sf(12F), FontStyle.Regular, GraphicsUnit.Pixel) : InputTitleFont,
                Cursor = Cursors.Hand
            };
            Height = compact ? Dpi.S(36) : Math.Max(52, InputTitleFont.Height + 18);
            Margin = compact ? new Padding(0, 0, 0, Dpi.S(2)) : new Padding(0, 0, 0, 9);
            Cursor = Cursors.Hand;
            Controls.Add(cycle);
            Controls.Add(title);
            foreach (Control child in Controls) TrackChildPointer(child);
            EventHandler select = delegate { if (DeviceClicked != null) DeviceClicked(this, EventArgs.Empty); };
            Click += select;
            title.Click += select;
            cycle.CheckedChanged += delegate
            {
                if (!updating && CycleChanged != null) CycleChanged(cycle.Checked);
            };
            ResizeLabels();
        }

        public void UpdateState(string name, bool isDefault, bool selected)
        {
            title.Text = AccessibleName = name;
            cycle.AccessibleName = "参与输入快捷切换：" + name;
            SetCurrentState(isDefault);
            updating = true;
            try { cycle.Checked = selected; }
            finally { updating = false; }
        }

        public void ApplyTheme(bool dark)
        {
            SurfaceColor = compact
                ? (dark ? Color.FromArgb(34, 34, 36) : Color.FromArgb(247, 247, 249))
                : (dark ? Color.FromArgb(48, 48, 48) : Color.White);
            CurrentSurfaceColor = compact
                ? (dark ? Color.FromArgb(43, 53, 55) : Color.FromArgb(234, 243, 244))
                : (dark ? Color.FromArgb(52, 52, 52) : Color.FromArgb(241, 241, 241));
            HoverColor = compact
                ? (dark ? Color.FromArgb(45, 45, 49) : Color.FromArgb(239, 239, 242))
                : (dark ? Color.FromArgb(57, 57, 57) : Color.FromArgb(227, 227, 227));
            BorderColor = compact
                ? (dark ? Color.FromArgb(50, 50, 54) : Color.FromArgb(228, 228, 232))
                : (dark ? Color.FromArgb(62, 62, 62) : Color.FromArgb(211, 211, 211));
            CurrentBorderColor = compact
                ? (dark ? Color.FromArgb(64, 82, 85) : Color.FromArgb(207, 226, 229))
                : (dark ? Color.FromArgb(104, 104, 104) : Color.FromArgb(157, 157, 157));
            IndicatorColor = dark ? Color.FromArgb(79, 179, 191) : Color.FromArgb(56, 149, 163);
            title.TextColor = dark ? Color.FromArgb(242, 242, 244) : Color.FromArgb(28, 28, 30);
            cycle.CheckedColor = compact
                ? (dark ? Color.FromArgb(79, 179, 191) : Color.FromArgb(56, 149, 163))
                : (dark ? Color.FromArgb(112, 112, 112) : Color.FromArgb(82, 82, 82));
            cycle.UncheckedColor = compact
                ? (dark ? Color.FromArgb(34, 34, 36) : Color.White)
                : SurfaceColor;
            cycle.BorderColor = compact
                ? (dark ? Color.FromArgb(90, 90, 96) : Color.FromArgb(196, 196, 202))
                : (dark ? Color.FromArgb(112, 112, 112) : Color.FromArgb(148, 148, 148));
            cycle.MarkColor = Color.White;
            cycle.FocusColor = dark ? Color.FromArgb(173, 173, 173) : Color.FromArgb(88, 88, 88);
            cycle.HoverColor = HoverColor;
            UpdateSurfaceColor();
            Invalidate(true);
        }

        protected override void OnResize(EventArgs e)
        {
            base.OnResize(e);
            ResizeLabels();
        }

        private void ResizeLabels()
        {
            if (title == null || cycle == null) return;
            if (compact)
            {
                var leftPad = Dpi.S(8);
                var textLeft = Dpi.S(32);
                var textRight = Dpi.S(28);
                var titleHeight = Math.Max(title.Font.Height + Dpi.S(4), Height - Dpi.S(4));
                var titleTop = Math.Max(0, (Height - titleHeight) / 2);
                cycle.Location = new Point(leftPad, (Height - cycle.Height) / 2);
                title.SetBounds(textLeft, titleTop, Math.Max(1, Width - textLeft - textRight), titleHeight);
                return;
            }
            var h = title.Font.Height + 8;
            var t = Math.Max(0, (Height - h) / 2);
            var tl = 60;
            var tr = 18;
            title.SetBounds(tl, t, Math.Max(1, Width - tl - tr), h);
            cycle.Location = new Point(18, (Height - cycle.Height) / 2);
        }
    }

    internal sealed class MuteIconButton : Control
    {
        private readonly bool microphone;
        private bool muted;
        private bool hovered;
        private bool pressed;

        public Color IconColor { get; set; }
        public Color MutedColor { get; set; }
        public Color HoverColor { get; set; }

        public bool Muted
        {
            get { return muted; }
            set
            {
                if (muted == value) return;
                muted = value;
                Invalidate();
            }
        }

        public MuteIconButton(bool microphone)
        {
            this.microphone = microphone;
            DoubleBuffered = true;
            Cursor = Cursors.Hand;
            TabStop = true;
            AccessibleRole = AccessibleRole.PushButton;
            IconColor = Color.FromArgb(28, 28, 30);
            MutedColor = Color.FromArgb(196, 43, 28);
            HoverColor = Color.FromArgb(236, 236, 240);
            SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.UserPaint | ControlStyles.ResizeRedraw, true);
        }

        protected override bool IsInputKey(Keys keyData)
        {
            if (keyData == Keys.Space || keyData == Keys.Enter) return true;
            return base.IsInputKey(keyData);
        }

        protected override void OnKeyDown(KeyEventArgs e)
        {
            if (e.KeyCode == Keys.Space || e.KeyCode == Keys.Enter)
            {
                OnClick(EventArgs.Empty);
                e.Handled = true;
                e.SuppressKeyPress = true;
            }
            base.OnKeyDown(e);
        }

        protected override void OnMouseEnter(EventArgs e) { hovered = true; Invalidate(); base.OnMouseEnter(e); }
        protected override void OnMouseLeave(EventArgs e) { hovered = false; pressed = false; Invalidate(); base.OnMouseLeave(e); }
        protected override void OnMouseDown(MouseEventArgs e) { pressed = true; Invalidate(); base.OnMouseDown(e); }
        protected override void OnMouseUp(MouseEventArgs e) { pressed = false; Invalidate(); base.OnMouseUp(e); }

        protected override void OnPaintBackground(PaintEventArgs e)
        {
            e.Graphics.Clear(Parent == null ? BackColor : Parent.BackColor);
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            var g = e.Graphics;
            g.SmoothingMode = SmoothingMode.AntiAlias;
            if (hovered || pressed)
            {
                var bgRect = new Rectangle(0, 0, Width - 1, Height - 1);
                using (var path = UiDrawing.RoundedRectangle(bgRect, Math.Min(7, Height / 4)))
                using (var brush = new SolidBrush(HoverColor))
                {
                    g.FillPath(brush, path);
                }
            }

            var cx = Width / 2f;
            var cy = Height / 2f;
            var s = Math.Max(0.85f, Math.Min(Width, Height) / 24f);
            var stroke = Math.Max(1.3f, 1.4f * s);
            var fg = !Enabled ? Color.FromArgb(130, IconColor) : (muted ? MutedColor : IconColor);

            using (var pen = new Pen(fg, stroke) { StartCap = LineCap.Round, EndCap = LineCap.Round, LineJoin = LineJoin.Round })
            using (var brush = new SolidBrush(fg))
            {
                if (microphone)
                {
                    var micW = 4.6f * s;
                    var micH = 7.4f * s;
                    var micRect = new RectangleF(cx - micW / 2f, cy - 5.6f * s, micW, micH);
                    using (var capsule = UiDrawing.RoundedRectangle(Rectangle.Round(micRect), Math.Max(2, (int)Math.Round(micW / 2f))))
                    {
                        g.DrawPath(pen, capsule);
                    }
                    g.DrawArc(pen, cx - 4.4f * s, cy - 3.6f * s, 8.8f * s, 7.6f * s, 10, 160);
                    g.DrawLine(pen, cx, cy + 4.0f * s, cx, cy + 6.2f * s);
                    g.DrawLine(pen, cx - 2.6f * s, cy + 6.2f * s, cx + 2.6f * s, cy + 6.2f * s);
                }
                else
                {
                    var body = new[]
                    {
                        new PointF(cx - 5.6f * s, cy - 2.2f * s),
                        new PointF(cx - 2.8f * s, cy - 2.2f * s),
                        new PointF(cx + 0.6f * s, cy - 5.0f * s),
                        new PointF(cx + 0.6f * s, cy + 5.0f * s),
                        new PointF(cx - 2.8f * s, cy + 2.2f * s),
                        new PointF(cx - 5.6f * s, cy + 2.2f * s)
                    };
                    g.FillPolygon(brush, body);
                    if (!muted)
                    {
                        g.DrawArc(pen, cx + 0.4f * s, cy - 2.8f * s, 3.8f * s, 5.6f * s, -52, 104);
                        g.DrawArc(pen, cx + 1.6f * s, cy - 4.8f * s, 5.4f * s, 9.6f * s, -52, 104);
                    }
                }

                if (muted)
                {
                    g.DrawLine(pen, cx - 5.6f * s, cy - 5.6f * s, cx + 5.6f * s, cy + 5.6f * s);
                }
            }
        }
    }

    internal sealed class EyeIconButton : Control
    {
        private bool hiddenState;
        private bool hovered;
        private bool pressed;

        public Color IconColor { get; set; }
        public Color ActiveColor { get; set; }
        public Color HoverColor { get; set; }

        public bool HiddenState
        {
            get { return hiddenState; }
            set
            {
                if (hiddenState == value) return;
                hiddenState = value;
                Invalidate();
            }
        }

        public EyeIconButton()
        {
            DoubleBuffered = true;
            Cursor = Cursors.Hand;
            TabStop = true;
            AccessibleRole = AccessibleRole.PushButton;
            IconColor = Color.FromArgb(160, 160, 168);
            ActiveColor = Color.FromArgb(79, 179, 191);
            HoverColor = Color.FromArgb(64, 64, 68);
            SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.UserPaint | ControlStyles.ResizeRedraw, true);
        }

        protected override bool IsInputKey(Keys keyData)
        {
            if (keyData == Keys.Space || keyData == Keys.Enter) return true;
            return base.IsInputKey(keyData);
        }

        protected override void OnKeyDown(KeyEventArgs e)
        {
            if (e.KeyCode == Keys.Space || e.KeyCode == Keys.Enter)
            {
                OnClick(EventArgs.Empty);
                e.Handled = true;
                e.SuppressKeyPress = true;
            }
            base.OnKeyDown(e);
        }

        protected override void OnMouseEnter(EventArgs e) { hovered = true; Invalidate(); base.OnMouseEnter(e); }
        protected override void OnMouseLeave(EventArgs e) { hovered = false; pressed = false; Invalidate(); base.OnMouseLeave(e); }
        protected override void OnMouseDown(MouseEventArgs e) { pressed = true; Invalidate(); base.OnMouseDown(e); }
        protected override void OnMouseUp(MouseEventArgs e) { pressed = false; Invalidate(); base.OnMouseUp(e); }

        protected override void OnPaintBackground(PaintEventArgs e)
        {
            e.Graphics.Clear(Parent == null ? BackColor : Parent.BackColor);
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            var g = e.Graphics;
            g.SmoothingMode = SmoothingMode.AntiAlias;
            if (hovered || pressed)
            {
                var bgRect = new Rectangle(0, 0, Width - 1, Height - 1);
                using (var path = UiDrawing.RoundedRectangle(bgRect, Math.Min(7, Height / 4)))
                using (var brush = new SolidBrush(HoverColor))
                {
                    g.FillPath(brush, path);
                }
            }

            var cx = Width / 2f;
            var cy = Height / 2f;
            var s = Math.Max(0.85f, Math.Min(Width, Height) / 24f);
            var fg = hiddenState ? ActiveColor : IconColor;
            using (var pen = new Pen(fg, Math.Max(1.3f, 1.4f * s)) { StartCap = LineCap.Round, EndCap = LineCap.Round, LineJoin = LineJoin.Round })
            using (var pupilBrush = new SolidBrush(fg))
            {
                // Clean almond eye outline
                var rx = 7.2f * s;
                var ry = 4.6f * s;
                using (var eye = new GraphicsPath())
                {
                    eye.AddBezier(
                        cx - rx, cy,
                        cx - rx * 0.45f, cy - ry * 1.35f,
                        cx + rx * 0.45f, cy - ry * 1.35f,
                        cx + rx, cy);
                    eye.AddBezier(
                        cx + rx, cy,
                        cx + rx * 0.45f, cy + ry * 1.35f,
                        cx - rx * 0.45f, cy + ry * 1.35f,
                        cx - rx, cy);
                    g.DrawPath(pen, eye);
                }
                var pr = 2.1f * s;
                g.FillEllipse(pupilBrush, cx - pr, cy - pr, pr * 2f, pr * 2f);
                if (hiddenState)
                {
                    g.DrawLine(pen, cx - 6.4f * s, cy - 5.8f * s, cx + 6.4f * s, cy + 5.8f * s);
                }
            }
        }
    }

    internal sealed class HiddenSectionHeader : Control
    {
        private static readonly Font HeaderFont = new Font("Microsoft YaHei UI", 8.25F, FontStyle.Regular, GraphicsUnit.Point);
        private bool expanded;
        private bool hovered;
        private int count;
        private Color textColor = Color.FromArgb(165, 165, 172);
        private Color hoverColor = Color.FromArgb(52, 52, 56);
        private Color lineColor = Color.FromArgb(62, 62, 66);

        public bool Expanded
        {
            get { return expanded; }
            set { expanded = value; Invalidate(); }
        }

        public HiddenSectionHeader()
        {
            DoubleBuffered = true;
            Cursor = Cursors.Hand;
            TabStop = true;
            Height = 36;
            Margin = new Padding(0, 6, 0, 6);
            SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.UserPaint | ControlStyles.ResizeRedraw, true);
        }

        public void SetState(int hiddenCount, bool isExpanded)
        {
            count = hiddenCount;
            expanded = isExpanded;
            AccessibleName = string.Format("已隐藏应用 ({0})", count);
            Invalidate();
        }

        public void ApplyTheme(bool dark)
        {
            BackColor = dark ? Color.FromArgb(38, 38, 38) : Color.FromArgb(246, 246, 246);
            textColor = dark ? Color.FromArgb(168, 168, 176) : Color.FromArgb(105, 105, 112);
            hoverColor = dark ? Color.FromArgb(50, 50, 54) : Color.FromArgb(234, 234, 238);
            lineColor = dark ? Color.FromArgb(58, 58, 62) : Color.FromArgb(218, 218, 224);
            Invalidate();
        }

        protected override void OnMouseEnter(EventArgs e) { hovered = true; Invalidate(); base.OnMouseEnter(e); }
        protected override void OnMouseLeave(EventArgs e) { hovered = false; Invalidate(); base.OnMouseLeave(e); }

        protected override void OnPaintBackground(PaintEventArgs e)
        {
            e.Graphics.Clear(Parent == null ? BackColor : Parent.BackColor);
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            var g = e.Graphics;
            g.SmoothingMode = SmoothingMode.AntiAlias;
            if (hovered)
            {
                using (var path = UiDrawing.RoundedRectangle(new Rectangle(0, 2, Width - 1, Height - 5), 7))
                using (var brush = new SolidBrush(hoverColor))
                {
                    g.FillPath(brush, path);
                }
            }

            var label = string.Format("已隐藏应用 ({0})", count);
            var cy = Height / 2f;
            var cx = 16f;
            using (var pen = new Pen(textColor, 1.6f) { StartCap = LineCap.Round, EndCap = LineCap.Round, LineJoin = LineJoin.Round })
            {
                if (expanded)
                {
                    g.DrawLines(pen, new[] { new PointF(cx - 4f, cy - 2f), new PointF(cx, cy + 2.5f), new PointF(cx + 4f, cy - 2f) });
                }
                else
                {
                    g.DrawLines(pen, new[] { new PointF(cx - 2f, cy - 4f), new PointF(cx + 2.5f, cy), new PointF(cx - 2f, cy + 4f) });
                }
            }

            var flags = TextFormatFlags.VerticalCenter | TextFormatFlags.Left | TextFormatFlags.SingleLine | TextFormatFlags.NoPadding;
            var textSize = TextRenderer.MeasureText(g, label, HeaderFont, Size.Empty, flags);
            var textRect = new Rectangle(30, 0, textSize.Width + 6, Height);
            TextRenderer.DrawText(g, label, HeaderFont, textRect, textColor, flags);

            var lineStart = textRect.Right + 10;
            if (lineStart < Width - 12)
            {
                using (var linePen = new Pen(lineColor, 1))
                {
                    g.DrawLine(linePen, lineStart, Height / 2, Width - 12, Height / 2);
                }
            }
        }
    }

    internal sealed class VolumeRow : Panel
    {
        private const string RangeHint = "各音频会话的音量不同。调节滑块会将它们设为同一个音量。";
        private readonly Label name = new Label { AutoEllipsis = true, TextAlign = ContentAlignment.MiddleLeft };
        private readonly Label value = new Label { AutoEllipsis = true, TextAlign = ContentAlignment.MiddleRight };
        private readonly VolumeSlider slider = new VolumeSlider();
        private readonly EyeIconButton hideIcon;
        private readonly MuteIconButton muteIcon;
        private readonly bool showApplicationIcon;
        private readonly bool compact;
        private readonly ToolTip tooltip = new ToolTip();
        private string volumeText;
        private string inputVolumeTarget;
        private Icon applicationIcon;
        private string iconPath;
        private Color border;
        private bool muted;
        private bool hiddenInTray;
        private bool dark;

        public event Action<int> VolumeCommitted;
        public event Action<bool> MuteClicked;
        public event Action<bool> HideToggled;
        public bool Dragging { get { return slider.Dragging; } }

        public VolumeRow(bool masterInput, bool compact = false, bool microphoneIcon = false)
        {
            showApplicationIcon = !masterInput;
            this.compact = compact;
            DoubleBuffered = true;
            if (compact)
            {
                name.Font = new Font("Microsoft YaHei UI", Dpi.Sf(12F), FontStyle.Regular, GraphicsUnit.Pixel);
                value.Font = new Font("Microsoft YaHei UI", Dpi.Sf(12F), FontStyle.Bold, GraphicsUnit.Pixel);
                Height = showApplicationIcon ? Dpi.S(56) : Dpi.S(54);
                Margin = Padding.Empty;
                muteIcon = new MuteIconButton(microphoneIcon);
                muteIcon.Click += delegate { if (MuteClicked != null) MuteClicked(!muted); };
                Controls.Add(name);
                Controls.Add(value);
                Controls.Add(muteIcon);
                Controls.Add(slider);
            }
            else
            {
                Height = masterInput ? Math.Max(60, Font.Height + 18) : 80;
                Margin = new Padding(0, 0, 0, 9);
                muteIcon = new MuteIconButton(microphoneIcon);
                muteIcon.Click += delegate { if (MuteClicked != null) MuteClicked(!muted); };
                Controls.Add(name);
                Controls.Add(slider);
                Controls.Add(value);
                Controls.Add(muteIcon);
                if (showApplicationIcon)
                {
                    hideIcon = new EyeIconButton();
                    hideIcon.Click += delegate { if (HideToggled != null) HideToggled(!hiddenInTray); };
                    Controls.Add(hideIcon);
                }
            }
            ResizeControls();
            slider.PreviewChanged += delegate { value.Text = slider.Value + "%"; };
            slider.PreviewCanceled += delegate { value.Text = volumeText; };
            slider.Committed += delegate
            {
                if (VolumeCommitted != null) VolumeCommitted(slider.Value);
            };
        }

        public void UpdateValues(string title, int minLevel, int maxLevel, bool isMuted, bool canAdjust, bool hasMixedMute)
        {
            name.Text = title;
            muted = isMuted;
            slider.Value = minLevel;
            var mixed = minLevel != maxLevel;
            if (slider.Mixed != mixed)
            {
                var hint = mixed ? RangeHint : null;
                tooltip.SetToolTip(slider, hint);
                tooltip.SetToolTip(value, hint);
                slider.AccessibleDescription = hint;
            }
            slider.Mixed = mixed;
            slider.Enabled = canAdjust;
            if (muteIcon != null) muteIcon.Enabled = canAdjust;
            slider.AccessibleName = title + " 音量";
            volumeText = canAdjust ? (mixed ? minLevel + "–" + maxLevel + "%" : minLevel + "%") : "不可调";
            value.Text = volumeText;
            SetMuteAppearance(isMuted, hasMixedMute);
        }

        private void SetMuteAppearance(bool isMuted, bool hasMixedMute)
        {
            var actionText = isMuted ? "取消静音" : (hasMixedMute ? "全部静音" : "静音");
            if (muteIcon != null)
            {
                muteIcon.Muted = isMuted;
                muteIcon.AccessibleName = name.Text + " " + actionText;
                tooltip.SetToolTip(muteIcon, actionText);
            }
        }

        public void SetInputVolumeTarget(string deviceName)
        {
            SetVolumeTarget(deviceName);
        }

        public void SetVolumeTarget(string deviceName)
        {
            if (!string.Equals(inputVolumeTarget, deviceName, StringComparison.Ordinal))
            {
                inputVolumeTarget = deviceName;
                tooltip.SetToolTip(name, deviceName);
            }
            slider.AccessibleName = deviceName + " 音量";
            if (muteIcon != null) muteIcon.AccessibleName = deviceName + " " + (muted ? "取消静音" : "静音");
        }

        public void SetHiddenState(bool hidden)
        {
            hiddenInTray = hidden;
            if (hideIcon != null)
            {
                hideIcon.HiddenState = hidden;
                hideIcon.AccessibleName = name.Text + (hidden ? " 恢复在托盘中显示" : " 在托盘中隐藏");
                tooltip.SetToolTip(hideIcon, hidden ? "点击恢复在托盘混音面板中显示" : "点击在托盘混音面板中隐藏该应用");
                ApplyHiddenVisual();
            }
        }

        private void ApplyHiddenVisual()
        {
            if (hideIcon == null) return;
            name.ForeColor = hiddenInTray
                ? (dark ? Color.FromArgb(140, 140, 148) : Color.FromArgb(148, 148, 154))
                : (dark ? Color.FromArgb(242, 242, 244) : Color.FromArgb(28, 28, 30));
            hideIcon.BackColor = BackColor;
            hideIcon.IconColor = dark ? Color.FromArgb(172, 172, 180) : Color.FromArgb(100, 100, 108);
            hideIcon.ActiveColor = dark ? Color.FromArgb(79, 179, 191) : Color.FromArgb(46, 142, 156);
            hideIcon.HoverColor = dark ? Color.FromArgb(64, 64, 68) : Color.FromArgb(232, 232, 238);
            hideIcon.Invalidate();
        }

        public void ApplyTheme(bool dark)
        {
            this.dark = dark;
            BackColor = compact
                ? (dark ? Color.FromArgb(34, 34, 36) : Color.FromArgb(247, 247, 249))
                : (dark ? Color.FromArgb(48, 48, 48) : Color.White);
            name.ForeColor = dark ? Color.FromArgb(242, 242, 244) : Color.FromArgb(28, 28, 30);
            value.ForeColor = compact
                ? (dark ? Color.FromArgb(232, 232, 236) : Color.FromArgb(32, 32, 36))
                : (dark ? Color.Gainsboro : Color.DimGray);
            border = compact
                ? (dark ? Color.FromArgb(50, 50, 54) : Color.FromArgb(228, 228, 232))
                : (dark ? Color.FromArgb(68, 68, 68) : Color.FromArgb(211, 211, 211));
            slider.ApplyTheme(dark, compact);
            if (muteIcon != null)
            {
                muteIcon.BackColor = BackColor;
                muteIcon.IconColor = dark ? Color.FromArgb(186, 186, 194) : Color.FromArgb(92, 92, 98);
                muteIcon.MutedColor = dark ? Color.FromArgb(255, 138, 148) : Color.FromArgb(196, 43, 28);
                muteIcon.HoverColor = dark ? Color.FromArgb(64, 64, 68) : Color.FromArgb(232, 232, 238);
                muteIcon.Invalidate();
            }
            ApplyHiddenVisual();
            Invalidate(true);
        }

        protected override void OnResize(EventArgs e)
        {
            base.OnResize(e);
            ResizeControls();
        }

        private void ResizeControls()
        {
            if (name == null || slider == null || value == null) return;
            if (compact)
            {
                var sidePad = Dpi.S(4);
                var valWidth = Dpi.S(76);
                var headerHeight = Dpi.S(20);
                var headerTop = Dpi.S(4);
                var nameLeft = showApplicationIcon ? Dpi.S(28) : sidePad;
                name.SetBounds(nameLeft, headerTop, Math.Max(1, Width - nameLeft - valWidth - sidePad - Dpi.S(4)), headerHeight);
                value.SetBounds(Width - valWidth - sidePad, headerTop, valWidth, headerHeight);

                var rowTop = showApplicationIcon ? Dpi.S(27) : Dpi.S(25);
                var iconSize = Dpi.S(24);
                if (muteIcon != null)
                {
                    muteIcon.SetBounds(sidePad - Dpi.S(2), rowTop, iconSize, iconSize);
                }
                var sliderLeft = sidePad + iconSize + Dpi.S(4);
                slider.SetBounds(sliderLeft, rowTop, Math.Max(1, Width - sliderLeft - sidePad), iconSize);
                return;
            }

            if (showApplicationIcon)
            {
                var iconBtnSize = 30;
                if (hideIcon != null)
                {
                    hideIcon.SetBounds(Width - 18 - iconBtnSize, 10, iconBtnSize, iconBtnSize);
                    name.SetBounds(56, 9, Math.Max(1, Width - 114), 32);
                }
                else
                {
                    name.SetBounds(56, 9, Math.Max(1, Width - 74), 32);
                }

                var controlTop = 43;
                var valW = 84;
                if (muteIcon != null) muteIcon.SetBounds(16, controlTop, iconBtnSize, iconBtnSize);
                value.SetBounds(Width - 18 - valW, controlTop, valW, iconBtnSize);
                slider.SetBounds(52, controlTop, Math.Max(1, Width - 76 - valW), iconBtnSize);
                return;
            }

            var top = (Height - 32) / 2;
            var mSize = 32;
            name.SetBounds(18, top, 96, 32);
            if (muteIcon != null) muteIcon.SetBounds(114, top, mSize, mSize);
            value.SetBounds(Width - 82, top, 64, 32);
            slider.SetBounds(152, top, Math.Max(1, Width - 240), 32);
        }

        private static readonly Dictionary<string, Icon> IconCache = new Dictionary<string, Icon>(StringComparer.OrdinalIgnoreCase);

        public void SetApplicationIcon(string executablePath)
        {
            if (!showApplicationIcon || string.Equals(iconPath, executablePath, StringComparison.OrdinalIgnoreCase)) return;
            iconPath = executablePath;
            applicationIcon = null;
            if (!string.IsNullOrEmpty(executablePath))
            {
                Icon cached;
                if (IconCache.TryGetValue(executablePath, out cached))
                {
                    applicationIcon = cached;
                }
                else
                {
                    try
                    {
                        if (File.Exists(executablePath)) applicationIcon = Icon.ExtractAssociatedIcon(executablePath);
                    }
                    catch (ArgumentException) { }
                    catch (IOException) { }
                    catch (System.Security.SecurityException) { }
                    catch (System.ComponentModel.Win32Exception) { }
                    IconCache[executablePath] = applicationIcon;
                }
            }
            Invalidate();
        }

        protected override void Dispose(bool disposing)
        {
            if (disposing)
            {
                tooltip.Dispose();
                applicationIcon = null;
            }
            base.Dispose(disposing);
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            base.OnPaint(e);
            if (!showApplicationIcon) return;

            var bounds = compact
                ? new Rectangle(Dpi.S(4), Dpi.S(5), Dpi.S(18), Dpi.S(18))
                : new Rectangle(18, 11, 28, 28);
            if (applicationIcon != null)
            {
                e.Graphics.InterpolationMode = InterpolationMode.HighQualityBicubic;
                e.Graphics.DrawIcon(applicationIcon, bounds);
                return;
            }

            e.Graphics.SmoothingMode = SmoothingMode.AntiAlias;
            using (var chip = UiDrawing.RoundedRectangle(bounds, compact ? Dpi.S(4) : 6))
            using (var background = new SolidBrush(border))
            using (var foreground = new SolidBrush(value.ForeColor))
            {
                e.Graphics.FillPath(background, chip);
                var cx = bounds.Left + bounds.Width / 2f;
                var cy = bounds.Top + bounds.Height / 2f;
                var r = bounds.Width * 0.28f;
                e.Graphics.FillEllipse(foreground, cx - r, cy - r, r * 2f, r * 2f);
            }
        }

        protected override void OnPaintBackground(PaintEventArgs e)
        {
            e.Graphics.Clear(Parent == null ? BackColor : Parent.BackColor);
            if (compact)
            {
                if (Width > Dpi.S(16) && Height > 1)
                {
                    var inset = Dpi.S(4);
                    using (var separator = new Pen(border, 1))
                        e.Graphics.DrawLine(separator, inset, Height - 1, Width - inset, Height - 1);
                }
                return;
            }
            if (Width < 16 || Height < 16) return;
            e.Graphics.SmoothingMode = SmoothingMode.AntiAlias;
            using (var shape = UiDrawing.RoundedRectangle(new Rectangle(0, 0, Width - 1, Height - 1), 8))
            using (var fill = new SolidBrush(BackColor))
            using (var outline = new Pen(border))
            {
                e.Graphics.FillPath(fill, shape);
                e.Graphics.DrawPath(outline, shape);
            }
        }
    }

    internal sealed class VolumeSlider : Control
    {
        private int value;
        private int beforeDrag;
        private bool dragging;
        private bool hovered;
        private bool compact;
        private Color rail, fill, hoverFill, thumbFill;

        public event EventHandler PreviewChanged;
        public event EventHandler PreviewCanceled;
        public event EventHandler Committed;
        public bool Dragging { get { return dragging; } }
        public bool Mixed { get; set; }
        public int Value
        {
            get { return value; }
            set { this.value = Math.Max(0, Math.Min(100, value)); Invalidate(); }
        }

        private int TrackInset { get { return compact ? Dpi.S(6) : 8; } }
        private int TrackHeight { get { return compact ? Dpi.S(6) : 8; } }

        public VolumeSlider()
        {
            DoubleBuffered = true;
            TabStop = true;
            AccessibleRole = AccessibleRole.Slider;
            Cursor = Cursors.Hand;
        }

        public void ApplyTheme(bool dark, bool compact = false)
        {
            this.compact = compact;
            rail = compact
                ? (dark ? Color.FromArgb(60, 60, 66) : Color.FromArgb(223, 223, 228))
                : (dark ? Color.FromArgb(89, 89, 89) : Color.FromArgb(208, 208, 208));
            fill = compact
                ? (dark ? Color.FromArgb(79, 179, 191) : Color.FromArgb(56, 149, 163))
                : (dark ? Color.FromArgb(201, 171, 133) : Color.FromArgb(115, 83, 52));
            hoverFill = compact
                ? (dark ? Color.FromArgb(105, 199, 210) : Color.FromArgb(43, 127, 140))
                : (dark ? Color.FromArgb(225, 193, 151) : Color.FromArgb(97, 67, 40));
            thumbFill = dark ? Color.FromArgb(245, 245, 248) : Color.White;
            Invalidate();
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            var inset = TrackInset;
            var trackHeight = TrackHeight;
            var trackWidth = TrackWidth;
            var track = new Rectangle(inset, (Height - trackHeight) / 2, trackWidth, trackHeight);
            if (track.Width < trackHeight || Height < trackHeight) return;

            e.Graphics.SmoothingMode = SmoothingMode.AntiAlias;
            var activeColor = hovered || dragging ? hoverFill : fill;
            using (var outline = UiDrawing.RoundedRectangle(track, trackHeight / 2))
            using (var background = new SolidBrush(rail))
            {
                e.Graphics.FillPath(background, outline);
                if (Enabled && Value > 0)
                {
                    var width = Math.Max(2, (int)Math.Round(track.Width * Value / 100.0));
                    var height = Math.Min(trackHeight, width);
                    var segment = new Rectangle(track.Left, track.Top + (trackHeight - height) / 2, width, height);
                    using (var progress = UiDrawing.RoundedRectangle(segment, height / 2))
                    using (var brush = new SolidBrush(activeColor))
                    {
                        e.Graphics.FillPath(brush, progress);
                    }
                }
                if (compact && Enabled && (hovered || dragging || Focused))
                {
                    var thumbSize = dragging ? Dpi.S(12) : Dpi.S(10);
                    var thumbCenterX = track.Left + (int)Math.Round(track.Width * Value / 100.0);
                    var thumbRect = new Rectangle(
                        thumbCenterX - thumbSize / 2,
                        (Height - thumbSize) / 2,
                        thumbSize,
                        thumbSize);
                    using (var tBrush = new SolidBrush(thumbFill))
                    using (var tPen = new Pen(activeColor, Math.Max(1.5f, 1.6f * Dpi.Scale)))
                    {
                        e.Graphics.FillEllipse(tBrush, thumbRect);
                        e.Graphics.DrawEllipse(tPen, thumbRect);
                    }
                }
                else if (!compact && Enabled && Focused)
                {
                    using (var border = UiDrawing.RoundedRectangle(Rectangle.Inflate(track, 3, 3), 7))
                    using (var pen = new Pen(fill)) e.Graphics.DrawPath(pen, border);
                }
            }
        }

        protected override void OnGotFocus(EventArgs e) { base.OnGotFocus(e); Invalidate(); }
        protected override void OnLostFocus(EventArgs e) { base.OnLostFocus(e); Invalidate(); }
        protected override void OnMouseEnter(EventArgs e) { base.OnMouseEnter(e); hovered = true; Invalidate(); }
        protected override void OnMouseLeave(EventArgs e) { base.OnMouseLeave(e); hovered = false; Invalidate(); }

        protected override void OnMouseDown(MouseEventArgs e)
        {
            base.OnMouseDown(e);
            if (e.Button != MouseButtons.Left) return;
            Focus();
            beforeDrag = Value;
            dragging = true;
            Capture = true;
            Preview(PositionValue(e.X));
        }

        protected override void OnMouseMove(MouseEventArgs e)
        {
            base.OnMouseMove(e);
            if (dragging) Preview(PositionValue(e.X));
        }

        protected override void OnMouseUp(MouseEventArgs e)
        {
            if (dragging && e.Button == MouseButtons.Left)
            {
                Preview(PositionValue(e.X));
                dragging = false;
                Capture = false;
                Invalidate();
                if ((Value != beforeDrag || Mixed) && Committed != null) Committed(this, EventArgs.Empty);
            }
            base.OnMouseUp(e);
        }

        protected override void OnMouseCaptureChanged(EventArgs e)
        {
            if (!Capture && dragging)
            {
                dragging = false;
                Preview(beforeDrag);
                if (PreviewCanceled != null) PreviewCanceled(this, EventArgs.Empty);
            }
            base.OnMouseCaptureChanged(e);
        }

        private int TrackWidth { get { return Math.Max(1, Width - 2 * TrackInset); } }

        private int PositionValue(int x) { return (int)Math.Round((x - TrackInset) * 100.0 / TrackWidth); }

        protected override bool IsInputKey(Keys keyData)
        {
            switch (keyData & Keys.KeyCode)
            {
                case Keys.Left: case Keys.Right: case Keys.Down: case Keys.Up: case Keys.Home: case Keys.End: return true;
                default: return base.IsInputKey(keyData);
            }
        }

        protected override void OnKeyDown(KeyEventArgs e)
        {
            base.OnKeyDown(e);
            int target;
            switch (e.KeyCode)
            {
                case Keys.Left: case Keys.Down: target = Value - 5; break;
                case Keys.Right: case Keys.Up: target = Value + 5; break;
                case Keys.Home: target = 0; break;
                case Keys.End: target = 100; break;
                default: return;
            }
            e.Handled = true;
            e.SuppressKeyPress = true;
            Preview(target);
            if (Committed != null) Committed(this, EventArgs.Empty);
        }

        private void Preview(int level)
        {
            Value = level;
            if (PreviewChanged != null) PreviewChanged(this, EventArgs.Empty);
        }
    }
}
