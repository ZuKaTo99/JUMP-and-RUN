using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Windows.Forms;

namespace JUMP_and_RUN
{
    public partial class Form1 : Form
    {
        private readonly List<AchievementPopup> _achievementPopupQueue = new List<AchievementPopup>();

        private Font _achTitleFont;
        private Font _achSubFont;
        private Font _achBadgeFont;
        private StringFormat _achCenterFormat;

        // Meldungen bleiben unterhalb der regulären Landeflächen.
        private const int PopupW = 430;
        private const int PopupH = 78;

        private const float TIn = 0.16f;
        private const float THold = 2.85f;
        private const float TOut = 0.28f;

        private const int MaxQueue = 10;
        private const int MaxVisible = 1;

        private void InitAchievementPopups()
        {
            if (_achTitleFont != null) return;

            _achTitleFont = new Font("Segoe UI", 13.0f, FontStyle.Bold);
            _achSubFont = new Font("Segoe UI", 10.0f, FontStyle.Regular);
            _achBadgeFont = new Font("Segoe UI", 8.5f, FontStyle.Bold);

            _achCenterFormat = new StringFormat
            {
                Alignment = StringAlignment.Center,
                LineAlignment = StringAlignment.Center
            };
        }

        private void DisposeAchievementPopups()
        {
            _achCenterFormat?.Dispose();
            _achCenterFormat = null;

            _achTitleFont?.Dispose();
            _achSubFont?.Dispose();
            _achBadgeFont?.Dispose();

            _achTitleFont = null;
            _achSubFont = null;
            _achBadgeFont = null;

            _achievementPopupQueue.Clear();
        }

        private void PushAchievementPopup(string title, string subtitle)
        {
            PushAchievementPopup(title, subtitle, 0);
        }

        private void PushAchievementPopup(string title, string subtitle, int priority)
        {
            PushCenterPopup("ACHIEVEMENT", title, subtitle, priority, PopupKind.Achievement);
        }

        private void PushCenterPopup(string badge, string title, string subtitle, int priority)
        {
            PushCenterPopup(badge, title, subtitle, priority, PopupKind.Achievement);
        }

        private void PushCenterPopup(string badge, string title, string subtitle, int priority, PopupKind kind)
        {
            InitAchievementPopups();

            if (string.IsNullOrWhiteSpace(badge))
                badge = "INFO";

            if (string.IsNullOrWhiteSpace(title))
                title = "Hinweis";

            subtitle = (subtitle ?? "").Trim();

            _achievementPopupQueue.Add(new AchievementPopup(badge.Trim(), title.Trim(), subtitle, priority, kind));

            // wichtige Sachen eher vorne
            _achievementPopupQueue.Sort((a, b) =>
            {
                int p = b.Priority.CompareTo(a.Priority);
                if (p != 0) return p;
                return a.CreatedUtc.CompareTo(b.CreatedUtc);
            });

            while (_achievementPopupQueue.Count > MaxQueue)
                _achievementPopupQueue.RemoveAt(_achievementPopupQueue.Count - 1);
        }

        private void ShowRunEventPopup(RunEventKind kind)
        {
            if (kind == RunEventKind.LaserPhase)
                PushCenterPopup("EVENT AKTIV", "LASER-PHASE", "Achte auf rote Laser und freie Sprungfenster.", 3, PopupKind.Event);
            else if (kind == RunEventKind.StomperPhase)
                PushCenterPopup("EVENT AKTIV", "STOMPER-PHASE", "Stampfer beobachten und nicht blind loslaufen.", 3, PopupKind.Event);
            else if (kind == RunEventKind.Wind)
                PushCenterPopup("EVENT AKTIV", "WIND-PHASE", "Der Wind drückt dich kurz zur Seite.", 3, PopupKind.Event);
        }

        private void ShowRunEventCompletePopup(RunEventKind kind, int scoreBonus, int coinBonus)
        {
            string title = EventDoneTitle(kind);
            string subtitle = "+" + scoreBonus + " Score   +" + coinBonus + " Coins";
            PushCenterPopup("EVENT GESCHAFFT", title, subtitle, 4, PopupKind.EventComplete);
        }

