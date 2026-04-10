// ============================================================
//  PaiDelta – ATAS Indikator
//  Kumulatives Delta (Ask-Vol minus Bid-Vol) mit Divergenz-Erkennung
//
//  Bullish Div : Preis macht tieferes Tief, Delta macht höheres Tief
//  Bearish Div : Preis macht höheres Hoch, Delta macht niedrigeres Hoch
//
//  v1.0  Session-Reset, PaintBar, HUD, Webhook, Logo
//        Zone-Integration (v1.1 geplant)
//
//  Version : 1.0
//  Autor   : PaiMei / Claude
// ============================================================

using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.ComponentModel.DataAnnotations;
using System.Drawing;
using System.IO;
using System.Linq;
using System.Net.Http;
using System.Text;
using System.Threading.Tasks;
using ATAS.Indicators;
using OFT.Rendering.Context;
using OFT.Rendering.Settings;
using OFT.Rendering.Tools;

[DisplayName("PaiDelta")]
[Category("PaiMei")]
[Description("© Copyright Created by PAIMEI 2026 | PaiDelta v1.0 – Kumulatives Delta + Divergenz")]
public class PaiDelta : Indicator
{
    private static readonly HttpClient _http = new HttpClient { Timeout = TimeSpan.FromSeconds(5) };

    // ─────────────────────────────────────────────
    //  Interner Typ
    // ─────────────────────────────────────────────

    private class DivSignal
    {
        public int     Bar;
        public bool    IsBullish;
        public decimal Price;    // Swing-Low (bullish) oder Swing-High (bearish)
        public decimal Delta;    // Kum. Delta am Signal-Bar
        // Erster Swing-Punkt für die Divergenz-Linie im Panel
        public int     PrevBar;
        public decimal PrevDelta;
    }

    // ─────────────────────────────────────────────
    //  Parameter – Allgemein
    // ─────────────────────────────────────────────

    private int  _lookbackBars  = 50;
    private int  _swingStrength = 3;
    private bool _sessionReset  = true;

    [Display(Name = "Lookback Bars (Divergenz-Fenster)",
             GroupName = "1. Allgemein", Order = 1)]
    [Range(10, 300)]
    public int LookbackBars
    { get => _lookbackBars; set { _lookbackBars = Math.Clamp(value, 10, 300); RecalculateValues(); } }

    [Display(Name = "Swing Stärke (Bars je Seite)",
             Description = "Anzahl Bars links und rechts die bestätigen, dass ein Bar ein lokales Tief/Hoch ist.",
             GroupName = "1. Allgemein", Order = 2)]
    [Range(1, 10)]
    public int SwingStrength
    { get => _swingStrength; set { _swingStrength = Math.Clamp(value, 1, 10); RecalculateValues(); } }

    [Display(Name = "Session-Reset täglich",
             Description = "Kumulatives Delta wird täglich um Mitternacht (Lokalzeit) zurückgesetzt.",
             GroupName = "1. Allgemein", Order = 3)]
    public bool SessionReset
    { get => _sessionReset; set { _sessionReset = value; RecalculateValues(); } }

    // ─────────────────────────────────────────────
    //  Parameter – PaintBar
    // ─────────────────────────────────────────────

    private bool _showPaintBar = true;
    private System.Windows.Media.Color _bullColor
        = System.Windows.Media.Color.FromArgb(160,  60, 200,  60);
    private System.Windows.Media.Color _bearColor
        = System.Windows.Media.Color.FromArgb(160, 200,  50,  50);

    [Display(Name = "PaintBar bei Divergenz",    GroupName = "2. PaintBar", Order = 1)]
    public bool ShowPaintBar
    { get => _showPaintBar; set { _showPaintBar = value; RecalculateValues(); } }

    [Display(Name = "Bullish Divergenz Farbe",   GroupName = "2. PaintBar", Order = 2)]
    public System.Windows.Media.Color BullColor
    { get => _bullColor; set { _bullColor = value; RecalculateValues(); } }

    [Display(Name = "Bearish Divergenz Farbe",   GroupName = "2. PaintBar", Order = 3)]
    public System.Windows.Media.Color BearColor
    { get => _bearColor; set { _bearColor = value; RecalculateValues(); } }

    // ─────────────────────────────────────────────
    //  Parameter – HUD
    // ─────────────────────────────────────────────

    private int _hudPosition = 1;   // 0=OL 1=OR 2=UL 3=UR
    private int _hudOffsetX  = 10;
    private int _hudOffsetY  = 10;

