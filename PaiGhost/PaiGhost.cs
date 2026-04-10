// ============================================================
// PaiGhost.cs
// © Copyright Created by PAIMEI 2026 | PaiGhost v1.5
// ============================================================
// Vereinfachter Multi-Timeframe Ghost Profile Indikator.
// Basiert auf PaiVolumeGhost, optimiert für das tägliche Trading:
//
//  • Eine Profilfarbe für alle GPs (optional: Transparenz pro GP)
//  • Bid/Ask: eine Farbpalette für alle Profile
//  • Heatmap: global über alle Profile (gemeinsamer MaxVol)
//  • Optische Trennung der Profile durch Labels (GP1POC, GP2VAH…)
//  • Naked POC + Mini-HUD
// ============================================================

using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.ComponentModel.DataAnnotations;
using System.Drawing;
using System.Linq;
using System.Windows.Media;
using ATAS.Indicators;
using OFT.Rendering.Context;
using OFT.Rendering.Tools;

namespace ATAS.Indicators
{
    [DisplayName("PaiGhost")]
    [Category("PaiMei")]
    [Description("© Copyright Created by PAIMEI 2026 | PaiGhost v1.5")]
    public class PaiGhost : Indicator
    {
        // ════════════════════════════════════════════════════════════
        //  Enums
        // ════════════════════════════════════════════════════════════

        public enum ProfileTf
        {
            M1=1, M3=3, M5=5, M10=10, M15=15, M30=30,
            H1=60, H2=120, H4=240, D1=1440
        }

        // ════════════════════════════════════════════════════════════
        //  Interne Typen
        // ════════════════════════════════════════════════════════════

        private class ProfileData
        {
            public readonly Dictionary<decimal, decimal> Ask   = new();
            public readonly Dictionary<decimal, decimal> Bid   = new();
            public readonly Dictionary<decimal, decimal> Total = new();
            public decimal PocPrice = decimal.MinValue;
            public decimal VahPrice = decimal.MinValue;
            public decimal ValPrice = decimal.MinValue;
            public decimal MaxVol   = 0;
            public int     StartBar = -1;
            public DateTime PeriodStart;
            public int HighLeftBar = -1, LowLeftBar = -1, PocLeftBar = -1;
            public void Clear() {
                Ask.Clear(); Bid.Clear(); Total.Clear();
                PocPrice = VahPrice = ValPrice = decimal.MinValue;
                MaxVol = 0; StartBar = -1;
                PeriodStart = DateTime.MinValue;
                HighLeftBar = LowLeftBar = PocLeftBar = -1;
            }
            public bool IsEmpty => Total.Count == 0;
        }

        private class TimeBucket
        {
            public DateTime PeriodStart;
            public int      FirstBar = -1;
            public readonly Dictionary<decimal, decimal> Ask   = new();
            public readonly Dictionary<decimal, decimal> Bid   = new();
            public readonly Dictionary<decimal, decimal> Total = new();
        }

        public enum HeatmapStyle
        {
            Classic  = 0,   // Blau → Grün → Gelb → Rot
            Warm     = 1,   // Schwarz → Dunkelrot → Orange → Weiß
            Cool     = 2,   // Schwarz → Dunkelblau → Cyan → Weiß
        }

        // ════════════════════════════════════════════════════════════
        //  SETTINGS – 1. Profil
        // ════════════════════════════════════════════════════════════

        [Display(Name = "Profile Timeframe",          GroupName = "1. Profil", Order = 1)]
        public ProfileTf ProfileTimeframe {
            get => _profileTimeframe;
            set { _profileTimeframe = value; try { RecalculateValues(); } catch { } }
        }
        private ProfileTf _profileTimeframe = ProfileTf.M15;

        [Display(Name = "Anzahl Ghost Profile (1-3)", GroupName = "1. Profil", Order = 2)]
        [Range(1, 3)]
        public int GhostCount {
            get => _ghostCount;
            set { _ghostCount = Math.Clamp(value, 1, 3); try { RecalculateValues(); } catch { } }
        }
        private int _ghostCount = 2;

        [Display(Name = "Profile Breite (%)",         GroupName = "1. Profil", Order = 3)]
        [Range(10, 200)]
        public int WidthFactor { get; set; } = 100;

        [Display(Name = "Label Schriftgröße",          GroupName = "1. Profil", Order = 4)]
        [Range(6, 20)]
        public int LabelFontSize { get; set; } = 9;

        [Display(Name = "Show GP1",                   GroupName = "1. Profil", Order = 5)]
        public bool ShowGp1 { get; set; } = true;

        [Display(Name = "Show GP2",                   GroupName = "1. Profil", Order = 6)]
        public bool ShowGp2 { get; set; } = true;

        [Display(Name = "Show GP3",                   GroupName = "1. Profil", Order = 7)]
        public bool ShowGp3 { get; set; } = true;