        private void UpdateAchievementPopups(float dt)
        {
            if (_achievementPopupQueue.Count == 0 || _summaryTimer > 0f)
                return;

            // Wartende Meldungen behalten ihre volle Anzeigezeit.
            for (int i = Math.Min(MaxVisible, _achievementPopupQueue.Count) - 1; i >= 0; i--)
            {
                var p = _achievementPopupQueue[i];
                p.Age += dt;

                if (p.Age >= p.TotalDuration)
                    _achievementPopupQueue.RemoveAt(i);
                else
                    _achievementPopupQueue[i] = p;
            }
        }

        private void DrawAchievementPopups(Graphics g)
        {
            if (_achievementPopupQueue.Count == 0 || _summaryTimer > 0f)
                return;

            InitAchievementPopups();

            var saved = g.Save();
            try
            {
                g.ScaleTransform(PopupScale, PopupScale);
                g.SmoothingMode = SmoothingMode.AntiAlias;
                int visible = Math.Min(MaxVisible, _achievementPopupQueue.Count);
                for (int i = 0; i < visible; i++)
                    DrawPopup(g, _achievementPopupQueue[i], i);
            }
            finally { g.Restore(saved); }
        }

        private float PopupScale => Math.Max(0.01f, HudScale);

        private RectangleF PopupRect(int index)
        {
            if (index != 0 || _achievementPopupQueue.Count == 0) return RectangleF.Empty;
            var popup = _achievementPopupQueue[0];
            float slide = (1f - EaseOut(Clamp01(popup.Age / TIn))) * 8f;
            return new RectangleF(HudViewport.Width - PopupW - HudEdgeSafeMargin,
                HudViewport.Height - PopupH - 16f + slide, PopupW, PopupH);
        }

