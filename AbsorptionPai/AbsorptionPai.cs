// ============================================================
//  AbsorptionPai – ATAS Indikator (Webhook Edition)
//  Multi-Timeframe: M5 / M15 / M30 / H1 per Checkbox aktivierbar
//
//  v1.5: Zwei Ratio-Modi zum Vergleich mit ATAS-Original:
//    Mode 0 – Same-Level:  Bid[P] / Ask[P]
//    Mode 1 – Diagonal:    Bid[P] / Ask[P+1]  (wie Imbalance)
//
//  Debug-Modus: Zeigt Bid/Ask-Werte + Ratio pro Tick direkt
//  im Chart an der zuletzt gescannten Kerze an.
//
//  Version : 1.5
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

[DisplayName("AbsorptionPai")]
[Category("PaiMei")]
[Description("Multi-TF Absorptionszonen – Bullish/Bearish Footprint-Erkennung per M5/M15/M30/H1.")]
public class AbsorptionPai : Indicator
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

    private class AbsorptionLevel
    {
        public decimal ZoneLow;
        public decimal ZoneHigh;
        public bool    IsBullish;
        public bool    IsLive;
        public int     RayStartBar;
        public long    AbsorbedVolume;
        public int     StackSize;
        public int     Timeframe;
    }

    // Debug-Eintrag für Render-Overlay
    private class DebugTick
    {
        public decimal Price;
        public long    Bid;
        public long    Ask;
        public long    BidCompare;  // verglichener Ask-Wert (Mode 1: Ask[P+1])
        public float   Ratio;
        public bool    Qualifies;
    }

    // ─────────────────────────────────────────────
    //  Parameter – Allgemein
    // ─────────────────────────────────────────────

    private int   _lookbackPeriods    = 3;
    private bool  _showCurrentPeriod  = true;
    private float _ratioThreshold     = 2.5f;
    private int   _minStackSize       = 5;
    private long  _minAbsorbedVolume  = 15;
    private int   _minBodyTicks       = 2;
    private int   _maxLevelsPerPeriod = 5;
    private bool  _showBullish        = true;
    private bool  _showBearish        = true;
    private int   _lineWidth          = 1;
    private int   _boxAlpha           = 40;
    private bool  _showLabels         = true;
    private float _labelFontSize      = 9.0f;
    private int   _ratioMode          = 0;       // 0=Same-Level, 1=Diagonal
    private bool  _debugMode          = false;
    private int   _debugBar           = 1;       // Wie viele Bars von rechts (1=letzte Kerze)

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

    private Color _bullColorM5   = Color.FromArgb(220,   0, 255, 240);
    private Color _bearColorM5   = Color.FromArgb(220, 255, 235,   0);
    private Color _bullColorM15  = Color.FromArgb(220,   0, 255, 240);
    private Color _bearColorM15  = Color.FromArgb(220, 255, 235,   0);
    private Color _bullColorM30  = Color.FromArgb(220,   0, 255, 240);
    private Color _bearColorM30  = Color.FromArgb(220, 255, 235,   0);
    private Color _bullColorH1   = Color.FromArgb(220,   0, 255, 240);
    private Color _bearColorH1   = Color.FromArgb(220, 255, 235,   0);

    // ─────────────────────────────────────────────
    //  Parameter – Label-Position
    // ─────────────────────────────────────────────

    private int  _liveLabelOffset   = 15;
    private bool _useRightAnchor    = false;
    private int  _rightAnchorOffset = 200;

    // ─────────────────────────────────────────────
    //  Parameter – Webhook
    // ─────────────────────────────────────────────

    private bool   _useWebhook = false;
    private string _webhookUrl = "https://n8n.srv1386793.hstgr.cloud/webhook/absorptionpai";

    // ════════════════════════════════════════════════════════════
    //  SETTINGS
    // ════════════════════════════════════════════════════════════

    [Display(Name = "Lookback-Perioden",            GroupName = "1. Allgemein", Order = 1)]
    [Range(0, 50)]
    public int LookbackPeriods
    { get => _lookbackPeriods; set { _lookbackPeriods = Math.Max(0, value); RecalculateValues(); } }

    [Display(Name = "Aktuelle Periode anzeigen",    GroupName = "1. Allgemein", Order = 2)]
    public bool ShowCurrentPeriod
    { get => _showCurrentPeriod; set { _showCurrentPeriod = value; RecalculateValues(); } }

    [Display(Name = "Ratio (Bid/Ask Multiplikator)",
             Description = "Bid/Ask-Verhältnis pro Level. 2.5 = ATAS-Original 250.",
             GroupName = "1. Allgemein", Order = 3)]
    [Range(1.0f, 20f)]
    public float RatioThreshold
    { get => _ratioThreshold; set { _ratioThreshold = value; RecalculateValues(); } }

    [Display(Name = "Ratio-Modus",
             Description = "0 = Same-Level: Bid[P]/Ask[P]  (aktuell)\n" +
                           "1 = Diagonal:   Bid[P]/Ask[P+1] (wie Imbalance-Kreuzlogik)\n" +
                           "Beide Modi testen und mit ATAS-Original vergleichen!",
             GroupName = "1. Allgemein", Order = 4)]
    [Range(0, 1)]
    public int RatioMode
    { get => _ratioMode; set { _ratioMode = value; RecalculateValues(); } }

    [Display(Name = "Min. gestapelte Levels",
             Description = "Entspricht 'Stacked levels' im ATAS-Original. Standard: 5.",
             GroupName = "1. Allgemein", Order = 5)]
    [Range(1, 10)]
    public int MinStackSize
    { get => _minStackSize; set { _minStackSize = Math.Max(1, value); RecalculateValues(); } }

    [Display(Name = "Min. Volumen pro Level (0=aus)",
             Description = "Bid >= X pro Tick (Bullish) / Ask >= X pro Tick (Bearish). " +
                           "Entspricht 'Minimum Volume' im ATAS-Original. Standard: 15.",
             GroupName = "1. Allgemein", Order = 6)]
    [Range(0, 100000)]
    public long MinAbsorbedVolume
    { get => _minAbsorbedVolume; set { _minAbsorbedVolume = Math.Max(0, value); RecalculateValues(); } }

    [Display(Name = "Min. Kerzenkörper (Ticks)",
             Description = "0 = deaktiviert.",
             GroupName = "1. Allgemein", Order = 7)]
    [Range(0, 50)]
    public int MinBodyTicks
    { get => _minBodyTicks; set { _minBodyTicks = Math.Max(0, value); RecalculateValues(); } }

    [Display(Name = "Max. Levels pro Periode",      GroupName = "1. Allgemein", Order = 8)]
    [Range(1, 20)]
    public int MaxLevelsPerPeriod
    { get => _maxLevelsPerPeriod; set { _maxLevelsPerPeriod = Math.Max(1, value); RecalculateValues(); } }

    [Display(Name = "Bullish Absorption anzeigen",  GroupName = "1. Allgemein", Order = 9)]
    public bool ShowBullish
    { get => _showBullish; set { _showBullish = value; RecalculateValues(); } }

    [Display(Name = "Bearish Absorption anzeigen",  GroupName = "1. Allgemein", Order = 10)]
    public bool ShowBearish
    { get => _showBearish; set { _showBearish = value; RecalculateValues(); } }

    [Display(Name = "Liniendicke",                  GroupName = "1. Allgemein", Order = 11)]
    [Range(1, 5)]
    public int LineWidth { get => _lineWidth; set { _lineWidth = value; } }

    [Display(Name = "Box-Transparenz (0–255)",      GroupName = "1. Allgemein", Order = 12)]
    [Range(0, 255)]
    public int BoxAlpha { get => _boxAlpha; set { _boxAlpha = value; } }

    [Display(Name = "Labels anzeigen",              GroupName = "1. Allgemein", Order = 13)]
    public bool ShowLabels { get => _showLabels; set { _showLabels = value; } }

    [Display(Name = "Label-Schriftgröße",           GroupName = "1. Allgemein", Order = 14)]
    [Range(6f, 20f)]
    public float LabelFontSize { get => _labelFontSize; set { _labelFontSize = value; } }

    // ── Debug ─────────────────────────────────────────────────────────────

    [Display(Name = "Debug-Modus aktiv",
             Description = "Zeigt Bid/Ask/Ratio pro Tick an der gewählten Kerze im Chart. " +
                           "Grün = qualifiziert, Rot = nicht qualifiziert. " +
                           "Zum direkten Vergleich mit dem ATAS-Original-Footprint.",
             GroupName = "1b. Debug", Order = 1)]
    public bool DebugMode
    { get => _debugMode; set { _debugMode = value; RecalculateValues(); } }

    [Display(Name = "Debug: Kerze von rechts (1=aktuell)",
             Description = "Welche Kerze debuggen? 1 = letzte Kerze, 2 = vorletzte, usw.",
             GroupName = "1b. Debug", Order = 2)]
    [Range(1, 50)]
    public int DebugBar
    { get => _debugBar; set { _debugBar = Math.Max(1, value); RecalculateValues(); } }

    // ── Zeitrahmen ────────────────────────────────────────────────────────

    [Display(Name = "M5  (5 Min) aktiv?",  GroupName = "2. Zeitrahmen", Order = 1)]
    public bool UseM5  { get => _useM5;  set { _useM5  = value; RecalculateValues(); } }

    [Display(Name = "M15 (15 Min) aktiv?", GroupName = "2. Zeitrahmen", Order = 2)]
    public bool UseM15 { get => _useM15; set { _useM15 = value; RecalculateValues(); } }

    [Display(Name = "M30 (30 Min) aktiv?", GroupName = "2. Zeitrahmen", Order = 3)]
    public bool UseM30 { get => _useM30; set { _useM30 = value; RecalculateValues(); } }

    [Display(Name = "H1  (1 Std) aktiv?",  GroupName = "2. Zeitrahmen", Order = 4)]
    public bool UseH1  { get => _useH1;  set { _useH1  = value; RecalculateValues(); } }

    // ── Farben ────────────────────────────────────────────────────────────

    [Display(Name = "Bull-Farbe", GroupName = "3. Farben M5",  Order = 1)]
    public Color BullColorM5  { get => _bullColorM5;  set { _bullColorM5  = value; } }
    [Display(Name = "Bear-Farbe", GroupName = "3. Farben M5",  Order = 2)]
    public Color BearColorM5  { get => _bearColorM5;  set { _bearColorM5  = value; } }

    [Display(Name = "Bull-Farbe", GroupName = "4. Farben M15", Order = 1)]
    public Color BullColorM15 { get => _bullColorM15; set { _bullColorM15 = value; } }
    [Display(Name = "Bear-Farbe", GroupName = "4. Farben M15", Order = 2)]
    public Color BearColorM15 { get => _bearColorM15; set { _bearColorM15 = value; } }

    [Display(Name = "Bull-Farbe", GroupName = "5. Farben M30", Order = 1)]
    public Color BullColorM30 { get => _bullColorM30; set { _bullColorM30 = value; } }
    [Display(Name = "Bear-Farbe", GroupName = "5. Farben M30", Order = 2)]
    public Color BearColorM30 { get => _bearColorM30; set { _bearColorM30 = value; } }

    [Display(Name = "Bull-Farbe", GroupName = "6. Farben H1",  Order = 1)]
    public Color BullColorH1  { get => _bullColorH1;  set { _bullColorH1  = value; } }
    [Display(Name = "Bear-Farbe", GroupName = "6. Farben H1",  Order = 2)]
    public Color BearColorH1  { get => _bearColorH1;  set { _bearColorH1  = value; } }

    // ── Label-Position ───────────────────────────────────────────────────

    [Display(Name = "Live-Label Abstand (px)",      GroupName = "7. Label-Position", Order = 1)]
    [Range(0, 300)]
    public int LiveLabelOffset { get => _liveLabelOffset; set { _liveLabelOffset = Math.Max(0, value); } }

    [Display(Name = "Rechts-Modus",                 GroupName = "7. Label-Position", Order = 2)]
    public bool UseRightAnchor { get => _useRightAnchor; set { _useRightAnchor = value; } }

    [Display(Name = "Abstand von Preisachse (px)",  GroupName = "7. Label-Position", Order = 3)]
    [Range(0, 800)]
    public int RightAnchorOffset { get => _rightAnchorOffset; set { _rightAnchorOffset = Math.Max(0, value); } }

    // ── Webhook ──────────────────────────────────────────────────────────

    [Display(Name = "Webhook aktiv?", GroupName = "8. Webhook", Order = 1)]
    public bool UseWebhook
    { get => _useWebhook; set { _useWebhook = value; RecalculateValues(); } }

    [Display(Name = "Webhook URL",    GroupName = "8. Webhook", Order = 2)]
    public string WebhookUrl
    { get => _webhookUrl; set { _webhookUrl = value; RecalculateValues(); } }

    // ─────────────────────────────────────────────
    //  State
    // ─────────────────────────────────────────────

    private List<AbsorptionLevel> _levels     = new List<AbsorptionLevel>();
    private List<DebugTick>       _debugTicks = new List<DebugTick>();
    private int                   _debugBarIndex = -1;
    private HashSet<decimal>      _touched    = new HashSet<decimal>();
    private int                   _lastBar    = -1;

    // ─────────────────────────────────────────────
    //  Konstruktor
    // ─────────────────────────────────────────────

    public AbsorptionPai()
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
            _levels.Clear();
            _touched.Clear();
            _debugTicks.Clear();
            _debugBarIndex = -1;

            // Debug: Ziel-Bar berechnen
            if (_debugMode)
            {
                int target = CurrentBar - _debugBar;
                if (target >= 0)
                {
                    _debugBarIndex = target;
                    BuildDebugTicks(target);
                }
            }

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
            && !string.IsNullOrEmpty(_webhookUrl) && _levels.Count > 0)
        {
            _lastBar = bar;
            var     candle = GetCandle(bar);
            decimal hi = candle.High, lo = candle.Low, cl = candle.Close;

            foreach (var lvl in _levels)
            {
                decimal key     = lvl.IsBullish ? lvl.ZoneLow : lvl.ZoneHigh;
                bool    touched = lo <= lvl.ZoneHigh && hi >= lvl.ZoneLow;

                if (touched && !_touched.Contains(key))
                { _touched.Add(key);    _ = SendWebhookAsync("touch",  lvl, hi, lo, cl); }
                else if (!touched && _touched.Contains(key))
                { _touched.Remove(key); _ = SendWebhookAsync("bounce", lvl, hi, lo, cl); }
            }
        }
    }

    // ─────────────────────────────────────────────
    //  Debug-Ticks aufbauen (Bullish, von Low aufwärts)
    // ─────────────────────────────────────────────

    private void BuildDebugTicks(int bar)
    {
        var candle = GetCandle(bar);
        if (candle.Volume == 0m) return;

        decimal tick      = InstrumentInfo?.TickSize ?? 0.25m;
        if (tick <= 0m) tick = 0.25m;
        decimal tradedLow = GetTradedLow(candle, tick);

        // Alle Ticks von tradedLow aufwärts einsammeln
        var allPvi = new List<(decimal price, long bid, long ask)>();
        for (decimal p = tradedLow; p <= candle.High + tick * 0.001m; p += tick)
        {
            var pvi = candle.GetPriceVolumeInfo(p);
            if (pvi == null) break;
            long b = (long)pvi.Bid, a = (long)pvi.Ask;
            if (b == 0 && a == 0) break;
            allPvi.Add((p, b, a));
        }

        for (int i = 0; i < allPvi.Count; i++)
        {
            var (price, bid, ask) = allPvi[i];

            long  compareAsk;
            float ratio;

            if (_ratioMode == 0)
            {
                // Same-Level: Bid[P] / Ask[P]
                compareAsk = ask;
                ratio = ask == 0 ? 99f : (float)bid / ask;
            }
            else
            {
                // Diagonal: Bid[P] / Ask[P+1]
                compareAsk = (i + 1 < allPvi.Count) ? allPvi[i + 1].ask : 0;
                ratio = compareAsk == 0 ? 99f : (float)bid / compareAsk;
            }

            bool volOk   = _minAbsorbedVolume <= 0 || bid >= _minAbsorbedVolume;
            bool ratioOk = ratio >= _ratioThreshold;

            _debugTicks.Add(new DebugTick
            {
                Price      = price,
                Bid        = bid,
                Ask        = ask,
                BidCompare = compareAsk,
                Ratio      = ratio,
                Qualifies  = volOk && ratioOk
            });
        }
    }

    // ─────────────────────────────────────────────
    //  Perioden-Verarbeitung
    // ─────────────────────────────────────────────

    private void ProcessPeriod(PeriodData period, bool isLive, int timeframe)
    {
        var candidates = new List<AbsorptionLevel>();
        for (int b = period.StartBar; b <= period.EndBar && b < CurrentBar; b++)
            FindAbsorption(b, isLive, timeframe, candidates);

        _levels.AddRange(candidates.Where(l =>  l.IsBullish)
            .OrderByDescending(l => l.AbsorbedVolume).Take(_maxLevelsPerPeriod));
        _levels.AddRange(candidates.Where(l => !l.IsBullish)
            .OrderByDescending(l => l.AbsorbedVolume).Take(_maxLevelsPerPeriod));
    }

    // ─────────────────────────────────────────────
    //  Traded Low/High Helpers (Phantom-Level-Fix)
    // ─────────────────────────────────────────────

    private decimal GetTradedLow(IndicatorCandle candle, decimal tick)
    {
        for (decimal p = candle.Low; p <= candle.High + tick * 0.001m; p += tick)
        {
            var pvi = candle.GetPriceVolumeInfo(p);
            if (pvi != null && ((long)pvi.Bid + (long)pvi.Ask) > 0) return p;
        }
        return candle.Low;
    }

    private decimal GetTradedHigh(IndicatorCandle candle, decimal tick)
    {
        for (decimal p = candle.High; p >= candle.Low - tick * 0.001m; p -= tick)
        {
            var pvi = candle.GetPriceVolumeInfo(p);
            if (pvi != null && ((long)pvi.Bid + (long)pvi.Ask) > 0) return p;
        }
        return candle.High;
    }

    // ─────────────────────────────────────────────
    //  Absorptions-Erkennung
    // ─────────────────────────────────────────────

    private void FindAbsorption(int bar, bool isLive, int timeframe,
                                List<AbsorptionLevel> candidates)
    {
        var candle = GetCandle(bar);
        if (candle.Volume == 0m) return;

        decimal tick = InstrumentInfo?.TickSize ?? 0.25m;
        if (tick <= 0m) tick = 0.25m;

        // ── BULLISH ───────────────────────────────────────────────────────
        if (_showBullish)
        {
            decimal tradedLow = GetTradedLow(candle, tick);

            // Alle Ticks von tradedLow aufwärts vorladen (für Diagonal-Mode)
            var pviList = new List<(decimal price, long bid, long ask)>();
            for (decimal p = tradedLow; p <= candle.High + tick * 0.001m; p += tick)
            {
                var pvi = candle.GetPriceVolumeInfo(p);
                if (pvi == null) break;
                long b = (long)pvi.Bid, a = (long)pvi.Ask;
                if (b == 0 && a == 0) break;
                pviList.Add((p, b, a));
            }

            int     stackCount    = 0;
            long    totalBid      = 0;
            decimal stackTopPrice = tradedLow;

            for (int i = 0; i < pviList.Count; i++)
            {
                var (price, bid, ask) = pviList[i];

                long  compareAsk;
                if (_ratioMode == 0)
                    compareAsk = ask;                                          // Same-Level
                else
                    compareAsk = (i + 1 < pviList.Count) ? pviList[i+1].ask : 0; // Diagonal

                bool volOk   = _minAbsorbedVolume <= 0 || bid >= _minAbsorbedVolume;
                bool ratioOk = compareAsk == 0
                    ? bid > 0
                    : (float)bid / compareAsk >= _ratioThreshold;

                if (volOk && ratioOk)
                { stackCount++; totalBid += bid; stackTopPrice = price; }
                else break;
            }

            bool bodyOk = _minBodyTicks == 0
                || (candle.Close - tradedLow) >= tick * _minBodyTicks;

            if (stackCount >= _minStackSize && bodyOk)
                candidates.Add(new AbsorptionLevel
                {
                    ZoneLow = tradedLow, ZoneHigh = stackTopPrice,
                    IsBullish = true, IsLive = isLive, RayStartBar = bar,
                    AbsorbedVolume = totalBid, StackSize = stackCount,
                    Timeframe = timeframe
                });
        }

        // ── BEARISH ───────────────────────────────────────────────────────
        if (_showBearish)
        {
            decimal tradedHigh = GetTradedHigh(candle, tick);

            var pviList = new List<(decimal price, long bid, long ask)>();
            for (decimal p = tradedHigh; p >= candle.Low - tick * 0.001m; p -= tick)
            {
                var pvi = candle.GetPriceVolumeInfo(p);
                if (pvi == null) break;
                long b = (long)pvi.Bid, a = (long)pvi.Ask;
                if (b == 0 && a == 0) break;
                pviList.Add((p, b, a));
            }

            int     stackCount       = 0;
            long    totalAsk         = 0;
            decimal stackBottomPrice = tradedHigh;

            for (int i = 0; i < pviList.Count; i++)
            {
                var (price, bid, ask) = pviList[i];

                long  compareBid;
                if (_ratioMode == 0)
                    compareBid = bid;                                              // Same-Level
                else
                    compareBid = (i + 1 < pviList.Count) ? pviList[i+1].bid : 0; // Diagonal

                bool volOk   = _minAbsorbedVolume <= 0 || ask >= _minAbsorbedVolume;
                bool ratioOk = compareBid == 0
                    ? ask > 0
                    : (float)ask / compareBid >= _ratioThreshold;

                if (volOk && ratioOk)
                { stackCount++; totalAsk += ask; stackBottomPrice = price; }
                else break;
            }

            bool bodyOk = _minBodyTicks == 0
                || (tradedHigh - candle.Close) >= tick * _minBodyTicks;

            if (stackCount >= _minStackSize && bodyOk)
                candidates.Add(new AbsorptionLevel
                {
                    ZoneLow = stackBottomPrice, ZoneHigh = tradedHigh,
                    IsBullish = false, IsLive = isLive, RayStartBar = bar,
                    AbsorbedVolume = totalAsk, StackSize = stackCount,
                    Timeframe = timeframe
                });
        }
    }

    // ─────────────────────────────────────────────
    //  Farb-Lookup
    // ─────────────────────────────────────────────

    private (Color bull, Color bear) GetColors(int tf, bool isLive)
    {
        Color bull, bear;
        switch (tf)
        {
            case 5:  bull = _bullColorM5;  bear = _bearColorM5;  break;
            case 15: bull = _bullColorM15; bear = _bearColorM15; break;
            case 30: bull = _bullColorM30; bear = _bearColorM30; break;
            default: bull = _bullColorH1;  bear = _bearColorH1;  break;
        }
        if (isLive)
        {
            bull = Color.FromArgb(Math.Max(20, bull.A / 2), bull.R, bull.G, bull.B);
            bear = Color.FromArgb(Math.Max(20, bear.A / 2), bear.R, bear.G, bear.B);
        }
        return (bull, bear);
    }

    // ─────────────────────────────────────────────
    //  Hilfsmethoden
    // ─────────────────────────────────────────────

    private IEnumerable<int> ActiveTimeframes()
    {
        if (_useM5)  yield return 5;
        if (_useM15) yield return 15;
        if (_useM30) yield return 30;
        if (_useH1)  yield return 60;
    }

    private List<PeriodData> BuildPeriods(int tfMinutes)
    {
        var result = new List<PeriodData>();
        if (CurrentBar < 2) return result;

        DateTime curStart = GetPeriodStart(GetCandle(0).Time, tfMinutes);
        int startBar = 0;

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

    // ─────────────────────────────────────────────
    //  Webhook
    // ─────────────────────────────────────────────

    private async Task SendWebhookAsync(string eventType, AbsorptionLevel lvl,
        decimal high, decimal low, decimal close)
    {
        try
        {
            string tfLabel = lvl.Timeframe == 60 ? "H1" : $"M{lvl.Timeframe}";
            string json = "{"
                + $"\"indicator\":\"AbsorptionPai\",\"version\":\"1.5\","
                + $"\"symbol\":\"{InstrumentInfo?.Instrument ?? "Unknown"}\","
                + $"\"timeframe\":\"{ChartInfo?.TimeFrame?.ToString() ?? "Unknown"}\","
                + $"\"zoneTimeframe\":\"{tfLabel}\","
                + $"\"time\":\"{DateTime.UtcNow:yyyy-MM-ddTHH:mm:ssZ}\","
                + $"\"event\":\"{eventType}\","
                + $"\"direction\":\"{(lvl.IsBullish ? "bullish" : "bearish")}\","
                + $"\"zoneLow\":{lvl.ZoneLow.ToString("F2", System.Globalization.CultureInfo.InvariantCulture)},"
                + $"\"zoneHigh\":{lvl.ZoneHigh.ToString("F2", System.Globalization.CultureInfo.InvariantCulture)},"
                + $"\"absorbedVolume\":{lvl.AbsorbedVolume},"
                + $"\"stackSize\":{lvl.StackSize},"
                + $"\"high\":{high.ToString("F2", System.Globalization.CultureInfo.InvariantCulture)},"
                + $"\"low\":{low.ToString("F2", System.Globalization.CultureInfo.InvariantCulture)},"
                + $"\"close\":{close.ToString("F2", System.Globalization.CultureInfo.InvariantCulture)},"
                + $"\"isLive\":{lvl.IsLive.ToString().ToLower()}"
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
        var font       = new RenderFont("Consolas", _labelFontSize);
        var legendFont = new RenderFont("Consolas", _labelFontSize + 1f);
        var debugFont  = new RenderFont("Consolas", 8.5f);

        // ── TF-Legende ────────────────────────────────────────────────────
        int activeTfCount = ActiveTimeframes().Count();
        int lx = region.Right - 245;
        int ly = region.Top + 4;

        if (activeTfCount > 0)
        {
            context.FillRectangle(Color.FromArgb(120, 20, 20, 30),
                new Rectangle(lx - 4, ly - 3, 165, activeTfCount * 15 + 6));
        }
        foreach (int tf in ActiveTimeframes())
        {
            string tfLabel   = tf == 60 ? "H1" : $"M{tf}";
            var (bull, bear) = GetColors(tf, isLive: false);
            context.DrawString($"■ {tfLabel} BULL", legendFont,
                Color.FromArgb(220, bull.R, bull.G, bull.B), lx,       ly);
            context.DrawString($"■ BEAR", legendFont,
                Color.FromArgb(220, bear.R, bear.G, bear.B), lx + 92, ly);
            ly += 15;
        }

        // ── Modus-Anzeige ────────────────────────────────────────────────
        string modeLabel = _ratioMode == 0 ? "Mode: Same-Level" : "Mode: Diagonal";
        context.DrawString(modeLabel, debugFont, Color.FromArgb(200, 255, 220, 80),
            region.Left + 7, region.Top + 4);

        // ── Zonen ────────────────────────────────────────────────────────
        int currentBarX = ChartInfo.GetXByBar(CurrentBar - 1);

        foreach (var lvl in _levels)
        {
            int yHigh = ChartInfo.GetYByPrice(lvl.ZoneHigh, false);
            int yLow  = ChartInfo.GetYByPrice(lvl.ZoneLow,  false);

            if (yHigh > region.Bottom && yLow > region.Bottom) continue;
            if (yHigh < region.Top    && yLow < region.Top)    continue;
            yHigh = Math.Max(yHigh, region.Top);
            yLow  = Math.Min(yLow,  region.Bottom);

            int xStart = _useRightAnchor
                ? region.Right - _rightAnchorOffset
                : ChartInfo.GetXByBar(lvl.RayStartBar);
            int xEnd = region.Right;
            if (xStart > xEnd || xStart < region.Left) xStart = Math.Max(region.Left, xStart);
            if (xStart > xEnd) continue;

            var (bullC, bearC) = GetColors(lvl.Timeframe, lvl.IsLive);
            Color baseColor    = lvl.IsBullish ? bullC : bearC;
            decimal touchKey   = lvl.IsBullish ? lvl.ZoneLow : lvl.ZoneHigh;
            bool  isTouched    = _touched.Contains(touchKey);

            int alpha = isTouched ? Math.Min(255, _boxAlpha + 40) : _boxAlpha;
            context.FillRectangle(
                Color.FromArgb(alpha, baseColor.R, baseColor.G, baseColor.B),
                new Rectangle(xStart, yHigh, xEnd - xStart, Math.Max(1, yLow - yHigh)));

            int lineY = lvl.IsBullish ? yLow : yHigh;
            var pen   = new RenderPen(
                Color.FromArgb(isTouched ? 255 : Math.Min(255, baseColor.A + 55),
                               baseColor.R, baseColor.G, baseColor.B),
                isTouched ? _lineWidth + 1 : _lineWidth)
            { DashStyle = lvl.IsLive ? System.Drawing.Drawing2D.DashStyle.Dot
                                     : System.Drawing.Drawing2D.DashStyle.Solid };
            context.DrawLine(pen, xStart, lineY, xEnd, lineY);

            if (_showLabels)
            {
                string tfLabel   = lvl.Timeframe == 60 ? "H1" : $"M{lvl.Timeframe}";
                decimal refPrice = lvl.IsBullish ? lvl.ZoneLow : lvl.ZoneHigh;
                string label     = $"[{tfLabel}] {(lvl.IsBullish ? "BUY" : "SELL")}"
                                 + $"{(lvl.IsLive ? "~" : "")}  {refPrice:F2}"
                                 + $"  [x{lvl.StackSize}]"
                                 + (isTouched ? " ◄" : "");

                int labelX = _useRightAnchor ? xStart + 5
                    : (lvl.IsLive ? currentBarX + _liveLabelOffset : xStart + 5);
                var sz     = context.MeasureString(label, font);
                int labelY = yHigh - (int)sz.Height - 3;

                context.FillRectangle(Color.FromArgb(180, 10, 10, 10),
                    new Rectangle(labelX - 2, labelY - 1, (int)sz.Width + 4, (int)sz.Height + 2));
                context.DrawString(label, font,
                    Color.FromArgb(200, baseColor.R, baseColor.G, baseColor.B), labelX, labelY);
            }
        }

        // ── Debug-Overlay ─────────────────────────────────────────────────
        if (_debugMode && _debugTicks.Count > 0 && _debugBarIndex >= 0)
        {
            int barX = ChartInfo.GetXByBar(_debugBarIndex);

            // Hintergrund-Panel
            int panelW = 230;
            int panelH = _debugTicks.Count * 14 + 20;
            int panelX = Math.Max(region.Left + 2, barX - panelW - 5);
            int panelY = region.Top + 30;

            context.FillRectangle(Color.FromArgb(210, 10, 10, 25),
                new Rectangle(panelX, panelY, panelW, panelH));

            string modeStr = _ratioMode == 0 ? "Bid[P]/Ask[P]" : "Bid[P]/Ask[P+1]";
            context.DrawString($"DEBUG Bar-{_debugBar}  {modeStr}", debugFont,
                Color.FromArgb(255, 255, 220, 80), panelX + 4, panelY + 3);

            int dy = panelY + 16;
            foreach (var t in _debugTicks)
            {
                // Zeige: Preis | Bid | Ask | Compare | Ratio | ✓/✗
                string cmpStr = _ratioMode == 1 ? $"cA:{t.BidCompare,3}" : "";
                string line   = $"{t.Price:F2}  B:{t.Bid,3} A:{t.Ask,3} {cmpStr} R:{t.Ratio:F1}";
                Color  col    = t.Qualifies
                    ? Color.FromArgb(220,  80, 255,  80)   // Grün = qualifiziert
                    : Color.FromArgb(220, 255,  80,  80);  // Rot  = nicht qualifiziert

                context.DrawString(line, debugFont, col, panelX + 4, dy);
                dy += 14;
                if (dy > region.Bottom - 14) break;
            }
        }

        // ── Signatur ──────────────────────────────────────────────────────
        try
        {
            var sig = ChartInfo.ChartContainer.Region;
            context.DrawString("©  Copyright Developed by PAIMEI 2026  |  AbsorptionPai  v1.6",
                new RenderFont("Arial", 9), Color.FromArgb(187, 255, 255),
                sig.Left + 7, sig.Bottom - 95);
        }
        catch
        {
            context.DrawString("©  Copyright Developed by PAIMEI 2026  |  AbsorptionPai  v1.6",
                new RenderFont("Arial", 9), Color.FromArgb(187, 255, 255),
                region.Left + 7, region.Bottom - 20);
        }
    }
}
