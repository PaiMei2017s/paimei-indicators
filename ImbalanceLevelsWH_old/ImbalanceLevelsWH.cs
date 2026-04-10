// ============================================================
//  Imbalance Levels WH – ATAS Indikator (Webhook Edition)
//  Multi-Timeframe: M5 / M15 / M30 / H1 per Checkbox aktivierbar
//  Jeder Zeitrahmen hat eigene Farben (Buy/Sell).
//  Webhook-Events: "touch" und "close_above"
//
//  Version : 2.1-WH
//  Autor   : PaiMei Trading Tools
// ============================================================

using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.ComponentModel.DataAnnotations;
using System.Drawing;
using System.Linq;
using System.Net.Http;
using System.Text;
using System.Threading.Tasks;
using ATAS.Indicators;
using OFT.Rendering.Context;
using OFT.Rendering.Settings;
using OFT.Rendering.Tools;

[DisplayName("Imbalance Levels WH")]
[Category("PaiMei")]
[Description("Multi-TF Imbalance Levels mit Webhook – M5/M15/M30/H1 per Checkbox.")]
public class ImbalanceLevelsWH : Indicator
{
    private static readonly HttpClient _http = new HttpClient { Timeout = TimeSpan.FromSeconds(5) };

    // ─────────────────────────────────────────────
    //  Interne Typen
    // ─────────────────────────────────────────────

    private class PeriodData
    {
        public int      StartBar;
        public int      EndBar;
        public DateTime PeriodStart;
    }

    private class ImbalanceZone
    {
        public decimal PriceLow;
        public decimal PriceHigh;
        public bool    IsBuying;
        public bool    IsLive;
        public int     RayStartBar;
        public int     StackSize;
        public int     Timeframe;   // 5, 15, 30, 60
    }

    // ─────────────────────────────────────────────
    //  Parameter – Allgemein
    // ─────────────────────────────────────────────

    private int   _lookbackPeriods   = 3;
    private bool  _showCurrentPeriod = true;
    private float _ratioThreshold    = 3.0f;
    private int   _minStackSize      = 2;
    private bool  _showBuying        = true;
    private bool  _showSelling       = true;
    private int   _lineWidth         = 1;
    private int   _boxAlpha          = 35;
    private bool  _showLabels        = true;
    private int   _liveLabelOffset   = 160;  // Pixel vom rechten Chartrand für aktive Zonen-Labels

    // ─────────────────────────────────────────────
    //  Parameter – Zeitrahmen
    // ─────────────────────────────────────────────

    private bool _useM5  = false;
    private bool _useM15 = true;
    private bool _useM30 = false;
    private bool _useH1  = false;

    // ─────────────────────────────────────────────
    //  Parameter – Farben
    // ─────────────────────────────────────────────

    private Color _buyColorM5   = Color.FromArgb(180,   0, 200, 220);  // Cyan
    private Color _sellColorM5  = Color.FromArgb(180, 220, 120,   0);  // Orange
    private Color _buyColorM15  = Color.FromArgb(180,  80, 220,  80);  // Lime
    private Color _sellColorM15 = Color.FromArgb(180, 220,  60,  60);  // Rot
    private Color _buyColorM30  = Color.FromArgb(180,  60, 120, 255);  // Blau
    private Color _sellColorM30 = Color.FromArgb(180, 220,  60, 200);  // Magenta
    private Color _buyColorH1   = Color.FromArgb(180, 255, 200,  40);  // Gold
    private Color _sellColorH1  = Color.FromArgb(180, 160,  60, 255);  // Violett

    // ─────────────────────────────────────────────
    //  Parameter – Webhook
    // ─────────────────────────────────────────────

    private bool   _useWebhook = false;
    private string _webhookUrl = "https://n8n.srv1386793.hstgr.cloud/webhook/imbalancewh";

    // ════════════════════════════════════════════════════════════
    //  SETTINGS
    // ════════════════════════════════════════════════════════════

    [Display(Name = "Lookback-Perioden",           GroupName = "1. Allgemein", Order = 1)]
    [Range(0, 50)]
    public int LookbackPeriods
    { get => _lookbackPeriods; set { _lookbackPeriods = Math.Max(0, value); RecalculateValues(); } }