    [Display(Name = "Position (0=OL 1=OR 2=UL 3=UR)",
             GroupName = "3. HUD", Order = 1)]
    [Range(0, 3)]
    public int HudPosition
    { get => _hudPosition; set { _hudPosition = Math.Clamp(value, 0, 3); } }

    [Display(Name = "Offset X (px)", GroupName = "3. HUD", Order = 2)]
    [Range(0, 500)]
    public int HudOffsetX { get => _hudOffsetX; set { _hudOffsetX = Math.Max(0, value); } }

    [Display(Name = "Offset Y (px)", GroupName = "3. HUD", Order = 3)]
    [Range(0, 500)]
    public int HudOffsetY { get => _hudOffsetY; set { _hudOffsetY = Math.Max(0, value); } }

    // ─────────────────────────────────────────────
    //  Parameter – Webhook
    // ─────────────────────────────────────────────

    private bool   _useWebhook = false;
    private string _webhookUrl = "https://n8n.srv1386793.hstgr.cloud/webhook/paidelta";

    [Display(Name = "Webhook aktiv?", GroupName = "4. Webhook", Order = 1)]
    public bool UseWebhook
    { get => _useWebhook; set { _useWebhook = value; } }

    [Display(Name = "Webhook URL",    GroupName = "4. Webhook", Order = 2)]
    public string WebhookUrl
    { get => _webhookUrl; set { _webhookUrl = value; } }

    // ─────────────────────────────────────────────
    //  DataSeries
    // ─────────────────────────────────────────────

    private readonly ValueDataSeries     _deltaBarSeries;
    private readonly ValueDataSeries     _deltaCumSeries;
    private readonly PaintbarsDataSeries _paintBars;
    private readonly ValueDataSeries     _divLineSeries;

    // ─────────────────────────────────────────────
    //  State
    // ─────────────────────────────────────────────

    private decimal    _cumDelta       = 0m;
    private DateTime   _lastSessionDay = DateTime.MinValue;
    private int        _lastSignalBar  = -1;
    private DivSignal? _lastSignal     = null;

    // ── Logo ──────────────────────────────────────
    private const int  _logoSize      = 48;
    private Bitmap?    _logoBitmap    = null;
    private List<(int dx, int dy, int w, Color col)> _logoScanlines = new();
    private int        _logoRenderedW = 0, _logoRenderedH = 0;

    private const string _embeddedLogoB64 =
        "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" +
        "/9k=";

    // ─────────────────────────────────────────────
    //  Konstruktor
    // ─────────────────────────────────────────────

    public PaiDelta()
    {
        EnableCustomDrawing = true;
        SubscribeToDrawingEvents(DrawingLayouts.Historical);

        _deltaBarSeries = new ValueDataSeries("Bar Delta")
        {
            Color         = System.Windows.Media.Colors.DodgerBlue,
            VisualType    = VisualMode.Histogram,
            ShowZeroValue = true,
            IsHidden      = false
        };

        _deltaCumSeries = new ValueDataSeries("Kum. Delta")
        {
            Color         = System.Windows.Media.Color.FromArgb(255, 200, 200, 200),
            VisualType    = VisualMode.Line,
            ShowZeroValue = false,
            IsHidden      = false
        };

        _paintBars = new PaintbarsDataSeries("PaintBars") { IsHidden = true };

        _divLineSeries = new ValueDataSeries("Div Linie")
        {
            Color         = System.Windows.Media.Color.FromArgb(200, 220, 80, 80),
            VisualType    = VisualMode.Line,
            ShowZeroValue = false,
            Width         = 2,
            IsHidden      = false
        };

        DataSeries[0] = _deltaBarSeries;
        DataSeries.Add(_deltaCumSeries);
        DataSeries.Add(_paintBars);
        DataSeries.Add(_divLineSeries);

        LoadLogo();
    }

    // ─────────────────────────────────────────────
    //  OnCalculate
    // ─────────────────────────────────────────────

