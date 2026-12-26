using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Windows.Forms;

namespace AudioTray
{
    internal sealed class ThemedScrollPanel : Panel
    {
        private const int ScrollBarLaneWidth = 12;
        private readonly Panel viewport;
        private readonly FlowLayoutPanel content;
        private readonly ScrollBarControl scrollBar;
        private readonly Dictionary<Control, MouseEventHandler> wheelHandlers = new Dictionary<Control, MouseEventHandler>();
        private readonly Dictionary<Control, ControlEventHandler> childAddedHandlers = new Dictionary<Control, ControlEventHandler>();
        private readonly Dictionary<Control, ControlEventHandler> childRemovedHandlers = new Dictionary<Control, ControlEventHandler>();
        private readonly Dictionary<Control, EventHandler> focusHandlers = new Dictionary<Control, EventHandler>();
        private int contentHeight;
        private int viewportHeight;
        private int offset;
        private int wheelRemainder;
        private bool layoutInProgress;
        private bool layoutAgain;
        private bool layoutPending;
        private MouseEventArgs lastWheelArgs;
        private Color thumbColor = Color.FromArgb(105, 105, 105);
        private Color thumbHoverColor = Color.FromArgb(165, 165, 165);

        public FlowLayoutPanel Content
        {
            get { return content; }
        }

        public int ScrollOffset
        {
            get { return offset; }
        }

        public int MaximumScroll
        {
            get { return Math.Max(0, contentHeight - viewportHeight); }
        }

        public int RequiredContentHeight
        {
            get { return CalculateContentHeight(); }
        }

        public Color ThumbColor
        {
            get { return thumbColor; }
            set
            {
                thumbColor = value;
                scrollBar.ThumbColor = value;
                scrollBar.Invalidate();
            }
        }

        public Color ThumbHoverColor
        {
            get { return thumbHoverColor; }
            set
            {
                thumbHoverColor = value;
                scrollBar.ThumbHoverColor = value;
                scrollBar.Invalidate();
            }
        }

        public ThemedScrollPanel()
        {
            SetStyle(ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw, true);
            BackColor = Color.FromArgb(38, 38, 38);
            Padding = Padding.Empty;
            Margin = Padding.Empty;

            viewport = new Panel
            {
                Location = Point.Empty,
                Size = Size.Empty,
                BackColor = BackColor,
                Margin = Padding.Empty,
                Padding = Padding.Empty,
                BorderStyle = BorderStyle.None,
                TabStop = false
            };

            content = new FlowLayoutPanel
            {
                AutoSize = false,
                AutoScroll = false,
                FlowDirection = FlowDirection.TopDown,
                WrapContents = false,
                Location = Point.Empty,
                Size = Size.Empty,
                BackColor = BackColor,
                Margin = Padding.Empty,
                Padding = Padding.Empty,
                TabStop = false
            };
            viewport.Controls.Add(content);

            scrollBar = new ScrollBarControl(SetOffset)
            {
                Location = Point.Empty,
                Size = Size.Empty,
                BackColor = BackColor,
                Visible = false
            };

            base.Controls.Add(viewport);
            base.Controls.Add(scrollBar);

            content.Layout += OnContentLayout;
            content.SizeChanged += OnContentSizeChanged;
            content.PaddingChanged += OnContentPaddingChanged;

            TrackSubtree(this);
            UpdateLayoutNow();
        }

        public void ApplyTheme(bool dark)
        {
            ApplyTheme(dark, dark ? Color.FromArgb(38, 38, 38) : Color.FromArgb(246, 246, 246));
        }

        public void ApplyTheme(bool dark, Color surfaceColor)
        {
            BackColor = surfaceColor;
            thumbColor = dark ? Color.FromArgb(92, 92, 98) : Color.FromArgb(182, 182, 188);
            thumbHoverColor = dark ? Color.FromArgb(148, 148, 156) : Color.FromArgb(124, 124, 132);
            viewport.BackColor = BackColor;
            content.BackColor = BackColor;
            scrollBar.BackColor = BackColor;
            scrollBar.ThumbColor = thumbColor;
            scrollBar.ThumbHoverColor = thumbHoverColor;
            Invalidate(true);
        }

        protected override void OnResize(EventArgs e)
        {
            base.OnResize(e);
            QueueLayoutUpdate();
        }

        protected override void OnMouseWheel(MouseEventArgs e)
        {
            HandleMouseWheel(this, e);
            base.OnMouseWheel(e);
        }