    [Display(Name = "Aktuelle Periode anzeigen",   GroupName = "1. Allgemein", Order = 2)]
    public bool ShowCurrentPeriod
    { get => _showCurrentPeriod; set { _showCurrentPeriod = value; RecalculateValues(); } }

    [Display(Name = "Verhältnis-Schwellenwert",    GroupName = "1. Allgemein", Order = 3)]
    [Range(1.5f, 20f)]
    public float RatioThreshold
    { get => _ratioThreshold; set { _ratioThreshold = value; RecalculateValues(); } }

    [Display(Name = "Min. gestapelte Levels",      GroupName = "1. Allgemein", Order = 4)]
    [Range(1, 10)]
    public int MinStackSize
    { get => _minStackSize; set { _minStackSize = Math.Max(1, value); RecalculateValues(); } }

    [Display(Name = "Buying Imbalances (Ask>Bid)", GroupName = "1. Allgemein", Order = 5)]
    public bool ShowBuying
    { get => _showBuying; set { _showBuying = value; RecalculateValues(); } }

    [Display(Name = "Selling Imbalances (Bid>Ask)",GroupName = "1. Allgemein", Order = 6)]
    public bool ShowSelling
    { get => _showSelling; set { _showSelling = value; RecalculateValues(); } }

    [Display(Name = "Liniendicke",                 GroupName = "1. Allgemein", Order = 7)]
    [Range(1, 5)]
    public int LineWidth  { get => _lineWidth; set { _lineWidth = value; } }

    [Display(Name = "Box-Transparenz (0-255)",     GroupName = "1. Allgemein", Order = 8)]
    [Range(0, 255)]
    public int BoxAlpha   { get => _boxAlpha;  set { _boxAlpha  = value; } }

    [Display(Name = "Labels anzeigen",             GroupName = "1. Allgemein", Order = 9)]
    public bool ShowLabels { get => _showLabels; set { _showLabels = value; } }

    [Display(Name = "Live-Label Abstand vom rechten Rand (px)",
             Description = "Pixel-Abstand des Labels vom rechten Chartrand für die aktuelle (Live-)Periode. Größerer Wert = weiter links. Standard: 160.",
             GroupName = "1b. Label-Position", Order = 1)]
    [Range(20, 600)]
    public int LiveLabelOffset { get => _liveLabelOffset; set { _liveLabelOffset = Math.Max(20, value); } }

    // ── Zeitrahmen Checkboxen ─────────────────────────────────────────────

    [Display(Name = "M5  (5 Min) aktiv?",  GroupName = "2. Zeitrahmen", Order = 1)]
    public bool UseM5  { get => _useM5;  set { _useM5  = value; RecalculateValues(); } }

    [Display(Name = "M15 (15 Min) aktiv?", GroupName = "2. Zeitrahmen", Order = 2)]
    public bool UseM15 { get => _useM15; set { _useM15 = value; RecalculateValues(); } }

    [Display(Name = "M30 (30 Min) aktiv?", GroupName = "2. Zeitrahmen", Order = 3)]
    public bool UseM30 { get => _useM30; set { _useM30 = value; RecalculateValues(); } }

    [Display(Name = "H1  (1 Std) aktiv?",  GroupName = "2. Zeitrahmen", Order = 4)]
    public bool UseH1  { get => _useH1;  set { _useH1  = value; RecalculateValues(); } }

    // ── Farben M5 ─────────────────────────────────────────────────────────

    [Display(Name = "Buy-Farbe",  GroupName = "3. Farben M5",  Order = 1)]
    public Color BuyColorM5  { get => _buyColorM5;  set { _buyColorM5  = value; } }

    [Display(Name = "Sell-Farbe", GroupName = "3. Farben M5",  Order = 2)]
    public Color SellColorM5 { get => _sellColorM5; set { _sellColorM5 = value; } }

    // ── Farben M15 ────────────────────────────────────────────────────────

    [Display(Name = "Buy-Farbe",  GroupName = "4. Farben M15", Order = 1)]
    public Color BuyColorM15  { get => _buyColorM15;  set { _buyColorM15  = value; } }

