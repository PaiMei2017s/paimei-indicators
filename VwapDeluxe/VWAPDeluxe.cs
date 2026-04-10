// ============================================================
//  VWAP Deluxe — ATAS Indikator
//  Port von Pine Script v6 (© gambcl)
//  VWAP mit bis zu 3 StdDev-Bändern + Kerbenfarbe + Webhook
//
//  Version : 1.0
//  Autor   : PaiMei / Claude
// ============================================================

using System;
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
using MediaColor = System.Windows.Media.Color;

namespace ATAS.Indicators.Custom
{
    [DisplayName("VWAP Deluxe")]
    [Description("VWAP mit 3 StdDev-Bändern, Fills, Kerbenfarbe und Webhook")]
    [Category("PaiMei")]
    public class VWAPDeluxe : Indicator
    {
        private static readonly HttpClient _http = new HttpClient
            { Timeout = TimeSpan.FromSeconds(5) };

        // ════════════════════════════════════════════════════
        //  ANCHOR ENUM
        // ════════════════════════════════════════════════════

        public enum AnchorPeriod { Session, Week, Month, Quarter, Year }

        // ════════════════════════════════════════════════════
        //  VWAP SETTINGS
        // ════════════════════════════════════════════════════

        private AnchorPeriod _anchor         = AnchorPeriod.Session;
        private bool         _colorByPrice   = false;
        private Color        _vwapColor      = Color.Cyan;
        private Color        _abovePriceCol  = Color.Red;
        private Color        _belowPriceCol  = Color.Lime;
        private int          _vwapWidth      = 2;

        [Display(Name = "Anchor Period",           GroupName = "1. VWAP",    Order = 1)]
        public AnchorPeriod Anchor { get => _anchor; set { _anchor = value; RecalculateValues(); } }
        [Display(Name = "VWAP Farbe",              GroupName = "1. VWAP",    Order = 2)]
        public Color VwapColor { get => _vwapColor; set { _vwapColor = value; RedrawChart(); } }
        [Display(Name = "Farbe nach Preis",        GroupName = "1. VWAP",    Order = 3)]
        public bool ColorByPrice { get => _colorByPrice; set { _colorByPrice = value; RedrawChart(); } }
        [Display(Name = "VWAP über Preis Farbe",   GroupName = "1. VWAP",    Order = 4)]
        public Color AbovePriceCol { get => _abovePriceCol; set { _abovePriceCol = value; RedrawChart(); } }
        [Display(Name = "VWAP unter Preis Farbe",  GroupName = "1. VWAP",    Order = 5)]
        public Color BelowPriceCol { get => _belowPriceCol; set { _belowPriceCol = value; RedrawChart(); } }
        [Display(Name = "Liniendicke",             GroupName = "1. VWAP",    Order = 6)] [Range(1,5)]
        public int VwapWidth { get => _vwapWidth; set { _vwapWidth = value; RedrawChart(); } }

        // ════════════════════════════════════════════════════
        //  BANDS SETTINGS
        // ════════════════════════════════════════════════════

        private bool  _showBand1   = true;
        private bool  _showBand2   = true;
        private bool  _showBand3   = true;
        private float _mult1       = 1.0f;
        private float _mult2       = 2.0f;
        private float _mult3       = 3.0f;
        private Color _band1Color  = Color.FromArgb(100, 30, 30, 200);
        private Color _band2Color  = Color.FromArgb(60,  30, 30, 200);
        private Color _band3Color  = Color.FromArgb(30,  30, 30, 200);

        [Display(Name = "Band 1 anzeigen",         GroupName = "2. Bänder",  Order = 1)]
        public bool ShowBand1 { get => _showBand1; set { _showBand1 = value; RedrawChart(); } }
        [Display(Name = "Band 1 Multiplikator",    GroupName = "2. Bänder",  Order = 2)] [Range(0.1f,10f)]
        public float Mult1 { get => _mult1; set { _mult1 = value; RecalculateValues(); } }
        [Display(Name = "Band 1 Farbe (Fill)",     GroupName = "2. Bänder",  Order = 3)]
        public Color Band1Color { get => _band1Color; set { _band1Color = value; RedrawChart(); } }

