// ═══════════════════════════════════════════════════════════════════════════
// PinBarProWH – ATAS Indikator (Webhook Edition)
// Created by Fabian Wind / Copyright Developed for ATAS by PAIMEI 2026
// Portiert von Pine Script v1.0
// Features: Ratio/Ticks, Standard/Engulfing/3-Candle, EMA Filter, S/R Lines
//           + Webhook Integration (n8n / HTTP POST)
// Version: 1.0-WH
// ═══════════════════════════════════════════════════════════════════════════

namespace ATAS.Indicators.Technical
{
    using System;
    using System.Collections.Generic;
    using System.ComponentModel;
    using System.ComponentModel.DataAnnotations;
    using System.Drawing;
    using System.Drawing.Drawing2D;
    using System.IO;
    using System.Net.Http;
    using System.Text;
    using System.Threading.Tasks;
    using ATAS.Indicators;
    using ATAS.DataFeedsCore;
    using OFT.Rendering.Context;
    using OFT.Rendering.Tools;
    using Color = System.Drawing.Color;

    public enum CalcMethodWH  { Ratio, FixedTicks }
    public enum SetupModeWH   { Standard, EngulfingPin, ThreeCandle }
    public enum CleanModeWH   { TimeBreak, DistanceBreak, Both }
    public enum LineStyleModeWH { Solid, Dotted, Dashed }
    public enum SlTpModusPB   { Automatisch, Manuell }
    public enum HudPosPB      { ObenLinks, ObenRechts, UntenLinks, UntenRechts }

    [DisplayName("PinBarProWH – PaiMei")]
    public class PinBarProWH : Indicator
    {
        private const string sVersion = "1.2-WH";

        // ── Statischer HttpClient (einmalig für alle Instanzen) ────────────
        private static readonly HttpClient _http = new HttpClient
        {
            Timeout = TimeSpan.FromSeconds(5)
        };

        // ── Parameter ─────────────────────────────────────────────────────
        // General
        private CalcMethodWH  _calcMethod  = CalcMethodWH.Ratio;
        private SetupModeWH   _setupMode   = SetupModeWH.ThreeCandle;

        // Ratio Settings
        private double _tailRatio   = 1.5;
        private double _noseRatio   = 0.15;
        private bool   _strictClose = true;

        // Tick Settings
        private int _maxBodyT   = 4;
        private int _minShadowT = 6;
        private int _maxOppT    = 3;

        // Filters
        private bool   _useTrend = false;
        private int    _emaLen   = 50;
        private double _minVol   = 5;

        // Visuals
        private bool   _useBox      = true;
        private bool   _paintBar    = true;
        private bool   _showEMA     = false;
        private int    _triangleSize = 8;

        // S/R Lines
        private bool             _useLines   = true;
        private LineStyleModeWH  _lineStyle  = LineStyleModeWH.Solid;
        private int              _lineWidth  = 2;

        // Smart Cleanup
        private bool         _useClean  = true;
        private CleanModeWH  _cleanMode = CleanModeWH.TimeBreak;
        private int          _breakBars = 180;
        private int          _maxDist   = 200;

        // CSV
        private bool   _writeCSV = false;
        private string _csvPath  = @"F:\documents\AtasIndikatoren\tv_signal.csv";

        // Webhook
        private bool   _useWebhook  = false;
        private string _webhookUrl  = "https://n8n.srv1386793.hstgr.cloud/webhook/pinbarprowh";

        // Früheinstieg
        private bool _fruehEinstiegAktiv   = false;
        private int  _fruehEinstiegProzent = 50;

        // Auto-Trading
        private bool     _autoTradingEnabled = false;
        private int      _contracts          = 1;
        private SlTpModusPB _slModus         = SlTpModusPB.Automatisch;
        private SlTpModusPB _tpModus         = SlTpModusPB.Automatisch;
        private int      _slPufferTicks      = 2;
        private int      _minTpVerhaeltnis   = 2;
        private int      _slManuelTicks      = 20;
        private int      _tpManuelTicks      = 40;

        // HUD
        private bool   _hudAn       = true;
        private HudPosPB _hudPos    = HudPosPB.UntenLinks;
        private int    _hudOffsetX  = 10;
        private int    _hudOffsetY  = -10;
        private int    _hudFontSize = 11;
        private int    _hudBgAlpha  = 200;

        // ── Farben ────────────────────────────────────────────────────────
        private Color _colorBull     = Color.FromArgb(70, 8, 153, 129);
        private Color _colorBear     = Color.FromArgb(70, 242, 54, 69);
        private Color _colorBullSolid = Color.FromArgb(8, 153, 129);
        private Color _colorBearSolid = Color.FromArgb(242, 54, 69);

        // ── Interne Strukturen ────────────────────────────────────────────
        private struct SRLine
        {
            public double Level;
            public bool   IsBull;
            public int    BarCreated;
            public int    BreakCount;
        }

        private List<SRLine> _srLines = new List<SRLine>();

        // Auto-Trading State
        private int     _winCount      = 0;
        private int     _lossCount     = 0;
        private bool    _warInPos      = false;
        private string  _letzterFehler = "";
        private decimal _letzterSl     = 0m;
        private decimal _letzterTp     = 0m;
        private string  _letzterTyp    = "";

        // Arrays für Signale
        private bool[]?   _triggerBull;
        private bool[]?   _triggerBear;
        private double[]? _ema;
        private double[]? _volume;
        private int       _lastBar = -1;

        // Render-Daten (befüllt in OnCalculate, verwendet in OnRender)
        private double[]? _renderHigh;
        private double[]? _renderLow;
        private double[]? _renderBoxHigh;
        private double[]? _renderBoxLow;
        private int[]?    _renderBoxStart;