    [Display(Name = "Sell-Farbe", GroupName = "4. Farben M15", Order = 2)]
    public Color SellColorM15 { get => _sellColorM15; set { _sellColorM15 = value; } }

    // ── Farben M30 ────────────────────────────────────────────────────────

    [Display(Name = "Buy-Farbe",  GroupName = "5. Farben M30", Order = 1)]
    public Color BuyColorM30  { get => _buyColorM30;  set { _buyColorM30  = value; } }

    [Display(Name = "Sell-Farbe", GroupName = "5. Farben M30", Order = 2)]
    public Color SellColorM30 { get => _sellColorM30; set { _sellColorM30 = value; } }

    // ── Farben H1 ─────────────────────────────────────────────────────────

    [Display(Name = "Buy-Farbe",  GroupName = "6. Farben H1",  Order = 1)]
    public Color BuyColorH1  { get => _buyColorH1;  set { _buyColorH1  = value; } }

    [Display(Name = "Sell-Farbe", GroupName = "6. Farben H1",  Order = 2)]
    public Color SellColorH1 { get => _sellColorH1; set { _sellColorH1 = value; } }

    // ── Webhook ───────────────────────────────────────────────────────────

    [Display(Name = "Webhook aktiv?", GroupName = "7. Webhook", Order = 1)]
    public bool UseWebhook
    { get => _useWebhook; set { _useWebhook = value; RecalculateValues(); } }

    [Display(Name = "Webhook URL",    GroupName = "7. Webhook", Order = 2)]
    public string WebhookUrl
    { get => _webhookUrl; set { _webhookUrl = value; RecalculateValues(); } }

    // ─────────────────────────────────────────────
    //  State
    // ─────────────────────────────────────────────

    private List<ImbalanceZone> _zones   = new List<ImbalanceZone>();
    private HashSet<decimal>    _touched = new HashSet<decimal>();
    private int                 _lastBar = -1;

    // ─────────────────────────────────────────────
    //  Konstruktor
    // ─────────────────────────────────────────────

    public ImbalanceLevelsWH()
    {
        DenyToChangePanel   = true;
        EnableCustomDrawing = true;
        SubscribeToDrawingEvents(DrawingLayouts.Historical);
    }

    // ─────────────────────────────────────────────
    //  Berechnung
    // ─────────────────────────────────────────────

    protected override void OnCalculate(int bar, decimal value)
    {
        if (bar == CurrentBar - 1)
        {
            _zones.Clear();
            _touched.Clear();

            foreach (int tf in ActiveTimeframes())
            {
                var allPeriods = BuildPeriods(tf);

                foreach (var period in allPeriods
                    .Where(p => p.EndBar < CurrentBar - 1)
                    .OrderByDescending(p => p.StartBar)
                    .Take(_lookbackPeriods))
                    ProcessPeriod(period, isLive: false, timeframe: tf);

                if (_showCurrentPeriod)
                {
                    var live = allPeriods
                        .Where(p => p.EndBar >= CurrentBar - 1)
                        .OrderByDescending(p => p.StartBar)
                        .FirstOrDefault();
                    if (live != null)
                        ProcessPeriod(live, isLive: true, timeframe: tf);
                }
            }
        }

        if (bar == CurrentBar && _lastBar != bar && _useWebhook
            && !string.IsNullOrEmpty(_webhookUrl) && _zones.Count > 0)
        {
            _lastBar = bar;
            var candle  = GetCandle(bar);
            decimal hi  = candle.High;
            decimal lo  = candle.Low;
            decimal cl  = candle.Close;

            foreach (var zone in _zones)
            {
                decimal key      = zone.PriceLow;
                bool touched     = lo <= zone.PriceHigh && hi >= zone.PriceLow;
                bool closeAbove  = _touched.Contains(key) && cl > zone.PriceHigh;

                if (touched && !_touched.Contains(key))
                { _touched.Add(key); _ = SendWebhookAsync("touch",       zone, hi, lo, cl); }
                else if (closeAbove)
                { _touched.Remove(key); _ = SendWebhookAsync("close_above", zone, hi, lo, cl); }
            }
        }
    }

