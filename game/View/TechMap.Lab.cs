using MarsColony.Advice;
using MarsColony.Data;
using MarsColony.Snapshot;

namespace MarsColony.View;

public sealed partial class TechMap
{
    /// <summary>The lab as it is this minute, in a small display: who has the job in hand, what it is, how far. A click picks its box.</summary>
    sealed partial class BenchPane : Control
    {
        readonly TechMap _m;
        readonly LedBoard _leds = new();
        BenchNow? _now;
        Texture2D? _face;
        public BenchPane(TechMap m)
        {
            _m = m;
            AddChild(_leds);
            MouseFilter = MouseFilterEnum.Stop;
            Resized += QueueRedraw;
            GuiInput += e => { if (e is InputEventMouseButton { Pressed: true, ButtonIndex: MouseButton.Left } && _now is { Job.Length: > 0 } b) _m.Pick(b.Job); };
        }

        public void Show(BenchNow now)
        {
            _now = now;
            _face = now.Who != null ? _m.Faces?.Small(now.Who) : null;
            MouseDefaultCursorShape = now.Job.Length > 0 ? CursorShape.PointingHand : CursorShape.Arrow;
            QueueRedraw();
        }

        public override void _Draw()
        {
            if (_now is not { } b) return;
            var all = new Rect2(Vector2.Zero, Size);
            MetalPaint.Plate(this, MetalPaint.Chamfer(all, 6), new Color(0.62f, 0.60f, 0.57f), 1.6f);
            SunkDisplay.Glass(this, all.Grow(-6));
            float edge = 12, pic = Size.Y - 2 * edge;
            var well = new Rect2(edge, edge, pic, pic);
            DrawRect(well, new Color(0, 0, 0, 0.5f));
            if (_face != null) DrawTextureRect(_face, well, false);
            else
            {
                // an empty chair
                var c = well.GetCenter(); float u = pic / 10; var ink = new Color(1, 1, 1, 0.17f);
                DrawRect(new Rect2(c.X - 2.2f * u, c.Y - 3.2f * u, 0.7f * u, 3.6f * u), ink);
                DrawRect(new Rect2(c.X - 2.2f * u, c.Y + 0.4f * u, 4.2f * u, 0.7f * u), ink);
                DrawRect(new Rect2(c.X - 0.3f * u, c.Y + 1.1f * u, 0.6f * u, 1.8f * u), ink);
                DrawRect(new Rect2(c.X - 1.9f * u, c.Y + 2.9f * u, 3.8f * u, 0.5f * u), ink);
            }
            DrawRect(well, new Color(1, 1, 1, 0.12f), false, 1);
            float x = well.End.X + 12, room = Size.X - x - 14, y = edge + 11;
            MetalPaint.Text(this, MetalPaint.Caps, new Vector2(x, y), b.Job.Length > 0 ? "IN THE LAB NOW" : "THE LAB", 12, b.Runs ? MetalPaint.Amber : MetalPaint.InkFaint);
            y += 20;
            MetalPaint.Text(this, MetalPaint.Bold, new Vector2(x, y), MetalPaint.Fit(MetalPaint.Bold, b.Title, 17, room), 17, b.Job.Length > 0 ? MetalPaint.Ink : MetalPaint.InkDim);
            y += 18;
            foreach (var line in MetalPaint.Wrap(MetalPaint.Face, b.Line, 14, room, b.Job.Length > 0 && Size.Y < 104 ? 1 : 2)) { MetalPaint.Text(this, MetalPaint.Face, new Vector2(x, y), line, 14, b.Runs || b.Job.Length == 0 ? MetalPaint.InkDim : MetalPaint.Amber); y += 16; }
            _leds.Begin();
            if (b.Job.Length > 0) _leds.Put("job", new Rect2(x, Size.Y - edge - 11, room, 11), LedKind.Along, b.Share, Meter.Progress, Tone.Calm);
            _leds.End();
        }
    }

    /// <summary>The lab's notebook: ruled paper, a line in it for everything found out so far, the newest at the foot. The wheel turns back, a click on a line picks its box.</summary>
    sealed partial class NotebookPane : Control
    {
        static readonly Color Paper = new(0.80f, 0.755f, 0.655f), Rule = new(0.42f, 0.50f, 0.56f, 0.30f), Margin = new(0.70f, 0.28f, 0.22f, 0.55f), Pen = new(0.13f, 0.15f, 0.24f), Pencil = new(0.36f, 0.33f, 0.30f);
        static Font? _hand;
        /// <summary>The hand of whoever sat at the bench, where Windows has one.</summary>
        static Font Hand => _hand ??= new SystemFont { FontNames = ["Segoe Print", "Ink Free", "Bahnschrift", "Noto Sans", "sans-serif"], FontWeight = 400 };
        const int Px = 13;
        const float RowH = 21, HeadH = 34, Hole = 22;

        readonly TechMap _m;
        IReadOnlyList<NoteLine> _lines = Array.Empty<NoteLine>();
        readonly List<(string Job, string Day, string Text, string Who, bool Starts)> _rows = new();
        int _all, _back, _over = -1;    // boxes in the tree; rows turned back from the newest
        string _sig = "";

        public NotebookPane(TechMap m) { _m = m; MouseFilter = MouseFilterEnum.Stop; ClipContents = true; Resized += Set; MouseExited += () => { _over = -1; QueueRedraw(); }; }

        public void Show(IReadOnlyList<NoteLine> lines, int all)
        {
            (_lines, _all) = (lines, all);
            string sig = lines.Count + "/" + all + _m._picked;
            if (sig == _sig) return;
            _sig = sig;
            Set();
        }