        [Display(Name = "Profil-Balken anzeigen",
                 Description = "Alle Ghost Profile Balken ein-/ausblenden.\n" +
                               "Labels, POC/VAH/VAL Linien und HUD bleiben sichtbar.",
                 GroupName = "1. Profil", Order = 8)]
        public bool ShowBars { get; set; } = true;

        // ════════════════════════════════════════════════════════════
        //  SETTINGS – 2. Farbe & Transparenz
        // ════════════════════════════════════════════════════════════

        [Display(Name = "Profilfarbe (alle GPs)",
                 Description = "Farbe der Ghost Profile Balken. " +
                               "Der Alpha-Wert im Farbpicker wird mit Alpha1/2/3 kombiniert.",
                 GroupName = "2. Farbe", Order = 1)]
        public System.Windows.Media.Color ProfileColor {
            get => _profileColor;
            set { _profileColor = value; }
        }
        private System.Windows.Media.Color _profileColor = System.Windows.Media.Colors.DodgerBlue;

        [Display(Name = "HUD Farbe",
                 Description = "Separate Farbe für das Mini-HUD Display. " +
                               "Unabhängig von der Profilfarbe — bleibt immer gut lesbar.",
                 GroupName = "2. Farbe", Order = 2)]
        public System.Windows.Media.Color HudColor {
            get => _hudColor;
            set { _hudColor = value; }
        }
        private System.Windows.Media.Color _hudColor = System.Windows.Media.Colors.Cyan;

        [Display(Name = "GP1 Transparenz (0=deckend 200=transparent)",
                 GroupName = "2. Farbe", Order = 2)]
        [Range(0, 200)]
        public int Alpha1 { get; set; } = 80;

        [Display(Name = "GP2 Transparenz",            GroupName = "2. Farbe", Order = 3)]
        [Range(0, 200)]
        public int Alpha2 { get; set; } = 130;

        [Display(Name = "GP3 Transparenz",            GroupName = "2. Farbe", Order = 4)]
        [Range(0, 200)]
        public int Alpha3 { get; set; } = 170;

        // ════════════════════════════════════════════════════════════
        //  SETTINGS – 3. Bid/Ask Split
        // ════════════════════════════════════════════════════════════

        [Display(Name = "Bid/Ask Split aktiv",
                 Description = "Teilt jeden Balken in Ask (links) und Bid (rechts). " +
                               "Gleiche Farben gelten für alle Profile.",
                 GroupName = "3. Bid/Ask Split", Order = 1)]
        public bool BidAskSplit { get; set; } = false;

        [Display(Name = "Ask Farbe (Käufer)",         GroupName = "3. Bid/Ask Split", Order = 2)]
        public System.Windows.Media.Color AskColor { get; set; } = System.Windows.Media.Colors.DodgerBlue;

        [Display(Name = "Bid Farbe (Verkäufer)",      GroupName = "3. Bid/Ask Split", Order = 3)]
        public System.Windows.Media.Color BidColor { get; set; } = System.Windows.Media.Colors.OrangeRed;

        // ════════════════════════════════════════════════════════════
        //  SETTINGS – 4. Heatmap
        // ════════════════════════════════════════════════════════════

        [Display(Name = "Heatmap aktiv (wenn Bid/Ask AUS)",
                 Description = "Globale Heatmap: Farb-Skala basiert auf dem MaxVol " +
                               "aller aktiven Profile zusammen.",
                 GroupName = "4. Heatmap", Order = 1)]
        public bool UseHeatmap { get; set; } = false;

        [Display(Name = "Heatmap Farbschema",
                 Description = "Classic  = Blau → Grün → Gelb → Rot\n" +
                               "Warm     = Schwarz → Dunkelrot → Orange → Weiß\n" +
                               "Cool     = Schwarz → Dunkelblau → Cyan → Weiß",
                 GroupName = "4. Heatmap", Order = 2)]
        public HeatmapStyle HeatmapMode { get; set; } = HeatmapStyle.Classic;

        // ════════════════════════════════════════════════════════════
        //  SETTINGS – 5. POC
        // ════════════════════════════════════════════════════════════

        [Display(Name = "POC anzeigen",               GroupName = "5. POC", Order = 1)]
        public bool ShowPoc { get; set; } = true;

        [Display(Name = "POC Liniendicke",            GroupName = "5. POC", Order = 2)]
        [Range(1, 5)]
        public int PocLineWidth { get; set; } = 2;

        // ════════════════════════════════════════════════════════════
        //  SETTINGS – 5b. GP Farben (je eine Farbe pro Profil)
        // ════════════════════════════════════════════════════════════

        [Display(Name = "GP1 Farbe (POC/VAH/VAL/High/Low)",
                 GroupName = "5b. GP Farben", Order = 1)]
        public System.Windows.Media.Color Gp1Color { get; set; }
            = System.Windows.Media.Colors.Yellow;