        // ════════════════════════════════════════════════════════════════════
        // SETTINGS
        // ════════════════════════════════════════════════════════════════════

        [Display(GroupName = "1. General Strategy", Name = "Calculation Method")]
        public CalcMethodWH CalcMethodSetting
        { get => _calcMethod; set { _calcMethod = value; RecalculateValues(); } }

        [Display(GroupName = "1. General Strategy", Name = "Setup Logic")]
        public SetupModeWH SetupModeSetting
        { get => _setupMode; set { _setupMode = value; RecalculateValues(); } }

        [Display(GroupName = "2. Ratio Settings", Name = "Min Tail-to-Body Ratio")]
        public double TailRatio
        { get => _tailRatio; set { _tailRatio = value; RecalculateValues(); } }

        [Display(GroupName = "2. Ratio Settings", Name = "Max Nose Ratio")]
        public double NoseRatio
        { get => _noseRatio; set { _noseRatio = value; RecalculateValues(); } }

        [Display(GroupName = "2. Ratio Settings", Name = "Strict Close Position?")]
        public bool StrictClose
        { get => _strictClose; set { _strictClose = value; RecalculateValues(); } }

        [Display(GroupName = "3. Tick Settings", Name = "Max Body (Ticks)")]
        public int MaxBodyT
        { get => _maxBodyT; set { _maxBodyT = value; RecalculateValues(); } }

        [Display(GroupName = "3. Tick Settings", Name = "Min Long Wick (Ticks)")]
        public int MinShadowT
        { get => _minShadowT; set { _minShadowT = value; RecalculateValues(); } }

        [Display(GroupName = "3. Tick Settings", Name = "Max Nose Wick (Ticks)")]
        public int MaxOppT
        { get => _maxOppT; set { _maxOppT = value; RecalculateValues(); } }

        [Display(GroupName = "4. Filters", Name = "Use EMA Trend Filter?")]
        public bool UseTrend
        { get => _useTrend; set { _useTrend = value; RecalculateValues(); } }

        [Display(GroupName = "4. Filters", Name = "EMA Length")]
        public int EmaLen
        { get => _emaLen; set { _emaLen = Math.Max(1, value); RecalculateValues(); } }

        [Display(GroupName = "4. Filters", Name = "Min Volume")]
        public double MinVol
        { get => _minVol; set { _minVol = value; RecalculateValues(); } }

        [Display(GroupName = "5. Visuals", Name = "Highlight Setup (Box)?")]
        public bool UseBox
        { get => _useBox; set { _useBox = value; RecalculateValues(); } }

        [Display(GroupName = "5. Visuals", Name = "Paint Candles?")]
        public bool PaintBar
        { get => _paintBar; set { _paintBar = value; RecalculateValues(); } }

        [Display(GroupName = "5. Visuals", Name = "Show EMA Line?")]
        public bool ShowEMA
        { get => _showEMA; set { _showEMA = value; RecalculateValues(); } }

        [Display(GroupName = "5. Visuals", Name = "Triangle Size (Pixel)")]
        public int TriangleSize
        { get => _triangleSize; set { _triangleSize = Math.Max(4, value); RecalculateValues(); } }

        [Display(GroupName = "5. Visuals", Name = "Bullish Color")]
        public Color ColorBull
        { get => _colorBull; set { _colorBull = value; RecalculateValues(); } }

        [Display(GroupName = "5. Visuals", Name = "Bearish Color")]
        public Color ColorBear
        { get => _colorBear; set { _colorBear = value; RecalculateValues(); } }

        [Display(GroupName = "6. S/R Lines", Name = "Draw S/R Lines?")]
        public bool UseLines
        { get => _useLines; set { _useLines = value; RecalculateValues(); } }

        [Display(GroupName = "6. S/R Lines", Name = "Line Style")]
        public LineStyleModeWH LineSty
        { get => _lineStyle; set { _lineStyle = value; RecalculateValues(); } }

        [Display(GroupName = "6. S/R Lines", Name = "Line Width")]
        public int LineWidthSetting
        { get => _lineWidth; set { _lineWidth = Math.Max(1, value); RecalculateValues(); } }

        [Display(GroupName = "7. Smart Cleanup", Name = "Auto-Delete Lines?")]
        public bool UseClean
        { get => _useClean; set { _useClean = value; RecalculateValues(); } }

        [Display(GroupName = "7. Smart Cleanup", Name = "Delete Condition")]
        public CleanModeWH CleanModeSetting
        { get => _cleanMode; set { _cleanMode = value; RecalculateValues(); } }

        [Display(GroupName = "7. Smart Cleanup", Name = "Max Bars (Time Break)")]
        public int BreakBars
        { get => _breakBars; set { _breakBars = Math.Max(1, value); RecalculateValues(); } }

        [Display(GroupName = "7. Smart Cleanup", Name = "Max Distance (Ticks)")]
        public int MaxDistTicks
        { get => _maxDist; set { _maxDist = Math.Max(1, value); RecalculateValues(); } }

        [Display(GroupName = "CSV Signal", Name = "CSV schreiben (AutoTrader)")]
        public bool WriteCSV
        { get => _writeCSV; set { _writeCSV = value; RecalculateValues(); } }

        [Display(GroupName = "CSV Signal", Name = "CSV Dateipfad")]
        public string CsvPath
        { get => _csvPath; set { _csvPath = value; RecalculateValues(); } }

        [Display(GroupName = "Webhook", Name = "Webhook aktiv?")]
        public bool UseWebhook
        { get => _useWebhook; set { _useWebhook = value; RecalculateValues(); } }

        [Display(GroupName = "Webhook", Name = "Webhook URL")]
        public string WebhookUrl
        { get => _webhookUrl; set { _webhookUrl = value; RecalculateValues(); } }