        protected override void OnBackColorChanged(EventArgs e)
        {
            base.OnBackColorChanged(e);
            if (viewport != null) viewport.BackColor = BackColor;
            if (content != null) content.BackColor = BackColor;
            if (scrollBar != null) scrollBar.BackColor = BackColor;
        }

        protected override void Dispose(bool disposing)
        {
            if (disposing)
            {
                if (content != null)
                {
                    content.Layout -= OnContentLayout;
                    content.SizeChanged -= OnContentSizeChanged;
                    content.PaddingChanged -= OnContentPaddingChanged;
                }
                UntrackSubtree(this);
            }
            base.Dispose(disposing);
        }

        private void OnContentLayout(object sender, LayoutEventArgs e)
        {
            QueueLayoutUpdate();
        }

        private void OnContentSizeChanged(object sender, EventArgs e)
        {
            QueueLayoutUpdate();
        }

        private void OnContentPaddingChanged(object sender, EventArgs e)
        {
            QueueLayoutUpdate();
        }

        private void TrackSubtree(Control control)
        {
            if (control == null || wheelHandlers.ContainsKey(control)) return;

            MouseEventHandler wheelHandler = HandleMouseWheel;
            EventHandler focusHandler = OnTrackedControlGotFocus;
            ControlEventHandler addedHandler = delegate(object sender, ControlEventArgs e)
            {
                TrackSubtree(e.Control);
                QueueLayoutUpdate();
            };
            ControlEventHandler removedHandler = delegate(object sender, ControlEventArgs e)
            {
                UntrackSubtree(e.Control);
                QueueLayoutUpdate();
            };

            wheelHandlers.Add(control, wheelHandler);
            focusHandlers.Add(control, focusHandler);
            childAddedHandlers.Add(control, addedHandler);
            childRemovedHandlers.Add(control, removedHandler);
            control.MouseWheel += wheelHandler;
            control.GotFocus += focusHandler;
            control.ControlAdded += addedHandler;
            control.ControlRemoved += removedHandler;

            foreach (Control child in control.Controls)
            {
                TrackSubtree(child);
            }
        }

        private void UntrackSubtree(Control control)
        {
            if (control == null) return;

            var children = new List<Control>();
            foreach (Control child in control.Controls) children.Add(child);
            foreach (Control child in children) UntrackSubtree(child);

            MouseEventHandler wheelHandler;
            if (wheelHandlers.TryGetValue(control, out wheelHandler))
            {
                control.MouseWheel -= wheelHandler;
                wheelHandlers.Remove(control);
            }

            EventHandler focusHandler;
            if (focusHandlers.TryGetValue(control, out focusHandler))
            {
                control.GotFocus -= focusHandler;
                focusHandlers.Remove(control);
            }

            ControlEventHandler addedHandler;
            if (childAddedHandlers.TryGetValue(control, out addedHandler))
            {
                control.ControlAdded -= addedHandler;
                childAddedHandlers.Remove(control);
            }

            ControlEventHandler removedHandler;
            if (childRemovedHandlers.TryGetValue(control, out removedHandler))
            {
                control.ControlRemoved -= removedHandler;
                childRemovedHandlers.Remove(control);
            }
        }

        private void HandleMouseWheel(object sender, MouseEventArgs e)
        {
            var handledArgs = e as HandledMouseEventArgs;
            if (handledArgs != null && handledArgs.Handled) return;
            if (object.ReferenceEquals(e, lastWheelArgs)) return;
            lastWheelArgs = e;

            if (contentHeight <= viewportHeight || viewportHeight <= 0) return;
            wheelRemainder += e.Delta;
            var notches = wheelRemainder / 120;
            if (handledArgs != null) handledArgs.Handled = true;
            if (notches == 0) return;
            wheelRemainder -= notches * 120;

            var lines = SystemInformation.MouseWheelScrollLines;
            if (lines == 0) return;
            var distance = lines == -1 ? viewportHeight : Math.Max(1, lines) * Math.Max(12, Font.Height);
            SetOffset(offset - notches * distance);
        }

        private void OnTrackedControlGotFocus(object sender, EventArgs e)
        {
            var focused = sender as Control;
            if (focused == null || !viewport.Visible) return;

            var card = focused;
            while (card.Parent != null && card.Parent != content) card = card.Parent;
            if (card.Parent != content || !card.IsHandleCreated) return;

            var cardBounds = card.RectangleToScreen(card.ClientRectangle);
            var viewportBounds = viewport.RectangleToScreen(viewport.ClientRectangle);
            if (cardBounds.Top < viewportBounds.Top)
            {
                SetOffset(offset + cardBounds.Top - viewportBounds.Top);
            }
            else if (cardBounds.Bottom > viewportBounds.Bottom)
            {
                SetOffset(offset + cardBounds.Bottom - viewportBounds.Bottom);
            }
        }

