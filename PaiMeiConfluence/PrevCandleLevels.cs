// ============================================================
//  PrevCandleLevels — ATAS Indikator
//  Zeigt Levels der letzten N Kerzen als horizontale Rays.
//
//  Gruppe A: High / Mid(HL) / Low    — Wick-basiert
//  Gruppe B: Open / Mid(OC) / Close  — Body-basiert
//  Gruppe C: Largest Candle          — High+Low der größten Kerze
//  Gruppe D: Range-POC               — Preis mit meisten Überschneidungen
//  Webhook:  Touch-Event bei Level-Berührung
//
//  Version : 5.0-WH
//  Autor   : PaiMei / Claude
// ============================================================

using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.ComponentModel.DataAnnotations;
using System.Drawing;
using System.Net.Http;
using System.Text;
using System.Threading.Tasks;
using ATAS.Indicators;
using OFT.Rendering.Context;
using OFT.Rendering.Settings;
using OFT.Rendering.Tools;

namespace ATAS.Indicators.Custom
{
    [DisplayName("Prev Candle Levels WH")]
    [Description("High/Mid/Low, Open/Close, Largest Candle, Range-POC + Webhook")]
    [Category("PaiMei")]
    public class PrevCandleLevels : Indicator
    {
        private static readonly HttpClient _http = new HttpClient
            { Timeout = TimeSpan.FromSeconds(5) };

        // ════════════════════════════════════════════════════
        //  GRUPPE A — Wick
        // ════════════════════════════════════════════════════

        private bool _showHigh  = true;
        private bool _showMidHL = true;
        private bool _showLow   = true;

        [Display(Name = "High anzeigen",           GroupName = "1a. Wick-Levels", Order = 1)]
        public bool ShowHigh  { get => _showHigh;  set { _showHigh  = value; RedrawChart(); } }
        [Display(Name = "Mid (High/Low) anzeigen", GroupName = "1a. Wick-Levels", Order = 2)]
        public bool ShowMidHL { get => _showMidHL; set { _showMidHL = value; RedrawChart(); } }
        [Display(Name = "Low anzeigen",            GroupName = "1a. Wick-Levels", Order = 3)]
        public bool ShowLow   { get => _showLow;   set { _showLow   = value; RedrawChart(); } }

        private Color _highColor  = Color.FromArgb(220,  80, 200,  80);
        private Color _midHLColor = Color.FromArgb(220, 220, 180,  40);
        private Color _lowColor   = Color.FromArgb(220, 220,  60,  60);

        [Display(Name = "High Farbe",      GroupName = "2a. Farben Wick", Order = 1)]
        public Color HighColor  { get => _highColor;  set { _highColor  = value; RedrawChart(); } }
        [Display(Name = "Mid (H/L) Farbe", GroupName = "2a. Farben Wick", Order = 2)]
        public Color MidHLColor { get => _midHLColor; set { _midHLColor = value; RedrawChart(); } }
        [Display(Name = "Low Farbe",       GroupName = "2a. Farben Wick", Order = 3)]
        public Color LowColor   { get => _lowColor;   set { _lowColor   = value; RedrawChart(); } }

        // ════════════════════════════════════════════════════
        //  GRUPPE B — Body
        // ════════════════════════════════════════════════════

        private bool _showOpen  = false;
        private bool _showMidOC = false;
        private bool _showClose = false;

        [Display(Name = "Open anzeigen",             GroupName = "1b. Body-Levels", Order = 1)]
        public bool ShowOpen  { get => _showOpen;  set { _showOpen  = value; RedrawChart(); } }
        [Display(Name = "Mid (Open/Close) anzeigen", GroupName = "1b. Body-Levels", Order = 2)]
        public bool ShowMidOC { get => _showMidOC; set { _showMidOC = value; RedrawChart(); } }
        [Display(Name = "Close anzeigen",            GroupName = "1b. Body-Levels", Order = 3)]
        public bool ShowClose { get => _showClose; set { _showClose = value; RedrawChart(); } }

