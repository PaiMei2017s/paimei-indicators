// ============================================================
//  ImbalancePai – ATAS Indikator (Webhook Edition)
//  Multi-Timeframe: M5 / M15 / M30 / H1 per Checkbox aktivierbar
//  Jeder Zeitrahmen hat eigene Farben (Buy/Sell).
//  Webhook-Events: "touch" und "close_above"
//
//  Version : 1.1
//  Autor   : PaiMei Trading Tools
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

[DisplayName("ImbalancePai")]
[Category("PaiMei")]
[Description("Multi-TF Imbalance Levels mit Webhook – M5/M15/M30/H1 per Checkbox.")]
public class ImbalancePai : Indicator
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
        // ── Naked Imbalance Add-on ──
        public bool    IsFilled;    // true = Price hat Zone bereits durchquert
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
    private float _labelFontSize     = 9.0f;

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
    //  Parameter – Label-Position
    // ─────────────────────────────────────────────

    private int _liveLabelOffset = 15;  // Pixel rechts von der aktuellen Kerze

    // ─────────────────────────────────────────────
    //  Parameter – Webhook
    // ─────────────────────────────────────────────

    private bool   _useWebhook = false;
    private string _webhookUrl = "https://n8n.srv1386793.hstgr.cloud/webhook/imbalancewh";

    // ─────────────────────────────────────────────
    //  Parameter – HUD
    // ─────────────────────────────────────────────

    // HUD-Position: 0=ObenLinks 1=ObenRechts 2=UntenLinks 3=UntenRechts
    private int  _hudPosition    = 3;   // Default: Unten Rechts
    private int  _hudOffsetX     = 10;
    private int  _hudOffsetY     = 10;
    private bool _showNakedCount = true;  // Naked-Counter im HUD

    // ─────────────────────────────────────────────
    //  Parameter – Naked Imbalance Add-on
    // ─────────────────────────────────────────────

    private bool _showOnlyNaked  = false;  // nur ungefüllte Zonen anzeigen
    private bool _showFilledFaded = true;  // gefüllte Zonen ausgeblendet (statt unsichtbar)
    private int  _filledAlpha    = 12;     // Alpha für gefüllte Zonen (wenn nicht versteckt)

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

    [Display(Name = "Label-Schriftgröße",          GroupName = "1. Allgemein", Order = 10)]
    [Range(6f, 20f)]
    public float LabelFontSize { get => _labelFontSize; set { _labelFontSize = value; } }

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

    // ── Label-Position ────────────────────────────────────────────────────

    [Display(Name = "Live-Label Abstand von der aktuellen Kerze (px)",
             Description = "Pixel-Abstand des Labels rechts von der aktuellen Kerze. Größerer Wert = weiter rechts. Standard: 15.",
             GroupName = "7. Label-Position", Order = 1)]
    [Range(0, 300)]
    public int LiveLabelOffset { get => _liveLabelOffset; set { _liveLabelOffset = Math.Max(0, value); } }

    [Display(Name = "Rechts-Modus: Levels am rechten Chartrand",
             Description = "Alle Levels (aktuell + Lookbacks) werden vom rechten Chartrand gezeichnet, nicht vom Entstehungs-Bar.",
             GroupName = "7. Label-Position", Order = 2)]
    public bool UseRightAnchor { get => _useRightAnchor; set { _useRightAnchor = value; } }
    private bool _useRightAnchor = false;

    [Display(Name = "Abstand von Preisachse (px)",
             Description = "Pixel-Abstand vom rechten Chartrand wenn Rechts-Modus aktiv. Standard: 200.",
             GroupName = "7. Label-Position", Order = 3)]
    [Range(0, 800)]
    public int RightAnchorOffset { get => _rightAnchorOffset; set { _rightAnchorOffset = Math.Max(0, value); } }
    private int _rightAnchorOffset = 200;

    [Display(Name = "Nur rechts der Kerzen",
             Description = "Alle Zonen beginnen erst am rechten Rand der aktuellen Kerze. " +
                           "Footprint-Daten bleiben dadurch vollständig lesbar.",
             GroupName = "7. Label-Position", Order = 4)]
    public bool RightOfCandles { get => _rightOfCandles; set { _rightOfCandles = value; } }
    private bool _rightOfCandles = false;

    // ── HUD Position ──────────────────────────────────────────────────────────

    [Display(Name = "Position (0=OL 1=OR 2=UL 3=UR)",
             Description = "HUD-Position: 0=Oben Links  1=Oben Rechts  " +
                           "2=Unten Links  3=Unten Rechts. Standard: 3 (Unten Rechts).",
             GroupName = "7b. HUD", Order = 1)]
    [Range(0, 3)]
    public int HudPosition
    { get => _hudPosition; set { _hudPosition = Math.Clamp(value, 0, 3); } }

    [Display(Name = "Abstand X (px)",  GroupName = "7b. HUD", Order = 2)]
    [Range(0, 500)]
    public int HudOffsetX
    { get => _hudOffsetX; set { _hudOffsetX = Math.Max(0, value); } }

    [Display(Name = "Abstand Y (px)",  GroupName = "7b. HUD", Order = 3)]
    [Range(0, 500)]
    public int HudOffsetY
    { get => _hudOffsetY; set { _hudOffsetY = Math.Max(0, value); } }

    [Display(Name = "Naked-Counter anzeigen",
             Description = "Zeigt im HUD wie viele offene (ungefüllte) BUY/SELL Imbalances " +
                           "über und unter dem aktuellen Preis liegen.",
             GroupName = "7b. HUD", Order = 4)]
    public bool ShowNakedCount
    { get => _showNakedCount; set { _showNakedCount = value; } }

    // ── Webhook ───────────────────────────────────────────────────────────

    [Display(Name = "Webhook aktiv?", GroupName = "8. Webhook", Order = 1)]
    public bool UseWebhook
    { get => _useWebhook; set { _useWebhook = value; RecalculateValues(); } }

    [Display(Name = "Webhook URL",    GroupName = "8. Webhook", Order = 2)]
    public string WebhookUrl
    { get => _webhookUrl; set { _webhookUrl = value; RecalculateValues(); } }

    // ── Naked Imbalance Add-on ────────────────────────────────────────────────

    [Display(Name = "Nur ungefüllte Zonen anzeigen",
             Description = "Zeigt nur Imbalance-Zonen an, die Price noch nicht durchquert hat " +
                           "(Naked Imbalances – ähnlich wie Isolated/Naked POCs). " +
                           "Lookback-Perioden bleiben unverändert – der Filter greift nur auf das Rendering.",
             GroupName = "9. Naked Imbalance", Order = 1)]
    public bool ShowOnlyNaked
    { get => _showOnlyNaked; set { _showOnlyNaked = value; RecalculateValues(); } }

    [Display(Name = "Gefüllte Zonen ausgeblendet zeigen",
             Description = "Wenn aktiv: gefüllte Zonen werden mit sehr niedrigem Alpha gerendert " +
                           "statt komplett ausgeblendet. Hilfreich zur Orientierung.",
             GroupName = "9. Naked Imbalance", Order = 2)]
    public bool ShowFilledFaded
    { get => _showFilledFaded; set { _showFilledFaded = value; } }

    [Display(Name = "Alpha gefüllte Zonen (0–80)",
             Description = "Transparenz der gefüllten Zonen wenn 'Ausgeblendet zeigen' aktiv ist.",
             GroupName = "9. Naked Imbalance", Order = 3)]
    [Range(0, 80)]
    public int FilledAlpha
    { get => _filledAlpha; set { _filledAlpha = Math.Max(0, Math.Min(80, value)); } }

    // ─────────────────────────────────────────────
    //  State
    // ─────────────────────────────────────────────

    private List<ImbalanceZone> _zones   = new List<ImbalanceZone>();
    private HashSet<decimal>    _touched = new HashSet<decimal>();
    private int                 _lastBar = -1;

    // ── Logo ──────────────────────────────────────
    private const int _logoSize = 48;
    private Bitmap?   _logoBitmap   = null;
    private List<(int dx, int dy, int w, Color col)> _logoScanlines = new();
    private int       _logoRenderedW = 0, _logoRenderedH = 0;

    // Eingebettetes Logo (Base64-kodiertes PNG) – fest im DLL kompiliert
    private const string _embeddedLogoB64 =
        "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" +
        "/9k=";

    // ─────────────────────────────────────────────
    //  Konstruktor
    // ─────────────────────────────────────────────

    public ImbalancePai()
    {
        DenyToChangePanel   = true;
        EnableCustomDrawing = true;
        SubscribeToDrawingEvents(DrawingLayouts.Historical);
        LoadLogo();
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

            // ── Naked Imbalance: gefüllte Zonen markieren ─────────────────────────
            if (_showOnlyNaked || _showFilledFaded)
                MarkFilledZones();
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
                decimal key     = zone.PriceLow;
                bool touched    = lo <= zone.PriceHigh && hi >= zone.PriceLow;
                bool closeAbove = _touched.Contains(key) && cl > zone.PriceHigh;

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
    //  Naked Imbalance: Gefüllte Zonen markieren
    //
    //  Eine Zone gilt als "gefüllt" wenn eine Kerze
    //  NACH dem Entstehungs-Bar die Zone überlappt:
    //    candle.Low  <= zone.PriceHigh  UND
    //    candle.High >= zone.PriceLow
    //  Live-Zonen werden nie als gefüllt markiert.
    // ─────────────────────────────────────────────

    private void MarkFilledZones()
    {
        if (_zones.Count == 0) return;

        int minBar = _zones
            .Where(z => !z.IsLive)
            .Select(z => z.RayStartBar)
            .DefaultIfEmpty(0)
            .Min();

        for (int b = minBar + 1; b < CurrentBar; b++)
        {
            var c = GetCandle(b);
            foreach (var zone in _zones)
            {
                if (zone.IsLive || zone.IsFilled || b <= zone.RayStartBar) continue;
                if (c.Low <= zone.PriceHigh && c.High >= zone.PriceLow)
                    zone.IsFilled = true;
            }
        }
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
                + $"\"indicator\":\"ImbalancePai\",\"version\":\"1.0\","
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
                {
                    runStart = col;
                    runColor = px;
                }
                else if (runStart >= 0 &&
                         (!visible || ColorDist(px, runColor) > 25))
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
    //  Dispose
    // ─────────────────────────────────────────────

    public override void Dispose()
    {
        _logoBitmap?.Dispose();
        base.Dispose();
    }

    // ─────────────────────────────────────────────
    //  Rendering
    // ─────────────────────────────────────────────

    protected override void OnRender(RenderContext context, DrawingLayouts layout)
    {
        if (ChartInfo is null) return;

        var region     = ChartInfo.Region;
        var font       = new RenderFont("Consolas", _labelFontSize);
        var legendFont = new RenderFont("Consolas", _labelFontSize + 1f);

        // ── TF-Legende + Naked-Counter HUD ───────────────────────────────────
        int activeTfCount = ActiveTimeframes().Count();

        // Naked-Counter berechnen
        decimal currentPrice = CurrentBar > 0 ? GetCandle(CurrentBar - 1).Close : 0m;
        int nakedBuyAbove = 0, nakedBuyBelow = 0;
        int nakedSellAbove = 0, nakedSellBelow = 0;
        if (_showNakedCount)
        {
            foreach (var z in _zones.Where(z => !z.IsFilled && !z.IsLive))
            {
                decimal mid = (z.PriceLow + z.PriceHigh) / 2m;
                if (z.IsBuying)  { if (mid >= currentPrice) nakedBuyAbove++;  else nakedBuyBelow++;  }
                else             { if (mid >= currentPrice) nakedSellAbove++; else nakedSellBelow++; }
            }
        }

        int hudRows  = activeTfCount + (_showNakedCount ? 3 : 0); // TF-Zeilen + Trennlinie + 2 Counter-Zeilen
        int hudW     = _showNakedCount ? 195 : 165;
        int hudH     = hudRows * 15 + 8;
        int legendW  = hudW;
        int legendH  = hudH;

        // Position berechnen
        int lx, ly;
        switch (_hudPosition)
        {
            case 0: // Oben Links
                lx = region.Left  + _hudOffsetX;
                ly = region.Top   + _hudOffsetY;
                break;
            case 1: // Oben Rechts
                lx = region.Right - legendW - _hudOffsetX;
                ly = region.Top   + _hudOffsetY;
                break;
            case 2: // Unten Links
                lx = region.Left  + _hudOffsetX;
                ly = region.Bottom - legendH - _hudOffsetY;
                break;
            default: // 3 = Unten Rechts (Standard)
                lx = region.Right  - legendW - _hudOffsetX;
                ly = region.Bottom - legendH - _hudOffsetY;
                break;
        }

        if (activeTfCount > 0)
        {
            context.FillRectangle(
                Color.FromArgb(150, 15, 15, 25),
                new Rectangle(lx - 4, ly - 3, legendW, legendH));
        }

        int tyBase = ly;
        foreach (int tf in ActiveTimeframes())
        {
            string tfLabel  = tf == 60 ? "H1" : $"M{tf}";
            var (buy, sell) = GetColors(tf, isLive: false);
            context.DrawString($"■ {tfLabel} BUY", legendFont,
                Color.FromArgb(220, buy.R,  buy.G,  buy.B), lx,      tyBase);
            context.DrawString($"■ SELL",           legendFont,
                Color.FromArgb(220, sell.R, sell.G, sell.B), lx + 85, tyBase);
            tyBase += 15;
        }

        // Naked-Counter Block
        if (_showNakedCount && activeTfCount > 0)
        {
            // Trennlinie
            context.DrawLine(
                new RenderPen(Color.FromArgb(80, 180, 180, 180), 1),
                lx - 2, tyBase, lx + legendW - 6, tyBase);
            tyBase += 5;

            // BUY oben/unten
            var cBuy  = Color.FromArgb(220,  80, 220,  80);
            var cSell = Color.FromArgb(220, 220,  60,  60);
            var cGray = Color.FromArgb(160, 160, 160, 160);

            context.DrawString("▲ BUY:",  legendFont, cGray, lx,       tyBase);
            context.DrawString($"{nakedBuyAbove}", legendFont,
                nakedBuyAbove > 0 ? cBuy : cGray, lx + 55, tyBase);
            context.DrawString("▼", legendFont, cGray, lx + 80, tyBase);
            context.DrawString($"{nakedBuyBelow}", legendFont,
                nakedBuyBelow > 0 ? cBuy : cGray, lx + 95, tyBase);
            tyBase += 15;

            // SELL oben/unten
            context.DrawString("▲ SELL:", legendFont, cGray, lx,       tyBase);
            context.DrawString($"{nakedSellAbove}", legendFont,
                nakedSellAbove > 0 ? cSell : cGray, lx + 55, tyBase);
            context.DrawString("▼", legendFont, cGray, lx + 80, tyBase);
            context.DrawString($"{nakedSellBelow}", legendFont,
                nakedSellBelow > 0 ? cSell : cGray, lx + 95, tyBase);
        }

        // ── Zonen ─────────────────────────────────────────────────────────
        int currentBarX = ChartInfo.GetXByBar(CurrentBar - 1);

        foreach (var zone in _zones)
        {
            // ── Naked Imbalance Filter ─────────────────────────────────────
            if (zone.IsFilled)
            {
                if (_showOnlyNaked) continue;               // komplett ausblenden
                if (!_showFilledFaded) continue;            // auch ausblenden wenn kein Fading
            }

            int yHigh = ChartInfo.GetYByPrice(zone.PriceHigh, false);
            int yLow  = ChartInfo.GetYByPrice(zone.PriceLow,  false);

            if (yHigh > region.Bottom && yLow > region.Bottom) continue;
            if (yHigh < region.Top    && yLow < region.Top)    continue;
            yHigh = Math.Max(yHigh, region.Top);
            yLow  = Math.Min(yLow,  region.Bottom);

            int xStart = _rightOfCandles
                ? currentBarX
                : (_useRightAnchor
                    ? region.Right - _rightAnchorOffset
                    : ChartInfo.GetXByBar(zone.RayStartBar));
            int xEnd   = region.Right;
            if (xStart > xEnd) continue;
            if (xStart < region.Left) xStart = region.Left;

            var (buyC, sellC) = GetColors(zone.Timeframe, zone.IsLive);
            Color baseColor   = zone.IsBuying ? buyC : sellC;
            bool  isTouched   = _touched.Contains(zone.PriceLow);

            // ── Gefüllte Zone: Alpha reduzieren ───────────────────────────
            if (zone.IsFilled)
                baseColor = Color.FromArgb(_filledAlpha, baseColor.R, baseColor.G, baseColor.B);

            // Box
            int alpha = zone.IsFilled
                ? _filledAlpha
                : (isTouched ? Math.Min(255, _boxAlpha + 40) : _boxAlpha);
            context.FillRectangle(
                Color.FromArgb(alpha, baseColor.R, baseColor.G, baseColor.B),
                new Rectangle(xStart, yHigh, xEnd - xStart, Math.Max(1, yLow - yHigh)));

            // Linie
            var pen = new RenderPen(baseColor, _lineWidth)
            {
                DashStyle = zone.IsFilled
                    ? System.Drawing.Drawing2D.DashStyle.Dash   // gefüllt = gestrichelt
                    : (zone.IsLive
                        ? System.Drawing.Drawing2D.DashStyle.Dot
                        : System.Drawing.Drawing2D.DashStyle.Solid)
            };
            int lineY = zone.IsBuying ? yHigh : yLow;
            context.DrawLine(pen, xStart, lineY, xEnd, lineY);

            // Label
            if (_showLabels && !zone.IsFilled)  // gefüllte Zonen: kein Label
            {
                string tfLabel = zone.Timeframe == 60 ? "H1" : $"M{zone.Timeframe}";
                string label   = $"[{tfLabel}] {(zone.IsBuying ? "BUY" : "SELL")}"
                               + $"{(zone.IsLive ? "~" : "")}  {zone.PriceHigh:F2}"
                               + $"  [x{zone.StackSize}]{(isTouched ? " <" : "")}";

                int labelX = (_useRightAnchor || _rightOfCandles)
                    ? xStart + 5
                    : (zone.IsLive ? currentBarX + _liveLabelOffset : xStart + 5);

                var labelColor = Color.FromArgb(200, baseColor.R, baseColor.G, baseColor.B);
                var sz         = context.MeasureString(label, font);
                int labelY     = lineY - (int)sz.Height - 3; // komplett über der Linie

                // Schwarzer Hintergrund
                context.FillRectangle(
                    Color.FromArgb(180, 10, 10, 10),
                    new Rectangle(labelX - 2, labelY - 1, (int)sz.Width + 4, (int)sz.Height + 2));

                context.DrawString(label, font, labelColor, labelX, labelY);
            }
        }

        // ── Signatur (auskommentiert – ersetzt durch Logo) ────────────────────
        // try
        // {
        //     var sig = ChartInfo.ChartContainer.Region;
        //     context.DrawString("©  Copyright Developed by PAIMEI 2026  |  ImbalancePai  v1.3",
        //         new RenderFont("Arial", 9), Color.FromArgb(187, 255, 255), sig.Left + 7, sig.Bottom - 95);
        // }
        // catch
        // {
        //     context.DrawString("©  Copyright Developed by PAIMEI 2026  |  ImbalancePai  v1.3",
        //         new RenderFont("Arial", 9), Color.FromArgb(187, 255, 255), region.Left + 7, region.Bottom - 20);
        // }

        // ── Logo (unten links, Position der ehemaligen Signatur) ─────────────
        if (_logoScanlines.Count > 0)
        {
            int logoX, logoY;
            try
            {
                var sig = ChartInfo.ChartContainer.Region;
                logoX   = sig.Left   + 7;
                logoY   = sig.Bottom - _logoRenderedH - 55;
            }
            catch
            {
                logoX   = region.Left   + 7;
                logoY   = region.Bottom - _logoRenderedH - 55;
            }
            foreach (var (dx, dy, w, col) in _logoScanlines)
                context.FillRectangle(col,
                    new Rectangle(logoX + dx, logoY + dy, w, 1));
        }
    }
}
