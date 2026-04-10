// ============================================================
//  HVN/LVN Levels WH – ATAS Indikator (Webhook Edition)
//  Multi-Timeframe: M5 / M15 / M30 / H1 per Checkbox aktivierbar
//  Jeder Zeitrahmen hat eigene Farben (HVN/LVN).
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

[DisplayName("HVN/LVN Levels WH")]
[Category("PaiMei")]
[Description("Multi-TF HVN/LVN Levels mit Webhook – M5/M15/M30/H1 per Checkbox. v2.1")]
public class HvnLvnLevelsWH : Indicator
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

    private class LevelInfo
    {
        public decimal Price;
        public long    Volume;
        public bool    IsHvn;
        public bool    IsLive;
        public int     RayStartBar;
        public int     Timeframe;   // 5, 15, 30, 60
    }

    // ─────────────────────────────────────────────
    //  Parameter – Allgemein
    // ─────────────────────────────────────────────

    private int   _lookbackPeriods   = 3;
    private int   _hvnCount          = 2;
    private int   _lvnCount          = 2;
    private float _vaPercent         = 70f;
    private bool  _showCurrentPeriod = true;
    private int   _lineWidth         = 1;
    private bool  _showLabels        = true;
    private int   _liveLabelOffset   = 15;   // Pixel rechts von der aktuellen Kerze für Live-Level-Labels

    // ─────────────────────────────────────────────
    //  Parameter – Zeitrahmen
    // ─────────────────────────────────────────────

    private bool _useM5  = false;
    private bool _useM15 = true;
    private bool _useM30 = false;
    private bool _useH1  = false;

    // ─────────────────────────────────────────────
    //  Parameter – Farben M5
    // ─────────────────────────────────────────────

    private Color _hvnColorM5     = Color.FromArgb(210,   0, 220, 220);  // Cyan
    private Color _lvnColorM5     = Color.FromArgb(210, 220, 120,   0);  // Orange
    private Color _hvnLiveColorM5 = Color.FromArgb(110,   0, 220, 220);
    private Color _lvnLiveColorM5 = Color.FromArgb(110, 220, 120,   0);

    // ─────────────────────────────────────────────
    //  Parameter – Farben M15
    // ─────────────────────────────────────────────

    private Color _hvnColorM15     = Color.FromArgb(210,   0, 220,  80);  // Grün
    private Color _lvnColorM15     = Color.FromArgb(210, 220,  60,  60);  // Rot
    private Color _hvnLiveColorM15 = Color.FromArgb(110,   0, 220,  80);
    private Color _lvnLiveColorM15 = Color.FromArgb(110, 220,  60,  60);

    // ─────────────────────────────────────────────
    //  Parameter – Farben M30
    // ─────────────────────────────────────────────

    private Color _hvnColorM30     = Color.FromArgb(210,  60, 120, 255);  // Blau
    private Color _lvnColorM30     = Color.FromArgb(210, 220,  60, 200);  // Magenta
    private Color _hvnLiveColorM30 = Color.FromArgb(110,  60, 120, 255);
    private Color _lvnLiveColorM30 = Color.FromArgb(110, 220,  60, 200);

    // ─────────────────────────────────────────────
    //  Parameter – Farben H1
    // ─────────────────────────────────────────────

    private Color _hvnColorH1     = Color.FromArgb(210, 255, 200,  40);  // Gold
    private Color _lvnColorH1     = Color.FromArgb(210, 160,  60, 255);  // Violett
    private Color _hvnLiveColorH1 = Color.FromArgb(110, 255, 200,  40);
    private Color _lvnLiveColorH1 = Color.FromArgb(110, 160,  60, 255);

    // ─────────────────────────────────────────────
    //  Parameter – Webhook
    // ─────────────────────────────────────────────

    private bool   _useWebhook = false;
    private string _webhookUrl = "https://n8n.srv1386793.hstgr.cloud/webhook/hvnlvnwh";

    // ════════════════════════════════════════════════════════════
    //  SETTINGS
    // ════════════════════════════════════════════════════════════

    [Display(Name = "Lookback-Perioden",           GroupName = "1. Allgemein", Order = 1)]
    [Range(0, 50)]
    public int LookbackPeriods
    { get => _lookbackPeriods; set { _lookbackPeriods = Math.Max(0, value); RecalculateValues(); } }

    [Display(Name = "Anzahl HVN pro Periode",      GroupName = "1. Allgemein", Order = 2)]
    [Range(1, 10)]
    public int HvnCount
    { get => _hvnCount; set { _hvnCount = Math.Max(1, value); RecalculateValues(); } }

    [Display(Name = "Anzahl LVN pro Periode",      GroupName = "1. Allgemein", Order = 3)]
    [Range(1, 10)]
    public int LvnCount
    { get => _lvnCount; set { _lvnCount = Math.Max(1, value); RecalculateValues(); } }

    [Display(Name = "Value Area %",                GroupName = "1. Allgemein", Order = 4)]
    [Range(10f, 99f)]
    public float VaPercent
    { get => _vaPercent; set { _vaPercent = value; RecalculateValues(); } }

    [Display(Name = "Aktuelle Periode anzeigen",   GroupName = "1. Allgemein", Order = 5)]
    public bool ShowCurrentPeriod
    { get => _showCurrentPeriod; set { _showCurrentPeriod = value; RecalculateValues(); } }

    [Display(Name = "Liniendicke",                 GroupName = "1. Allgemein", Order = 6)]
    [Range(1, 5)]
    public int LineWidth { get => _lineWidth; set { _lineWidth = value; } }

    [Display(Name = "Labels anzeigen",             GroupName = "1. Allgemein", Order = 7)]
    public bool ShowLabels { get => _showLabels; set { _showLabels = value; } }

    [Display(Name = "Label Schriftgröße",           GroupName = "1. Allgemein", Order = 8)]
    [Range(6f, 20f)]
    public float LabelFontSize { get => _labelFontSize; set { _labelFontSize = value; } }
    private float _labelFontSize = 7.5f;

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

    [Display(Name = "HVN-Farbe",           GroupName = "3. Farben M5", Order = 1)]
    public Color HvnColorM5     { get => _hvnColorM5;     set { _hvnColorM5     = value; } }

    [Display(Name = "LVN-Farbe",           GroupName = "3. Farben M5", Order = 2)]
    public Color LvnColorM5     { get => _lvnColorM5;     set { _lvnColorM5     = value; } }

    [Display(Name = "HVN-Farbe (laufend)", GroupName = "3. Farben M5", Order = 3)]
    public Color HvnLiveColorM5 { get => _hvnLiveColorM5; set { _hvnLiveColorM5 = value; } }

    [Display(Name = "LVN-Farbe (laufend)", GroupName = "3. Farben M5", Order = 4)]
    public Color LvnLiveColorM5 { get => _lvnLiveColorM5; set { _lvnLiveColorM5 = value; } }

    // ── Farben M15 ────────────────────────────────────────────────────────

    [Display(Name = "HVN-Farbe",           GroupName = "4. Farben M15", Order = 1)]
    public Color HvnColorM15     { get => _hvnColorM15;     set { _hvnColorM15     = value; } }

    [Display(Name = "LVN-Farbe",           GroupName = "4. Farben M15", Order = 2)]
    public Color LvnColorM15     { get => _lvnColorM15;     set { _lvnColorM15     = value; } }

    [Display(Name = "HVN-Farbe (laufend)", GroupName = "4. Farben M15", Order = 3)]
    public Color HvnLiveColorM15 { get => _hvnLiveColorM15; set { _hvnLiveColorM15 = value; } }

    [Display(Name = "LVN-Farbe (laufend)", GroupName = "4. Farben M15", Order = 4)]
    public Color LvnLiveColorM15 { get => _lvnLiveColorM15; set { _lvnLiveColorM15 = value; } }

    // ── Farben M30 ────────────────────────────────────────────────────────

    [Display(Name = "HVN-Farbe",           GroupName = "5. Farben M30", Order = 1)]
    public Color HvnColorM30     { get => _hvnColorM30;     set { _hvnColorM30     = value; } }

    [Display(Name = "LVN-Farbe",           GroupName = "5. Farben M30", Order = 2)]
    public Color LvnColorM30     { get => _lvnColorM30;     set { _lvnColorM30     = value; } }

    [Display(Name = "HVN-Farbe (laufend)", GroupName = "5. Farben M30", Order = 3)]
    public Color HvnLiveColorM30 { get => _hvnLiveColorM30; set { _hvnLiveColorM30 = value; } }

    [Display(Name = "LVN-Farbe (laufend)", GroupName = "5. Farben M30", Order = 4)]
    public Color LvnLiveColorM30 { get => _lvnLiveColorM30; set { _lvnLiveColorM30 = value; } }

    // ── Farben H1 ─────────────────────────────────────────────────────────

    [Display(Name = "HVN-Farbe",           GroupName = "6. Farben H1", Order = 1)]
    public Color HvnColorH1     { get => _hvnColorH1;     set { _hvnColorH1     = value; } }

    [Display(Name = "LVN-Farbe",           GroupName = "6. Farben H1", Order = 2)]
    public Color LvnColorH1     { get => _lvnColorH1;     set { _lvnColorH1     = value; } }

    [Display(Name = "HVN-Farbe (laufend)", GroupName = "6. Farben H1", Order = 3)]
    public Color HvnLiveColorH1 { get => _hvnLiveColorH1; set { _hvnLiveColorH1 = value; } }

    [Display(Name = "LVN-Farbe (laufend)", GroupName = "6. Farben H1", Order = 4)]
    public Color LvnLiveColorH1 { get => _lvnLiveColorH1; set { _lvnLiveColorH1 = value; } }

    // ── Label-Position ────────────────────────────────────────────────────

    [Display(Name = "Live-Label Abstand von der aktuellen Kerze (px)",
             Description = "Pixel-Abstand des Labels rechts von der aktuellen Kerze. Größerer Wert = weiter rechts. Standard: 15.",
             GroupName = "7. Label-Position", Order = 1)]
    [Range(0, 300)]
    public int LiveLabelOffset { get => _liveLabelOffset; set { _liveLabelOffset = Math.Max(0, value); } }

    [Display(Name = "Label Hintergrund-Alpha",
             Description = "Transparenz des schwarzen Label-Hintergrunds (0 = unsichtbar, 255 = voll schwarz). Standard: 180.",
             GroupName = "7. Label-Position", Order = 2)]
    [Range(0, 255)]
    public int LabelBgAlpha { get => _labelBgAlpha; set { _labelBgAlpha = value; } }

    private int _labelBgAlpha = 180;

    // ── Webhook ───────────────────────────────────────────────────────────

    [Display(Name = "Webhook aktiv?", GroupName = "8. Webhook", Order = 1)]
    public bool UseWebhook
    { get => _useWebhook; set { _useWebhook = value; RecalculateValues(); } }

    [Display(Name = "Webhook URL",    GroupName = "8. Webhook", Order = 2)]
    public string WebhookUrl
    { get => _webhookUrl; set { _webhookUrl = value; RecalculateValues(); } }

    // ─────────────────────────────────────────────
    //  State
    // ─────────────────────────────────────────────

    private List<LevelInfo>  _levels  = new List<LevelInfo>();
    private HashSet<decimal> _touched = new HashSet<decimal>();
    private int              _lastBar = -1;

    // ─────────────────────────────────────────────
    //  Konstruktor
    // ─────────────────────────────────────────────

    public HvnLvnLevelsWH() : base(true)
    {
        DenyToChangePanel   = true;
        EnableCustomDrawing = true;
        SubscribeToDrawingEvents(DrawingLayouts.Historical);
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
    //  Berechnung
    // ─────────────────────────────────────────────

    protected override void OnCalculate(int bar, decimal value)
    {
        if (bar == CurrentBar - 1)
        {
            _levels.Clear();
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
            && !string.IsNullOrEmpty(_webhookUrl) && _levels.Count > 0)
        {
            _lastBar = bar;
            var candle = GetCandle(bar);
            decimal hi = candle.High, lo = candle.Low, cl = candle.Close;

            foreach (var level in _levels)
            {
                decimal price     = level.Price;
                string  type      = level.IsHvn ? "HVN" : "LVN";
                bool isTouched    = lo <= price && price <= hi;
                bool isCloseAbove = _touched.Contains(price) && cl > price;

                if (isTouched && !_touched.Contains(price))
                { _touched.Add(price); _ = SendWebhookAsync("touch",       type, price, level.Volume, hi, lo, cl, level.IsLive, level.Timeframe); }
                else if (isCloseAbove)
                { _touched.Remove(price); _ = SendWebhookAsync("close_above", type, price, level.Volume, hi, lo, cl, level.IsLive, level.Timeframe); }
            }
        }
    }

    // ─────────────────────────────────────────────
    //  Perioden-Verarbeitung
    // ─────────────────────────────────────────────

    private void ProcessPeriod(PeriodData period, bool isLive, int timeframe)
    {
        var profile = AggregateVolumeProfile(period.StartBar, period.EndBar);
        if (profile.Count < 5) return;

        long totalVolume = profile.Values.Sum();
        if (totalVolume == 0) return;

        var sortedPrices = profile.Keys.OrderBy(p => p).ToList();

        decimal poc    = profile.OrderByDescending(kv => kv.Value).First().Key;
        int     pocIdx = sortedPrices.IndexOf(poc);

        long targetVolume = (long)(totalVolume * _vaPercent / 100f);
        long accumulated  = profile[poc];
        int  loIdx        = pocIdx - 1;
        int  hiIdx        = pocIdx + 1;
        int  vaLoIdx      = pocIdx;
        int  vaHiIdx      = pocIdx;

        while (accumulated < targetVolume && (loIdx >= 0 || hiIdx < sortedPrices.Count))
        {
            long loVol = loIdx >= 0                 ? profile[sortedPrices[loIdx]] : 0L;
            long hiVol = hiIdx < sortedPrices.Count ? profile[sortedPrices[hiIdx]] : 0L;

            if (loVol >= hiVol && loIdx >= 0)
            { accumulated += loVol; vaLoIdx = loIdx; loIdx--; }
            else if (hiIdx < sortedPrices.Count)
            { accumulated += hiVol; vaHiIdx = hiIdx; hiIdx++; }
            else break;
        }

        if (vaHiIdx - vaLoIdx < 2) return;

        var hvnCandidates = new List<(decimal price, long vol)>();
        var lvnCandidates = new List<(decimal price, long vol)>();

        for (int i = vaLoIdx + 1; i < vaHiIdx; i++)
        {
            long vCurr = profile[sortedPrices[i]];
            long vPrev = profile[sortedPrices[i - 1]];
            long vNext = profile[sortedPrices[i + 1]];

            if (vCurr > vPrev && vCurr > vNext)
                hvnCandidates.Add((sortedPrices[i], vCurr));
            else if (vCurr < vPrev && vCurr < vNext)
                lvnCandidates.Add((sortedPrices[i], vCurr));
        }

        foreach (var hvn in hvnCandidates.OrderByDescending(x => x.vol).Take(_hvnCount))
            _levels.Add(new LevelInfo { Price = hvn.price, Volume = hvn.vol,
                IsHvn = true,  IsLive = isLive, RayStartBar = period.EndBar, Timeframe = timeframe });

        foreach (var lvn in lvnCandidates.OrderBy(x => x.vol).Take(_lvnCount))
            _levels.Add(new LevelInfo { Price = lvn.price, Volume = lvn.vol,
                IsHvn = false, IsLive = isLive, RayStartBar = period.EndBar, Timeframe = timeframe });
    }

    // ─────────────────────────────────────────────
    //  Farb-Lookup
    // ─────────────────────────────────────────────

    private (Color hvn, Color lvn) GetColors(int tf, bool isLive)
    {
        switch (tf)
        {
            case 5:  return isLive ? (_hvnLiveColorM5,  _lvnLiveColorM5)
                                   : (_hvnColorM5,      _lvnColorM5);
            case 15: return isLive ? (_hvnLiveColorM15, _lvnLiveColorM15)
                                   : (_hvnColorM15,     _lvnColorM15);
            case 30: return isLive ? (_hvnLiveColorM30, _lvnLiveColorM30)
                                   : (_hvnColorM30,     _lvnColorM30);
            default: return isLive ? (_hvnLiveColorH1,  _lvnLiveColorH1)
                                   : (_hvnColorH1,      _lvnColorH1);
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

    private Dictionary<decimal, long> AggregateVolumeProfile(int startBar, int endBar)
    {
        var     profile  = new Dictionary<decimal, long>();
        decimal tickSize = InstrumentInfo.TickSize;
        if (tickSize <= 0m) tickSize = 0.25m;

        for (int b = startBar; b <= endBar && b < CurrentBar; b++)
        {
            var candle = GetCandle(b);
            for (decimal price = candle.Low; price <= candle.High + tickSize * 0.001m; price += tickSize)
            {
                var pvi = candle.GetPriceVolumeInfo(price);
                if (pvi == null) continue;
                long vol = (long)pvi.Volume;
                if (vol <= 0) continue;

                if (profile.TryGetValue(price, out long existing))
                    profile[price] = existing + vol;
                else
                    profile[price] = vol;
            }
        }
        return profile;
    }

    // ─────────────────────────────────────────────
    //  Webhook
    // ─────────────────────────────────────────────

    private async Task SendWebhookAsync(
        string eventType, string levelType, decimal levelPrice, long levelVolume,
        decimal high, decimal low, decimal close, bool isLive, int timeframe)
    {
        try
        {
            string tfLabel = timeframe == 60 ? "H1" : $"M{timeframe}";
            string json = "{"
                + $"\"indicator\":\"HvnLvnLevelsWH\",\"version\":\"2.0-WH\","
                + $"\"symbol\":\"{InstrumentInfo?.Instrument ?? "Unknown"}\","
                + $"\"timeframe\":\"{ChartInfo?.TimeFrame?.ToString() ?? "Unknown"}\","
                + $"\"zoneTimeframe\":\"{tfLabel}\","
                + $"\"time\":\"{DateTime.UtcNow:yyyy-MM-ddTHH:mm:ssZ}\","
                + $"\"event\":\"{eventType}\","
                + $"\"levelType\":\"{levelType}\","
                + $"\"levelPrice\":{levelPrice.ToString("F2", System.Globalization.CultureInfo.InvariantCulture)},"
                + $"\"levelVolume\":{levelVolume},"
                + $"\"high\":{high.ToString("F2",  System.Globalization.CultureInfo.InvariantCulture)},"
                + $"\"low\":{low.ToString("F2",   System.Globalization.CultureInfo.InvariantCulture)},"
                + $"\"close\":{close.ToString("F2", System.Globalization.CultureInfo.InvariantCulture)},"
                + $"\"isLive\":{isLive.ToString().ToLower()}"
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
        int activeTfCount = ActiveTimeframes().Count();
        int legendW       = 160;
        int legendH       = activeTfCount * 15 + 6;
        int lx            = region.Right - 230;
        int ly            = region.Top + 4;

        if (activeTfCount > 0)
        {
            context.FillRectangle(
                Color.FromArgb(120, 20, 20, 30),
                new Rectangle(lx - 4, ly - 3, legendW, legendH));
        }

        foreach (int tf in ActiveTimeframes())
        {
            string tfLabel   = tf == 60 ? "H1" : $"M{tf}";
            var (hvnC, lvnC) = GetColors(tf, isLive: false);
            Color hvnLabel   = Color.FromArgb(220, hvnC.R, hvnC.G, hvnC.B);
            Color lvnLabel   = Color.FromArgb(220, lvnC.R, lvnC.G, lvnC.B);

            context.DrawString($"■ {tfLabel} HVN", legendFont, hvnLabel, lx,      ly);
            context.DrawString($"■ LVN",            legendFont, lvnLabel, lx + 85, ly);
            ly += 15;
        }

        // ── Level-Linien ──────────────────────────────────────────────────
        if (_levels == null || _levels.Count == 0) return;

        foreach (var level in _levels)
        {
            int y = ChartInfo.GetYByPrice(level.Price, false);
            if (y < region.Top || y > region.Bottom) continue;

            int xStart = ChartInfo.GetXByBar(level.RayStartBar);
            int xEnd   = region.Right;
            if (xStart > xEnd) continue;
            if (xStart < region.Left) xStart = region.Left;

            var (hvnC, lvnC) = GetColors(level.Timeframe, level.IsLive);
            Color lineColor  = level.IsHvn ? hvnC : lvnC;
            bool  isTouched  = _touched.Contains(level.Price);

            var pen = new RenderPen(lineColor, _lineWidth)
            {
                DashStyle = level.IsLive
                    ? System.Drawing.Drawing2D.DashStyle.Dot
                    : (level.IsHvn
                        ? System.Drawing.Drawing2D.DashStyle.Solid
                        : System.Drawing.Drawing2D.DashStyle.Dash)
            };

            context.DrawLine(pen, xStart, y, xEnd, y);

            if (_showLabels)
            {
                string tfLabel = level.Timeframe == 60 ? "H1" : $"M{level.Timeframe}";
                string tag     = level.IsLive ? "~" : "";
                string touch   = isTouched    ? " ◄" : "";
                string label   = level.IsHvn
                    ? $"[{tfLabel}] HVN{tag}  {level.Price:F2}  ({level.Volume:N0}){touch}"
                    : $"[{tfLabel}] LVN{tag}  {level.Price:F2}  ({level.Volume:N0}){touch}";

                // Live-Levels: Label rechts von der aktuellen Kerze → kein Überlapp mit Kerzenkörper.
                // Historische Levels: Label direkt am Ray-Start (wie bisher).
                int currentBarX = ChartInfo.GetXByBar(CurrentBar - 1);
                int labelX = level.IsLive
                    ? currentBarX + _liveLabelOffset
                    : xStart + 5;

                var  labelColor = Color.FromArgb(200, lineColor.R, lineColor.G, lineColor.B);
                var  labelSize  = context.MeasureString(label, font);
                context.FillRectangle(
                    Color.FromArgb(_labelBgAlpha, 0, 0, 0),
                    new Rectangle(labelX - 2, y - 14, (int)labelSize.Width + 5, (int)labelSize.Height + 2));
                context.DrawString(label, font, labelColor, labelX, y - 13);
            }
        }

        // ── Signatur ─────────────────────────────────────────────────────
        try
        {
            var sig = ChartInfo.ChartContainer.Region;
            context.DrawString("©  Copyright Developed by PAIMEI 2026  |  HVN/LVN Levels WH  v2.1-WH",
                new RenderFont("Arial", 9), Color.FromArgb(187, 255, 255), sig.Left + 7, sig.Bottom - 95);
        }
        catch
        {
            context.DrawString("©  Copyright Developed by PAIMEI 2026  |  HVN/LVN Levels WH  v2.1-WH",
                new RenderFont("Arial", 9), Color.FromArgb(187, 255, 255), region.Left + 7, region.Bottom - 20);
        }
    }
}