        [Display(Name = "GP2 Farbe",
                 GroupName = "5b. GP Farben", Order = 2)]
        public System.Windows.Media.Color Gp2Color { get; set; }
            = System.Windows.Media.Colors.DodgerBlue;

        [Display(Name = "GP3 Farbe",
                 GroupName = "5b. GP Farben", Order = 3)]
        public System.Windows.Media.Color Gp3Color { get; set; }
            = System.Windows.Media.Colors.MediumPurple;

        // ════════════════════════════════════════════════════════════
        //  SETTINGS – 6. Naked POC
        // ════════════════════════════════════════════════════════════

        [Display(Name = "Naked POC anzeigen",         GroupName = "6. Naked POC", Order = 1)]
        public bool ShowNakedPoc { get; set; } = true;

        [Display(Name = "Naked POC Farbe",            GroupName = "6. Naked POC", Order = 2)]
        public System.Windows.Media.Color NakedPocColor { get; set; } = System.Windows.Media.Colors.Magenta;

        [Display(Name = "Naked POC Liniendicke",      GroupName = "6. Naked POC", Order = 3)]
        [Range(1, 5)]
        public int NakedPocLineWidth { get; set; } = 1;

        [Display(Name = "Max. Naked POCs",            GroupName = "6. Naked POC", Order = 4)]
        [Range(1, 20)]
        public int MaxNakedPocs { get; set; } = 5;

        // ════════════════════════════════════════════════════════════
        //  SETTINGS – 7. Value Area
        // ════════════════════════════════════════════════════════════

        [Display(Name = "VAH / VAL anzeigen",         GroupName = "7. Value Area", Order = 1)]
        public bool ShowVa { get; set; } = true;

        [Display(Name = "Value Area %",               GroupName = "7. Value Area", Order = 2)]
        [Range(50, 95)]
        public int ValueAreaPct { get; set; } = 70;

        [Display(Name = "VAH/VAL Liniendicke",        GroupName = "7. Value Area", Order = 5)]
        [Range(1, 5)]
        public int VaLineWidth { get; set; } = 1;

        [Display(Name = "Profile High/Low anzeigen",  GroupName = "7. Value Area", Order = 6)]
        public bool ShowProfileBounds { get; set; } = true;

        // ════════════════════════════════════════════════════════════
        //  SETTINGS – 8. Mini-HUD
        // ════════════════════════════════════════════════════════════

        [Display(Name = "Mini-HUD anzeigen",          GroupName = "8. Mini-HUD", Order = 1)]
        public bool ShowHud { get; set; } = true;

        [Display(Name = "HUD Y-Abstand von oben (px)",GroupName = "8. Mini-HUD", Order = 2)]
        [Range(0, 500)]
        public int HudYOffset { get; set; } = 60;

        // ════════════════════════════════════════════════════════════
        //  Fields
        // ════════════════════════════════════════════════════════════

        private decimal _tickSize  = 0.25m;
        private int     _tfMinutes = 15;

        private readonly List<TimeBucket> _completedBuckets = new();
        private TimeBucket?               _currentBucket    = null;

        private readonly ProfileData _gp1 = new();
        private readonly ProfileData _gp2 = new();
        private readonly ProfileData _gp3 = new();

        private readonly List<decimal> _nakedPocs    = new();
        private decimal                _lastNakedPoc = decimal.MinValue;

        // ════════════════════════════════════════════════════════════
        //  Constructor
        // ════════════════════════════════════════════════════════════

        public PaiGhost()
        {
            EnableCustomDrawing = true;
            SubscribeToDrawingEvents(DrawingLayouts.Final);
            DenyToChangePanel = true;
        }

        // ════════════════════════════════════════════════════════════
        //  Period Start Helper
        // ════════════════════════════════════════════════════════════

        private DateTime GetPeriodStart(DateTime t)
        {
            _tfMinutes = (int)_profileTimeframe;
            if (_tfMinutes >= 1440) return t.Date;
            if (_tfMinutes >= 60) {
                int hours = _tfMinutes / 60;
                return new DateTime(t.Year, t.Month, t.Day, (t.Hour / hours) * hours, 0, 0);
            }
            int slot = (t.Hour * 60 + t.Minute) / _tfMinutes;
            int startMin = slot * _tfMinutes;
            return new DateTime(t.Year, t.Month, t.Day, startMin / 60, startMin % 60, 0);
        }

        // ════════════════════════════════════════════════════════════
        //  OnCalculate
        // ════════════════════════════════════════════════════════════