        [Display(Name = "Band 2 anzeigen",         GroupName = "2. Bänder",  Order = 4)]
        public bool ShowBand2 { get => _showBand2; set { _showBand2 = value; RedrawChart(); } }
        [Display(Name = "Band 2 Multiplikator",    GroupName = "2. Bänder",  Order = 5)] [Range(0.1f,10f)]
        public float Mult2 { get => _mult2; set { _mult2 = value; RecalculateValues(); } }
        [Display(Name = "Band 2 Farbe (Fill)",     GroupName = "2. Bänder",  Order = 6)]
        public Color Band2Color { get => _band2Color; set { _band2Color = value; RedrawChart(); } }

        [Display(Name = "Band 3 anzeigen",         GroupName = "2. Bänder",  Order = 7)]
        public bool ShowBand3 { get => _showBand3; set { _showBand3 = value; RedrawChart(); } }
        [Display(Name = "Band 3 Multiplikator",    GroupName = "2. Bänder",  Order = 8)] [Range(0.1f,10f)]
        public float Mult3 { get => _mult3; set { _mult3 = value; RecalculateValues(); } }
        [Display(Name = "Band 3 Farbe (Fill)",     GroupName = "2. Bänder",  Order = 9)]
        public Color Band3Color { get => _band3Color; set { _band3Color = value; RedrawChart(); } }

        // ════════════════════════════════════════════════════
        //  BAR COLORS
        // ════════════════════════════════════════════════════

        private bool  _colorBalance    = false;
        private bool  _colorBullImb    = false;
        private bool  _colorBearImb    = false;
        private bool  _colorInteract   = false;

        private Color _balBullCol   = Color.FromArgb(255, 0xb8, 0xb8, 0xb8);
        private Color _balBearCol   = Color.FromArgb(255, 0x63, 0x63, 0x63);
        private Color _bullImbBull  = Color.FromArgb(255, 0x4c, 0xaf, 0x50);
        private Color _bullImbBear  = Color.FromArgb(255, 0x1b, 0x5e, 0x20);
        private Color _bearImbBull  = Color.FromArgb(255, 0xf2, 0x36, 0x45);
        private Color _bearImbBear  = Color.FromArgb(255, 0x80, 0x19, 0x22);
        private Color _interactBull = Color.FromArgb(255, 0xff, 0xeb, 0x3b);
        private Color _interactBear = Color.FromArgb(255, 0xf5, 0x7f, 0x17);

        [Display(Name = "Balance Region einfärben",      GroupName = "3. Kerzenfarbe", Order = 1)]
        public bool ColorBalance { get => _colorBalance; set { _colorBalance = value; RecalculateValues(); } }
        [Display(Name = "Bullish Imbalance einfärben",   GroupName = "3. Kerzenfarbe", Order = 2)]
        public bool ColorBullImb { get => _colorBullImb; set { _colorBullImb = value; RecalculateValues(); } }
        [Display(Name = "Bearish Imbalance einfärben",   GroupName = "3. Kerzenfarbe", Order = 3)]
        public bool ColorBearImb { get => _colorBearImb; set { _colorBearImb = value; RecalculateValues(); } }
        [Display(Name = "VWAP/Band Interaction einfärben",GroupName = "3. Kerzenfarbe", Order = 4)]
        public bool ColorInteract { get => _colorInteract; set { _colorInteract = value; RecalculateValues(); } }

        // ════════════════════════════════════════════════════
        //  WEBHOOK
        // ════════════════════════════════════════════════════

        private bool   _useWebhook = false;
        private string _webhookUrl = "https://n8n.srv1386793.hstgr.cloud/webhook/vwapdeluxe";

        [Display(Name = "Webhook aktiv?",    GroupName = "4. Webhook", Order = 1)]
        public bool UseWebhook { get => _useWebhook; set { _useWebhook = value; RecalculateValues(); } }
        [Display(Name = "Webhook URL",       GroupName = "4. Webhook", Order = 2)]
        public string WebhookUrl { get => _webhookUrl; set { _webhookUrl = value; } }

        // ════════════════════════════════════════════════════
        //  DATA SERIES
        // ════════════════════════════════════════════════════

        private readonly PaintbarsDataSeries _paintBars;

        // ════════════════════════════════════════════════════
        //  INTERNAL CALCULATION ARRAYS
        // ════════════════════════════════════════════════════