        // ── Früheinstieg ──────────────────────────────────────────────────

        [Display(GroupName = "7. Früheinstieg", Name = "Früheinstieg aktiv", Order = 1,
                 Description = "Signal bereits auf der laufenden 3. Kerze, ohne auf deren Schluss zu warten")]
        public bool FruehEinstiegAktiv
        { get => _fruehEinstiegAktiv; set { _fruehEinstiegAktiv = value; } }

        [Display(GroupName = "7. Früheinstieg", Name = "Mindest-Kerzendauer (%)", Order = 2,
                 Description = "Wie viel % der Kerze muss abgelaufen sein (z.B. 50 = nach 30s bei M1)")]
        [Range(10, 90)]
        public int FruehEinstiegProzent
        { get => _fruehEinstiegProzent; set { _fruehEinstiegProzent = value; } }

        [Display(GroupName = "8. Auto-Trading", Name = "Auto-Trading aktiv", Order = 1)]
        public bool AutoTradingEnabled
        { get => _autoTradingEnabled; set { _autoTradingEnabled = value; } }

        [Display(GroupName = "8. Auto-Trading", Name = "Kontraktanzahl", Order = 2)]
        [Range(1, 100)]
        public int Contracts
        { get => _contracts; set { _contracts = Math.Max(1, value); } }

        [Display(GroupName = "8. Auto-Trading", Name = "SL Modus", Order = 3)]
        public SlTpModusPB SlModus
        { get => _slModus; set { _slModus = value; } }

        [Display(GroupName = "8. Auto-Trading", Name = "TP Modus", Order = 4)]
        public SlTpModusPB TpModus
        { get => _tpModus; set { _tpModus = value; } }

        [Display(GroupName = "8. Auto-Trading", Name = "SL Puffer auto (Ticks)", Order = 5,
                 Description = "Long: Ticks unter Tief | Short: Ticks über Hoch")]
        [Range(1, 50)]
        public int SlPufferTicks
        { get => _slPufferTicks; set { _slPufferTicks = value; } }

        [Display(GroupName = "8. Auto-Trading", Name = "Min TP Verhältnis (2 = 2:1)", Order = 6)]
        [Range(1, 10)]
        public int MinTpVerhaeltnis
        { get => _minTpVerhaeltnis; set { _minTpVerhaeltnis = value; } }

        [Display(GroupName = "8. Auto-Trading", Name = "SL manuell (Ticks vom Entry)", Order = 7)]
        [Range(1, 9999)]
        public int SlManuelTicks
        { get => _slManuelTicks; set { _slManuelTicks = value; } }

        [Display(GroupName = "8. Auto-Trading", Name = "TP manuell (Ticks vom Entry)", Order = 8)]
        [Range(1, 9999)]
        public int TpManuelTicks
        { get => _tpManuelTicks; set { _tpManuelTicks = value; } }

        // ── HUD ───────────────────────────────────────────────────────────

        [Display(GroupName = "9. HUD", Name = "HUD anzeigen", Order = 1)]
        public bool HudAn
        { get => _hudAn; set { _hudAn = value; } }

        [Display(GroupName = "9. HUD", Name = "HUD Position", Order = 2)]
        public HudPosPB HudPosition
        { get => _hudPos; set { _hudPos = value; } }

        [Display(GroupName = "9. HUD", Name = "HUD Offset X (px)", Order = 3)]
        [Range(-2000, 2000)]
        public int HudOffsetX
        { get => _hudOffsetX; set { _hudOffsetX = value; } }

        [Display(GroupName = "9. HUD", Name = "HUD Offset Y (px)", Order = 4)]
        [Range(-2000, 2000)]
        public int HudOffsetY
        { get => _hudOffsetY; set { _hudOffsetY = value; } }

        [Display(GroupName = "9. HUD", Name = "HUD Schriftgröße", Order = 5)]
        [Range(8, 20)]
        public int HudFontSize
        { get => _hudFontSize; set { _hudFontSize = value; } }

        [Display(GroupName = "9. HUD", Name = "HUD Hintergrund-Alpha", Order = 6)]
        [Range(0, 255)]
        public int HudBgAlpha
        { get => _hudBgAlpha; set { _hudBgAlpha = value; } }

        // ════════════════════════════════════════════════════════════════════
        // KONSTRUKTOR
        // ════════════════════════════════════════════════════════════════════

        public PinBarProWH() : base(true)
        {
            EnableCustomDrawing = true;
            DenyToChangePanel   = true;
            SubscribeToDrawingEvents(DrawingLayouts.Historical | DrawingLayouts.Final);
        }

        // ════════════════════════════════════════════════════════════════════
        // BERECHNUNG
        // ════════════════════════════════════════════════════════════════════