        protected override void OnCalculate(int bar, decimal value)
        {
            if (bar == 0) {
                _completedBuckets.Clear();
                _currentBucket = null;
                _gp1.Clear(); _gp2.Clear(); _gp3.Clear();
                _nakedPocs.Clear();
                _lastNakedPoc = decimal.MinValue;
                if (InstrumentInfo != null && InstrumentInfo.TickSize > 0)
                    _tickSize = (decimal)InstrumentInfo.TickSize;
            }

            var c           = GetCandle(bar);
            var localTime   = DateTime.SpecifyKind(c.Time, DateTimeKind.Utc).ToLocalTime();
            var periodStart = GetPeriodStart(localTime);

            if (_currentBucket == null || _currentBucket.PeriodStart != periodStart) {
                if (_currentBucket != null) _completedBuckets.Add(_currentBucket);
                _currentBucket = new TimeBucket { PeriodStart = periodStart, FirstBar = bar };
            }
            AddBarToBucket(_currentBucket, c);

            if (bar != CurrentBar - 1) return;

            int n = _completedBuckets.Count;
            if (n < 1) return;

            BuildGp(_gp1, _completedBuckets[n - 1], bar);
            if (n >= 2 && _ghostCount >= 2) BuildGp(_gp2, _completedBuckets[n - 2], bar);
            else _gp2.Clear();
            if (n >= 3 && _ghostCount >= 3) BuildGp(_gp3, _completedBuckets[n - 3], bar);
            else _gp3.Clear();

            // Naked POC tracking
            if (_gp1.PocPrice != decimal.MinValue && _gp1.PocPrice != _lastNakedPoc) {
                if (!_nakedPocs.Contains(_gp1.PocPrice)) _nakedPocs.Add(_gp1.PocPrice);
                _lastNakedPoc = _gp1.PocPrice;
            }
            _nakedPocs.RemoveAll(p => p >= c.Low && p <= c.High);
            while (_nakedPocs.Count > MaxNakedPocs) _nakedPocs.RemoveAt(0);
        }

        // ════════════════════════════════════════════════════════════
        //  AddBarToBucket
        // ════════════════════════════════════════════════════════════

        private void AddBarToBucket(TimeBucket bucket, IndicatorCandle c)
        {
            for (decimal p = c.Low; p <= c.High; p += _tickSize) {
                var info = c.GetPriceVolumeInfo(p);
                if (info == null) continue;
                decimal ask = info.Ask, bid = info.Bid;
                decimal tot = ask + bid > 0 ? ask + bid : info.Volume;
                Accumulate(bucket.Ask, p, ask);
                Accumulate(bucket.Bid, p, bid);
                Accumulate(bucket.Total, p, tot);
            }
        }

        private static void Accumulate(Dictionary<decimal, decimal> d, decimal key, decimal val)
        {
            if (!d.TryGetValue(key, out var ex)) d[key] = val;
            else d[key] = ex + val;
        }

        // ════════════════════════════════════════════════════════════
        //  BuildGp
        // ════════════════════════════════════════════════════════════

        private void BuildGp(ProfileData gp, TimeBucket bucket, int lastBar)
        {
            gp.Clear();
            foreach (var kv in bucket.Ask)   gp.Ask[kv.Key]   = kv.Value;
            foreach (var kv in bucket.Bid)   gp.Bid[kv.Key]   = kv.Value;
            foreach (var kv in bucket.Total) gp.Total[kv.Key] = kv.Value;

            foreach (var kv in gp.Total)
                if (kv.Value > gp.MaxVol) { gp.MaxVol = kv.Value; gp.PocPrice = kv.Key; }

            CalcVa(gp);
            gp.StartBar    = _currentBucket?.FirstBar ?? lastBar;
            gp.PeriodStart = bucket.PeriodStart;

            if (gp.StartBar > 0) {
                decimal high = gp.Total.Count > 0 ? gp.Total.Keys.Max() : decimal.MinValue;
                decimal low  = gp.Total.Count > 0 ? gp.Total.Keys.Min() : decimal.MaxValue;
                decimal poc  = gp.PocPrice;
                for (int b = gp.StartBar - 1; b >= 0; b--) {
                    var c = GetCandle(b);
                    if (gp.HighLeftBar == -1 && high != decimal.MinValue && c.High >= high && c.Low <= high) gp.HighLeftBar = b;
                    if (gp.LowLeftBar  == -1 && low  != decimal.MaxValue && c.High >= low  && c.Low <= low)  gp.LowLeftBar  = b;
                    if (gp.PocLeftBar  == -1 && poc  != decimal.MinValue && c.High >= poc  && c.Low <= poc)  gp.PocLeftBar  = b;
                    if (gp.HighLeftBar >= 0 && gp.LowLeftBar >= 0 && gp.PocLeftBar >= 0) break;
                    if (gp.StartBar - b > 500) break;
                }
            }
        }

        // ════════════════════════════════════════════════════════════
        //  CalcVa
        // ════════════════════════════════════════════════════════════