    // ─────────────────────────────────────────────
    //  Aktive Zeitrahmen
    // ─────────────────────────────────────────────

    private IEnumerable<int> ActiveTimeframes()
    {
        if (_useM5)  yield return 5;
        if (_useM15) yield return 15;
        if (_useM30) yield return 30;
        if (_useH1)  yield return 60;
    }

    // ─────────────────────────────────────────────
    //  Perioden-Verarbeitung
    // ─────────────────────────────────────────────

    private void ProcessPeriod(PeriodData period, bool isLive, int timeframe)
    {
        var profile = AggregateAskBidProfile(period.StartBar, period.EndBar);
        if (profile.Count < _minStackSize) return;

        var sortedPrices = profile.Keys.OrderBy(p => p).ToList();

        if (_showBuying)
            foreach (var stack in FindStacks(sortedPrices, profile, buying: true))
                _zones.Add(new ImbalanceZone { PriceLow = stack.First(), PriceHigh = stack.Last(),
                    IsBuying = true,  IsLive = isLive, RayStartBar = period.EndBar,
                    StackSize = stack.Count, Timeframe = timeframe });

        if (_showSelling)
            foreach (var stack in FindStacks(sortedPrices, profile, buying: false))
                _zones.Add(new ImbalanceZone { PriceLow = stack.First(), PriceHigh = stack.Last(),
                    IsBuying = false, IsLive = isLive, RayStartBar = period.EndBar,
                    StackSize = stack.Count, Timeframe = timeframe });
    }

    private List<List<decimal>> FindStacks(
        List<decimal> sortedPrices,
        Dictionary<decimal, (long ask, long bid)> profile,
        bool buying)
    {
        var result     = new List<List<decimal>>();
        var currentRun = new List<decimal>();

        foreach (var price in sortedPrices)
        {
            var (ask, bid) = profile[price];
            bool q = buying
                ? (bid == 0 ? ask > 0 : ask > 0 && (float)ask / bid >= _ratioThreshold)
                : (ask == 0 ? bid > 0 : bid > 0 && (float)bid / ask >= _ratioThreshold);

            if (q) { currentRun.Add(price); }
            else
            {
                if (currentRun.Count >= _minStackSize) result.Add(new List<decimal>(currentRun));
                currentRun.Clear();
            }
        }
        if (currentRun.Count >= _minStackSize) result.Add(new List<decimal>(currentRun));
        return result;
    }

    // ─────────────────────────────────────────────
    //  Farb-Lookup
    // ─────────────────────────────────────────────

    private (Color buy, Color sell) GetColors(int tf, bool isLive)
    {
        Color buy, sell;
        switch (tf)
        {
            case 5:  buy = _buyColorM5;  sell = _sellColorM5;  break;
            case 15: buy = _buyColorM15; sell = _sellColorM15; break;
            case 30: buy = _buyColorM30; sell = _sellColorM30; break;
            default: buy = _buyColorH1;  sell = _sellColorH1;  break;
        }
        if (isLive)
        {
            buy  = Color.FromArgb(Math.Max(20, buy.A  / 2), buy.R,  buy.G,  buy.B);
            sell = Color.FromArgb(Math.Max(20, sell.A / 2), sell.R, sell.G, sell.B);
        }
        return (buy, sell);
    }

    // ─────────────────────────────────────────────
    //  Hilfsmethoden
    // ─────────────────────────────────────────────

    private List<PeriodData> BuildPeriods(int tfMinutes)
    {
        var result = new List<PeriodData>();
        if (CurrentBar < 2) return result;

        DateTime curStart = GetPeriodStart(GetCandle(0).Time, tfMinutes);
        int      startBar = 0;

        for (int i = 1; i < CurrentBar; i++)
        {
            DateTime cs = GetPeriodStart(GetCandle(i).Time, tfMinutes);
            if (cs != curStart)
            {
                result.Add(new PeriodData { StartBar = startBar, EndBar = i - 1, PeriodStart = curStart });
                curStart = cs; startBar = i;
            }
        }
        result.Add(new PeriodData { StartBar = startBar, EndBar = CurrentBar - 1, PeriodStart = curStart });
        return result;
    }