        private decimal[] _vwap;
        private decimal[] _upper1, _lower1;
        private decimal[] _upper2, _lower2;
        private decimal[] _upper3, _lower3;
        private decimal[] _cumVol, _cumTP;
        private decimal[] _cumTP2;   // für StdDev
        private int       _sessionStart = 0;
        private int       _lastWHBar   = -1;

        // ════════════════════════════════════════════════════
        //  CONSTRUCTOR
        // ════════════════════════════════════════════════════

        public VWAPDeluxe() : base(true)
        {
            EnableCustomDrawing = true;
            DenyToChangePanel   = true;
            SubscribeToDrawingEvents(DrawingLayouts.Historical);

            _paintBars = new PaintbarsDataSeries("PaintBars", "VWAP Bars")
                { IsHidden = true };

            DataSeries[0] = _paintBars;
        }

        private static MediaColor ToWpf(Color c) =>
            MediaColor.FromArgb(c.A, c.R, c.G, c.B);

        // ════════════════════════════════════════════════════
        //  Session-Reset Erkennung
        // ════════════════════════════════════════════════════

        private bool IsNewPeriod(int bar)
        {
            if (bar == 0) return true;
            var curr = GetCandle(bar).Time;
            var prev = GetCandle(bar - 1).Time;

            switch (_anchor)
            {
                case AnchorPeriod.Session:
                    return curr.Date != prev.Date;
                case AnchorPeriod.Week:
                    return curr.DayOfWeek < prev.DayOfWeek || (curr - prev).TotalDays >= 7;
                case AnchorPeriod.Month:
                    return curr.Month != prev.Month || curr.Year != prev.Year;
                case AnchorPeriod.Quarter:
                    return ((curr.Month - 1) / 3) != ((prev.Month - 1) / 3) || curr.Year != prev.Year;
                case AnchorPeriod.Year:
                    return curr.Year != prev.Year;
                default:
                    return curr.Date != prev.Date;
            }
        }

        // ════════════════════════════════════════════════════
        //  OnCalculate
        // ════════════════════════════════════════════════════