        float DayX => Hole + 46;
        int Fits => Math.Max(1, (int)((Size.Y - HeadH - 10) / RowH));

        void Set()
        {
            _rows.Clear();
            float room = Size.X - DayX - 8 - 14;
            foreach (var l in _lines)
            {
                var text = MetalPaint.Wrap(Hand, l.Text, Px, room, 3);
                bool own = l.Who.Length > 0 && text.Count > 0 && MetalPaint.Width(Hand, text[^1], Px) + 14 + MetalPaint.Width(Hand, l.Who, Px - 1) > room;   // the name goes on a line of its own where it has to
                for (int i = 0; i < text.Count; i++) _rows.Add((l.Job, i == 0 && l.Sol >= 0 ? $"Sol {l.Sol}" : "", text[i], i == text.Count - 1 && !own ? l.Who : "", i == 0));
                if (own) _rows.Add((l.Job, "", "", l.Who, false));
            }
            _back = Math.Clamp(_back, 0, Math.Max(0, _rows.Count - Fits));
            QueueRedraw();
        }

        /// <summary>The top row: never the middle of a note, unless one alone fills the page.</summary>
        int First
        {
            get
            {
                int at = Math.Max(0, _rows.Count - Fits - _back), k = at;
                while (k < _rows.Count && !_rows[k].Starts) k++;
                return k < _rows.Count ? k : at;
            }
        }
        int RowAt(Vector2 p) => p.Y < HeadH ? -1 : (int)((p.Y - HeadH) / RowH) is var r && r < Fits && First + r < _rows.Count ? First + r : -1;

        public override void _GuiInput(InputEvent e)
        {
            if (e is InputEventMouseMotion mm && RowAt(mm.Position) is var over && over != _over) { _over = over; MouseDefaultCursorShape = over >= 0 ? CursorShape.PointingHand : CursorShape.Arrow; QueueRedraw(); }
            if (e is not InputEventMouseButton { Pressed: true } mb) return;
            if (mb.ButtonIndex is MouseButton.WheelUp or MouseButton.WheelDown)
            {
                _back = Math.Clamp(_back + (mb.ButtonIndex == MouseButton.WheelUp ? 2 : -2), 0, Math.Max(0, _rows.Count - Fits));
                QueueRedraw(); AcceptEvent();
            }
            else if (mb.ButtonIndex == MouseButton.Left && RowAt(mb.Position) is >= 0 and var r) { _m.Pick(_rows[r].Job); AcceptEvent(); }
        }

        public override void _Draw()
        {
            // the page under it, then this one
            DrawRect(new Rect2(4, 5, Size.X - 5, Size.Y - 5), Paper.Darkened(0.35f));
            var page = new Rect2(0, 0, Size.X - 4, Size.Y - 4);
            DrawRect(page, Paper);
            RubberPaint.Grain(this, page);
            for (int i = 0; i < 6; i++) DrawRect(page.Grow(-i), new Color(0.35f, 0.24f, 0.14f, 0.030f), false, 2);    // dust has been at its edges
            for (float y = HeadH + RowH; y < page.End.Y - 4; y += RowH) DrawLine(new Vector2(0, y), new Vector2(page.End.X, y), Rule, 1);
            DrawLine(new Vector2(DayX, 0), new Vector2(DayX, page.End.Y), Margin, 1.2f);
            for (float y = 17; y < page.End.Y - 6; y += 34) { DrawCircle(new Vector2(11, y), 5, new Color(0.10f, 0.10f, 0.11f)); DrawArc(new Vector2(11, y), 5, 0, Mathf.Tau, 16, new Color(0.45f, 0.38f, 0.28f, 0.7f), 1); }

            MetalPaint.Text(this, MetalPaint.Caps, new Vector2(DayX + 9, 22), "LAB NOTEBOOK", 12, Pencil);
            string count = _lines.Count == 0 ? "" : $"{_lines.Count} of {_all}";
            MetalPaint.Text(this, MetalPaint.Bold, new Vector2(page.End.X - 12 - MetalPaint.Width(MetalPaint.Bold, count, 13), 22), count, 13, Pencil);
            if (_rows.Count == 0) MetalPaint.Text(this, Hand, new Vector2(DayX + 9, HeadH + RowH - 6), MetalPaint.Fit(Hand, "Know nothing yet. Good place to start.", Px, page.End.X - DayX - 16), Px, Pencil);
            int at = First;
            for (int r = 0; r < Fits && at + r < _rows.Count; r++)
            {
                var (job, day, text, who, _) = _rows[at + r];
                float y = HeadH + (r + 1) * RowH;
                if (job == _m._picked || _over >= 0 && _rows[_over < _rows.Count ? _over : 0].Job == job) DrawRect(new Rect2(DayX + 2, y - RowH + 1, page.End.X - DayX - 4, RowH - 1), new Color(0.98f, 0.80f, 0.30f, job == _m._picked ? 0.38f : 0.18f));   // the marker pen
                if (day.Length > 0) MetalPaint.Text(this, MetalPaint.Bold, new Vector2(DayX - 7 - MetalPaint.Width(MetalPaint.Bold, day, 12), y - 6), day, 12, Pencil);
                float x = MetalPaint.Text(this, Hand, new Vector2(DayX + 9, y - 6), text, Px, Pen);
                if (who.Length > 0) MetalPaint.Text(this, Hand, new Vector2(page.End.X - 12 - MetalPaint.Width(Hand, who, Px - 1), y - 6), who, Px - 1, new Color(0.55f, 0.20f, 0.15f));
            }
            if (at > 0) MetalPaint.Text(this, MetalPaint.Bold, new Vector2(DayX / 2 + 4, HeadH - 4), "▲", 11, Pencil);
        }
    }
}