        protected override void OnCalculate(int bar, decimal value)
        {
            if (bar == 0)
            {
                int size = Math.Max(CurrentBar + 500, 1000);
                _triggerBull      = new bool[size];
                _triggerBear      = new bool[size];
                _ema              = new double[size];
                _volume           = new double[size];
                _renderHigh       = new double[size];
                _renderLow        = new double[size];
                _renderBoxHigh    = new double[size];
                _renderBoxLow     = new double[size];
                _renderBoxStart   = new int[size];
                _srLines.Clear();
                _lastBar          = -1;
                return;
            }

            if (_triggerBull is null || _triggerBear is null || _ema is null) return;

            // Dynamisch vergrößern
            if (bar >= _triggerBull.Length)
            {
                int newSize = bar + 500;
                Array.Resize(ref _triggerBull,     newSize);
                Array.Resize(ref _triggerBear,     newSize);
                Array.Resize(ref _ema,             newSize);
                Array.Resize(ref _volume,          newSize);
                Array.Resize(ref _renderHigh,      newSize);
                Array.Resize(ref _renderLow,       newSize);
                Array.Resize(ref _renderBoxHigh,   newSize);
                Array.Resize(ref _renderBoxLow,    newSize);
                Array.Resize(ref _renderBoxStart,  newSize);
            }

            var candle = GetCandle(bar);
            double o   = (double)candle.Open;
            double h   = (double)candle.High;
            double l   = (double)candle.Low;
            double c   = (double)candle.Close;
            double vol = (double)candle.Volume;
            double tick = (double)(InstrumentInfo?.TickSize ?? 0.25m);

            // ── EMA ──────────────────────────────────────────────────────
            double k = 2.0 / (_emaLen + 1);
            _ema[bar]     = bar == 1 ? c : c * k + _ema[bar - 1] * (1 - k);
            _volume![bar] = vol;

            // ── Pin Bar Shape ─────────────────────────────────────────────
            double bodySize   = Math.Abs(c - o);
            double totalRange = h - l;
            double upperWick  = h - Math.Max(o, c);
            double lowerWick  = Math.Min(o, c) - l;
            int    tBody      = (int)Math.Round(bodySize  / tick);
            int    tUpper     = (int)Math.Round(upperWick / tick);
            int    tLower     = (int)Math.Round(lowerWick / tick);
            double bodyPerc   = totalRange > 0 ? (bodySize / totalRange) * 100.0 : 0;

            bool isBullShape = false;
            bool isBearShape = false;

            if (_calcMethod == CalcMethodWH.Ratio)
            {
                isBullShape = totalRange > 0
                    && bodySize > 0
                    && bodyPerc <= 35.0
                    && (lowerWick / bodySize) >= _tailRatio
                    && lowerWick > upperWick * 2.0;

                if (_strictClose)
                    isBullShape = isBullShape && c > l + totalRange * 0.60;

                isBearShape = totalRange > 0
                    && bodySize > 0
                    && bodyPerc <= 35.0
                    && (upperWick / bodySize) >= _tailRatio
                    && upperWick > lowerWick * 2.0;

                if (_strictClose)
                    isBearShape = isBearShape && c < h - totalRange * 0.60;
            }
            else // FixedTicks
            {
                isBullShape = tLower >= _minShadowT && tBody <= _maxBodyT && tUpper <= _maxOppT;
                isBearShape = tUpper >= _minShadowT && tBody <= _maxBodyT && tLower <= _maxOppT;
            }

            // ── Filters ───────────────────────────────────────────────────
            bool isBullTrend = !_useTrend || c > _ema[bar];
            bool isBearTrend = !_useTrend || c < _ema[bar];
            bool isVolValid  = vol >= _minVol;

            bool validBullPin = isBullShape && isBullTrend && isVolValid;
            bool validBearPin = isBearShape && isBearTrend && isVolValid;

            // ── Setup Trigger ─────────────────────────────────────────────
            bool trigBull = false;
            bool trigBear = false;

            if (bar >= 2)
            {
                var c1 = GetCandle(bar - 1);
                var c2 = GetCandle(bar - 2);
                double o1 = (double)c1.Open, h1 = (double)c1.High, l1 = (double)c1.Low, cl1 = (double)c1.Close;
                double o2 = (double)c2.Open,                        l2 = (double)c2.Low, cl2 = (double)c2.Close;

                double body1  = Math.Abs(cl1 - o1);
                double range1 = h1 - l1;
                double upper1 = h1 - Math.Max(o1, cl1);
                double lower1 = Math.Min(o1, cl1) - l1;
                double bPerc1 = range1 > 0 ? (body1 / range1) * 100.0 : 0;
                bool volValid1 = c1.Volume >= (decimal)_minVol;

                bool bullShape1 = false, bearShape1 = false;
                if (_calcMethod == CalcMethodWH.Ratio)
                {
                    bullShape1 = range1 > 0 && body1 > 0 && bPerc1 <= 35.0
                                 && (lower1 / body1) >= _tailRatio
                                 && lower1 > upper1 * 2.0
                                 && (!_strictClose || cl1 > l1 + range1 * 0.60);
                    bearShape1 = range1 > 0 && body1 > 0 && bPerc1 <= 35.0
                                 && (upper1 / body1) >= _tailRatio
                                 && upper1 > lower1 * 2.0
                                 && (!_strictClose || cl1 < h1 - range1 * 0.60);
                }
                else
                {
                    int tb1 = (int)Math.Round(body1  / tick);
                    int tu1 = (int)Math.Round(upper1 / tick);
                    int tl1 = (int)Math.Round(lower1 / tick);
                    bullShape1 = tl1 >= _minShadowT && tb1 <= _maxBodyT && tu1 <= _maxOppT;
                    bearShape1 = tu1 >= _minShadowT && tb1 <= _maxBodyT && tl1 <= _maxOppT;
                }

                bool validBullPin1 = bullShape1 && (!_useTrend || cl1 > _ema[bar - 1]) && volValid1;
                bool validBearPin1 = bearShape1 && (!_useTrend || cl1 < _ema[bar - 1]) && volValid1;

                if (_setupMode == SetupModeWH.ThreeCandle)
                {
                    // ── Normaler Trigger (geschlossene Kerze) ────────────────
                    trigBull = cl2 < o2 && validBullPin1 && c > o && h > h1;
                    trigBear = cl2 > o2 && validBearPin1 && c < o && l < l1;

                    // ── Früheinstieg (nur auf laufender Kerze) ───────────────
                    if (!trigBull && !trigBear && _fruehEinstiegAktiv && bar == CurrentBar)
                    {
                        var aktuelleKerze = GetCandle(bar);
                        int tfSekunden    = 60;
                        try { if (int.TryParse(ChartInfo?.TimeFrame?.ToString(), out int tfMin)) tfSekunden = tfMin * 60; } catch { }
                        var    kerzenStart   = aktuelleKerze.Time;
                        double abgelaufenPct = tfSekunden > 0
                            ? (DateTime.Now - kerzenStart).TotalSeconds / tfSekunden * 100.0
                            : 0;

                        if (abgelaufenPct >= _fruehEinstiegProzent)
                        {
                            // Kerze 3 muss bereits die Richtung zeigen
                            bool kerze3Bearish = c < o;
                            bool kerze3Bullish = c > o;

                            if (cl2 > o2 && validBearPin1 && kerze3Bearish && l < l1)
                                trigBear = true;
                            if (cl2 < o2 && validBullPin1 && kerze3Bullish && h > h1)
                                trigBull = true;
                        }
                    }
                }
                else if (_setupMode == SetupModeWH.EngulfingPin)
                {
                    trigBull = validBullPin && h >= h1 && l <= l1;
                    trigBear = validBearPin && h >= h1 && l <= l1;
                }
                else // Standard
                {
                    trigBull = validBullPin;
                    trigBear = validBearPin;
                }
            }
            else if (_setupMode == SetupModeWH.Standard)
            {
                trigBull = validBullPin;
                trigBear = validBearPin;
            }

            _triggerBull[bar] = trigBull;
            _triggerBear[bar] = trigBear;

            // ── Render-Daten speichern ────────────────────────────────────
            _renderHigh![bar] = h;
            _renderLow! [bar] = l;

            if (trigBull || trigBear)
            {
                int boxStart = _setupMode == SetupModeWH.ThreeCandle  ? bar - 2
                             : _setupMode == SetupModeWH.EngulfingPin ? bar - 1 : bar;
                boxStart = Math.Max(0, boxStart);

                double bHigh = h, bLow = l;
                for (int bi = boxStart; bi <= bar; bi++)
                {
                    var bc = GetCandle(bi);
                    bHigh = Math.Max(bHigh, (double)bc.High);
                    bLow  = Math.Min(bLow,  (double)bc.Low);
                }
                _renderBoxHigh! [bar] = bHigh;
                _renderBoxLow!  [bar] = bLow;
                _renderBoxStart![bar] = boxStart;
            }

            // ── S/R Lines erstellen ───────────────────────────────────────
            if (trigBull && _useLines)
            {
                double srLevel = _setupMode == SetupModeWH.ThreeCandle
                    ? Math.Min(l, Math.Min((double)GetCandle(bar-1).Low, (double)GetCandle(bar-2).Low))
                    : l;
                _srLines.Add(new SRLine { Level = srLevel, IsBull = true, BarCreated = bar, BreakCount = 0 });
            }

            if (trigBear && _useLines)
            {
                double srLevel = _setupMode == SetupModeWH.ThreeCandle
                    ? Math.Max(h, Math.Max((double)GetCandle(bar-1).High, (double)GetCandle(bar-2).High))
                    : h;
                _srLines.Add(new SRLine { Level = srLevel, IsBull = false, BarCreated = bar, BreakCount = 0 });
            }

            // ── S/R Cleanup ───────────────────────────────────────────────
            if (_useClean && bar == CurrentBar)
            {
                for (int i = _srLines.Count - 1; i >= 0; i--)
                {
                    var sr = _srLines[i];
                    double distTicks = sr.IsBull
                        ? (c - sr.Level) / tick
                        : (sr.Level - c) / tick;

                    bool broken   = sr.IsBull ? c < sr.Level : c > sr.Level;
                    int  newCount = broken ? sr.BreakCount + 1 : 0;
                    _srLines[i] = new SRLine
                    {
                        Level      = sr.Level,
                        IsBull     = sr.IsBull,
                        BarCreated = sr.BarCreated,
                        BreakCount = newCount
                    };

                    bool delTime = newCount >= _breakBars;
                    bool delDist = distTicks > _maxDist;

                    bool deleteIt = _cleanMode switch
                    {
                        CleanModeWH.TimeBreak     => delTime,
                        CleanModeWH.DistanceBreak => delDist,
                        _                         => delTime || delDist
                    };

                    if (deleteIt) _srLines.RemoveAt(i);
                }
            }

            // ── CSV + Webhook (nur auf aktuellem Bar, einmalig) ───────────
            if (bar == CurrentBar && _lastBar != bar)
            {
                _lastBar = bar;

                TrackPosition();

                double tickD = (double)(InstrumentInfo?.TickSize ?? 0.25m);
                decimal tickM = InstrumentInfo?.TickSize ?? 0.25m;

                if (trigBull)
                {
                    if (_writeCSV) WriteSignalCSV("PinBarProWH Long",  (decimal)c);
                    if (_useWebhook && !string.IsNullOrEmpty(_webhookUrl))
                        _ = SendWebhookAsync("bullish", o, h, l, c, vol, lowerWick / Math.Max(bodySize, 0.001), upperWick / Math.Max(totalRange, 0.001));

                    // SL/TP berechnen und Order platzieren
                    decimal entry  = (decimal)c;
                    decimal sl     = _slModus == SlTpModusPB.Manuell
                        ? entry - _slManuelTicks * tickM
                        : (decimal)l - _slPufferTicks * tickM;
                    decimal risiko = entry - sl;
                    if (risiko > 0)
                    {
                        decimal tp = _tpModus == SlTpModusPB.Manuell
                            ? entry + _tpManuelTicks * tickM
                            : entry + risiko * _minTpVerhaeltnis;
                        _letzterTyp = "LONG";
                        _letzterSl  = sl;
                        _letzterTp  = tp;
                        if (_autoTradingEnabled) PlaceOrder(true, sl, tp);
                    }
                }

                if (trigBear)
                {
                    if (_writeCSV) WriteSignalCSV("PinBarProWH Short", (decimal)c);
                    if (_useWebhook && !string.IsNullOrEmpty(_webhookUrl))
                        _ = SendWebhookAsync("bearish", o, h, l, c, vol, upperWick / Math.Max(bodySize, 0.001), lowerWick / Math.Max(totalRange, 0.001));

                    // SL/TP berechnen und Order platzieren
                    decimal entry  = (decimal)c;
                    decimal sl     = _slModus == SlTpModusPB.Manuell
                        ? entry + _slManuelTicks * tickM
                        : (decimal)h + _slPufferTicks * tickM;
                    decimal risiko = sl - entry;
                    if (risiko > 0)
                    {
                        decimal tp = _tpModus == SlTpModusPB.Manuell
                            ? entry - _tpManuelTicks * tickM
                            : entry - risiko * _minTpVerhaeltnis;
                        _letzterTyp = "SHORT";
                        _letzterSl  = sl;
                        _letzterTp  = tp;
                        if (_autoTradingEnabled) PlaceOrder(false, sl, tp);
                    }
                }
            }
        }