        private void CalcVa(ProfileData p)
        {
            if (p.Total.Count == 0 || p.PocPrice == decimal.MinValue) return;
            decimal totalVol  = p.Total.Values.Sum();
            decimal targetVol = totalVol * ValueAreaPct / 100m;
            decimal vaVol     = p.Total.TryGetValue(p.PocPrice, out var pv) ? pv : 0;
            decimal vah = p.PocPrice, val = p.PocPrice;
            decimal up = p.PocPrice + _tickSize, dn = p.PocPrice - _tickSize;
            decimal max = p.Total.Keys.Max(), min = p.Total.Keys.Min();
            while (vaVol < targetVol) {
                decimal vu = up <= max && p.Total.TryGetValue(up, out var u) ? u : 0;
                decimal vd = dn >= min && p.Total.TryGetValue(dn, out var d) ? d : 0;
                bool canUp = up <= max, canDn = dn >= min;
                if (!canUp && !canDn) break;
                if (canUp && (!canDn || vu >= vd)) { vaVol += vu; vah = up; up += _tickSize; }
                else                               { vaVol += vd; val = dn; dn -= _tickSize; }
            }
            p.VahPrice = vah;
            p.ValPrice  = val;
        }

        // ════════════════════════════════════════════════════════════
        //  GetChartTfMinutes
        // ════════════════════════════════════════════════════════════

        private int GetChartTfMinutes()
        {
            try {
                if (ChartInfo?.TimeFrame != null &&
                    int.TryParse(ChartInfo.TimeFrame.ToString(), out int tf))
                    return tf;
            } catch { }
            return 1;
        }

        // ════════════════════════════════════════════════════════════
        //  OnRender
        // ════════════════════════════════════════════════════════════

