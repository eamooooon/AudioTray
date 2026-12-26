using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.IO;
using System.Security;
using System.Windows.Forms;
using Microsoft.Win32;

namespace AudioTray
{
    /// <summary>界面主题模式。</summary>
    public enum ThemeMode
    {
        /// <summary>始终使用深色主题。</summary>
        Dark,

        /// <summary>始终使用浅色主题。</summary>
        Light,

        /// <summary>跟随 Windows 应用主题设置。</summary>
        System
    }

    internal static class ThemePreference
    {
        private const string PersonalizeKeyPath = @"Software\Microsoft\Windows\CurrentVersion\Themes\Personalize";
        private const string AppsUseLightThemeValue = "AppsUseLightTheme";

        public static bool IsDark(ThemeMode mode)
        {
            if (mode == ThemeMode.Dark) return true;
            if (mode == ThemeMode.System) return IsSystemDark();
            return false;
        }

        private static bool IsSystemDark()
        {
            try
            {
                using (var key = Registry.CurrentUser.OpenSubKey(PersonalizeKeyPath, false))
                {
                    if (key == null) return false;
                    var value = key.GetValue(AppsUseLightThemeValue, null);
                    return value is int && (int)value == 0;
                }
            }
            catch (IOException) { }
            catch (UnauthorizedAccessException) { }
            catch (SecurityException) { }
            catch (ObjectDisposedException) { }

            // Windows or policy may deny this read. Default to the light theme.
            return false;
        }
    }

    internal sealed class ThemeModeRow : DeviceRowPanel
    {
        private static readonly Font RowLabelFont = new Font("Microsoft YaHei UI", 8.25F, FontStyle.Regular, GraphicsUnit.Point);
        private readonly Label title;
        private readonly ThemeModeSegment selector;
        private readonly Action<ThemeMode> change;

        public ThemeMode Mode
        {
            get { return selector.SelectedMode; }
            set { selector.SelectedMode = value; }
        }

        public ThemeModeRow(ThemeMode mode, Action<ThemeMode> change)
        {
            this.change = change;
            Height = 68;
            Margin = new Padding(0, 0, 0, 8);
            SurfaceColor = Color.FromArgb(48, 48, 48);
            HoverColor = Color.FromArgb(57, 57, 57);
            CurrentSurfaceColor = Color.FromArgb(48, 48, 48);
            BorderColor = Color.FromArgb(62, 62, 62);
            CurrentBorderColor = Color.FromArgb(104, 104, 104);
            IsCurrent = false;

            title = new Label
            {
                Text = "界面主题",
                AutoSize = false,
                Location = new Point(18, 21),
                Size = new Size(140, 26),
                TextAlign = ContentAlignment.MiddleLeft,
                ForeColor = Color.FromArgb(245, 245, 245),
                BackColor = BackColor,
                Font = RowLabelFont
            };
            Controls.Add(title);

            selector = new ThemeModeSegment(mode)
            {
                Anchor = AnchorStyles.Top | AnchorStyles.Right,
                Location = new Point(Width - 366, 16),
                Size = new Size(348, 36)
            };
            selector.SelectedModeChanged += delegate
            {
                if (this.change != null) this.change(selector.SelectedMode);
            };
            Controls.Add(selector);

            Resize += delegate { LayoutChildren(); };
            TrackChildPointer(title);
            TrackChildPointer(selector);
            LayoutChildren();
            ApplyTheme(ThemePreference.IsDark(mode));
        }

        public void ApplyTheme(bool dark)
        {
            SurfaceColor = dark ? Color.FromArgb(48, 48, 48) : Color.White;
            HoverColor = dark ? Color.FromArgb(57, 57, 57) : Color.FromArgb(224, 224, 224);
            CurrentSurfaceColor = SurfaceColor;
            BorderColor = dark ? Color.FromArgb(62, 62, 62) : Color.FromArgb(211, 211, 211);
            CurrentBorderColor = dark ? Color.FromArgb(104, 104, 104) : Color.FromArgb(157, 157, 157);
            UpdateSurfaceColor();

            title.ForeColor = dark ? Color.FromArgb(245, 245, 245) : Color.FromArgb(32, 32, 32);
            title.BackColor = BackColor;
            selector.ApplyTheme(dark);
        }

        private void LayoutChildren()
        {
            var selectorWidth = Math.Min(348, Math.Max(240, Width - 190));
            selector.Size = new Size(selectorWidth, 36);
            selector.Location = new Point(Math.Max(18, Width - selectorWidth - 18), (Height - selector.Height) / 2);
            title.Width = Math.Max(80, selector.Left - title.Left - 18);
        }
    }

    internal sealed class ThemeModeSegment : Control
    {
        private static readonly string[] Labels = { "深色", "浅色", "跟随系统" };
        private int selectedIndex;
        private int hoverIndex = -1;

        public event EventHandler SelectedModeChanged;

        public ThemeMode SelectedMode
        {
            get { return (ThemeMode)selectedIndex; }
            set { SetSelectedMode(value, false); }
        }

        private Color trackColor;
        private Color activeColor;
        private Color hoverColor;
        private Color borderColor;
        private Color textColor;
        private Color activeTextColor;

        public ThemeModeSegment(ThemeMode mode)
        {
            selectedIndex = Math.Max(0, Math.Min(Labels.Length - 1, (int)mode));
            DoubleBuffered = true;
            Cursor = Cursors.Hand;
            TabStop = true;
            AccessibleRole = AccessibleRole.PageTabList;
            AccessibleName = "界面主题选项";
            AccessibleDescription = "使用左右方向键选择深色、浅色或跟随系统；Home 和 End 可快速切换。";
            Font = new Font("Microsoft YaHei UI", 8.25F, FontStyle.Regular, GraphicsUnit.Point);
            SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.UserPaint | ControlStyles.ResizeRedraw, true);
            ApplyTheme(true);
        }