        // ════════════════════════════════════════════════════════════════════
        // WEBHOOK
        // ════════════════════════════════════════════════════════════════════

        private async Task SendWebhookAsync(
            string direction,
            double open, double high, double low, double close,
            double volume, double tailRatioVal, double noseRatioVal)
        {
            try
            {
                string symbol    = InstrumentInfo?.Instrument ?? "Unknown";
                string timeframe = ChartInfo?.TimeFrame?.ToString()     ?? "Unknown";
                string timeUtc   = DateTime.UtcNow.ToString("yyyy-MM-ddTHH:mm:ssZ");

                // Kompaktes JSON ohne externe Bibliothek
                string json = "{"
                    + $"\"indicator\":\"PinBarProWH\","
                    + $"\"version\":\"{sVersion}\","
                    + $"\"symbol\":\"{symbol}\","
                    + $"\"timeframe\":\"{timeframe}\","
                    + $"\"time\":\"{timeUtc}\","
                    + $"\"direction\":\"{direction}\","
                    + $"\"open\":{open.ToString("F2", System.Globalization.CultureInfo.InvariantCulture)},"
                    + $"\"high\":{high.ToString("F2", System.Globalization.CultureInfo.InvariantCulture)},"
                    + $"\"low\":{low.ToString("F2", System.Globalization.CultureInfo.InvariantCulture)},"
                    + $"\"close\":{close.ToString("F2", System.Globalization.CultureInfo.InvariantCulture)},"
                    + $"\"volume\":{volume.ToString("F0", System.Globalization.CultureInfo.InvariantCulture)},"
                    + $"\"tailRatio\":{tailRatioVal.ToString("F2", System.Globalization.CultureInfo.InvariantCulture)},"
                    + $"\"noseRatio\":{noseRatioVal.ToString("F2", System.Globalization.CultureInfo.InvariantCulture)}"
                    + "}";

                var content = new StringContent(json, Encoding.UTF8, "application/json");
                await _http.PostAsync(_webhookUrl, content).ConfigureAwait(false);
            }
            catch
            {
                // Silent fail – Chart darf nie abstürzen
            }
        }