    protected override void OnCalculate(int bar, decimal value)
    {
        // ── Reset bei Bar 0 (RecalculateValues-Sicherheit) ───────────────
        if (bar == 0)
        {
            _cumDelta        = 0m;
            _lastSessionDay  = DateTime.MinValue;
            _lastSignalBar   = -1;
            _lastSignal      = null;
            _divLineSeries[0] = 0m;  // Series-Reset
        }

        // ── Delta per Bar (Ask-Vol minus Bid-Vol) ─────────────────────────
        decimal barDelta    = ComputeBarDelta(bar);
        _deltaBarSeries[bar] = barDelta;

        // ── Kumulatives Delta (optional Session-Reset) ────────────────────
        if (_sessionReset)
        {
            var candle    = GetCandle(bar);
            var localTime = DateTime.SpecifyKind(candle.Time, DateTimeKind.Utc).ToLocalTime();
            if (localTime.Date != _lastSessionDay)
            {
                _cumDelta       = 0m;
                _lastSessionDay = localTime.Date;
            }
        }
        _cumDelta           += barDelta;
        _deltaCumSeries[bar]  = _cumDelta;

        // ── Nur auf dem letzten Bar: Divergenz suchen ─────────────────────
        if (bar != CurrentBar - 1) return;
        if (bar < _lookbackBars + _swingStrength * 2) return;

        var (bullBar, bearBar,
             prevBullBar, prevBullDelta,
             prevBearBar, prevBearDelta) = DetectDivergence(bar);

        // PaintBar: divergierende Bars einfärben
        if (_showPaintBar)
        {
            if (bullBar >= 0)
            {
                for (int b = bullBar; b <= bar; b++)
                    _paintBars[b] = _bullColor;
            }
            else if (bearBar >= 0)
            {
                for (int b = bearBar; b <= bar; b++)
                    _paintBars[b] = _bearColor;
            }
        }

        // Signal merken + Webhook + Divergenz-Linie in Series füllen
        bool newSignal = false;
        if (bullBar >= 0 && bullBar != _lastSignalBar)
        {
            _lastSignalBar = bullBar;
            _lastSignal    = new DivSignal
            {
                Bar        = bullBar,
                IsBullish  = true,
                Price      = GetCandle(bullBar).Low,
                Delta      = _deltaCumSeries[bullBar],
                PrevBar    = prevBullBar,
                PrevDelta  = prevBullDelta
            };
            newSignal = true;
            if (_useWebhook && !string.IsNullOrEmpty(_webhookUrl))
                _ = SendWebhookAsync(_lastSignal);
        }
        else if (bearBar >= 0 && bearBar != _lastSignalBar)
        {
            _lastSignalBar = bearBar;
            _lastSignal    = new DivSignal
            {
                Bar        = bearBar,
                IsBullish  = false,
                Price      = GetCandle(bearBar).High,
                Delta      = _deltaCumSeries[bearBar],
                PrevBar    = prevBearBar,
                PrevDelta  = prevBearDelta
            };
            newSignal = true;
            if (_useWebhook && !string.IsNullOrEmpty(_webhookUrl))
                _ = SendWebhookAsync(_lastSignal);
        }

        // Divergenz-Linie als DataSeries füllen (ATAS rendert im Sub-Panel)
        if (newSignal && _lastSignal != null && _lastSignal.PrevBar >= 0)
        {
            // Komplettes Fenster löschen
            for (int b = 0; b <= bar; b++)
                _divLineSeries[b] = 0m;

            int    b1 = _lastSignal.PrevBar;
            int    b2 = _lastSignal.Bar;

            // Peak des Kum. Delta zwischen PrevBar und Bar finden
            int     peakBar   = b1;
            decimal peakDelta = _deltaCumSeries[b1];
            for (int b = b1; b <= b2; b++)
            {
                decimal v = _deltaCumSeries[b];
                if (_lastSignal.IsBullish ? v < peakDelta : v > peakDelta)
                { peakDelta = v; peakBar = b; }
            }

            // Nur den abfallenden Teil füllen: Peak → Signal-Bar
            for (int b = peakBar; b <= b2; b++)
                _divLineSeries[b] = _deltaCumSeries[b];
        }
    }

    // ─────────────────────────────────────────────
    //  Delta-Berechnung per Bar
    //  (Ask-Vol minus Bid-Vol, summiert über alle
    //   Preisniveaus wie in ImbalancePai bewährt)
    // ─────────────────────────────────────────────

    private decimal ComputeBarDelta(int bar)
    {
        var     candle   = GetCandle(bar);
        decimal tick     = InstrumentInfo?.TickSize ?? 0.25m;
        if (tick <= 0m) tick = 0.25m;

        long totalAsk = 0, totalBid = 0;
        for (decimal p = candle.Low; p <= candle.High + tick * 0.001m; p += tick)
        {
            var pvi = candle.GetPriceVolumeInfo(p);
            if (pvi == null) continue;
            totalAsk += (long)pvi.Ask;
            totalBid += (long)pvi.Bid;
        }
        return totalAsk - totalBid;
    }