        protected override void OnCalculate(int bar, decimal value)
        {
            if (bar == 0)
            {
                int sz = CurrentBar + 200;
                _vwap   = new decimal[sz];
                _upper1 = new decimal[sz]; _lower1 = new decimal[sz];
                _upper2 = new decimal[sz]; _lower2 = new decimal[sz];
                _upper3 = new decimal[sz]; _lower3 = new decimal[sz];
                _cumVol = new decimal[sz];
                _cumTP  = new decimal[sz];
                _cumTP2 = new decimal[sz];
                _sessionStart = 0;
                return;
            }

            // Array dynamisch vergrößern
            if (bar >= _vwap.Length)
            {
                int ns = bar + 200;
                Array.Resize(ref _vwap,   ns);
                Array.Resize(ref _upper1, ns); Array.Resize(ref _lower1, ns);
                Array.Resize(ref _upper2, ns); Array.Resize(ref _lower2, ns);
                Array.Resize(ref _upper3, ns); Array.Resize(ref _lower3, ns);
                Array.Resize(ref _cumVol, ns);
                Array.Resize(ref _cumTP,  ns);
                Array.Resize(ref _cumTP2, ns);
            }

            var candle = GetCandle(bar);
            decimal tp  = (candle.High + candle.Low + candle.Close) / 3m;  // ohlc4 ≈ typical price
            decimal vol = candle.Volume;

            // Session-Reset
            if (IsNewPeriod(bar))
            {
                _sessionStart  = bar;
                _cumVol[bar]   = vol;
                _cumTP[bar]    = tp * vol;
                _cumTP2[bar]   = tp * tp * vol;
            }
            else
            {
                _cumVol[bar]   = _cumVol[bar - 1] + vol;
                _cumTP[bar]    = _cumTP[bar - 1]  + tp * vol;
                _cumTP2[bar]   = _cumTP2[bar - 1] + tp * tp * vol;
            }

            decimal cumV = _cumVol[bar] == 0 ? 1 : _cumVol[bar];
            decimal vwap = _cumTP[bar] / cumV;
            _vwap[bar]   = vwap;

            // StdDev = sqrt(E[x²] - E[x]²)
            decimal variance = Math.Max(0, _cumTP2[bar] / cumV - vwap * vwap);
            decimal stddev   = (decimal)Math.Sqrt((double)variance);

            _upper1[bar] = vwap + stddev * (decimal)_mult1;
            _lower1[bar] = vwap - stddev * (decimal)_mult1;
            _upper2[bar] = vwap + stddev * (decimal)_mult2;
            _lower2[bar] = vwap - stddev * (decimal)_mult2;
            _upper3[bar] = vwap + stddev * (decimal)_mult3;
            _lower3[bar] = vwap - stddev * (decimal)_mult3;

            // ── Kerbenfarbe ───────────────────────────────────────────────
            bool bull = candle.Close >= candle.Open;
            bool inBalance = candle.Close <= _upper1[bar] && candle.Close >= _lower1[bar];
            bool inBullImb = candle.Close > _upper1[bar];
            bool inBearImb = candle.Close < _lower1[bar];
            bool touches   = (vwap >= candle.Low && vwap <= candle.High)
                          || (_showBand1 && (_upper1[bar] >= candle.Low && _upper1[bar] <= candle.High))
                          || (_showBand1 && (_lower1[bar] >= candle.Low && _lower1[bar] <= candle.High));

            Color? paintCol = null;
            if (_colorInteract && touches)
                paintCol = bull ? _interactBull : _interactBear;
            else if (_colorBullImb && inBullImb)
                paintCol = bull ? _bullImbBull : _bullImbBear;
            else if (_colorBearImb && inBearImb)
                paintCol = bull ? _bearImbBull : _bearImbBear;
            else if (_colorBalance && inBalance)
                paintCol = bull ? _balBullCol : _balBearCol;

            if (paintCol.HasValue)
                _paintBars[bar] = ToWpf(paintCol.Value);

            // ── Webhook ───────────────────────────────────────────────────
            if (_useWebhook && bar == CurrentBar && bar != _lastWHBar
                && !string.IsNullOrEmpty(_webhookUrl))
            {
                _lastWHBar = bar;
                bool touchVwap = vwap >= candle.Low && vwap <= candle.High;
                if (touchVwap)
                    _ = SendWebhookAsync("vwap_touch", vwap, candle.High, candle.Low, candle.Close);
            }
        }

        // ════════════════════════════════════════════════════
        //  OnRender
        // ════════════════════════════════════════════════════

        protected override void OnRender(RenderContext context, DrawingLayouts layout)
        {
            if (ChartInfo is null || _vwap is null) return;
            if (layout != DrawingLayouts.Historical) return;

            var region = ChartInfo.Region;

            for (int bar = Math.Max(1, CurrentBar - 2000); bar <= CurrentBar; bar++)
            {
                if (bar >= _vwap.Length) break;
                if (_vwap[bar] == 0 || _vwap[bar - 1] == 0) continue;

                int x1 = ChartInfo.GetXByBar(bar - 1);
                int x2 = ChartInfo.GetXByBar(bar);
                if (x2 < region.Left || x1 > region.Right) continue;

                // ── Fills ─────────────────────────────────────────────────
                DrawFill(context, bar, x1, x2, _vwap, _upper1, Band1Color, _showBand1);
                DrawFill(context, bar, x1, x2, _vwap, _lower1, Band1Color, _showBand1);
                DrawFill(context, bar, x1, x2, _upper1, _upper2, Band2Color, _showBand1 && _showBand2);
                DrawFill(context, bar, x1, x2, _lower1, _lower2, Band2Color, _showBand1 && _showBand2);
                DrawFill(context, bar, x1, x2, _upper2, _upper3, Band3Color, _showBand2 && _showBand3);
                DrawFill(context, bar, x1, x2, _lower2, _lower3, Band3Color, _showBand2 && _showBand3);

                // ── Linien ────────────────────────────────────────────────
                decimal close = GetCandle(bar).Close;
                Color vwapCol = _colorByPrice
                    ? (_vwap[bar] > close ? _abovePriceCol : _belowPriceCol)
                    : _vwapColor;

                DrawLine(context, bar, x1, x2, _vwap,   _vwap,   vwapCol, _vwapWidth, true);
                DrawLine(context, bar, x1, x2, _upper1, _upper1, Color.FromArgb(150, 60, 60, 220), 1, _showBand1);
                DrawLine(context, bar, x1, x2, _lower1, _lower1, Color.FromArgb(150, 60, 60, 220), 1, _showBand1);
                DrawLine(context, bar, x1, x2, _upper2, _upper2, Color.FromArgb(100, 60, 60, 220), 1, _showBand2);
                DrawLine(context, bar, x1, x2, _lower2, _lower2, Color.FromArgb(100, 60, 60, 220), 1, _showBand2);
                DrawLine(context, bar, x1, x2, _upper3, _upper3, Color.FromArgb(60,  60, 60, 220), 1, _showBand3);
                DrawLine(context, bar, x1, x2, _lower3, _lower3, Color.FromArgb(60,  60, 60, 220), 1, _showBand3);
            }

            // ── Signatur ──────────────────────────────────────────────────
            try
            {
                var sig = ChartInfo.ChartContainer.Region;
                context.DrawString(
                    "©  Copyright Created by PAIMEI 2026  |  VWAP Deluxe  v1.0",
                    new RenderFont("Arial", 9), Color.FromArgb(140, 255, 255, 255),
                    sig.Left + 7, sig.Bottom - 95);
            }
            catch
            {
                context.DrawString(
                    "©  Copyright Created by PAIMEI 2026  |  VWAP Deluxe  v1.0",
                    new RenderFont("Arial", 9), Color.FromArgb(140, 255, 255, 255),
                    region.Left + 7, region.Bottom - 20);
            }
        }