        protected override void OnRender(RenderContext context, DrawingLayouts layout)
        {
            if (ChartInfo is null) return;
            int lastBar = CurrentBar - 1;
            if (lastBar < 0) return;

            int xAnchor = _currentBucket?.FirstBar >= 0
                ? ChartInfo.GetXByBar(_currentBucket.FirstBar)
                : ChartInfo.GetXByBar(lastBar);

            int barPxWidth;
            try { barPxWidth = (int)ChartInfo.PriceChartContainer.BarsWidth; }
            catch { barPxWidth = 6; }
            if (barPxWidth <= 0) barPxWidth = 6;

            int chartTfMin    = GetChartTfMinutes();
            int barsPerPeriod = chartTfMin > 0 ? Math.Max(1, _tfMinutes / chartTfMin) : 1;
            int maxBarWidth   = Math.Max(20, (int)(barsPerPeriod * barPxWidth * WidthFactor / 100.0));

            var font   = new RenderFont("Arial", LabelFontSize);
            var region = ChartInfo.Region;

            // ── Globaler MaxVol für Heatmap ───────────────────────────────────────────
            decimal globalMaxVol = 0;
            if (UseHeatmap && !BidAskSplit) {
                if (!_gp1.IsEmpty) globalMaxVol = Math.Max(globalMaxVol, _gp1.MaxVol);
                if (!_gp2.IsEmpty) globalMaxVol = Math.Max(globalMaxVol, _gp2.MaxVol);
                if (!_gp3.IsEmpty) globalMaxVol = Math.Max(globalMaxVol, _gp3.MaxVol);
            }

            // ── FINAL: Balken zuerst, dann Linien/Labels darüber ─────────────────────
            if (layout != DrawingLayouts.Final) return;

            // 1. Balken (GP3 → GP2 → GP1)
            if (ShowBars) {
                if (_ghostCount >= 3 && ShowGp3 && !_gp3.IsEmpty)
                    RenderBars(context, _gp3, xAnchor, maxBarWidth, Alpha3, globalMaxVol);
                if (_ghostCount >= 2 && ShowGp2 && !_gp2.IsEmpty)
                    RenderBars(context, _gp2, xAnchor, maxBarWidth, Alpha2, globalMaxVol);
                if (ShowGp1 && !_gp1.IsEmpty)
                    RenderBars(context, _gp1, xAnchor, maxBarWidth, Alpha1, globalMaxVol);
            }

            // 2. Linien + Labels
            if (_ghostCount >= 3 && ShowGp3 && !_gp3.IsEmpty)
                RenderLines(context, font, _gp3, xAnchor, maxBarWidth, "GP3", Gp3Color);
            if (_ghostCount >= 2 && ShowGp2 && !_gp2.IsEmpty)
                RenderLines(context, font, _gp2, xAnchor, maxBarWidth, "GP2", Gp2Color);
            if (ShowGp1 && !_gp1.IsEmpty)
                RenderLines(context, font, _gp1, xAnchor, maxBarWidth, "GP1", Gp1Color);

            // ── Naked POCs ────────────────────────────────────────────────────────────
            if (ShowNakedPoc) {
                var nakedPen = new RenderPen(ToDrawingColor(NakedPocColor), NakedPocLineWidth)
                    { DashStyle = System.Drawing.Drawing2D.DashStyle.Dot };
                foreach (var np in _nakedPocs) {
                    int y = ChartInfo.GetYByPrice(np, false);
                    if (y < region.Top || y > region.Bottom) continue;
                    context.DrawLine(nakedPen, region.Left, y, region.Right, y);
                    DrawLabel(context, font, NakedPocColor,
                        $"nPOC  {np:F2}", xAnchor + maxBarWidth + 4, y);
                }
            }

            // ── Mini-HUD direkt über dem Profil-Start ────────────────────────────────
            if (ShowHud) {
                string tfLabel = _tfMinutes >= 1440 ? "D1"
                    : _tfMinutes >= 60 ? $"H{_tfMinutes/60}"
                    : $"M{_tfMinutes}";

                // HUD beginnt bei xAnchor, Y = konfigurierbarer Offset vom oberen Chartrand
                int hx = xAnchor;
                int hy = region.Top + HudYOffset;

                void HudLine(string txt, System.Windows.Media.Color col) {
                    var sz = context.MeasureString(txt, font);
                    context.FillRectangle(System.Drawing.Color.FromArgb(200, 10, 10, 20),
                        new System.Drawing.Rectangle(hx - 2, hy - 1, (int)sz.Width + 4, (int)sz.Height + 2));
                    context.DrawString(txt, font, ToDrawingColor(col), hx, hy);
                    hy += (int)sz.Height + 3;
                }

                // Volumen formatieren: ab 1000 als K, ab 1Mio als M
                string FmtVol(decimal v) =>
                    v >= 1_000_000m ? $"{v/1_000_000m:F2}M"
                    : v >= 1_000m   ? $"{v/1_000m:F1}K"
                    : $"{v:F0}";

                decimal gp1Vol = _gp1.Total.Values.Sum();
                decimal gp2Vol = _gp2.Total.Values.Sum();
                decimal gp3Vol = _gp3.Total.Values.Sum();

                HudLine($"PaiGhost  [{tfLabel}]", System.Windows.Media.Colors.White);
                if (!_gp1.IsEmpty)
                    HudLine($"GP1  POC {_gp1.PocPrice:F2}  Vol {FmtVol(gp1Vol)}", _hudColor);
                if (_ghostCount >= 2 && !_gp2.IsEmpty)
                    HudLine($"GP2  POC {_gp2.PocPrice:F2}  Vol {FmtVol(gp2Vol)}", _hudColor);
                if (_ghostCount >= 3 && !_gp3.IsEmpty)
                    HudLine($"GP3  POC {_gp3.PocPrice:F2}  Vol {FmtVol(gp3Vol)}", _hudColor);
            }

            // ── Signatur ──────────────────────────────────────────────────────────────
            try {
                var sig = ChartInfo.ChartContainer.Region;
                context.DrawString("©  Copyright Created by PAIMEI 2026  |  PaiGhost  v1.4",
                    new RenderFont("Arial", 9), System.Drawing.Color.FromArgb(187, 255, 255),
                    sig.Left + 7, sig.Bottom - 95);
            } catch {
                context.DrawString("©  Copyright Created by PAIMEI 2026  |  PaiGhost  v1.4",
                    new RenderFont("Arial", 9), System.Drawing.Color.FromArgb(187, 255, 255),
                    region.Left + 7, region.Bottom - 20);
            }
        }

        // ════════════════════════════════════════════════════════════
        //  RenderBars — nur Volumen-Balken (Historical Layout)
        // ════════════════════════════════════════════════════════════