    private DateTime GetPeriodStart(DateTime t, int minutes)
    {
        if (minutes < 60)
            return new DateTime(t.Year, t.Month, t.Day, t.Hour, (t.Minute / minutes) * minutes, 0);
        int hours = minutes / 60;
        return new DateTime(t.Year, t.Month, t.Day, (t.Hour / hours) * hours, 0, 0);
    }

    private Dictionary<decimal, (long ask, long bid)> AggregateAskBidProfile(int startBar, int endBar)
    {
        var     profile  = new Dictionary<decimal, (long ask, long bid)>();
        decimal tickSize = InstrumentInfo.TickSize;
        if (tickSize <= 0m) tickSize = 0.25m;

        for (int b = startBar; b <= endBar && b < CurrentBar; b++)
        {
            var candle = GetCandle(b);
            for (decimal price = candle.Low; price <= candle.High + tickSize * 0.001m; price += tickSize)
            {
                var pvi = candle.GetPriceVolumeInfo(price);
                if (pvi == null) continue;
                long ask = (long)pvi.Ask, bid = (long)pvi.Bid;
                if (ask == 0 && bid == 0) continue;

                if (profile.TryGetValue(price, out var ex))
                    profile[price] = (ex.ask + ask, ex.bid + bid);
                else
                    profile[price] = (ask, bid);
            }
        }
        return profile;
    }

    // ─────────────────────────────────────────────
    //  Webhook
    // ─────────────────────────────────────────────

    private async Task SendWebhookAsync(string eventType, ImbalanceZone zone,
        decimal high, decimal low, decimal close)
    {
        try
        {
            string tfLabel = zone.Timeframe == 60 ? "H1" : $"M{zone.Timeframe}";
            string json = "{"
                + $"\"indicator\":\"ImbalanceLevelsWH\",\"version\":\"2.0-WH\","
                + $"\"symbol\":\"{InstrumentInfo?.Instrument ?? "Unknown"}\","
                + $"\"timeframe\":\"{ChartInfo?.TimeFrame?.ToString() ?? "Unknown"}\","
                + $"\"zoneTimeframe\":\"{tfLabel}\","
                + $"\"time\":\"{DateTime.UtcNow:yyyy-MM-ddTHH:mm:ssZ}\","
                + $"\"event\":\"{eventType}\","
                + $"\"direction\":\"{(zone.IsBuying ? "buying" : "selling")}\","
                + $"\"zoneLow\":{zone.PriceLow.ToString("F2",  System.Globalization.CultureInfo.InvariantCulture)},"
                + $"\"zoneHigh\":{zone.PriceHigh.ToString("F2", System.Globalization.CultureInfo.InvariantCulture)},"
                + $"\"stackSize\":{zone.StackSize},"
                + $"\"high\":{high.ToString("F2",  System.Globalization.CultureInfo.InvariantCulture)},"
                + $"\"low\":{low.ToString("F2",   System.Globalization.CultureInfo.InvariantCulture)},"
                + $"\"close\":{close.ToString("F2", System.Globalization.CultureInfo.InvariantCulture)},"
                + $"\"isLive\":{zone.IsLive.ToString().ToLower()}"
                + "}";

            await _http.PostAsync(_webhookUrl,
                new StringContent(json, Encoding.UTF8, "application/json")).ConfigureAwait(false);
        }
        catch { }
    }

    // ─────────────────────────────────────────────
    //  Rendering
    // ─────────────────────────────────────────────