        private Color _openColor  = Color.FromArgb(200, 100, 180, 255);
        private Color _midOCColor = Color.FromArgb(200, 200, 100, 255);
        private Color _closeColor = Color.FromArgb(200, 255, 140,   0);

        [Display(Name = "Open Farbe",      GroupName = "2b. Farben Body", Order = 1)]
        public Color OpenColor  { get => _openColor;  set { _openColor  = value; RedrawChart(); } }
        [Display(Name = "Mid (O/C) Farbe", GroupName = "2b. Farben Body", Order = 2)]
        public Color MidOCColor { get => _midOCColor; set { _midOCColor = value; RedrawChart(); } }
        [Display(Name = "Close Farbe",     GroupName = "2b. Farben Body", Order = 3)]
        public Color CloseColor { get => _closeColor; set { _closeColor = value; RedrawChart(); } }

        // ════════════════════════════════════════════════════
        //  GRUPPE C — Largest Candle
        // ════════════════════════════════════════════════════

        private bool  _showLargest      = false;
        private Color _largestHighColor = Color.FromArgb(255, 255, 255, 255);
        private Color _largestLowColor  = Color.FromArgb(255, 180, 180, 180);
        private int   _largestLineWidth = 2;

        [Display(Name = "Largest Candle anzeigen", GroupName = "1c. Largest Candle", Order = 1)]
        public bool ShowLargest { get => _showLargest; set { _showLargest = value; RedrawChart(); } }
        [Display(Name = "High-Farbe (Largest)",    GroupName = "1c. Largest Candle", Order = 2)]
        public Color LargestHighColor { get => _largestHighColor; set { _largestHighColor = value; RedrawChart(); } }
        [Display(Name = "Low-Farbe  (Largest)",    GroupName = "1c. Largest Candle", Order = 3)]
        public Color LargestLowColor  { get => _largestLowColor;  set { _largestLowColor  = value; RedrawChart(); } }
        [Display(Name = "Liniendicke (Largest)",   GroupName = "1c. Largest Candle", Order = 4)]
        [Range(1, 5)]
        public int LargestLineWidth { get => _largestLineWidth; set { _largestLineWidth = value; RedrawChart(); } }

        // ════════════════════════════════════════════════════
        //  GRUPPE D — Range-POC
        // ════════════════════════════════════════════════════

        private bool  _showRangePoc      = false;
        private Color _rangePocColor     = Color.FromArgb(255, 255,  80, 200);
        private int   _rangePocLineWidth = 2;

        [Display(Name = "Range-POC anzeigen",  GroupName = "1d. Range-POC", Order = 1)]
        public bool ShowRangePoc { get => _showRangePoc; set { _showRangePoc = value; RedrawChart(); } }
        [Display(Name = "Range-POC Farbe",     GroupName = "1d. Range-POC", Order = 2)]
        public Color RangePocColor { get => _rangePocColor; set { _rangePocColor = value; RedrawChart(); } }
        [Display(Name = "Liniendicke (POC)",   GroupName = "1d. Range-POC", Order = 3)]
        [Range(1, 5)]
        public int RangePocLineWidth { get => _rangePocLineWidth; set { _rangePocLineWidth = value; RedrawChart(); } }

        // ════════════════════════════════════════════════════
        //  LINIEN / LABELS / MULTI-CANDLE / SONSTIGES
        // ════════════════════════════════════════════════════

        private int   _lineWidthA     = 1;
        private int   _lineWidthB     = 1;
        private bool  _showLabels     = true;
        private bool  _labelsOnlyLast = true;
        private float _labelSize      = 8f;
        private int   _candleCount    = 1;
        private bool  _fadeOldCandles = true;
        private int   _rayExtension   = 3;
        private bool  _drawAbovePrice = false;