    // ─────────────────────────────────────────────
    //  Divergenz-Erkennung
    //
    //  Gibt (bullBar, bearBar) zurück  → -1 = keine.
    //
    //  Bullish : Preis  tieferes Tief  + Delta  höheres Tief  → Absorption
    //  Bearish : Preis  höheres Hoch   + Delta  niedrigeres Hoch → Erschöpfung
    // ─────────────────────────────────────────────

    private (int bullBar, int bearBar,
             int prevBullBar, decimal prevBullDelta,
             int prevBearBar, decimal prevBearDelta)
        DetectDivergence(int currentBar)
    {
        int start = Math.Max(_swingStrength, currentBar - _lookbackBars);
        int end   = currentBar - _swingStrength;

        var swingLows  = new List<(int bar, decimal price, decimal delta)>();
        var swingHighs = new List<(int bar, decimal price, decimal delta)>();

        for (int i = start; i <= end; i++)
        {
            decimal lo = GetCandle(i).Low;
            decimal hi = GetCandle(i).High;
            bool isLow = true, isHigh = true;

            for (int j = i - _swingStrength; j <= i + _swingStrength; j++)
            {
                if (j == i || j < 0 || j >= CurrentBar) continue;
                decimal cLo = GetCandle(j).Low;
                decimal cHi = GetCandle(j).High;
                if (cLo < lo) isLow  = false;
                if (cHi > hi) isHigh = false;
                if (!isLow && !isHigh) break;
            }

            if (isLow)  swingLows.Add((i, lo, _deltaCumSeries[i]));
            if (isHigh) swingHighs.Add((i, hi, _deltaCumSeries[i]));
        }

        int     bullBar = -1, bearBar = -1;
        int     prevBullBar = -1, prevBearBar = -1;
        decimal prevBullDelta = 0m, prevBearDelta = 0m;

        if (swingLows.Count >= 2)
        {
            var (b1, p1, d1) = swingLows[swingLows.Count - 2];
            var (b2, p2, d2) = swingLows[swingLows.Count - 1];
            if (p2 < p1 && d2 > d1)
            {
                bullBar      = b2;
                prevBullBar  = b1;
                prevBullDelta = d1;
            }
        }

        if (swingHighs.Count >= 2)
        {
            var (b1, p1, d1) = swingHighs[swingHighs.Count - 2];
            var (b2, p2, d2) = swingHighs[swingHighs.Count - 1];
            if (p2 > p1 && d2 < d1)
            {
                bearBar      = b2;
                prevBearBar  = b1;
                prevBearDelta = d1;
            }
        }

        return (bullBar, bearBar, prevBullBar, prevBullDelta, prevBearBar, prevBearDelta);
    }

    // ─────────────────────────────────────────────
    //  Webhook
    // ─────────────────────────────────────────────

    private async Task SendWebhookAsync(DivSignal signal)
    {
        try
        {
            string json = "{"
                + $"\"indicator\":\"PaiDelta\",\"version\":\"1.0\","
                + $"\"symbol\":\"{InstrumentInfo?.Instrument ?? "Unknown"}\","
                + $"\"timeframe\":\"{ChartInfo?.TimeFrame?.ToString() ?? "Unknown"}\","
                + $"\"time\":\"{DateTime.UtcNow:yyyy-MM-ddTHH:mm:ssZ}\","
                + $"\"type\":\"{(signal.IsBullish ? "bullish_div" : "bearish_div")}\","
                + $"\"price\":{signal.Price.ToString("F2",  System.Globalization.CultureInfo.InvariantCulture)},"
                + $"\"delta\":{signal.Delta.ToString("F0",  System.Globalization.CultureInfo.InvariantCulture)}"
                + "}";

            await _http.PostAsync(_webhookUrl,
                new StringContent(json, Encoding.UTF8, "application/json")).ConfigureAwait(false);
        }
        catch { }
    }

    // ─────────────────────────────────────────────
    //  Logo laden + Scanlines vorberechnen
    // ─────────────────────────────────────────────

    private void LoadLogo()
    {
        try
        {
            _logoBitmap?.Dispose();
            _logoBitmap = null;
            _logoScanlines.Clear();
            _logoRenderedW = _logoRenderedH = 0;

            Image? source = null;
            try
            {
                byte[] bytes = Convert.FromBase64String(_embeddedLogoB64);
                using var ms = new MemoryStream(bytes);
                source = Image.FromStream(ms);
            }
            catch { }

            if (source == null) return;

            float scale   = Math.Min((float)_logoSize / source.Width,
                                     (float)_logoSize / source.Height);
            int   scaledW = Math.Max(1, (int)(source.Width  * scale));
            int   scaledH = Math.Max(1, (int)(source.Height * scale));

            _logoBitmap    = new Bitmap(source, new Size(scaledW, scaledH));
            _logoRenderedW = scaledW;
            _logoRenderedH = scaledH;
            source.Dispose();

            PrecomputeScanlines();
        }
        catch { _logoBitmap = null; _logoScanlines.Clear(); }
    }