        private void DrawPopup(Graphics g, AchievementPopup p, int index)
        {
            float t = p.Age;

            float inT = Clamp01(t / TIn);
            float outT = Clamp01((p.TotalDuration - t) / TOut);

            float aF = Math.Min(inT, outT);
            int a = (int)(aF * 245f);
            if (a < 6) return;

            bool isEvent = p.Kind == PopupKind.Event;
            bool isEventComplete = p.Kind == PopupKind.EventComplete;
            bool isMission = p.Kind == PopupKind.Mission;
            bool isWidePopup = isEvent || isEventComplete || isMission;
            RectangleF rect = PopupRect(index);

            Color neon;
            Color glowColor;
            Color back;
            Color back2;

            if (isEventComplete)
            {
                neon = Color.FromArgb(a, 255, 210, 70);
                glowColor = Color.FromArgb((int)(a * 0.34f), 255, 190, 40);
                back = Color.FromArgb(a, 42, 34, 8);
                back2 = Color.FromArgb(a, 22, 16, 4);
            }
            else if (isEvent)
            {
                neon = Color.FromArgb(a, 0, 235, 255);
                glowColor = Color.FromArgb((int)(a * 0.32f), 0, 235, 255);
                back = Color.FromArgb(a, 8, 34, 42);
                back2 = Color.FromArgb(a, 4, 16, 22);
            }
            else if (isMission)
            {
                neon = Color.FromArgb(a, 120, 255, 120);
                glowColor = Color.FromArgb((int)(a * 0.30f), 120, 255, 120);
                back = Color.FromArgb(a, 12, 34, 12);
                back2 = Color.FromArgb(a, 4, 18, 4);
            }
            else
            {
                neon = Color.FromArgb(a, 255, 0, 51);
                glowColor = Color.FromArgb((int)(a * 0.25f), 255, 0, 51);
                back = Color.FromArgb(a, 32, 32, 32);
                back2 = Color.FromArgb(a, 20, 20, 20);
            }

            using (var shadow = new SolidBrush(Color.FromArgb((int)(a * 0.35f), 0, 0, 0)))
            using (var border = new Pen(neon, 2.4f))
            using (var glow = new Pen(glowColor, isWidePopup ? 8f : 6f))
            using (var path = RoundedRect(rect, 16f))
            {
                // Shadow
                RectangleF sh = new RectangleF(rect.X + 5, rect.Y + 7, rect.Width, rect.Height);
                using (var shPath = RoundedRect(sh, 16f))
                    g.FillPath(shadow, shPath);

                // Background gradient
                using (var brush = new LinearGradientBrush(rect, back, back2, LinearGradientMode.Vertical))
                    g.FillPath(brush, path);

                // Glow + Border
                g.DrawPath(glow, path);
                g.DrawPath(border, path);

                // Badge
                RectangleF badgeRect = new RectangleF(rect.X + 12, rect.Y + 8, 170f, 18f);
                using (var badgePath = RoundedRect(badgeRect, 11f))
                using (var badgeFill = new SolidBrush(neon))
                using (var badgeText = new SolidBrush(isWidePopup ? Color.FromArgb(a, 0, 20, 25) : Color.FromArgb(a, 0, 0, 0)))
                {
                    g.FillPath(badgeFill, badgePath);
                    g.DrawString(p.Badge, _achBadgeFont, badgeText, badgeRect, CenterFormat());
                }

                // Text
                using (var titleBrush = new SolidBrush(Color.FromArgb(a, 250, 250, 250)))
                using (var subBrush = new SolidBrush(Color.FromArgb((int)(a * 0.95f), 220, 220, 220)))
                {
                    bool achievement = p.Kind == PopupKind.Achievement;
                    string title = achievement && !string.IsNullOrWhiteSpace(p.Subtitle) ? p.Subtitle : p.Title;
                    string subtitle = achievement ? p.Title : p.Subtitle;
                    RectangleF titleRect = new RectangleF(rect.X + 12, rect.Y + 28, rect.Width - 24, 25);
                    RectangleF subRect = new RectangleF(rect.X + 12, rect.Y + 53, rect.Width - 24, 20);
                    using (var titleFormat = new StringFormat { FormatFlags = StringFormatFlags.NoWrap, Trimming = StringTrimming.EllipsisCharacter })
                    using (var subFormat = new StringFormat { FormatFlags = StringFormatFlags.NoWrap, Trimming = StringTrimming.EllipsisCharacter })
                    {
                        g.DrawString(title, _achTitleFont, titleBrush, titleRect, titleFormat);
                        if (!string.IsNullOrWhiteSpace(subtitle))
                            g.DrawString(subtitle, _achSubFont, subBrush, subRect, subFormat);
                    }
                }
            }
        }

        private StringFormat CenterFormat()
        {
            InitAchievementPopups();
            return _achCenterFormat;
        }

        private static GraphicsPath RoundedRect(RectangleF r, float radius)
        {
            float d = radius * 2f;
            var path = new GraphicsPath();

            path.AddArc(r.X, r.Y, d, d, 180, 90);
            path.AddArc(r.Right - d, r.Y, d, d, 270, 90);
            path.AddArc(r.Right - d, r.Bottom - d, d, d, 0, 90);
            path.AddArc(r.X, r.Bottom - d, d, d, 90, 90);

            path.CloseFigure();
            return path;
        }

        private static float Clamp01(float v)
        {
            if (v < 0f) return 0f;
            if (v > 1f) return 1f;
            return v;
        }

        private static float EaseOut(float t)
        {
            t = Clamp01(t);
            return 1f - (1f - t) * (1f - t);
        }

        private enum PopupKind
        {
            Achievement,
            Event,
            EventComplete,
            Mission
        }

        private struct AchievementPopup
        {
            public AchievementPopup(string badge, string title, string subtitle, int priority, PopupKind kind)
            {
                Badge = badge;
                Title = title;
                Subtitle = subtitle;
                Priority = priority;
                Kind = kind;
                Age = 0f;
                CreatedUtc = DateTime.UtcNow;
            }

            public string Badge;
            public string Title;
            public string Subtitle;
            public int Priority;
            public PopupKind Kind;
            public float Age;
            public DateTime CreatedUtc;

            public float TotalDuration => TIn + THold + TOut;
        }
    }
}