        [Display(Name = "Liniendicke Wick",             GroupName = "3. Linien",       Order = 1)] [Range(1,4)]
        public int LineWidthA { get => _lineWidthA; set { _lineWidthA = value; RedrawChart(); } }
        [Display(Name = "Liniendicke Body",             GroupName = "3. Linien",       Order = 2)] [Range(1,4)]
        public int LineWidthB { get => _lineWidthB; set { _lineWidthB = value; RedrawChart(); } }

        [Display(Name = "Preis-Labels anzeigen",        GroupName = "4. Labels",       Order = 1)]
        public bool ShowLabels { get => _showLabels; set { _showLabels = value; RedrawChart(); } }
        [Display(Name = "Labels nur bei letzter Kerze", GroupName = "4. Labels",       Order = 2)]
        public bool LabelsOnlyLast { get => _labelsOnlyLast; set { _labelsOnlyLast = value; RedrawChart(); } }
        [Display(Name = "Schriftgröße",                 GroupName = "4. Labels",       Order = 3)] [Range(6f,16f)]
        public float LabelSize { get => _labelSize; set { _labelSize = value; RedrawChart(); } }

        [Display(Name = "Anzahl Kerzen (letzte N)",     GroupName = "5. Multi-Candle", Order = 1)] [Range(1,20)]
        public int CandleCount { get => _candleCount; set { _candleCount = Math.Max(1,value); RedrawChart(); } }
        [Display(Name = "Ältere Kerzen transparenter",  GroupName = "5. Multi-Candle", Order = 2)]
        public bool FadeOldCandles { get => _fadeOldCandles; set { _fadeOldCandles = value; RedrawChart(); } }

        [Display(Name = "Verlängerung (Bars)",          GroupName = "6. Sonstiges",    Order = 1)] [Range(0,50)]
        public int RayExtension { get => _rayExtension; set { _rayExtension = value; RedrawChart(); } }
        [Display(Name = "Über Preis-Chart zeichnen",    GroupName = "6. Sonstiges",    Order = 2)]
        public bool ShowAbovePrice { get => _drawAbovePrice; set { _drawAbovePrice = value; RedrawChart(); } }

        // ════════════════════════════════════════════════════
        //  WEBHOOK
        // ════════════════════════════════════════════════════

        private bool   _useWebhook  = false;
        private string _webhookUrl  = "https://n8n.srv1386793.hstgr.cloud/webhook/prevcandlelevels";

        [Display(Name = "Webhook aktiv?", GroupName = "7. Webhook", Order = 1)]
        public bool UseWebhook
        { get => _useWebhook; set { _useWebhook = value; RecalculateValues(); } }

        [Display(Name = "Webhook URL",    GroupName = "7. Webhook", Order = 2)]
        public string WebhookUrl
        { get => _webhookUrl; set { _webhookUrl = value; } }

        // ════════════════════════════════════════════════════
        //  INTERNER TYP
        // ════════════════════════════════════════════════════

        private class CandleSnapshot
        {
            public int     Bar;
            public decimal High, MidHL, Low;
            public decimal Open, MidOC, Close;
            public decimal Range;
        }

        // ════════════════════════════════════════════════════
        //  STATE
        // ════════════════════════════════════════════════════

        private readonly List<CandleSnapshot>  _snapshots  = new List<CandleSnapshot>();
        private readonly HashSet<string>        _touched    = new HashSet<string>();
        private decimal _largestHigh, _largestLow, _rangePoc;
        private int     _largestBar, _lastBar = -1;

        // ════════════════════════════════════════════════════
        //  PUBLIC STRATEGY INTERFACE
        //  Lesbar von externen Strategien via GetIndicator<T>()
        // ════════════════════════════════════════════════════

        /// <summary>High der letzten Referenzkerze</summary>
        public decimal LastCandleHigh  { get; private set; }
        /// <summary>Low der letzten Referenzkerze</summary>
        public decimal LastCandleLow   { get; private set; }
        /// <summary>Open der letzten Referenzkerze</summary>
        public decimal LastCandleOpen  { get; private set; }
        /// <summary>Close der letzten Referenzkerze</summary>
        public decimal LastCandleClose { get; private set; }
        /// <summary>Mitte High/Low der letzten Referenzkerze</summary>
        public decimal LastCandleMidHL { get; private set; }
        /// <summary>Range-POC über alle Referenzkerzen</summary>
        public decimal LastRangePoc    { get; private set; }