        private void RenderBars(RenderContext context,
            ProfileData p, int xAnchor, int maxBarWidth, int alphaParam,
            decimal globalMaxVol)
        {
            if (p.IsEmpty || ChartInfo is null) return;

            var region = ChartInfo.Region;
            // Slider-Alpha (0=deckend, 200=transparent) kombiniert mit Farbpicker-Alpha
            int sliderAlpha = Math.Clamp(255 - alphaParam, 10, 255);
            int colorAlpha  = _profileColor.A;  // Alpha aus dem ATAS Farbpicker
            int alpha       = Math.Clamp((int)(sliderAlpha * colorAlpha / 255.0), 10, 255);

            var sortedPrices = p.Total.Keys.OrderBy(x => x).ToList();
            if (sortedPrices.Count == 0) return;

            decimal refMaxVol = (UseHeatmap && globalMaxVol > 0) ? globalMaxVol : p.MaxVol;
            if (refMaxVol <= 0) return;

            int tickPx = sortedPrices.Count > 1
                ? Math.Abs(ChartInfo.GetYByPrice(sortedPrices[0], false) -
                           ChartInfo.GetYByPrice(sortedPrices[1], false))
                : 2;
            if (tickPx <= 0) tickPx = 2;
            int barH = Math.Max(1, tickPx);

            foreach (decimal price in sortedPrices) {
                if (!p.Total.TryGetValue(price, out var tot)) continue;
                int barW = Math.Max(1, (int)Math.Round((double)(tot / refMaxVol) * maxBarWidth));
                int y1   = ChartInfo.GetYByPrice(price, false);
                if (y1 + barH < region.Top || y1 > region.Bottom) continue;

                if (BidAskSplit) {
                    decimal ask = p.Ask.TryGetValue(price, out var av) ? av : 0;
                    decimal bid = p.Bid.TryGetValue(price, out var bv) ? bv : 0;
                    decimal totab = ask + bid > 0 ? ask + bid : tot;
                    int askW = totab > 0 ? Math.Max(1, (int)(barW * ask / totab)) : barW / 2;
                    int bidW = Math.Max(1, barW - askW);
                    context.FillRectangle(System.Drawing.Color.FromArgb(alpha, ToDrawingColor(AskColor)),
                        new System.Drawing.Rectangle(xAnchor, y1, askW, barH));
                    context.FillRectangle(System.Drawing.Color.FromArgb(alpha, ToDrawingColor(BidColor)),
                        new System.Drawing.Rectangle(xAnchor + askW, y1, bidW, barH));
                } else if (UseHeatmap) {
                    double ratio = refMaxVol > 0 ? (double)(tot / refMaxVol) : 0;
                    context.FillRectangle(GetHeatmapColor(ratio, alpha),
                        new System.Drawing.Rectangle(xAnchor, y1, barW, barH));
                } else {
                    context.FillRectangle(
                        System.Drawing.Color.FromArgb(alpha, _profileColor.R, _profileColor.G, _profileColor.B),
                        new System.Drawing.Rectangle(xAnchor, y1, barW, barH));
                }
            }
        }

        // ════════════════════════════════════════════════════════════
        //  RenderLines — POC, VAH, VAL, High/Low (Final Layout)
        // ════════════════════════════════════════════════════════════

        private void RenderLines(RenderContext context, RenderFont font,
            ProfileData p, int xAnchor, int maxBarWidth, string gpTag,
            System.Windows.Media.Color gpColor)
        {
            if (p.IsEmpty || ChartInfo is null) return;
            var region = ChartInfo.Region;

            // POC
            if (ShowPoc && p.PocPrice != decimal.MinValue) {
                int y   = ChartInfo.GetYByPrice(p.PocPrice, false);
                if (y >= region.Top && y <= region.Bottom) {
                    var pen = new RenderPen(ToDrawingColor(gpColor), PocLineWidth)
                        { DashStyle = System.Drawing.Drawing2D.DashStyle.Dash };
                    context.DrawLine(pen, xAnchor, y, xAnchor + maxBarWidth, y);
                    DrawLabel(context, font, gpColor, $"{gpTag}POC  {p.PocPrice:F2}", xAnchor + maxBarWidth + 4, y);
                    if (p.PocLeftBar >= 0)
                        context.DrawLine(pen, ChartInfo.GetXByBar(p.PocLeftBar), y, xAnchor, y);
                }
            }

            // VAH
            if (ShowVa && p.VahPrice != decimal.MinValue) {
                int y   = ChartInfo.GetYByPrice(p.VahPrice, false);
                if (y >= region.Top && y <= region.Bottom) {
                    var pen = new RenderPen(ToDrawingColor(gpColor), VaLineWidth)
                        { DashStyle = System.Drawing.Drawing2D.DashStyle.Dash };
                    context.DrawLine(pen, xAnchor, y, xAnchor + maxBarWidth, y);
                    DrawLabel(context, font, gpColor, $"{gpTag}VAH  {p.VahPrice:F2}", xAnchor + maxBarWidth + 4, y);
                }
            }

            // VAL
            if (ShowVa && p.ValPrice != decimal.MinValue) {
                int y   = ChartInfo.GetYByPrice(p.ValPrice, false);
                if (y >= region.Top && y <= region.Bottom) {
                    var pen = new RenderPen(ToDrawingColor(gpColor), VaLineWidth)
                        { DashStyle = System.Drawing.Drawing2D.DashStyle.Dash };
                    context.DrawLine(pen, xAnchor, y, xAnchor + maxBarWidth, y);
                    DrawLabel(context, font, gpColor, $"{gpTag}VAL  {p.ValPrice:F2}", xAnchor + maxBarWidth + 4, y);
                }
            }

            // Profile High / Low
            if (ShowProfileBounds && p.Total.Count > 0) {
                decimal high = p.Total.Keys.Max();
                decimal low  = p.Total.Keys.Min();
                var boundPen = new RenderPen(
                    System.Drawing.Color.FromArgb(160, ToDrawingColor(gpColor)), 1)
                    { DashStyle = System.Drawing.Drawing2D.DashStyle.Dash };

                if (p.Total.TryGetValue(high, out var hv) && p.MaxVol > 0) {
                    int hw = Math.Max(1, (int)Math.Round((double)(hv / p.MaxVol) * maxBarWidth));
                    int y  = ChartInfo.GetYByPrice(high, false);
                    if (y >= region.Top && y <= region.Bottom) {
                        context.DrawLine(boundPen, xAnchor + hw, y, xAnchor + maxBarWidth, y);
                        DrawLabel(context, font, gpColor, $"{gpTag}High  {high:F2}", xAnchor + maxBarWidth + 4, y);
                        if (p.HighLeftBar >= 0)
                            context.DrawLine(boundPen, ChartInfo.GetXByBar(p.HighLeftBar), y, xAnchor, y);
                    }
                }
                if (p.Total.TryGetValue(low, out var lv) && p.MaxVol > 0) {
                    int lw = Math.Max(1, (int)Math.Round((double)(lv / p.MaxVol) * maxBarWidth));
                    int y  = ChartInfo.GetYByPrice(low, false);
                    if (y >= region.Top && y <= region.Bottom) {
                        context.DrawLine(boundPen, xAnchor + lw, y, xAnchor + maxBarWidth, y);
                        DrawLabel(context, font, gpColor, $"{gpTag}Low  {low:F2}", xAnchor + maxBarWidth + 4, y);
                        if (p.LowLeftBar >= 0)
                            context.DrawLine(boundPen, ChartInfo.GetXByBar(p.LowLeftBar), y, xAnchor, y);
                    }
                }
            }
        }