        private void DrawFill(RenderContext ctx, int bar, int x1, int x2,
                               decimal[] serA, decimal[] serB, Color col, bool show)
        {
            if (!show || bar >= serA.Length || bar >= serB.Length) return;
            if (serA[bar] == 0 || serB[bar] == 0) return;

            var region = ChartInfo.Region;
            int yA0 = ChartInfo.GetYByPrice(serA[bar - 1], false);
            int yA1 = ChartInfo.GetYByPrice(serA[bar],     false);
            int yB0 = ChartInfo.GetYByPrice(serB[bar - 1], false);
            int yB1 = ChartInfo.GetYByPrice(serB[bar],     false);

            ctx.FillPolygon(col, new[] {
                new Point(x1, yA0), new Point(x2, yA1),
                new Point(x2, yB1), new Point(x1, yB0)
            });
        }

        private void DrawLine(RenderContext ctx, int bar, int x1, int x2,
                               decimal[] ser, decimal[] _unused, Color col, int width, bool show)
        {
            if (!show || bar >= ser.Length) return;
            if (ser[bar] == 0 || ser[bar - 1] == 0) return;

            int y1 = ChartInfo.GetYByPrice(ser[bar - 1], false);
            int y2 = ChartInfo.GetYByPrice(ser[bar],     false);
            ctx.DrawLine(new RenderPen(col, width), x1, y1, x2, y2);
        }

        // ════════════════════════════════════════════════════
        //  Webhook
        // ════════════════════════════════════════════════════

        private async Task SendWebhookAsync(string evt, decimal level,
            decimal high, decimal low, decimal close)
        {
            try
            {
                var ic = System.Globalization.CultureInfo.InvariantCulture;
                string json = "{"
                    + $"\"indicator\":\"VWAPDeluxe\",\"version\":\"1.0\","
                    + $"\"symbol\":\"{InstrumentInfo?.Instrument ?? "Unknown"}\","
                    + $"\"timeframe\":\"{ChartInfo?.TimeFrame?.ToString() ?? "Unknown"}\","
                    + $"\"time\":\"{DateTime.UtcNow:yyyy-MM-ddTHH:mm:ssZ}\","
                    + $"\"event\":\"{evt}\","
                    + $"\"level\":{level.ToString("F2", ic)},"
                    + $"\"high\":{high.ToString("F2", ic)},"
                    + $"\"low\":{low.ToString("F2", ic)},"
                    + $"\"close\":{close.ToString("F2", ic)}"
                    + "}";
                await _http.PostAsync(_webhookUrl,
                    new StringContent(json, Encoding.UTF8, "application/json"))
                    .ConfigureAwait(false);
            }
            catch { }
        }
    }
}