        // ════════════════════════════════════════════════════
        //  CONSTRUCTOR
        // ════════════════════════════════════════════════════

        public PrevCandleLevels() : base(true)
        {
            EnableCustomDrawing = true;
            SubscribeToDrawingEvents(DrawingLayouts.Historical);
            DataSeries[0] = new ValueDataSeries("_dummy")
                { ShowZeroValue = false, IsHidden = true };
        }

        // ════════════════════════════════════════════════════
        //  OnCalculate
        // ════════════════════════════════════════════════════

        protected override void OnCalculate(int bar, decimal value)
        {
            if (bar == 0) { _snapshots.Clear(); _touched.Clear(); return; }

            // Snapshots neu aufbauen wenn neue Kerze
            if (bar == CurrentBar - 1 || bar == CurrentBar)
            {
                _snapshots.Clear();
                for (int i = 1; i <= _candleCount && (bar - i) >= 0; i++)
                {
                    var c = GetCandle(bar - i);
                    _snapshots.Add(new CandleSnapshot
                    {
                        Bar   = bar - i,
                        High  = c.High,  Low   = c.Low,
                        MidHL = c.Low  + (c.High - c.Low) / 2m,
                        Open  = c.Open, Close = c.Close,
                        MidOC = Math.Min(c.Open, c.Close)
                              + Math.Abs(c.Open - c.Close) / 2m,
                        Range = c.High - c.Low,
                    });
                }
                CalcLargestAndPOC();

                // Public Strategy Interface aktualisieren
                if (_snapshots.Count > 0)
                {
                    var s = _snapshots[0];
                    LastCandleHigh  = s.High;
                    LastCandleLow   = s.Low;
                    LastCandleOpen  = s.Open;
                    LastCandleClose = s.Close;
                    LastCandleMidHL = s.MidHL;
                    LastRangePoc    = _rangePoc;
                }

                // Touched-Set bei neuer Kerze zurücksetzen
                if (_lastBar != bar) { _touched.Clear(); _lastBar = bar; }
            }

            // Webhook: Touch-Check auf aktueller (Live-)Kerze
            if (_useWebhook && bar == CurrentBar
                && !string.IsNullOrEmpty(_webhookUrl)
                && _snapshots.Count > 0 && InstrumentInfo != null)
            {
                var candle = GetCandle(bar);
                CheckAndFire(candle.High, candle.Low, candle.Close);
            }
        }

        // ════════════════════════════════════════════════════
        //  Touch-Check — alle aktiven Levels prüfen
        // ════════════════════════════════════════════════════

        private void CheckAndFire(decimal high, decimal low, decimal close)
        {
            var snap = _snapshots[0];  // letzte Kerze

            TryFire("H",   snap.High,       high, low, close);
            TryFire("M",   snap.MidHL,      high, low, close);
            TryFire("L",   snap.Low,        high, low, close);
            if (_showOpen)  TryFire("O",  snap.Open,  high, low, close);
            if (_showMidOC) TryFire("MB", snap.MidOC, high, low, close);
            if (_showClose) TryFire("C",  snap.Close, high, low, close);

            if (_showLargest)
            {
                TryFire("LH", _largestHigh, high, low, close);
                TryFire("LL", _largestLow,  high, low, close);
            }
            if (_showRangePoc && _snapshots.Count > 1)
                TryFire("POC", _rangePoc, high, low, close);
        }

        private void TryFire(string levelName, decimal levelPrice,
                              decimal high, decimal low, decimal close)
        {
            // Touch = aktuelle Bar berührt das Level
            bool touched = low <= levelPrice && high >= levelPrice;
            if (!touched) return;
            if (_touched.Contains(levelName)) return;   // nur einmal pro Kerze

            _touched.Add(levelName);
            _ = SendWebhookAsync(levelName, levelPrice, high, low, close);
        }