        // ════════════════════════════════════════════════════════════
        //  Helpers
        // ════════════════════════════════════════════════════════════

        private System.Drawing.Color GetHeatmapColor(double ratio, int alpha)
        {
            ratio = Math.Clamp(ratio, 0.0, 1.0);
            int r, g, b;
            switch (HeatmapMode)
            {
                case HeatmapStyle.Warm:
                    // Schwarz → Dunkelrot → Orange → Gelb → Weiß
                    if (ratio < 0.25)      { double t=ratio/0.25;        r=(int)(160*t); g=0;             b=0; }
                    else if (ratio < 0.50) { double t=(ratio-0.25)/0.25; r=(int)(160+95*t); g=(int)(80*t); b=0; }
                    else if (ratio < 0.75) { double t=(ratio-0.50)/0.25; r=255; g=(int)(80+120*t);         b=0; }
                    else                   { double t=(ratio-0.75)/0.25; r=255; g=(int)(200+55*t); b=(int)(200*t); }
                    break;

                case HeatmapStyle.Cool:
                    // Schwarz → Dunkelblau → Blau → Cyan → Weiß
                    if (ratio < 0.25)      { double t=ratio/0.25;        r=0; g=0;             b=(int)(160*t); }
                    else if (ratio < 0.50) { double t=(ratio-0.25)/0.25; r=0; g=(int)(80*t);   b=(int)(160+95*t); }
                    else if (ratio < 0.75) { double t=(ratio-0.50)/0.25; r=0; g=(int)(80+120*t); b=255; }
                    else                   { double t=(ratio-0.75)/0.25; r=(int)(200*t); g=255; b=255; }
                    break;

                default: // Classic: Blau → Grün → Gelb → Rot
                    if (ratio < 0.33)      { double t=ratio/0.33;        r=0;             g=(int)(255*t);     b=(int)(255*(1-t)); }
                    else if (ratio < 0.66) { double t=(ratio-0.33)/0.33; r=(int)(255*t);  g=255;              b=0; }
                    else                   { double t=(ratio-0.66)/0.34; r=255;           g=(int)(255*(1-t)); b=0; }
                    break;
            }
            return System.Drawing.Color.FromArgb(alpha, r, g, b);
        }

        private static System.Drawing.Color ToDrawingColor(System.Windows.Media.Color c)
            => System.Drawing.Color.FromArgb(c.A, c.R, c.G, c.B);

        private static System.Drawing.Color ToDrawingColor(System.Drawing.Color c, int alpha)
            => System.Drawing.Color.FromArgb(alpha, c.R, c.G, c.B);

        private void DrawLabel(RenderContext context, RenderFont font,
            System.Windows.Media.Color color, string label, int lx, int ly)
        {
            if (ChartInfo is null) return;
            var sz = context.MeasureString(label, font);
            ly -= (int)sz.Height / 2;
            context.FillRectangle(System.Drawing.Color.FromArgb(170, 10, 10, 10),
                new System.Drawing.Rectangle(lx - 2, ly - 1, (int)sz.Width + 4, (int)sz.Height + 2));
            context.DrawString(label, font, ToDrawingColor(color), lx, ly);
        }
    }
}