        // ════════════════════════════════════════════════════════════════════
        // CSV
        // ════════════════════════════════════════════════════════════════════

        private void WriteSignalCSV(string label, decimal price)
        {
            try
            {
                string dir = Path.GetDirectoryName(_csvPath) ?? "";
                if (!string.IsNullOrEmpty(dir) && !Directory.Exists(dir))
                    Directory.CreateDirectory(dir);
                File.WriteAllText(_csvPath, $"{label},{(int)price}");
            }
            catch { }
        }

        private void WriteDebugLog(string msg)
        {
            try
            {
                string logPath = @"F:\Documents\AtasIndikatoren\PinBarProWH\pinbarprowh_debug.txt";
                File.AppendAllText(logPath, DateTime.Now.ToString("HH:mm:ss") + " " + msg + Environment.NewLine);
            }
            catch { }
        }

        // ════════════════════════════════════════════════════════════════════
        // AUTO-TRADING
        // ════════════════════════════════════════════════════════════════════

        private async void PlaceOrder(bool isLong, decimal sl, decimal tp)
        {
            if (TradingManager == null) { _letzterFehler = "TradingMgr null"; return; }
            try
            {
                var order = new Order
                {
                    Portfolio      = TradingManager.Portfolio,
                    Security       = TradingManager.Security,
                    Type           = OrderTypes.Market,
                    Direction      = isLong ? OrderDirections.Buy : OrderDirections.Sell,
                    QuantityToFill = _contracts,
                    Comment        = isLong ? "PINBARPRO LONG" : "PINBARPRO SHORT"
                };
                _letzterFehler = "Sending...";
                await TradingManager.OpenOrderAsync(order, true, false, false);
                await System.Threading.Tasks.Task.Delay(1000);
                TradingManager.SetStopLoss(new PriceUnit(sl,   PriceUnitTypes.Price));
                TradingManager.SetTakeProfit(new PriceUnit(tp, PriceUnitTypes.Price));
                _letzterFehler = $"{_letzterTyp} OK  SL:{sl:F2}  TP:{tp:F2}";
            }
            catch (Exception ex) { _letzterFehler = $"ERR: {ex.Message}"; }
        }