        // ════════════════════════════════════════════════════
        //  Largest Candle + Range-POC
        // ════════════════════════════════════════════════════

        private void CalcLargestAndPOC()
        {
            if (_snapshots.Count == 0) return;

            var largest = _snapshots[0];
            foreach (var s in _snapshots)
                if (s.Range > largest.Range) largest = s;
            _largestHigh = largest.High;
            _largestLow  = largest.Low;
            _largestBar  = largest.Bar;

            decimal tickSize = InstrumentInfo?.TickSize ?? 0.25m;
            if (tickSize <= 0m) tickSize = 0.25m;

            decimal rangeMin = decimal.MaxValue, rangeMax = decimal.MinValue;
            foreach (var s in _snapshots)
            {
                if (s.Low  < rangeMin) rangeMin = s.Low;
                if (s.High > rangeMax) rangeMax = s.High;
            }
            if (rangeMax <= rangeMin) { _rangePoc = rangeMin; return; }

            int buckets = (int)Math.Min(2000,
                Math.Round((rangeMax - rangeMin) / tickSize) + 1);
            if (buckets <= 0) { _rangePoc = rangeMin; return; }

            var counts = new int[buckets];
            foreach (var s in _snapshots)
            {
                int lo = Math.Max(0, Math.Min(buckets-1,
                    (int)Math.Round((s.Low  - rangeMin) / tickSize)));
                int hi = Math.Max(0, Math.Min(buckets-1,
                    (int)Math.Round((s.High - rangeMin) / tickSize)));
                for (int b = lo; b <= hi; b++) counts[b]++;
            }
            int maxCount = 0, maxBucket = 0;
            for (int b = 0; b < buckets; b++)
                if (counts[b] > maxCount) { maxCount = counts[b]; maxBucket = b; }
            _rangePoc = rangeMin + maxBucket * tickSize;
        }

        // ════════════════════════════════════════════════════
        //  Webhook senden
        // ════════════════════════════════════════════════════

        private async Task SendWebhookAsync(string levelName, decimal levelPrice,
                                             decimal high, decimal low, decimal close)
        {
            try
            {
                var ic = System.Globalization.CultureInfo.InvariantCulture;
                string json = "{"
                    + $"\"indicator\":\"PrevCandleLevels\",\"version\":\"5.0-WH\","
                    + $"\"symbol\":\"{InstrumentInfo?.Instrument ?? "Unknown"}\","
                    + $"\"timeframe\":\"{ChartInfo?.TimeFrame?.ToString() ?? "Unknown"}\","
                    + $"\"time\":\"{DateTime.UtcNow:yyyy-MM-ddTHH:mm:ssZ}\","
                    + $"\"event\":\"touch\","
                    + $"\"level\":\"{levelName}\","
                    + $"\"levelPrice\":{levelPrice.ToString("F2", ic)},"
                    + $"\"high\":{high.ToString("F2",  ic)},"
                    + $"\"low\":{low.ToString("F2",   ic)},"
                    + $"\"close\":{close.ToString("F2", ic)}"
                    + "}";

                await _http.PostAsync(_webhookUrl,
                    new StringContent(json, Encoding.UTF8, "application/json"))
                    .ConfigureAwait(false);
            }
            catch { }
        }

        // ════════════════════════════════════════════════════
        //  OnRender
        // ════════════════════════════════════════════════════