        public void ApplyTheme(bool dark)
        {
            trackColor = dark ? Color.FromArgb(43, 43, 43) : Color.FromArgb(235, 235, 235);
            activeColor = dark ? Color.FromArgb(57, 57, 57) : Color.White;
            hoverColor = dark ? Color.FromArgb(48, 48, 48) : Color.FromArgb(224, 224, 224);
            borderColor = dark ? Color.FromArgb(62, 62, 62) : Color.FromArgb(211, 211, 211);
            textColor = dark ? Color.FromArgb(173, 173, 173) : Color.FromArgb(103, 103, 103);
            activeTextColor = dark ? Color.FromArgb(245, 245, 245) : Color.FromArgb(32, 32, 32);
            BackColor = dark ? Color.FromArgb(48, 48, 48) : Color.White;
            Invalidate();
        }

        protected override bool IsInputKey(Keys keyData)
        {
            var key = keyData & Keys.KeyCode;
            if (key == Keys.Left || key == Keys.Right || key == Keys.Home || key == Keys.End || key == Keys.Space || key == Keys.Enter) return true;
            return base.IsInputKey(keyData);
        }

        protected override void OnMouseClick(MouseEventArgs e)
        {
            var index = GetIndexAt(e.Location);
            if (index >= 0)
            {
                Focus();
                SetSelectedMode((ThemeMode)index, true);
            }
            base.OnMouseClick(e);
        }

        protected override void OnMouseMove(MouseEventArgs e)
        {
            var next = GetIndexAt(e.Location);
            if (next != hoverIndex)
            {
                hoverIndex = next;
                Invalidate();
            }
            base.OnMouseMove(e);
        }

        protected override void OnMouseLeave(EventArgs e)
        {
            hoverIndex = -1;
            Invalidate();
            base.OnMouseLeave(e);
        }

        protected override void OnKeyDown(KeyEventArgs e)
        {
            if (e.KeyCode == Keys.Left || e.KeyCode == Keys.Right)
            {
                SetSelectedMode((ThemeMode)Math.Max(0, Math.Min(Labels.Length - 1,
                    selectedIndex + (e.KeyCode == Keys.Left ? -1 : 1))), true);
                e.Handled = true;
                e.SuppressKeyPress = true;
            }
            else if (e.KeyCode == Keys.Home || e.KeyCode == Keys.End)
            {
                SetSelectedMode((ThemeMode)(e.KeyCode == Keys.Home ? 0 : Labels.Length - 1), true);
                e.Handled = true;
                e.SuppressKeyPress = true;
            }
            else if (e.KeyCode == Keys.Space || e.KeyCode == Keys.Enter)
            {
                e.Handled = true;
                e.SuppressKeyPress = true;
            }
            base.OnKeyDown(e);
        }

        protected override void OnGotFocus(EventArgs e)
        {
            Invalidate();
            base.OnGotFocus(e);
        }

        protected override void OnLostFocus(EventArgs e)
        {
            Invalidate();
            base.OnLostFocus(e);
        }

        protected override void OnPaintBackground(PaintEventArgs e)
        {
            e.Graphics.Clear(BackColor);
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            if (Width < 60 || Height < 18) return;
            e.Graphics.SmoothingMode = SmoothingMode.AntiAlias;
            var group = new Rectangle(0, 0, Width - 1, Height - 1);
            using (var path = UiDrawing.RoundedRectangle(group, Math.Min(10, Height / 2)))
            using (var track = new SolidBrush(trackColor))
            using (var border = new Pen(borderColor, 1))
            {
                e.Graphics.FillPath(track, path);
                e.Graphics.DrawPath(border, path);
            }

            for (var i = 0; i < Labels.Length; i++)
            {
                var rect = GetSegmentBounds(i);
                var active = i == selectedIndex;
                if (active || i == hoverIndex)
                {
                    var chip = Rectangle.Inflate(rect, -2, 0);
                    using (var path = UiDrawing.RoundedRectangle(chip, Math.Min(7, Height / 2)))
                    using (var brush = new SolidBrush(active ? activeColor : hoverColor))
                    {
                        e.Graphics.FillPath(brush, path);
                    }
                }

                TextRenderer.DrawText(e.Graphics, Labels[i], Font, rect,
                    active ? activeTextColor : textColor,
                    TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter |
                    TextFormatFlags.SingleLine | TextFormatFlags.NoPadding | TextFormatFlags.NoPrefix);
            }

            if (Focused && ShowFocusCues)
            {
                var selection = Rectangle.Inflate(GetSegmentBounds(selectedIndex), -3, -1);
                using (var outline = UiDrawing.RoundedRectangle(selection, 6))
                using (var pen = new Pen(textColor)) e.Graphics.DrawPath(pen, outline);
            }
        }

        private int GetIndexAt(Point point)
        {
            for (var index = 0; index < Labels.Length; index++)
            {
                if (GetSegmentBounds(index).Contains(point)) return index;
            }
            return -1;
        }

        private Rectangle GetSegmentBounds(int index)
        {
            var width = Math.Max(0, Width - 8);
            var left = 4 + width * index / Labels.Length;
            var right = 4 + width * (index + 1) / Labels.Length;
            return Rectangle.FromLTRB(left, 3, right, Math.Max(3, Height - 3));
        }

        private void SetSelectedMode(ThemeMode mode, bool notify)
        {
            var next = Math.Max(0, Math.Min(Labels.Length - 1, (int)mode));
            if (selectedIndex == next) return;
            selectedIndex = next;
            Invalidate();
            if (notify && SelectedModeChanged != null) SelectedModeChanged(this, EventArgs.Empty);
        }
    }
}