        private void QueueLayoutUpdate()
        {
            if (IsDisposed) return;
            if (layoutInProgress)
            {
                layoutAgain = true;
                return;
            }

            if (!IsHandleCreated)
            {
                UpdateLayoutNow();
                return;
            }
            if (layoutPending) return;

            layoutPending = true;
            BeginInvoke((MethodInvoker)delegate
            {
                layoutPending = false;
                if (!IsDisposed) UpdateLayoutNow();
            });
        }

        private void UpdateLayoutNow()
        {
            if (IsDisposed || layoutInProgress) return;
            layoutInProgress = true;
            try
            {
                do
                {
                    layoutAgain = false;
                    var availableWidth = Math.Max(0, ClientSize.Width);
                    viewportHeight = Math.Max(0, ClientSize.Height);
                    var requiredHeight = CalculateContentHeight();
                    var needsScrollBar = requiredHeight > viewportHeight && viewportHeight > 0;
                    var scrollBarWidth = needsScrollBar ? Math.Min(ScrollBarLaneWidth, availableWidth) : 0;
                    var viewportWidth = Math.Max(0, availableWidth - scrollBarWidth);

                    if (viewport.Bounds != new Rectangle(0, 0, viewportWidth, viewportHeight))
                    {
                        viewport.SetBounds(0, 0, viewportWidth, viewportHeight);
                    }
                    if (scrollBar.Bounds != new Rectangle(viewportWidth, 0, scrollBarWidth, viewportHeight))
                    {
                        scrollBar.SetBounds(viewportWidth, 0, scrollBarWidth, viewportHeight);
                    }
                    scrollBar.Visible = needsScrollBar;

                    contentHeight = Math.Max(viewportHeight, requiredHeight);
                    offset = ClampOffset(offset);
                    var contentBounds = new Rectangle(0, -offset, viewportWidth, contentHeight);
                    if (content.Bounds != contentBounds)
                    {
                        content.SetBounds(contentBounds.X, contentBounds.Y, contentBounds.Width, contentBounds.Height);
                    }
                    scrollBar.SetMetrics(contentHeight, viewportHeight, offset);
                }
                while (layoutAgain && !IsDisposed);
            }
            finally
            {
                layoutInProgress = false;
            }
        }

        private int CalculateContentHeight()
        {
            long height = content.Padding.Vertical;
            foreach (Control child in content.Controls)
            {
                // A hidden page still needs its full content height when it becomes visible again.
                height += child.Height + child.Margin.Vertical;
            }
            return (int)Math.Min(int.MaxValue, height);
        }

        private int ClampOffset(int value)
        {
            var maximum = Math.Max(0, contentHeight - viewportHeight);
            return Math.Max(0, Math.Min(maximum, value));
        }

        private void SetOffset(int value)
        {
            var next = ClampOffset(value);
            if (offset == next) return;
            offset = next;
            content.Top = -offset;
            scrollBar.SetMetrics(contentHeight, viewportHeight, offset);
        }

        private sealed class ScrollBarControl : Control
        {
            private readonly Action<int> setOffset;
            private int contentHeight;
            private int viewportHeight;
            private int offset;
            private int dragOffset;
            private bool dragging;
            private bool thumbHovered;

            public Color ThumbColor { get; set; }
            public Color ThumbHoverColor { get; set; }

            public ScrollBarControl(Action<int> setOffset)
            {
                this.setOffset = setOffset;
                Cursor = Cursors.Hand;
                TabStop = false;
                DoubleBuffered = true;
                ThumbColor = Color.FromArgb(105, 105, 105);
                ThumbHoverColor = Color.FromArgb(165, 165, 165);
                SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.UserPaint | ControlStyles.ResizeRedraw, true);
            }

            public void SetMetrics(int contentHeight, int viewportHeight, int offset)
            {
                this.contentHeight = Math.Max(0, contentHeight);
                this.viewportHeight = Math.Max(0, viewportHeight);
                this.offset = Math.Max(0, Math.Min(Math.Max(0, this.contentHeight - this.viewportHeight), offset));
                Invalidate();
            }

            protected override void OnPaintBackground(PaintEventArgs e)
            {
                e.Graphics.Clear(BackColor);
            }