        protected override void OnRender(RenderContext context, DrawingLayouts layout)
        {
            if (ChartInfo is null || _snapshots.Count == 0) return;

            var region = ChartInfo.Region;
            var font   = _showLabels ? new RenderFont("Arial", _labelSize) : null;
            int xEnd   = ChartInfo.GetXByBar(CurrentBar + _rayExtension);

            // ── Wick / Body — nur letzte Kerze ───────────────────────────
            var  snap   = _snapshots[0];
            int  xStart = ChartInfo.GetXByBar(snap.Bar);
            int  xs     = Math.Max(xStart, region.Left);
            int  xe     = Math.Min(xEnd,   region.Right);

            if (_showHigh)  DrawRay(context, region, xs, xe, snap.High,  _highColor,  "H",  font, _lineWidthA, 1f);
            if (_showMidHL) DrawRay(context, region, xs, xe, snap.MidHL, _midHLColor, "M",  font, _lineWidthA, 1f);
            if (_showLow)   DrawRay(context, region, xs, xe, snap.Low,   _lowColor,   "L",  font, _lineWidthA, 1f);
            if (_showOpen)  DrawRay(context, region, xs, xe, snap.Open,  _openColor,  "O",  font, _lineWidthB, 1f);
            if (_showMidOC) DrawRay(context, region, xs, xe, snap.MidOC, _midOCColor, "MB", font, _lineWidthB, 1f);
            if (_showClose) DrawRay(context, region, xs, xe, snap.Close, _closeColor, "C",  font, _lineWidthB, 1f);

            // ── Largest Candle ────────────────────────────────────────────
            if (_showLargest)
            {
                int xlStart = ChartInfo.GetXByBar(_largestBar);
                int xlx = Math.Max(xlStart, region.Left);
                int xle = Math.Min(xEnd, region.Right);
                DrawRay(context, region, xlx, xle, _largestHigh, _largestHighColor, "LH", font, _largestLineWidth, 1f);
                DrawRay(context, region, xlx, xle, _largestLow,  _largestLowColor,  "LL", font, _largestLineWidth, 1f);
            }

            // ── Range-POC ─────────────────────────────────────────────────
            if (_showRangePoc && _snapshots.Count > 1)
            {
                int xpStart = ChartInfo.GetXByBar(_snapshots[_snapshots.Count - 1].Bar);
                int xpx = Math.Max(xpStart, region.Left);
                int xpe = Math.Min(xEnd, region.Right);
                DrawRay(context, region, xpx, xpe, _rangePoc, _rangePocColor, "POC", font, _rangePocLineWidth, 1f);
            }

            // ── Signatur ──────────────────────────────────────────────────
            try
            {
                var sig = ChartInfo.ChartContainer.Region;
                context.DrawString(
                    "©  Copyright Created by PAIMEI 2026  |  Prev Candle Levels WH  v5.0-WH",
                    new RenderFont("Arial", 9), Color.FromArgb(140, 255, 255, 255),
                    sig.Left + 7, sig.Bottom - 95);
            }
            catch
            {
                context.DrawString(
                    "©  Copyright Created by PAIMEI 2026  |  Prev Candle Levels WH  v5.0-WH",
                    new RenderFont("Arial", 9), Color.FromArgb(140, 255, 255, 255),
                    region.Left + 7, region.Bottom - 20);
            }
        }

        // ════════════════════════════════════════════════════
        //  DrawRay
        // ════════════════════════════════════════════════════

        private void DrawRay(RenderContext context, Rectangle region,
                             int xStart, int xEnd,
                             decimal price, Color col,
                             string tag, RenderFont font,
                             int lineWidth, float fade)
        {
            int y = ChartInfo.GetYByPrice(price, false);
            if (y < region.Top || y > region.Bottom) return;

            int   alpha    = Math.Max(30, (int)(col.A * fade));
            Color fadedCol = Color.FromArgb(alpha, col.R, col.G, col.B);
            context.DrawLine(new RenderPen(fadedCol, lineWidth), xStart, y, xEnd, y);

            if (font != null)
            {
                string label = $"{tag}  {price:F2}";
                var    sz    = context.MeasureString(label, font);
                int    lx    = xEnd + 4;
                int    ly    = y - (int)(sz.Height / 2);
                if (lx + (int)sz.Width > region.Right)
                    lx = xStart - (int)sz.Width - 4;
                context.DrawString(label, font,
                    Color.FromArgb(Math.Max(30, (int)(210 * fade)), col.R, col.G, col.B),
                    lx, ly);
            }
        }
    }
}