    private void PrecomputeScanlines()
    {
        _logoScanlines.Clear();
        if (_logoBitmap == null) return;

        for (int row = 0; row < _logoBitmap.Height; row++)
        {
            int   runStart = -1;
            Color runColor = Color.Transparent;

            for (int col = 0; col <= _logoBitmap.Width; col++)
            {
                Color px      = col < _logoBitmap.Width
                    ? _logoBitmap.GetPixel(col, row)
                    : Color.Transparent;
                bool  visible = px.A > 10;

                if (visible && runStart == -1)
                { runStart = col; runColor = px; }
                else if (runStart >= 0 && (!visible || ColorDist(px, runColor) > 25))
                {
                    _logoScanlines.Add((runStart, row, col - runStart,
                        Color.FromArgb(runColor.A, runColor.R, runColor.G, runColor.B)));
                    runStart = visible ? col : -1;
                    if (visible) runColor = px;
                }
            }
        }
    }

    private static int ColorDist(Color a, Color b)
        => Math.Abs(a.R - b.R) + Math.Abs(a.G - b.G) + Math.Abs(a.B - b.B);

    // ─────────────────────────────────────────────
    //  OnRender
    // ─────────────────────────────────────────────

    protected override void OnRender(RenderContext context, DrawingLayouts layout)
    {
        if (ChartInfo is null) return;

        var region   = ChartInfo.Region;
        var hudFont  = new RenderFont("Arial", 10);
        var hudSmall = new RenderFont("Arial",  9);

        // ── HUD ───────────────────────────────────────────────────────────
        string hudLine1 = _lastSignal == null
            ? "kein Signal"
            : (_lastSignal.IsBullish ? "▲  BULLISH DIV" : "▼  BEARISH DIV");
        string hudLine2 = _lastSignal == null
            ? ""
            : $"Δ  {_lastSignal.Delta:F0}   @  {_lastSignal.Price:F2}";

        int hudW = 175, hudH = _lastSignal != null ? 44 : 28;

        int hx, hy;
        switch (_hudPosition)
        {
            case 0: hx = region.Left  + _hudOffsetX;
                    hy = region.Top   + _hudOffsetY; break;
            case 1: hx = region.Right - hudW - _hudOffsetX;
                    hy = region.Top   + _hudOffsetY; break;
            case 2: hx = region.Left  + _hudOffsetX;
                    hy = region.Bottom - hudH - _hudOffsetY; break;
            default: hx = region.Right - hudW - _hudOffsetX;
                     hy = region.Bottom - hudH - _hudOffsetY; break;
        }

        context.FillRectangle(Color.FromArgb(160, 10, 10, 20),
            new Rectangle(hx, hy, hudW, hudH));
        context.DrawRectangle(new RenderPen(Color.FromArgb(80, 100, 100, 140), 1),
            new Rectangle(hx, hy, hudW, hudH));

        Color sigColor = _lastSignal == null
            ? Color.FromArgb(140, 140, 140)
            : (_lastSignal.IsBullish
                ? Color.FromArgb( 80, 220,  80)
                : Color.FromArgb(220,  60,  60));

        context.DrawString(hudLine1, hudFont, sigColor, hx + 6, hy + 5);

        if (!string.IsNullOrEmpty(hudLine2))
            context.DrawString(hudLine2, hudSmall,
                Color.FromArgb(160, 160, 160), hx + 6, hy + 24);

        // ── Logo (unten links im Sub-Panel) ───────────────────────────────
        if (_logoScanlines.Count > 0)
        {
            int logoX = region.Left + 7;
            int logoY = region.Bottom - _logoRenderedH - 4;
            foreach (var (dx, dy, w, col) in _logoScanlines)
                context.FillRectangle(col, new Rectangle(logoX + dx, logoY + dy, w, 1));
        }
    }

    // ─────────────────────────────────────────────
    //  Dispose
    // ─────────────────────────────────────────────

    public override void Dispose()
    {
        _logoBitmap?.Dispose();
        base.Dispose();
    }
}