            protected override void OnPaint(PaintEventArgs e)
            {
                if (contentHeight <= viewportHeight || viewportHeight <= 0) return;
                var thumb = GetThumbBounds();
                if (thumb.Width <= 0 || thumb.Height <= 0) return;
                e.Graphics.SmoothingMode = SmoothingMode.AntiAlias;
                using (var path = RoundedRectangle(thumb, thumb.Width / 2))
                using (var brush = new SolidBrush(dragging || thumbHovered ? ThumbHoverColor : ThumbColor))
                {
                    e.Graphics.FillPath(brush, path);
                }
            }

            protected override void OnMouseDown(MouseEventArgs e)
            {
                if (e.Button == MouseButtons.Left)
                {
                    var thumb = GetThumbBounds();
                    if (GetThumbHitBounds(thumb).Contains(e.Location))
                    {
                        dragging = true;
                        dragOffset = e.Y - thumb.Top;
                        Capture = true;
                    }
                    else
                    {
                        setOffset(offset + (e.Y < thumb.Top ? -viewportHeight : viewportHeight));
                    }
                    Invalidate();
                }
                base.OnMouseDown(e);
            }

            protected override void OnMouseMove(MouseEventArgs e)
            {
                if (dragging)
                {
                    MoveThumbTo(e.Y - dragOffset);
                }
                else
                {
                    var nextHover = GetThumbHitBounds(GetThumbBounds()).Contains(e.Location);
                    if (nextHover != thumbHovered)
                    {
                        thumbHovered = nextHover;
                        Invalidate();
                    }
                }
                base.OnMouseMove(e);
            }

            protected override void OnMouseUp(MouseEventArgs e)
            {
                if (e.Button == MouseButtons.Left && dragging)
                {
                    dragging = false;
                    Capture = false;
                    thumbHovered = GetThumbHitBounds(GetThumbBounds()).Contains(e.Location);
                    Invalidate();
                }
                base.OnMouseUp(e);
            }

            protected override void OnMouseLeave(EventArgs e)
            {
                if (!dragging && thumbHovered)
                {
                    thumbHovered = false;
                    Invalidate();
                }
                base.OnMouseLeave(e);
            }

            protected override void OnMouseCaptureChanged(EventArgs e)
            {
                if (!Capture && dragging)
                {
                    dragging = false;
                    Invalidate();
                }
                base.OnMouseCaptureChanged(e);
            }

            private void MoveThumbTo(int top)
            {
                var track = GetTrackBounds();
                var thumb = GetThumbBounds();
                var travel = track.Height - thumb.Height;
                if (travel <= 0) return;
                var clampedTop = Math.Max(track.Top, Math.Min(track.Bottom - thumb.Height, top));
                var maxOffset = Math.Max(0, contentHeight - viewportHeight);
                var next = (int)Math.Round((clampedTop - track.Top) * (double)maxOffset / travel);
                setOffset(next);
            }

            private Rectangle GetTrackBounds()
            {
                return new Rectangle(0, 3, Width, Math.Max(0, Height - 6));
            }

            private Rectangle GetThumbBounds()
            {
                var track = GetTrackBounds();
                if (track.Height <= 0 || contentHeight <= 0) return Rectangle.Empty;
                var width = dragging || thumbHovered ? 6 : 4;
                width = Math.Min(width, Width);
                var thumbHeight = (int)Math.Round(track.Height * (double)viewportHeight / Math.Max(1, contentHeight));
                thumbHeight = Math.Max(Math.Min(24, track.Height), Math.Min(track.Height, thumbHeight));
                var travel = track.Height - thumbHeight;
                var maxOffset = Math.Max(0, contentHeight - viewportHeight);
                var top = track.Top + (maxOffset == 0 ? 0 : (int)Math.Round(travel * (double)offset / maxOffset));
                return new Rectangle((Width - width) / 2, top, width, thumbHeight);
            }

            private Rectangle GetThumbHitBounds(Rectangle thumb)
            {
                return thumb.IsEmpty ? Rectangle.Empty : new Rectangle(0, thumb.Top, Width, thumb.Height);
            }

            private static GraphicsPath RoundedRectangle(Rectangle rect, int radius)
            {
                var path = new GraphicsPath();
                if (rect.Width <= 0 || rect.Height <= 0)
                {
                    return path;
                }
                var diameter = Math.Max(1, Math.Min(radius * 2, Math.Min(rect.Width, rect.Height)));
                path.AddArc(rect.Left, rect.Top, diameter, diameter, 180, 90);
                path.AddArc(rect.Right - diameter, rect.Top, diameter, diameter, 270, 90);
                path.AddArc(rect.Right - diameter, rect.Bottom - diameter, diameter, diameter, 0, 90);
                path.AddArc(rect.Left, rect.Bottom - diameter, diameter, diameter, 90, 90);
                path.CloseFigure();
                return path;
            }
        }
    }
}
