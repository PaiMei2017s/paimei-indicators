// ============================================================
// PaiVolumeGhost.cs
// © Copyright Created by PAIMEI 2026 | Pai Volume Ghost v3.9
// ============================================================
// v3.0: Multi-Timeframe Profile (Zeit-basierte Buckets)
//       Funktioniert auf jedem Chart-TF solange Chart-Bars
//       <= Profil-Timeframe sind (z.B. M1/M5 Chart → M15 Profile)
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
    [DisplayName("Pai Volume Ghost")]
    [Category("PaiMei")]
    [Description("© Copyright Created by PAIMEI 2026 | Pai Volume Ghost v3.9")]
    public class PaiVolumeGhost : Indicator
    {
        // ── Profil Timeframe ─────────────────────────────────────────────────────────

        public enum ProfileTf
        {
            M1   = 1,
            M3   = 3,
            M5   = 5,
            M10  = 10,
            M15  = 15,
            M30  = 30,
            H1   = 60,
            H2   = 120,
            H4   = 240,
            D1   = 1440
        }

        [Display(Name = "Profile Timeframe", GroupName = "Profile Timeframe", Order = 1)]
        public ProfileTf ProfileTimeframe
        {
            get => _profileTimeframe;
            set
            {
                _profileTimeframe = value;
                try { RecalculateValues(); } catch { }
            }
        }
        private ProfileTf _profileTimeframe = ProfileTf.M15;

        [Display(Name = "Number of Ghost Profiles (1-3)", GroupName = "Profile Timeframe", Order = 2)]
        [Range(1, 3)]
        public int GhostCount
        {
            get => _ghostCount;
            set { _ghostCount = value; try { RecalculateValues(); } catch { } }
        }
        private int _ghostCount = 2;

        [Display(Name = "Profile Width Factor (%)", GroupName = "Profile Timeframe", Order = 3)]
        [Range(10, 200)]
        public int WidthFactor { get; set; } = 100;

        [Display(Name = "Label Font Size", GroupName = "Profile Timeframe", Order = 4)]
        [Range(6, 20)]
        public int LabelFontSize { get; set; } = 9;

        // ── Mini-HUD ─────────────────────────────────────────────────────────────────

        [Display(Name = "Show Mini-HUD", GroupName = "Mini-HUD", Order = 5)]
        public bool ShowHud { get; set; } = true;

        [Display(Name = "HUD Y-Offset from top (px)", GroupName = "Mini-HUD", Order = 6)]
        [Range(0, 500)]
        public int HudYOffset { get; set; } = 60;

        [Display(Name = "Timeframe Title Color", GroupName = "Mini-HUD", Order = 7)]
        public System.Windows.Media.Color HudTitleColor { get; set; } = System.Windows.Media.Colors.White;

        // ── GP Colors ────────────────────────────────────────────────────────────────

        [Display(Name = "GP1 Color (POC / VAH / VAL / HUD)", GroupName = "GP Colors", Order = 20)]
        public System.Windows.Media.Color Gp1Color { get; set; } = System.Windows.Media.Colors.Yellow;

        [Display(Name = "GP2 Color (POC / VAH / VAL / HUD)", GroupName = "GP Colors", Order = 21)]
        public System.Windows.Media.Color Gp2Color { get; set; } = System.Windows.Media.Colors.Orange;

        [Display(Name = "GP3 Color (POC / VAH / VAL / HUD)", GroupName = "GP Colors", Order = 22)]
        public System.Windows.Media.Color Gp3Color { get; set; } = System.Windows.Media.Colors.LightBlue;

        // ── Ghost Profile Visibility ─────────────────────────────────────────────────

        [Display(Name = "Show GP1 (previous period)", GroupName = "Ghost Profile Visibility", Order = 10)]
        public bool ShowGp1 { get; set; } = true;

        [Display(Name = "Show GP2 (2 periods back)",  GroupName = "Ghost Profile Visibility", Order = 11)]
        public bool ShowGp2 { get; set; } = true;

        [Display(Name = "Show GP3 (3 periods back)",  GroupName = "Ghost Profile Visibility", Order = 12)]
        public bool ShowGp3 { get; set; } = true;

        // ── Bid/Ask Split ────────────────────────────────────────────────────────────

        [Display(Name = "Enable Bid/Ask Split", GroupName = "Bid/Ask Split", Order = 20)]
        public bool BidAskSplit { get; set; } = true;

        [Display(Name = "Ask Color (Buyer)",    GroupName = "Bid/Ask Split", Order = 21)]
        public System.Windows.Media.Color AskColor { get; set; } = System.Windows.Media.Colors.DodgerBlue;

        [Display(Name = "Bid Color (Seller)",   GroupName = "Bid/Ask Split", Order = 22)]
        public System.Windows.Media.Color BidColor { get; set; } = System.Windows.Media.Colors.OrangeRed;

        // ── Heatmap ──────────────────────────────────────────────────────────────────

        [Display(Name = "Enable Heatmap (when Bid/Ask OFF)", GroupName = "Heatmap", Order = 30)]
        public bool UseHeatmap { get; set; } = true;

        // ── POC ─────────────────────────────────────────────────────────────────────

        [Display(Name = "Show POC",      GroupName = "POC", Order = 40)]
        public bool ShowPoc { get; set; } = true;

        [Display(Name = "POC Line Width", GroupName = "POC", Order = 41)]
        [Range(1, 5)]
        public int PocLineWidth { get; set; } = 2;

        [Display(Name = "POC Color",     GroupName = "POC", Order = 42)]
        public System.Windows.Media.Color PocColor { get; set; } = System.Windows.Media.Colors.Yellow;

        // ── Naked POC ────────────────────────────────────────────────────────────────

        [Display(Name = "Show Naked POC",          GroupName = "Naked POC", Order = 50)]
        public bool ShowNakedPoc { get; set; } = true;

        [Display(Name = "Naked POC Color",         GroupName = "Naked POC", Order = 51)]
        public System.Windows.Media.Color NakedPocColor { get; set; } = System.Windows.Media.Colors.Magenta;

        [Display(Name = "Naked POC Line Width",    GroupName = "Naked POC", Order = 52)]
        [Range(1, 5)]
        public int NakedPocLineWidth { get; set; } = 1;

        [Display(Name = "Max Naked POCs to show",  GroupName = "Naked POC", Order = 53)]
        [Range(1, 20)]
        public int MaxNakedPocs { get; set; } = 5;

        // ── Value Area ───────────────────────────────────────────────────────────────

        [Display(Name = "Show VAH / VAL",  GroupName = "Value Area", Order = 60)]
        public bool ShowVa { get; set; } = true;

        [Display(Name = "Value Area %",    GroupName = "Value Area", Order = 61)]
        [Range(50, 95)]
        public int ValueAreaPct { get; set; } = 70;

        [Display(Name = "VAH Color",       GroupName = "Value Area", Order = 62)]
        public System.Windows.Media.Color VahColor { get; set; } = System.Windows.Media.Colors.LimeGreen;

        [Display(Name = "VAL Color",       GroupName = "Value Area", Order = 63)]
        public System.Windows.Media.Color ValColor { get; set; } = System.Windows.Media.Colors.OrangeRed;

        [Display(Name = "VAH/VAL Line Width", GroupName = "Value Area", Order = 64)]
        [Range(1, 5)]
        public int VaLineWidth { get; set; } = 1;

        [Display(Name = "Show Profile High / Low lines", GroupName = "Value Area", Order = 65)]
        public bool ShowProfileBounds { get; set; } = true;

        [Display(Name = "Color Bars by VA Zone (normal mode only)", GroupName = "Value Area", Order = 66)]
        public bool ColorBarsByVaZone { get; set; } = true;

        [Display(Name = "Outside-VA Transparency Boost", GroupName = "Value Area", Order = 67)]
        [Range(0, 200)]
        public int OutsideVaAlphaBoost { get; set; } = 120;

        // ── Transparency ─────────────────────────────────────────────────────────────

        [Display(Name = "GP1 Transparency (0=opaque 200=transparent)", GroupName = "Transparency", Order = 70)]
        [Range(0, 200)]
        public int Alpha1 { get; set; } = 100;

        [Display(Name = "GP2 Transparency", GroupName = "Transparency", Order = 71)]
        [Range(0, 200)]
        public int Alpha2 { get; set; } = 150;

        [Display(Name = "GP3 Transparency", GroupName = "Transparency", Order = 72)]
        [Range(0, 200)]
        public int Alpha3 { get; set; } = 180;

        // ── Profile Data ─────────────────────────────────────────────────────────────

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
            public DateTime PeriodEnd;

            // Linker Berührungs-Bar für High, Low, POC (für Linien in die Vergangenheit)
            public int HighLeftBar = -1;
            public int LowLeftBar  = -1;
            public int PocLeftBar  = -1;

            public void Clear()
            {
                Ask.Clear(); Bid.Clear(); Total.Clear();
                PocPrice = VahPrice = ValPrice = decimal.MinValue;
                MaxVol   = 0;
                StartBar = -1;
                PeriodStart = DateTime.MinValue;
                PeriodEnd   = DateTime.MinValue;
                HighLeftBar = LowLeftBar = PocLeftBar = -1;
            }

            public bool IsEmpty => Total.Count == 0;
        }

        // ── Bucket: eine Profil-Periode ──────────────────────────────────────────────

        private class TimeBucket
        {
            public DateTime PeriodStart;
            public int      FirstBar = -1;
            public readonly Dictionary<decimal, decimal> Ask   = new();
            public readonly Dictionary<decimal, decimal> Bid   = new();
            public readonly Dictionary<decimal, decimal> Total = new();
        }

        // ── Fields ──────────────────────────────────────────────────────────────────

        private decimal _tickSize = 0.25m;
        private int     _tfMinutes = 15;

        // Vollständig abgeschlossene Buckets (älteste zuerst)
        private readonly List<TimeBucket>    _completedBuckets = new();
        // Aktuell laufender Bucket (VP2 = noch im Aufbau)
        private TimeBucket?                  _currentBucket    = null;

        private readonly ProfileData _gp1 = new();
        private readonly ProfileData _gp2 = new();
        private readonly ProfileData _gp3 = new();

        private readonly List<decimal> _nakedPocs   = new();
        private decimal                _lastNakedPoc = decimal.MinValue;

        // ── Constructor ─────────────────────────────────────────────────────────────

        public PaiVolumeGhost()
        {
            EnableCustomDrawing = true;
            SubscribeToDrawingEvents(DrawingLayouts.Final);
            DenyToChangePanel = true;
        }

        // ── Period Start Helper ──────────────────────────────────────────────────────

        private DateTime GetPeriodStart(DateTime t)
        {
            _tfMinutes = (int)_profileTimeframe;

            if (_tfMinutes >= 1440) // D1
                return t.Date;

            if (_tfMinutes >= 60) // H1, H2, H4
            {
                int hours = _tfMinutes / 60;
                return new DateTime(t.Year, t.Month, t.Day, (t.Hour / hours) * hours, 0, 0);
            }

            // M1..M30
            int slot = (t.Hour * 60 + t.Minute) / _tfMinutes;
            int startMin = slot * _tfMinutes;
            return new DateTime(t.Year, t.Month, t.Day, startMin / 60, startMin % 60, 0);
        }

        // ── OnCalculate ─────────────────────────────────────────────────────────────

        protected override void OnCalculate(int bar, decimal value)
        {
            if (bar == 0)
            {
                _completedBuckets.Clear();
                _currentBucket = null;
                _gp1.Clear(); _gp2.Clear(); _gp3.Clear();
                _nakedPocs.Clear();
                _lastNakedPoc = decimal.MinValue;

                if (InstrumentInfo != null && InstrumentInfo.TickSize > 0)
                    _tickSize = (decimal)InstrumentInfo.TickSize;
            }

            var c           = GetCandle(bar);
            // c.Time in ATAS ist UTC → in Lokalzeit (CET/CEST) umrechnen
            var localTime   = DateTime.SpecifyKind(c.Time, DateTimeKind.Utc).ToLocalTime();
            var periodStart = GetPeriodStart(localTime);

            // Neuer Bucket?
            if (_currentBucket == null || _currentBucket.PeriodStart != periodStart)
            {
                // Alten Bucket abschließen
                if (_currentBucket != null)
                    _completedBuckets.Add(_currentBucket);

                _currentBucket = new TimeBucket
                {
                    PeriodStart = periodStart,
                    FirstBar    = bar
                };
            }

            // Bar zum aktuellen Bucket hinzufügen
            AddBarToBucket(_currentBucket, c);

            // Nur am letzten Bar: GP1/GP2/GP3 aus abgeschlossenen Buckets bauen
            if (bar != CurrentBar - 1) return;

            int n = _completedBuckets.Count;
            if (n < 1) return;

            // GP1 = letzter abgeschlossener Bucket
            // GP2 = vorletzter, GP3 = vorvorvorletzter
            BuildGp(_gp1, _completedBuckets[n - 1], bar);
            if (n >= 2 && GhostCount >= 2) BuildGp(_gp2, _completedBuckets[n - 2], bar);
            else _gp2.Clear();
            if (n >= 3 && GhostCount >= 3) BuildGp(_gp3, _completedBuckets[n - 3], bar);
            else _gp3.Clear();

            // Naked POCs: GP1 POC registrieren wenn neu
            if (_gp1.PocPrice != decimal.MinValue && _gp1.PocPrice != _lastNakedPoc)
            {
                if (!_nakedPocs.Contains(_gp1.PocPrice))
                    _nakedPocs.Add(_gp1.PocPrice);
                _lastNakedPoc = _gp1.PocPrice;
            }

            // Berührt → entfernen
            _nakedPocs.RemoveAll(p => p >= c.Low && p <= c.High);
            while (_nakedPocs.Count > MaxNakedPocs)
                _nakedPocs.RemoveAt(0);
        }

        // ── AddBarToBucket ───────────────────────────────────────────────────────────

        private void AddBarToBucket(TimeBucket bucket, IndicatorCandle c)
        {
            for (decimal p = c.Low; p <= c.High; p += _tickSize)
            {
                var info = c.GetPriceVolumeInfo(p);
                if (info == null) continue;

                decimal ask = info.Ask;
                decimal bid = info.Bid;
                decimal tot = ask + bid > 0 ? ask + bid : info.Volume;

                Accumulate(bucket.Ask,   p, ask);
                Accumulate(bucket.Bid,   p, bid);
                Accumulate(bucket.Total, p, tot);
            }
        }

        private static void Accumulate(Dictionary<decimal, decimal> d, decimal key, decimal val)
        {
            if (!d.TryGetValue(key, out var existing)) d[key] = val;
            else d[key] = existing + val;
        }

        // ── BuildGp ─────────────────────────────────────────────────────────────────

        private void BuildGp(ProfileData gp, TimeBucket bucket, int lastBar)
        {
            gp.Clear();
            foreach (var kv in bucket.Ask)   gp.Ask[kv.Key]   = kv.Value;
            foreach (var kv in bucket.Bid)   gp.Bid[kv.Key]   = kv.Value;
            foreach (var kv in bucket.Total) gp.Total[kv.Key] = kv.Value;

            // POC
            foreach (var kv in gp.Total)
                if (kv.Value > gp.MaxVol) { gp.MaxVol = kv.Value; gp.PocPrice = kv.Key; }

            // VAH/VAL
            CalcVa(gp);

            // Ankerpunkt = erster Bar des aktuellen (laufenden) Buckets
            gp.StartBar    = _currentBucket?.FirstBar ?? lastBar;
            gp.PeriodStart = bucket.PeriodStart;
            gp.PeriodEnd   = bucket.PeriodStart.AddMinutes(_tfMinutes);

            // Linker Berührungs-Bar: vom Profil-Start rückwärts scannen
            if (gp.StartBar > 0)
            {
                decimal high = gp.Total.Count > 0 ? gp.Total.Keys.Max() : decimal.MinValue;
                decimal low  = gp.Total.Count > 0 ? gp.Total.Keys.Min() : decimal.MaxValue;
                decimal poc  = gp.PocPrice;

                for (int b = gp.StartBar - 1; b >= 0; b--)
                {
                    var c = GetCandle(b);
                    if (gp.HighLeftBar == -1 && high != decimal.MinValue && c.High >= high && c.Low <= high)
                        gp.HighLeftBar = b;
                    if (gp.LowLeftBar == -1 && low != decimal.MaxValue && c.High >= low && c.Low <= low)
                        gp.LowLeftBar = b;
                    if (gp.PocLeftBar == -1 && poc != decimal.MinValue && c.High >= poc && c.Low <= poc)
                        gp.PocLeftBar = b;

                    // Alle gefunden → abbrechen
                    if (gp.HighLeftBar >= 0 && gp.LowLeftBar >= 0 && gp.PocLeftBar >= 0) break;

                    // Maximal 500 Bars zurückscannen
                    if (gp.StartBar - b > 500) break;
                }
            }
        }

        // ── CalcVa ──────────────────────────────────────────────────────────────────

        private void CalcVa(ProfileData p)
        {
            if (p.Total.Count == 0 || p.PocPrice == decimal.MinValue) return;

            decimal totalVol  = p.Total.Values.Sum();
            decimal targetVol = totalVol * ValueAreaPct / 100m;
            decimal vaVol     = p.Total.TryGetValue(p.PocPrice, out var pv) ? pv : 0;
            decimal vah = p.PocPrice, val = p.PocPrice;
            decimal up  = p.PocPrice + _tickSize, dn = p.PocPrice - _tickSize;
            decimal max = p.Total.Keys.Max(), min = p.Total.Keys.Min();

            while (vaVol < targetVol)
            {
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

        // ── OnRender ────────────────────────────────────────────────────────────────

        protected override void OnRender(RenderContext context, DrawingLayouts layout)
        {
            int lastBar = CurrentBar - 1;
            if (lastBar < 0) return;

            // Ankerpunkt = erster Bar des aktuell laufenden Buckets
            int xAnchor = _currentBucket != null && _currentBucket.FirstBar >= 0
                ? ChartInfo!.GetXByBar(_currentBucket.FirstBar)
                : ChartInfo!.GetXByBar(lastBar);

            // Breite = Anzahl Chart-Bars in einer Profil-Periode × BarWidth
            int barPxWidth;
            try { barPxWidth = (int)ChartInfo!.PriceChartContainer.BarsWidth; }
            catch { barPxWidth = 0; }
            if (barPxWidth <= 0) barPxWidth = 6; // sicherer Fallback
            int chartTfMin = GetChartTfMinutes();
            int barsPerPeriod = chartTfMin > 0
                ? Math.Max(1, _tfMinutes / chartTfMin)
                : 1;
            int maxBarWidth = (int)(barsPerPeriod * barPxWidth * WidthFactor / 100.0);
            maxBarWidth = Math.Max(maxBarWidth, 20);

            var font = new RenderFont("Arial", LabelFontSize);

            // GP3 → GP2 → GP1 (GP1 vorne)
            if (GhostCount >= 3 && ShowGp3 && !_gp3.IsEmpty)
                RenderProfile(context, font, _gp3, xAnchor, maxBarWidth, Alpha3, 3, Gp3Color);
            if (GhostCount >= 2 && ShowGp2 && !_gp2.IsEmpty)
                RenderProfile(context, font, _gp2, xAnchor, maxBarWidth, Alpha2, 2, Gp2Color);
            if (ShowGp1 && !_gp1.IsEmpty)
                RenderProfile(context, font, _gp1, xAnchor, maxBarWidth, Alpha1, 1, Gp1Color);

            // Naked POCs
            if (ShowNakedPoc && _nakedPocs.Count > 0)
            {
                int xLeft  = ChartInfo!.Region.Left;
                int xRight = ChartInfo!.Region.Right;
                var pen    = new RenderPen(ToDrawingColor(NakedPocColor), NakedPocLineWidth);
                pen.DashStyle = System.Drawing.Drawing2D.DashStyle.Dash;

                foreach (var poc in _nakedPocs)
                {
                    int y = ChartInfo!.GetYByPrice(poc, false);
                    context.DrawLine(pen, xLeft, y, xRight, y);
                    DrawLabel(context, font, NakedPocColor,
                        $"Naked POC  {poc:F2}", xRight - 220, y);
                }
            }

            // ── Mini-HUD ─────────────────────────────────────────────────────────
            if (ShowHud)
            {
                string tfName = _profileTimeframe.ToString();
                int    yTop   = ChartInfo!.Region.Top + HudYOffset;
                int    hudX   = xAnchor + 4;
                int    lineH  = LabelFontSize + 10;

                // Zeile 1: Timeframe — eigene Titelfarbe
                DrawHudLine(context, font, HudTitleColor,
                    $">> {tfName} Ghost Profile", hudX, yTop);

                // Zeile 2-4: GP Zeiten — je in GP-Farbe
                if (ShowGp1 && !_gp1.IsEmpty && _gp1.PeriodStart != DateTime.MinValue)
                    DrawHudLine(context, font, Gp1Color,
                        $"GP1: {_gp1.PeriodStart:HH:mm}-{_gp1.PeriodEnd:HH:mm}",
                        hudX, yTop + lineH);

                if (GhostCount >= 2 && ShowGp2 && !_gp2.IsEmpty && _gp2.PeriodStart != DateTime.MinValue)
                    DrawHudLine(context, font, Gp2Color,
                        $"GP2: {_gp2.PeriodStart:HH:mm}-{_gp2.PeriodEnd:HH:mm}",
                        hudX, yTop + lineH * 2);

                if (GhostCount >= 3 && ShowGp3 && !_gp3.IsEmpty && _gp3.PeriodStart != DateTime.MinValue)
                    DrawHudLine(context, font, Gp3Color,
                        $"GP3: {_gp3.PeriodStart:HH:mm}-{_gp3.PeriodEnd:HH:mm}",
                        hudX, yTop + lineH * 3);
            }
        }

        // ── GetChartTfMinutes ────────────────────────────────────────────────────────

        private int GetChartTfMinutes()
        {
            if (ChartInfo?.TimeFrame == null) return 1;
            if (int.TryParse(ChartInfo.TimeFrame, out int min)) return min;
            return 1;
        }

        // ── RenderProfile ────────────────────────────────────────────────────────────

        private void RenderProfile(RenderContext context, RenderFont font,
            ProfileData p, int xAnchor, int maxBarWidth, int transparency, int gpNum,
            System.Windows.Media.Color gpColor)
        {
            if (p.MaxVol <= 0) return;
            string gpTag = $"GP{gpNum}";
            int alpha    = Math.Clamp(255 - transparency, 20, 255);
            var askColor = System.Drawing.Color.FromArgb(alpha, AskColor.R, AskColor.G, AskColor.B);
            var bidColor = System.Drawing.Color.FromArgb(alpha, BidColor.R, BidColor.G, BidColor.B);

            foreach (var kv in p.Total)
            {
                decimal price = kv.Key;
                decimal tot   = kv.Value;
                int barW = (int)Math.Round((double)(tot / p.MaxVol) * maxBarWidth);
                if (barW < 1) barW = 1;

                int y1 = ChartInfo!.GetYByPrice(price,             false);
                int y2 = ChartInfo!.GetYByPrice(price + _tickSize, false);
                if (y1 > y2) { int t = y1; y1 = y2; y2 = t; }
                int barH = Math.Max(1, y2 - y1);

                if (BidAskSplit)
                {
                    decimal av  = p.Ask.TryGetValue(price, out var a) ? a : 0;
                    decimal bv  = p.Bid.TryGetValue(price, out var b) ? b : 0;
                    int askW = (int)Math.Round((double)(av / p.MaxVol) * maxBarWidth);
                    int bidW = (int)Math.Round((double)(bv / p.MaxVol) * maxBarWidth);
                    if (askW > 0)
                        context.FillRectangle(askColor,
                            new System.Drawing.Rectangle(xAnchor, y1, askW, barH));
                    if (bidW > 0)
                        context.FillRectangle(bidColor,
                            new System.Drawing.Rectangle(xAnchor + askW, y1, bidW, barH));
                }
                else if (UseHeatmap)
                {
                    double ratio = p.MaxVol > 0 ? (double)(tot / p.MaxVol) : 0;
                    context.FillRectangle(GetHeatmapColor(ratio, alpha),
                        new System.Drawing.Rectangle(xAnchor, y1, barW, barH));
                }
                else
                {
                    System.Drawing.Color col;
                    if (ColorBarsByVaZone
                        && p.VahPrice != decimal.MinValue
                        && p.ValPrice != decimal.MinValue)
                    {
                        // POC-Bar: PocColor
                        if (price == p.PocPrice)
                        {
                            col = System.Drawing.Color.FromArgb(
                                alpha, PocColor.R, PocColor.G, PocColor.B);
                        }
                        // Inside VA (VAL ≤ price ≤ VAH): gpColor, volle Deckkraft
                        else if (price >= p.ValPrice && price <= p.VahPrice)
                        {
                            col = System.Drawing.Color.FromArgb(
                                alpha, gpColor.R, gpColor.G, gpColor.B);
                        }
                        // Outside VA: gpColor, stark gedimmt
                        else
                        {
                            int dimAlpha = Math.Max(10, alpha - OutsideVaAlphaBoost);
                            col = System.Drawing.Color.FromArgb(
                                dimAlpha, gpColor.R, gpColor.G, gpColor.B);
                        }
                    }
                    else
                    {
                        // Kein VA-Coloring: einheitlich gpColor
                        col = System.Drawing.Color.FromArgb(
                            alpha, gpColor.R, gpColor.G, gpColor.B);
                    }
                    context.FillRectangle(col,
                        new System.Drawing.Rectangle(xAnchor, y1, barW, barH));
                }
            }

            // POC — GP-Farbe, gestrichelt
            if (ShowPoc && p.PocPrice != decimal.MinValue)
            {
                int y   = ChartInfo!.GetYByPrice(p.PocPrice, false);
                var pen = new RenderPen(ToDrawingColor(gpColor), PocLineWidth);
                pen.DashStyle = System.Drawing.Drawing2D.DashStyle.Dash;
                context.DrawLine(pen, xAnchor, y, xAnchor + maxBarWidth, y);
                DrawLabel(context, font, gpColor,
                    $"{gpTag} POC  {p.PocPrice:F2}", xAnchor + maxBarWidth + 4, y);

                // Links bis zur Berührung
                if (p.PocLeftBar >= 0)
                {
                    int xLeft = ChartInfo!.GetXByBar(p.PocLeftBar);
                    context.DrawLine(pen, xLeft, y, xAnchor, y);
                }
            }

            // VAH — GP-Farbe, gestrichelt
            if (ShowVa && p.VahPrice != decimal.MinValue)
            {
                int y   = ChartInfo!.GetYByPrice(p.VahPrice, false);
                var pen = new RenderPen(ToDrawingColor(gpColor), VaLineWidth);
                pen.DashStyle = System.Drawing.Drawing2D.DashStyle.Dash;
                context.DrawLine(pen, xAnchor, y, xAnchor + maxBarWidth, y);
                DrawLabel(context, font, gpColor,
                    $"{gpTag} VAH  {p.VahPrice:F2}", xAnchor + maxBarWidth + 4, y);
            }

            // VAL — GP-Farbe, gestrichelt
            if (ShowVa && p.ValPrice != decimal.MinValue)
            {
                int y   = ChartInfo!.GetYByPrice(p.ValPrice, false);
                var pen = new RenderPen(ToDrawingColor(gpColor), VaLineWidth);
                pen.DashStyle = System.Drawing.Drawing2D.DashStyle.Dash;
                context.DrawLine(pen, xAnchor, y, xAnchor + maxBarWidth, y);
                DrawLabel(context, font, gpColor,
                    $"{gpTag} VAL  {p.ValPrice:F2}", xAnchor + maxBarWidth + 4, y);
            }

            // Profile High / Low — gestrichelt
            if (ShowProfileBounds && p.Total.Count > 0)
            {
                var boundPen = new RenderPen(ToDrawingColor(gpColor), 1);
                boundPen.DashStyle = System.Drawing.Drawing2D.DashStyle.Dash;
                decimal high = p.Total.Keys.Max();
                decimal low  = p.Total.Keys.Min();

                decimal highVol = p.Total.TryGetValue(high, out var hv) ? hv : 0;
                decimal lowVol  = p.Total.TryGetValue(low,  out var lv) ? lv : 0;
                int highBarW = Math.Max(1, (int)Math.Round((double)(highVol / p.MaxVol) * maxBarWidth));
                int lowBarW  = Math.Max(1, (int)Math.Round((double)(lowVol  / p.MaxVol) * maxBarWidth));

                // High: rechts von Balkenspitze bis Profilrand
                int yHigh = ChartInfo!.GetYByPrice(high, false);
                context.DrawLine(boundPen, xAnchor + highBarW, yHigh, xAnchor + maxBarWidth, yHigh);
                DrawLabel(context, font, gpColor,
                    $"{gpTag} High  {high:F2}", xAnchor + maxBarWidth + 4, yHigh);
                // Links bis Berührung
                if (p.HighLeftBar >= 0)
                {
                    int xLeft = ChartInfo!.GetXByBar(p.HighLeftBar);
                    context.DrawLine(boundPen, xLeft, yHigh, xAnchor, yHigh);
                }

                // Low: rechts von Balkenspitze bis Profilrand
                int yLow = ChartInfo!.GetYByPrice(low, false);
                context.DrawLine(boundPen, xAnchor + lowBarW, yLow, xAnchor + maxBarWidth, yLow);
                DrawLabel(context, font, gpColor,
                    $"{gpTag} Low  {low:F2}", xAnchor + maxBarWidth + 4, yLow);
                // Links bis Berührung
                if (p.LowLeftBar >= 0)
                {
                    int xLeft = ChartInfo!.GetXByBar(p.LowLeftBar);
                    context.DrawLine(boundPen, xLeft, yLow, xAnchor, yLow);
                }
            }
        }

        // ── Heatmap Color ────────────────────────────────────────────────────────────

        private static System.Drawing.Color GetHeatmapColor(double ratio, int alpha)
        {
            ratio = Math.Clamp(ratio, 0.0, 1.0);
            int r, g, b;
            if (ratio < 0.33)
            {
                double t = ratio / 0.33;
                r = 0; g = (int)(255 * t); b = (int)(255 * (1 - t));
            }
            else if (ratio < 0.66)
            {
                double t = (ratio - 0.33) / 0.33;
                r = (int)(255 * t); g = 255; b = 0;
            }
            else
            {
                double t = (ratio - 0.66) / 0.34;
                r = 255; g = (int)(255 * (1 - t)); b = 0;
            }
            return System.Drawing.Color.FromArgb(alpha, r, g, b);
        }

        // ── HUD Line Helper ──────────────────────────────────────────────────────────

        private void DrawHudLine(RenderContext context, RenderFont font,
            System.Windows.Media.Color color, string text, int lx, int ly)
        {
            var sz  = context.MeasureString(text, font);
            var bg  = new System.Drawing.Rectangle(lx - 2, ly - 1, (int)sz.Width + 4, (int)sz.Height + 2);
            context.FillRectangle(System.Drawing.Color.FromArgb(200, 10, 10, 10), bg);
            context.DrawString(text, font, ToDrawingColor(color), lx, ly);
        }

        // ── Label Helper ────────────────────────────────────────────────────────────

        private void DrawLabel(RenderContext context, RenderFont font,
            System.Windows.Media.Color color, string label, int lx, int ly)
        {
            var sz = context.MeasureString(label, font);
            ly    -= (int)sz.Height / 2;
            var bg = new System.Drawing.Rectangle(lx - 2, ly - 1, (int)sz.Width + 4, (int)sz.Height + 2);
            context.FillRectangle(System.Drawing.Color.FromArgb(170, 10, 10, 10), bg);
            context.DrawString(label, font, ToDrawingColor(color), lx, ly);
        }

        // ── Color Helper ────────────────────────────────────────────────────────────

        private static System.Drawing.Color ToDrawingColor(System.Windows.Media.Color c)
            => System.Drawing.Color.FromArgb(c.A, c.R, c.G, c.B);
    }
}