    protected override void OnRender(RenderContext context, DrawingLayouts layout)
    {
        if (ChartInfo is null) return;

        var region     = ChartInfo.Region;
        var font       = new RenderFont("Consolas", 7.5f);
        var legendFont = new RenderFont("Consolas", 8.5f);

        // ── TF-Legende oben links ─────────────────────────────────────────
        int activeTfCount = ActiveTimeframes().Count();
        int legendW       = 160;
        int legendH       = activeTfCount * 15 + 6;
        int lx            = region.Right - 230;   // links vom Timer-Block
        int ly            = region.Top   + 4;

        if (activeTfCount > 0)
        {
            context.FillRectangle(
                Color.FromArgb(120, 20, 20, 30),
                new Rectangle(lx - 4, ly - 3, legendW, legendH));
        }

        foreach (int tf in ActiveTimeframes())
        {
            string tfLabel     = tf == 60 ? "H1" : $"M{tf}";
            var   (buy, sell)  = GetColors(tf, isLive: false);
            Color buyLabel     = Color.FromArgb(220, buy.R,  buy.G,  buy.B);
            Color sellLabel    = Color.FromArgb(220, sell.R, sell.G, sell.B);

            context.DrawString($"■ {tfLabel} BUY",  legendFont, buyLabel,  lx,      ly);
            context.DrawString($"■ SELL",            legendFont, sellLabel, lx + 85, ly);
            ly += 15;
        }

        // ── Zonen ────────────────────────────────────────────────────────
        foreach (var zone in _zones)
        {
            int yHigh = ChartInfo.GetYByPrice(zone.PriceHigh, false);
            int yLow  = ChartInfo.GetYByPrice(zone.PriceLow,  false);

            if (yHigh > region.Bottom && yLow > region.Bottom) continue;
            if (yHigh < region.Top    && yLow < region.Top)    continue;
            yHigh = Math.Max(yHigh, region.Top);
            yLow  = Math.Min(yLow,  region.Bottom);

            int xStart = ChartInfo.GetXByBar(zone.RayStartBar);
            int xEnd   = region.Right;
            if (xStart > xEnd) continue;
            if (xStart < region.Left) xStart = region.Left;

            var (buyC, sellC) = GetColors(zone.Timeframe, zone.IsLive);
            Color baseColor   = zone.IsBuying ? buyC : sellC;
            bool  isTouched   = _touched.Contains(zone.PriceLow);

            // Box
            int alpha   = isTouched ? Math.Min(255, _boxAlpha + 40) : _boxAlpha;
            context.FillRectangle(
                Color.FromArgb(alpha, baseColor.R, baseColor.G, baseColor.B),
                new Rectangle(xStart, yHigh, xEnd - xStart, Math.Max(1, yLow - yHigh)));

            // Linie
            var pen = new RenderPen(baseColor, _lineWidth)
            {
                DashStyle = zone.IsLive
                    ? System.Drawing.Drawing2D.DashStyle.Dot
                    : System.Drawing.Drawing2D.DashStyle.Solid
            };
            int lineY = zone.IsBuying ? yHigh : yLow;
            context.DrawLine(pen, xStart, lineY, xEnd, lineY);

            // Label
            if (_showLabels)
            {
                string tfLabel = zone.Timeframe == 60 ? "H1" : $"M{zone.Timeframe}";
                string label   = $"[{tfLabel}] {(zone.IsBuying ? "BUY" : "SELL")}"
                               + $"{(zone.IsLive ? "~" : "")}  {zone.PriceHigh:F2}"
                               + $"  [x{zone.StackSize}]{(isTouched ? " ◄" : "")}";

                // Aktive (Live) Zonen: Label rechts vom Chartrand platzieren → kein Überlapp mit Kerze.
                // Historische Zonen: Label direkt am Ray-Start (wie bisher).
                int labelX = zone.IsLive
                    ? xEnd - _liveLabelOffset
                    : xStart + 5;

                context.DrawString(label, font,
                    Color.FromArgb(200, baseColor.R, baseColor.G, baseColor.B),
                    labelX, lineY - 13);
            }
        }

        // ── Signatur ─────────────────────────────────────────────────────
        try
        {
            var sig = ChartInfo.ChartContainer.Region;
            context.DrawString("©  Copyright Developed by PAIMEI 2026  |  Imbalance Levels WH  v2.1-WH",
                new RenderFont("Arial", 9), Color.FromArgb(255, 255, 50, 50), sig.Left + 7, sig.Bottom - 95);
        }
        catch
        {
            context.DrawString("©  Copyright Developed by PAIMEI 2026  |  Imbalance Levels WH  v2.1-WH",
                new RenderFont("Arial", 9), Color.FromArgb(255, 255, 50, 50), region.Left + 7, region.Bottom - 20);
        }
    }
}