        private void TrackPosition()
        {
            bool inPos = TradingManager?.Position?.Volume != 0;
            if (TradingManager != null && _warInPos && !inPos)
            {
                decimal pnl = TradingManager.Position?.RealizedPnL ?? 0m;
                if (pnl >= 0) _winCount++; else _lossCount++;
            }
            _warInPos = inPos;
        }

        // ════════════════════════════════════════════════════════════════════
        // RENDERING
        // ════════════════════════════════════════════════════════════════════

        protected override void OnRender(RenderContext context, DrawingLayouts layout)
        {
            if (ChartInfo is null || InstrumentInfo is null) return;

            var region = ChartInfo.ChartContainer.Region;

            // ── Nur im Final-Pass: Dashboard, Signatur, Info-Block, HUD ─────
            if (layout == DrawingLayouts.Final)
            {
            // ── Dashboard Status ─────────────────────────────────────────────
            bool inPosD = TradingManager?.Position?.Volume != 0;
            string posStrD = !inPosD ? "Flat"
                : (TradingManager?.Position?.Volume > 0 ? "LONG aktiv" : "SHORT aktiv");
            string infoD = $"Mode:{_setupMode}  Calc:{_calcMethod}";
            string sigD  = string.IsNullOrEmpty(_letzterTyp) ? ""
                : $"{_letzterTyp} SL:{_letzterSl:F2} TP:{_letzterTp:F2}";
            PaiMeiStatusWriter.Schreibe("pinbarprowh.txt",
                _autoTradingEnabled, posStrD, _winCount, _lossCount, infoD, sigD);

            // ── Signatur (auskommentiert – wird von der Copyright-Zeile unten ersetzt) ──
            // context.DrawString(
            //     $"©  Created by Fabian Wind / Developed for ATAS by PAIMEI 2026  |  PinBarProWH  v{sVersion}",
            //     new RenderFont("Arial", 9),
            //     Color.FromArgb(187, 255, 255),
            //     region.Left + 7,
            //     region.Bottom - 95);

            // ── Info-Block oben rechts ────────────────────────────────────────
            string modeLabel = _setupMode switch
            {
                SetupModeWH.ThreeCandle  => "Mode: 3-Candle",
                SetupModeWH.EngulfingPin => "Mode: Engulfing",
                _                        => "Mode: Standard"
            };
            string calcLabel    = _calcMethod == CalcMethodWH.Ratio ? "Calc: Ratio" : "Calc: Ticks";
            string webhookLabel = _useWebhook ? "WH: ON" : "WH: OFF";

            var infoFont = new RenderFont("Consolas", 9);
            int lineH    = 16;
            int timerBlockW = 85;
            // WickPaiPoc sitzt bei region.Right - 305, Breite 130px
            // PinBarPro direkt links daneben mit 5px Abstand
            int xLeft    = region.Right - timerBlockW - 220 - 5 - 130;
            int yInfo    = region.Top  + 10;
            int boxW     = 130;

            context.FillRectangle(
                Color.FromArgb(120, 20, 20, 30),
                new Rectangle(xLeft, yInfo - 3, boxW, lineH * 3 + 6));

            context.DrawString(modeLabel,    infoFont, Color.FromArgb(220, 255, 200,  80), xLeft + 6, yInfo);
            context.DrawString(calcLabel,    infoFont, Color.FromArgb(180, 180, 220, 255), xLeft + 6, yInfo + lineH);
            context.DrawString(webhookLabel, infoFont,
                _useWebhook
                    ? Color.FromArgb(220,  80, 220,  80)
                    : Color.FromArgb(180, 180, 180, 180),
                xLeft + 6, yInfo + lineH * 2);

            // ── Optionales HUD (steuerbar per HUD anzeigen) ──────────────────────
            if (_hudAn && layout == DrawingLayouts.Final)
            {
                var    hudR   = ChartInfo.Region;
                var    fnt    = new RenderFont("Arial", _hudFontSize);
                var    fntSm  = new RenderFont("Arial", Math.Max(7, _hudFontSize - 1));
                int    lh     = _hudFontSize + 7;
                int    estH   = lh * 6;

                int hx2, hy2;
                switch (_hudPos)
                {
                    case HudPosPB.ObenRechts:  hx2 = hudR.Width - 300; hy2 = 8; break;
                    case HudPosPB.UntenRechts: hx2 = hudR.Width - 300; hy2 = hudR.Height - estH - 8; break;
                    case HudPosPB.UntenLinks:  hx2 = 8; hy2 = hudR.Height - estH - 8; break;
                    default:                   hx2 = 8; hy2 = 8; break;
                }
                hx2 += _hudOffsetX;
                hy2 += _hudOffsetY;

                int cy2 = hy2;
                void HudLine(string text, RenderFont f, Color col)
                {
                    var sz = context.MeasureString(text, f);
                    context.FillRectangle(Color.FromArgb(_hudBgAlpha, 0, 0, 0),
                        new Rectangle(hx2 - 2, cy2 - 1, (int)sz.Width + 6, (int)sz.Height + 2));
                    context.DrawString(text, f, col, hx2, cy2);
                    cy2 += lh;
                }

                bool    inPos2  = TradingManager?.Position?.Volume != 0;
                decimal posVol2 = TradingManager?.Position?.Volume ?? 0m;
                string  posT2   = !inPos2 ? "Flat" : posVol2 > 0 ? "LONG aktiv" : "SHORT aktiv";
                Color   posC2   = !inPos2 ? Color.Gray : posVol2 > 0 ? Color.LimeGreen : Color.OrangeRed;

                HudLine($"PinBarPro  |  {(_autoTradingEnabled ? "Auto: AN" : "Auto: AUS")}", fnt,
                    _autoTradingEnabled ? Color.LimeGreen : Color.White);
                int    tot2 = _winCount + _lossCount;
                double q2   = tot2 > 0 ? Math.Round(_winCount * 100.0 / tot2, 1) : 0;
                HudLine($"W:{_winCount}  L:{_lossCount}  Q:{q2}%  |  {posT2}", fnt, posC2);
                HudLine($"Mode: {_setupMode}  |  {(_calcMethod == CalcMethodWH.Ratio ? "Ratio" : "Ticks")}",
                    fntSm, Color.LightBlue);
                HudLine($"EMA: {(_useTrend ? $"AN ({_emaLen})" : "AUS")}",
                    fntSm, _useTrend ? Color.LimeGreen : Color.Gray);
                if (!string.IsNullOrEmpty(_letzterTyp))
                {
                    Color sc = _letzterTyp == "LONG" ? Color.LimeGreen : Color.OrangeRed;
                    HudLine($"{_letzterTyp}  SL:{_letzterSl:F2}  TP:{_letzterTp:F2}", fntSm, sc);
                }
                if (!string.IsNullOrEmpty(_letzterFehler))
                    HudLine($">> {_letzterFehler}", fntSm, Color.Yellow);
            }

            } // Ende Final-Pass

            if (_triggerBull is null || _triggerBear is null) return;

            var container  = ChartInfo.PriceChartContainer;
            int chartWidth = container.Region.Width;

            DashStyle dash = _lineStyle switch
            {
                LineStyleModeWH.Dotted => DashStyle.Dot,
                LineStyleModeWH.Dashed => DashStyle.Dash,
                _                      => DashStyle.Solid
            };

            for (int bar = 2; bar < Math.Min(CurrentBar + 1, _triggerBull.Length); bar++)
            {
                bool isBull = _triggerBull[bar];
                bool isBear = _triggerBear[bar];
                if (!isBull && !isBear) continue;

                int x = container.GetXByBar(bar, false);

                // ── Box ──────────────────────────────────────────────────
                if (_useBox && _renderBoxHigh != null)
                {
                    int xStart = container.GetXByBar(_renderBoxStart![bar], false);
                    int yTop   = container.GetYByPrice((decimal)_renderBoxHigh[bar], false);
                    int yBot   = container.GetYByPrice((decimal)_renderBoxLow! [bar], false);
                    Color boxColor = isBull ? _colorBull : _colorBear;
                    context.FillRectangle(boxColor, new Rectangle(xStart, yTop, x - xStart + 4, yBot - yTop));
                }

                // ── Triangles ────────────────────────────────────────────
                if (isBull && _renderLow != null)
                {
                    int yMark = container.GetYByPrice((decimal)_renderLow[bar], false) + _triangleSize + 4;
                    Point[] tri =
                    {
                        new Point(x,                 yMark),
                        new Point(x - _triangleSize, yMark + _triangleSize * 2),
                        new Point(x + _triangleSize, yMark + _triangleSize * 2)
                    };
                    context.FillPolygon(_colorBullSolid, tri);
                    context.DrawString("Buy", new RenderFont("Arial", 7), _colorBullSolid,
                        x - 8, yMark + _triangleSize * 2 + 2);
                }

                if (isBear && _renderHigh != null)
                {
                    int yMark = container.GetYByPrice((decimal)_renderHigh[bar], false) - _triangleSize - 4;
                    Point[] tri =
                    {
                        new Point(x,                 yMark),
                        new Point(x - _triangleSize, yMark - _triangleSize * 2),
                        new Point(x + _triangleSize, yMark - _triangleSize * 2)
                    };
                    context.FillPolygon(_colorBearSolid, tri);
                    context.DrawString("Sell", new RenderFont("Arial", 7), _colorBearSolid,
                        x - 9, yMark - _triangleSize * 2 - 12);
                }
            }

            // ── S/R Lines als Ray (ab Signal-Bar nach rechts) ────────────
            if (_useLines)
            {
                int xRight = container.Region.Right;

                foreach (var sr in _srLines)
                {
                    int barsOld = CurrentBar - sr.BarCreated;
                    if (barsOld > 1440) continue;

                    int y      = container.GetYByPrice((decimal)sr.Level, false);
                    int xStart = container.GetXByBar(sr.BarCreated, false);

                    if (xStart > xRight) continue;
                    if (xStart < container.Region.Left)
                        xStart = container.Region.Left;

                    Color srColor = sr.IsBull ? _colorBullSolid : _colorBearSolid;
                    var   srPen   = new RenderPen(srColor, _lineWidth, dash);
                    context.DrawLine(srPen, xStart, y, xRight, y);
                }
            }
        }
    }

    // ════════════════════════════════════════════════════════════════════
    // PaiMeiStatusWriter – schreibt Dashboard-Statusdatei
    // ════════════════════════════════════════════════════════════════════

    internal static class PaiMeiStatusWriter
    {
        private static readonly string _baseDir = @"C:\Temp\PaiMei";

        public static void Schreibe(
            string   dateiname,
            bool     autoAn,
            string   position,
            int      wins,
            int      losses,
            string   info,
            string   signal)
        {
            try
            {
                if (!Directory.Exists(_baseDir))
                    Directory.CreateDirectory(_baseDir);

                int   total  = wins + losses;
                double quote = total > 0 ? Math.Round(wins * 100.0 / total, 1) : 0;

                string[] lines =
                {
                    $"auto={( autoAn ? "AN" : "AUS")}",
                    $"pos={position}",
                    $"wl=W {wins} L {losses}  Q:{quote}%",
                    $"info={info}",
                    $"signal={signal}",
                    $"updated={DateTime.Now:HH:mm:ss}"
                };

                File.WriteAllLines(Path.Combine(_baseDir, dateiname), lines);
            }
            catch { }
        }
    }
}
