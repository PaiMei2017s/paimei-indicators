// © Copyright Created by PAIMEI 2026 | PaiPullback v1.7
// Pullback Pattern: Basekerze → 2–N Pullback-Kerzen → Signal in Trendrichtung
// v1.4: EMA-Filter ersetzt durch HH/HL-Trendstruktur (kein Lag mehr)

using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.ComponentModel.DataAnnotations;
using ATAS.Indicators;
using ATAS.Indicators.Drawing;
using OFT.Rendering.Context;
using OFT.Rendering.Tools;

namespace ATAS.Indicators
{
    [DisplayName("PaiPullback v1.7")]
    [Category("PaiMei")]
    [Description("© Copyright Created by PAIMEI 2026 | PaiPullback v1.7")]
    public class PaiPullback : Indicator
    {
        // ══════════════════════════════════════════════════════════════════════
        //  BACKING FIELDS
        // ══════════════════════════════════════════════════════════════════════

        private int     _trendLookback      = 10;
        private int     _maxPullbackCandles = 0;
        private int     _minSignalCandle    = 3;
        private bool    _requireTrendClose  = true;
        private bool    _enableLong         = true;
        private bool    _enableShort        = true;
        private decimal _minCandleSizeTicks = 0;
        private int     _atrPeriod          = 14;
        private decimal _atrMultiplier      = 0.5m;
        private decimal _rrRatio            = 2.0m;
        private int     _maxVisibleSetups   = 3;
        private int     _swingLookback      = 10;
        private int     _hhllLookback       = 5;

        // ══════════════════════════════════════════════════════════════════════
        //  PROPERTIES
        // ══════════════════════════════════════════════════════════════════════

        [Display(Name = "Trendfilter deaktivieren",
                 Description = "Aus = Rolling-Window HH/HL Filter aktiv\nAn  = Alle Pullback-Setups ohne Trendfilter",
                 GroupName = "1. Trendfilter", Order = 0)]
        public bool DisableTrendFilter { get; set; } = false;

        [Display(Name = "Trend Lookback (Bars)",
                 Description = "Trendfilter via Rolling-Window HH/HL:\n" +
                               "Uptrend  = Max(High_A) > Max(High_B) UND Min(Low_A) > Min(Low_B)\n" +
                               "Downtrend = umgekehrt  |  Ignoriert wenn Trendfilter deaktiviert.",
                 GroupName = "1. Trendfilter", Order = 1)]
        public int TrendLookback
        {
            get => _trendLookback;
            set { _trendLookback = Math.Clamp(value, 2, 200); RecalculateValues(); }
        }

        [Display(Name = "Max. Pullback Kerzen (0 = unbegrenzt)",
                 Description = "Setup läuft ab nach N Kerzen ohne Signal.\n0 = kein Timeout, Setup läuft bis Signal oder Invalidierung.",
                 GroupName = "2. Pattern", Order = 10)]
        public int MaxPullbackCandles
        {
            get => _maxPullbackCandles;
            set { _maxPullbackCandles = Math.Clamp(value, 0, 20); RecalculateValues(); }
        }

        [Display(Name = "Frühestes Signal (Kerze Nr.)", GroupName = "2. Pattern", Order = 11)]
        public int MinSignalCandle
        {
            get => _minSignalCandle;
            set { _minSignalCandle = Math.Clamp(value, 2, 9); RecalculateValues(); }
        }

        [Display(Name = "Signal nur bei Trendkerze", GroupName = "2. Pattern", Order = 12)]
        public bool RequireTrendClose
        {
            get => _requireTrendClose;
            set { _requireTrendClose = value; RecalculateValues(); }
        }

        [Display(Name = "Min. Kerzengröße Basekerze (Ticks)",
                 Description = "Basekerze muss mindestens N Ticks Body haben. 0 = deaktiviert.",
                 GroupName = "2. Pattern", Order = 13)]
        [Range(0.0, 200.0)]
        public decimal MinCandleSizeTicks
        {
            get => _minCandleSizeTicks;
            set { _minCandleSizeTicks = Math.Clamp(value, 0, 200); RecalculateValues(); }
        }

        [Display(Name = "Long Setups aktiv", GroupName = "3. Richtung", Order = 20)]
        public bool EnableLong
        {
            get => _enableLong;
            set { _enableLong = value; RecalculateValues(); }
        }

        [Display(Name = "Short Setups aktiv", GroupName = "3. Richtung", Order = 21)]
        public bool EnableShort
        {
            get => _enableShort;
            set { _enableShort = value; RecalculateValues(); }
        }

        // ── BOS / CHoCH ───────────────────────────────────────────────────────
        [Display(Name = "BOS / CHoCH anzeigen",
                 Description = "BOS   (Break of Structure)     = Trendfortsetzung\n" +
                               "CHoCH (Change of Character) = mögliche Trendwende\n" +
                               "Beide werden als Label + horizontale Linie gezeichnet.",
                 GroupName = "3b. BOS / CHoCH", Order = 25)]
        public bool ShowBosChoch { get; set; } = false;

        [Display(Name = "Swing Lookback (Bars)",
                 Description = "Anzahl Bars für Swing-High/Low Erkennung.",
                 GroupName = "3b. BOS / CHoCH", Order = 26)]
        public int SwingLookback
        {
            get => _swingLookback;
            set { _swingLookback = Math.Clamp(value, 3, 50); RecalculateValues(); }
        }

        [Display(Name = "BOS Farbe",   GroupName = "3b. BOS / CHoCH", Order = 27)]
        public System.Windows.Media.Color BosColor { get; set; }
            = System.Windows.Media.Colors.DodgerBlue;

        [Display(Name = "CHoCH Farbe", GroupName = "3b. BOS / CHoCH", Order = 28)]
        public System.Windows.Media.Color ChochColor { get; set; }
            = System.Windows.Media.Colors.Magenta;

        [Display(Name = "BOS/CHoCH Linienlänge (Bars)", GroupName = "3b. BOS / CHoCH", Order = 29)]
        [Range(5, 100)]
        public int BosLineLength { get; set; } = 15;

        [Display(Name = "ATR Stop Loss aktiv",
                 Description = "SL = Basekerze-Low/High ± ATR-Puffer.\nAus = SL direkt auf Basekerze-Linie.",
                 GroupName = "4. ATR Stop Loss", Order = 30)]
        public bool UseAtrSl { get; set; } = false;

        [Display(Name = "ATR Periode", GroupName = "4. ATR Stop Loss", Order = 31)]
        public int AtrPeriod
        {
            get => _atrPeriod;
            set { _atrPeriod = Math.Clamp(value, 2, 200); RecalculateValues(); }
        }

        [Display(Name = "ATR Multiplikator", GroupName = "4. ATR Stop Loss", Order = 32)]
        [Range(0.1, 10.0)]
        public decimal AtrMultiplier
        {
            get => _atrMultiplier;
            set { _atrMultiplier = Math.Clamp(value, 0.1m, 10m); RecalculateValues(); }
        }

        [Display(Name = "Take Profit anzeigen", GroupName = "5. Take Profit", Order = 40)]
        public bool ShowTp { get; set; } = true;

        [Display(Name = "RR Ratio (z.B. 2.0 = 1:2)", GroupName = "5. Take Profit", Order = 41)]
        [Range(0.5, 10.0)]
        public decimal RrRatio
        {
            get => _rrRatio;
            set { _rrRatio = Math.Clamp(value, 0.5m, 10m); RecalculateValues(); }
        }

        [Display(Name = "TP/SL Linienlänge (Bars rechts)",
                 GroupName = "5. Take Profit", Order = 42)]
        [Range(5, 100)]
        public int TpLineLength { get; set; } = 20;

        [Display(Name = "Letzte N Setups anzeigen",
                 Description = "Nur die letzten N Setups zeichnen. 0 = alle.",
                 GroupName = "5. Take Profit", Order = 43)]
        public int MaxVisibleSetups
        {
            get => _maxVisibleSetups;
            set { _maxVisibleSetups = Math.Clamp(value, 0, 100); RecalculateValues(); }
        }

        // ── Farben ────────────────────────────────────────────────────────────
        [Display(Name = "Basekerze",          GroupName = "6. Farben", Order = 50)]
        public System.Windows.Media.Color BaseCandleColor { get; set; }
            = System.Windows.Media.Colors.Crimson;

        [Display(Name = "Pullback Kerzen",    GroupName = "6. Farben", Order = 51)]
        public System.Windows.Media.Color PullbackColor { get; set; }
            = System.Windows.Media.Color.FromRgb(180, 60, 60);

        [Display(Name = "Signal Kerze",       GroupName = "6. Farben", Order = 52)]
        public System.Windows.Media.Color SignalColor { get; set; }
            = System.Windows.Media.Colors.LimeGreen;

        [Display(Name = "Invalidiert",        GroupName = "6. Farben", Order = 53)]
        public System.Windows.Media.Color InvalidColor { get; set; }
            = System.Windows.Media.Colors.DimGray;

        [Display(Name = "SL Linie",           GroupName = "6. Farben", Order = 54)]
        public System.Windows.Media.Color SlLineColor { get; set; }
            = System.Windows.Media.Colors.OrangeRed;

        [Display(Name = "TP Linie",           GroupName = "6. Farben", Order = 55)]
        public System.Windows.Media.Color TpLineColor { get; set; }
            = System.Windows.Media.Colors.LimeGreen;

        [Display(Name = "Level Linie",        GroupName = "6. Farben", Order = 56)]
        public System.Windows.Media.Color LevelLineColor { get; set; }
            = System.Windows.Media.Colors.White;

        [Display(Name = "Liniendicke",        GroupName = "6. Farben", Order = 57)]
        [Range(1, 4)]
        public int LineWidth { get; set; } = 1;

        [Display(Name = "Label Farbe",        GroupName = "6. Farben", Order = 58)]
        public System.Windows.Media.Color LabelColor { get; set; }
            = System.Windows.Media.Colors.White;

        [Display(Name = "Label Schriftgröße", GroupName = "6. Farben", Order = 59)]
        [Range(6, 20)]
        public int LabelSize { get; set; } = 9;

        // ── Exact Match ───────────────────────────────────────────────────────
        [Display(Name = "Exact Match anzeigen",
                 Description = "Markiert Kerzenpaare wo Preispunkte benachbarter Kerzen\n" +
                               "tickgenau übereinstimmen.\n" +
                               "Body: Close/Open Treffer  |  Wick: inkl. High/Low",
                 GroupName = "7. Exact Match", Order = 70)]
        public bool ShowExactMatch { get; set; } = false;

        [Display(Name = "Body Match (Close↔Open)",
                 Description = "Close[N]==Open[N+1] oder Open[N]==Close[N+1]",
                 GroupName = "7. Exact Match", Order = 71)]
        public bool MatchBodies { get; set; } = true;

        [Display(Name = "Wick Match (inkl. High/Low)",
                 Description = "Alle Kombinationen: High/Low[N] trifft Open/Close/High/Low[N+1]",
                 GroupName = "7. Exact Match", Order = 72)]
        public bool MatchWicks { get; set; } = true;

        [Display(Name = "Toleranz (Ticks)",
                 Description = "0 = nur exakte Treffer  |  1-2 = auch Fast-Treffer",
                 GroupName = "7. Exact Match", Order = 73)]
        [Range(0, 5)]
        public int MatchToleranceTicks { get; set; } = 0;

        [Display(Name = "Body Match Farbe",  GroupName = "7. Exact Match", Order = 74)]
        public System.Windows.Media.Color MatchBodyColor { get; set; }
            = System.Windows.Media.Colors.Yellow;

        [Display(Name = "Wick Match Farbe",  GroupName = "7. Exact Match", Order = 75)]
        public System.Windows.Media.Color MatchWickColor { get; set; }
            = System.Windows.Media.Colors.Cyan;

        [Display(Name = "Punkt Radius (px)", GroupName = "7. Exact Match", Order = 76)]
        [Range(2, 10)]
        public int MatchDotRadius { get; set; } = 4;

        // ── HH / HL / LH / LL ────────────────────────────────────────────────
        [Display(Name = "HH/HL/LH/LL anzeigen",
                 Description = "Swing-Struktur Labels mit Verbindungslinien.\n" +
                               "HH/LH = Swing Highs  |  HL/LL = Swing Lows",
                 GroupName = "8. HH/HL/LH/LL", Order = 80)]
        public bool ShowHhll { get; set; } = false;

        [Display(Name = "Lookback (Bars)",
                 Description = "Swing High wenn High[bar] > max(High der letzten N Bars)\n" +
                               "Swing Low  wenn Low[bar]  < min(Low  der letzten N Bars)",
                 GroupName = "8. HH/HL/LH/LL", Order = 81)]
        public int HhllLookback
        {
            get => _hhllLookback;
            set { _hhllLookback = Math.Clamp(value, 2, 100); RecalculateValues(); }
        }

        [Display(Name = "Linien anzeigen",
                 Description = "Gestrichelte Verbindungslinie vom letzten zum aktuellen Swing",
                 GroupName = "8. HH/HL/LH/LL", Order = 82)]
        public bool ShowHhllLines { get; set; } = true;

        [Display(Name = "Centered Pivot (präziser, N Bars Verzögerung)",
                 Description = "Aus = Trailing (sofort, High > max der letzten N Bars)\n" +
                               "An  = Centered (High > max N Bars VOR und N Bars NACH)\n" +
                               "      Liefert echte lokale Extrema, aber mit N Bars Delay.",
                 GroupName = "8. HH/HL/LH/LL", Order = 83)]
        public bool HhllCentered { get; set; } = false;

        [Display(Name = "HH Farbe",  GroupName = "8. HH/HL/LH/LL", Order = 83)]
        public System.Windows.Media.Color HhColor { get; set; }
            = System.Windows.Media.Colors.LimeGreen;

        [Display(Name = "LH Farbe",  GroupName = "8. HH/HL/LH/LL", Order = 84)]
        public System.Windows.Media.Color LhColor { get; set; }
            = System.Windows.Media.Color.FromRgb(100, 180, 100);

        [Display(Name = "HL Farbe",  GroupName = "8. HH/HL/LH/LL", Order = 85)]
        public System.Windows.Media.Color HlColor { get; set; }
            = System.Windows.Media.Color.FromRgb(100, 180, 100);

        [Display(Name = "LL Farbe",  GroupName = "8. HH/HL/LH/LL", Order = 86)]
        public System.Windows.Media.Color LlColor { get; set; }
            = System.Windows.Media.Colors.OrangeRed;

        [Display(Name = "Label Schriftgröße", GroupName = "8. HH/HL/LH/LL", Order = 87)]
        [Range(6, 16)]
        public int HhllLabelSize { get; set; } = 9;

        // ══════════════════════════════════════════════════════════════════════
        //  DATA SERIES
        // ══════════════════════════════════════════════════════════════════════

        private readonly PaintbarsDataSeries _pb = new("PaintBars") { IsHidden = true };

        private readonly ValueDataSeries _longSig = new("Long Signal")
        {
            VisualType = VisualMode.UpArrow, Width = 2, ShowZeroValue = false
        };
        private readonly ValueDataSeries _shortSig = new("Short Signal")
        {
            VisualType = VisualMode.DownArrow, Width = 2, ShowZeroValue = false
        };

        // ══════════════════════════════════════════════════════════════════════
        //  PER-BAR ARRAYS  — die einzige Render-Datenquelle, kein separates
        //  _ranges-List mehr → kein Flickern beim Scroll
        // ══════════════════════════════════════════════════════════════════════

        private const int CHUNK = 50_000;

        private decimal[] _lookHigh  = new decimal[CHUNK];  // High vor N Bars
        private decimal[] _lookLow   = new decimal[CHUNK];  // Low  vor N Bars
        private decimal[] _atr        = new decimal[CHUNK];
        private decimal[] _cachedLow  = new decimal[CHUNK];
        private decimal[] _cachedHigh = new decimal[CHUNK];

        // Für Nummern-Labels
        private int[]     _pullbackNr = new int[CHUNK];  // 1..N im Setup, 0 = kein Setup
        private int[]     _setupDir   = new int[CHUNK];  // +1 Long, -1 Short, 0 = kein

        // Für Level-Linie: pro Bar den Level-Preis speichern, 0 = nicht im Setup
        private decimal[] _levelArr   = new decimal[CHUNK];

        // Für SL/TP: nur an der Signalkerze gesetzt, OnRender zeichnet ab dort
        private decimal[] _slArr      = new decimal[CHUNK];  // 0 = kein Signal
        private decimal[] _tpArr      = new decimal[CHUNK];

        // BOS / CHoCH: pro Bar  0=nichts, 1=BOS Long, 2=BOS Short, 3=CHoCH Long, 4=CHoCH Short
        private int[]     _bosArr     = new int[CHUNK];
        private decimal[] _bosPrArr   = new decimal[CHUNK];
        private decimal[] _swingHiArr = new decimal[CHUNK];
        private decimal[] _swingLoArr = new decimal[CHUNK];

        // Exact Match: bis zu MAX_MATCHES Treffer pro Bar
        private const int MAX_MATCHES = 8;
        private int[]     _matchCount  = new int[CHUNK];
        private decimal[] _matchPrices = new decimal[CHUNK * MAX_MATCHES];
        private bool[]    _matchIsBody = new bool[CHUNK * MAX_MATCHES];

        // HH/HL/LH/LL Swing-Struktur
        // _hiType[bar]: 0=none, 1=HH, 2=LH
        // _loType[bar]: 0=none, 1=HL, 2=LL
        private int[]     _hiType     = new int[CHUNK];
        private int[]     _hiPrevBar  = new int[CHUNK];   // Bar des vorherigen Swing-Highs
        private int[]     _loType     = new int[CHUNK];
        private int[]     _loPrevBar  = new int[CHUNK];   // Bar des vorherigen Swing-Lows

        // State: letzter erkannter Swing High/Low
        private int     _lastHiBar   = -1;
        private decimal _lastHiPrice = 0;
        private int     _lastLoBar   = -1;
        private decimal _lastLoPrice = 0;

        // Für MaxVisibleSetups: kein separates _signalBars mehr
        // → OnRender scannt _slArr direkt (kein Race mit OnRecalculate)

        // ── Active-Setup State ────────────────────────────────────────────────
        private bool    _inSetup;
        private bool    _setupLong;
        private decimal _setupLevel;
        private int     _setupStartBar;
        private int     _pbCount;
        private int     _blockBar          = -1;

        // ══════════════════════════════════════════════════════════════════════
        //  KONSTRUKTOR
        // ══════════════════════════════════════════════════════════════════════

        public PaiPullback()
        {
            EnableCustomDrawing = true;
            SubscribeToDrawingEvents(DrawingLayouts.Final);
            _longSig.Color  = System.Windows.Media.Colors.LimeGreen;
            _shortSig.Color = System.Windows.Media.Colors.OrangeRed;
            DataSeries[0] = _pb;
            DataSeries.Add(_longSig);
            DataSeries.Add(_shortSig);
            LoadLogo();
        }

        // ══════════════════════════════════════════════════════════════════════
        //  RECALCULATE — nur State zurücksetzen, KEINE Arrays leeren
        //  Arrays werden in OnCalculate pro Bar überschrieben → kein Flickern
        // ══════════════════════════════════════════════════════════════════════

        protected override void OnRecalculate()
        {
            _inSetup          = false;
            _blockBar         = -1;
            Array.Clear(_slArr,  0, _slArr.Length);
            Array.Clear(_tpArr,  0, _tpArr.Length);
            // HH/HL State reset
            _lastHiBar   = -1;
            _lastHiPrice = 0;
            _lastLoBar   = -1;
            _lastLoPrice = 0;
        }

        // ══════════════════════════════════════════════════════════════════════
        //  ON CALCULATE
        // ══════════════════════════════════════════════════════════════════════

        protected override void OnCalculate(int bar, decimal value)
        {
            Grow(bar);

            // Nur den laufenden Bar (CurrentBar-1) per Tick resetten.
            // Abgeschlossene Bars behalten ihren Wert stabil →
            // kein Race-Fenster zwischen Reset und Neuberechnung in OnRender.
            if (bar == CurrentBar - 1)
            {
                _pullbackNr[bar] = 0;
                _setupDir[bar]   = 0;
                _levelArr[bar]   = 0;
                _longSig[bar]    = 0;
                _shortSig[bar]   = 0;
                _pb[bar]         = null;
                _slArr[bar]      = 0;
                _tpArr[bar]      = 0;
                _bosArr[bar]     = 0;
                _bosPrArr[bar]   = 0;
                _swingHiArr[bar] = 0;
                _swingLoArr[bar] = 0;
                _matchCount[bar] = 0;
                _hiType[bar]     = 0;
                _loType[bar]     = 0;
            }

            var c = GetCandle(bar);
            _cachedLow[bar]  = c.Low;
            _cachedHigh[bar] = c.High;

            if (bar == 0) { _atr[0] = c.High - c.Low; return; }

            var prev = GetCandle(bar - 1);

            decimal tr = Math.Max(c.High - c.Low,
                         Math.Max(Math.Abs(c.High - prev.Close),
                                  Math.Abs(c.Low  - prev.Close)));
            _atr[bar] = tr / _atrPeriod + _atr[bar - 1] * (1m - 1m / _atrPeriod);

            if (bar < _trendLookback * 2 + _atrPeriod + 1) return;

            bool isBull   = c.Close    >= c.Open;
            bool isBear   = c.Close    <  c.Open;
            bool prevBull = prev.Close >= prev.Open;
            bool prevBear = prev.Close <  prev.Open;

            // ── Rolling-Window HH/HL Trendfilter ─────────────────────────────
            // Fenster A = letzte N Bars  |  Fenster B = N Bars davor
            // Uptrend:  Max(High_A) > Max(High_B)  UND  Min(Low_A) > Min(Low_B)
            // Downtrend: Max(High_A) < Max(High_B)  UND  Min(Low_A) < Min(Low_B)
            decimal hiA = decimal.MinValue, loA = decimal.MaxValue;
            decimal hiB = decimal.MinValue, loB = decimal.MaxValue;
            for (int i = 0; i < _trendLookback; i++)
            {
                var ca = GetCandle(bar - i);
                var cb = GetCandle(bar - _trendLookback - i);
                if (ca.High > hiA) hiA = ca.High;
                if (ca.Low  < loA) loA = ca.Low;
                if (cb.High > hiB) hiB = cb.High;
                if (cb.Low  < loB) loB = cb.Low;
            }
            bool trendUp = DisableTrendFilter || (hiA > hiB && loA > loB);
            bool trendDn = DisableTrendFilter || (hiA < hiB && loA < loB);

            decimal tickSize = InstrumentInfo?.TickSize ?? 0.25m;

            // ── BOS / CHoCH Erkennung ─────────────────────────────────────────
            _bosArr[bar]     = 0;
            _bosPrArr[bar]   = 0;
            _swingHiArr[bar] = 0;
            _swingLoArr[bar] = 0;

            if (ShowBosChoch && bar >= _swingLookback * 2 + 1)
            {
                // Letztes Swing-High: höchster High der _swingLookback Bars vor aktuellem Bar
                decimal swHi = decimal.MinValue;
                decimal swLo = decimal.MaxValue;
                for (int i = 1; i <= _swingLookback; i++)
                {
                    var sc = GetCandle(bar - i);
                    if (sc.High > swHi) swHi = sc.High;
                    if (sc.Low  < swLo) swLo = sc.Low;
                }
                _swingHiArr[bar] = swHi;
                _swingLoArr[bar] = swLo;

                // Vorheriger Bar hatte noch keinen Break
                decimal prevSwHi = _swingHiArr[bar - 1];
                decimal prevSwLo = _swingLoArr[bar - 1];

                if (prevSwHi > 0 && prevSwLo > 0)
                {
                    bool breakHi = prev.Close <= prevSwHi && c.Close > prevSwHi;
                    bool breakLo = prev.Close >= prevSwLo && c.Close < prevSwLo;

                    if (breakHi)
                    {
                        // Close über letztes Swing-High
                        // Uptrend  → BOS Long (Fortsetzung)
                        // Downtrend → CHoCH Long (Wende)
                        bool wasUp = _bosArr[bar - 1] == 0 && hiA > hiB;
                        _bosArr[bar]   = wasUp ? 1 : 3;   // 1=BOS Long, 3=CHoCH Long
                        _bosPrArr[bar] = prevSwHi;
                    }
                    else if (breakLo)
                    {
                        // Close unter letztes Swing-Low
                        // Downtrend → BOS Short (Fortsetzung)
                        // Uptrend   → CHoCH Short (Wende)
                        bool wasDn = hiA < hiB;
                        _bosArr[bar]   = wasDn ? 2 : 4;   // 2=BOS Short, 4=CHoCH Short
                        _bosPrArr[bar] = prevSwLo;
                    }
                }
            }

            // ── HH / HL / LH / LL Erkennung ──────────────────────────────────
            // Reset NUR für aktuellen Bar (past bars bleiben stabil)
            _hiType[bar]    = 0;
            _hiPrevBar[bar] = -1;
            _loType[bar]    = 0;
            _loPrevBar[bar] = -1;

            if (ShowHhll)
            {
                if (!HhllCentered && bar >= _hhllLookback + 1)
                {
                    // ── TRAILING: High[bar] > max(N Bars davor) ──────────────
                    decimal maxHi = decimal.MinValue, minLo = decimal.MaxValue;
                    for (int i = 1; i <= _hhllLookback; i++)
                    {
                        var sc = GetCandle(bar - i);
                        if (sc.High > maxHi) maxHi = sc.High;
                        if (sc.Low  < minLo) minLo = sc.Low;
                    }

                    if (c.High >= maxHi)
                    {
                        _hiType[bar]    = (_lastHiPrice <= 0 || c.High >= _lastHiPrice) ? 1 : 2;
                        _hiPrevBar[bar] = _lastHiBar;
                        _lastHiBar      = bar;
                        _lastHiPrice    = c.High;
                    }
                    if (c.Low <= minLo)
                    {
                        _loType[bar]    = (_lastLoPrice <= 0 || c.Low >= _lastLoPrice) ? 1 : 2;
                        _loPrevBar[bar] = _lastLoBar;
                        _lastLoBar      = bar;
                        _lastLoPrice    = c.Low;
                    }
                }
                else if (HhllCentered && bar >= _hhllLookback * 2)
                {
                    // ── CENTERED PIVOT: N Bars vor UND nach pivotBar ──────────
                    // pivotBar = bar - N  (hat jetzt N Bars auf beiden Seiten)
                    int     pb    = bar - _hhllLookback;
                    decimal pbHi  = _cachedHigh[pb];
                    decimal pbLo  = _cachedLow[pb];

                    bool isSwingHi = _hiType[pb] == 0;  // noch nicht gesetzt
                    bool isSwingLo = _loType[pb] == 0;

                    for (int i = 1; i <= _hhllLookback && (isSwingHi || isSwingLo); i++)
                    {
                        if (isSwingHi && (_cachedHigh[pb - i] >= pbHi ||
                                          _cachedHigh[pb + i] >= pbHi)) isSwingHi = false;
                        if (isSwingLo && (_cachedLow[pb - i]  <= pbLo ||
                                          _cachedLow[pb + i]  <= pbLo)) isSwingLo = false;
                    }

                    if (isSwingHi)
                    {
                        _hiType[pb]    = (_lastHiPrice <= 0 || pbHi >= _lastHiPrice) ? 1 : 2;
                        _hiPrevBar[pb] = _lastHiBar;
                        _lastHiBar     = pb;
                        _lastHiPrice   = pbHi;
                    }
                    if (isSwingLo)
                    {
                        _loType[pb]    = (_lastLoPrice <= 0 || pbLo >= _lastLoPrice) ? 1 : 2;
                        _loPrevBar[pb] = _lastLoBar;
                        _lastLoBar     = pb;
                        _lastLoPrice   = pbLo;
                    }
                }
            }

            // ── Exact Match Erkennung ─────────────────────────────────────────
            _matchCount[bar] = 0;
            if (ShowExactMatch && bar > 0)
            {
                decimal tol      = MatchToleranceTicks * tickSize;
                int     idx      = bar * MAX_MATCHES;
                int     cnt      = 0;
                var     n0       = GetCandle(bar - 1);  // Vorgänger
                // Preispunkte beider Kerzen
                decimal[] pp  = new[] { c.Open, c.Close, c.High, c.Low };
                decimal[] pn0 = new[] { n0.Open, n0.Close, n0.High, n0.Low };
                // Body-relevant: Index 0=Open, 1=Close
                // Wick-relevant: Index 2=High, 3=Low

                for (int pi = 0; pi < pp.Length && cnt < MAX_MATCHES; pi++)
                for (int qi = 0; qi < pn0.Length && cnt < MAX_MATCHES; qi++)
                {
                    bool isBody = (pi <= 1 && qi <= 1);
                    bool isWick = !isBody;

                    if (isBody  && !MatchBodies) continue;
                    if (isWick  && !MatchWicks)  continue;
                    if (pi == qi && pi <= 1)     continue; // Open==Open etc. überspringen

                    if (Math.Abs(pp[pi] - pn0[qi]) <= tol)
                    {
                        // Duplikat-Check: gleicher Preis bereits registriert?
                        bool dup = false;
                        for (int d = 0; d < cnt; d++)
                            if (_matchPrices[idx + d] == pp[pi]) { dup = true; break; }
                        if (dup) continue;

                        _matchPrices[idx + cnt] = pp[pi];
                        _matchIsBody[idx + cnt] = isBody;
                        cnt++;
                    }
                }
                _matchCount[bar] = cnt;
            }

            // ── barstate.isconfirmed Äquivalent ──────────────────────────────
            // Signal-Logik nur auf ABGESCHLOSSENEN Kerzen ausführen.
            // bar == CurrentBar-1 ist der live-bildende Bar → überspringen.
            // Entspricht Pine Script's barstate.isconfirmed:
            // Kein Intrabar-Repainting, kein Refresh nötig.
            if (bar == CurrentBar - 1) return;

            // ── Aktives Setup verarbeiten ────────────────────────────────────
            if (_inSetup)
            {
                _pbCount++;
                _setupDir[bar]   = _setupLong ? 1 : -1;
                _pullbackNr[bar] = _pbCount;
                _levelArr[bar]   = _setupLevel;

                bool invalid = _setupLong
                    ? c.Close < _setupLevel
                    : c.Close > _setupLevel;

                bool signal = false;
                if (!invalid && _pbCount >= _minSignalCandle)
                {
                    bool trendCloseOk = !_requireTrendClose
                        || (_setupLong ? isBull : isBear);
                    if (trendCloseOk) signal = true;
                }

                if (invalid)
                {
                    _pb[bar]       = InvalidColor;
                    _levelArr[bar] = 0;           // Level-Linie endet vor Invalid-Kerze
                    _inSetup       = false;
                    // kein blockBar → sofort neu zählbar ab nächster Kerze
                }
                else if (signal)
                {
                    _pb[bar] = SignalColor;
                    if (_setupLong) _longSig[bar]  = c.Low  - tickSize * 3;
                    else            _shortSig[bar] = c.High + tickSize * 3;

                    // SL / TP berechnen und am Signalbar speichern
                    decimal sl = _setupLong
                        ? _setupLevel - (UseAtrSl ? _atrMultiplier * _atr[bar] : 0)
                        : _setupLevel + (UseAtrSl ? _atrMultiplier * _atr[bar] : 0);
                    decimal dist = Math.Abs(c.Close - sl);
                    decimal tp   = _setupLong ? c.Close + _rrRatio * dist
                                              : c.Close - _rrRatio * dist;

                    _slArr[bar] = sl;
                    _tpArr[bar] = tp;
                    _inSetup  = false;
                    _blockBar = bar;
                }
                else
                {
                    _pb[bar] = PullbackColor;
                    if (_maxPullbackCandles > 0 && _pbCount >= _maxPullbackCandles)
                        _inSetup = false;  // Timeout → kein blockBar
                }
            }

            // ── Neues Setup starten ──────────────────────────────────────────
            if (!_inSetup && bar != _blockBar)
            {
                decimal bodySize = Math.Abs(c.Close - c.Open);
                bool    bodyOk   = _minCandleSizeTicks <= 0
                                   || bodySize >= _minCandleSizeTicks * tickSize;
                if (bodyOk)
                {
                    if      (_enableLong  && trendUp && isBear && prevBull)
                        StartSetup(bar, true,  c.Low);
                    else if (_enableShort && trendDn && isBull && prevBear)
                        StartSetup(bar, false, c.High);
                }
            }
        }

        // ══════════════════════════════════════════════════════════════════════
        //  ON RENDER — liest nur aus per-Bar-Arrays, nie aus separater Liste
        // ══════════════════════════════════════════════════════════════════════

        protected override void OnRender(RenderContext context, DrawingLayouts layout)
        {
            if (layout != DrawingLayouts.Final) return;
            if (ChartInfo == null) return;

            var region = ChartInfo.Region;
            var font   = new RenderFont("Arial", LabelSize);

            var penLevel = new RenderPen(ToGdi(LevelLineColor), LineWidth)
                { DashStyle = System.Drawing.Drawing2D.DashStyle.Dot };
            var penSl    = new RenderPen(ToGdi(SlLineColor),    LineWidth)
                { DashStyle = System.Drawing.Drawing2D.DashStyle.Dot };
            var penTp    = new RenderPen(ToGdi(TpLineColor),    LineWidth)
                { DashStyle = System.Drawing.Drawing2D.DashStyle.Dot };

            int total = CurrentBar;

            // ── Level-Linien: zusammenhängende Segmente aus _levelArr ─────────
            // Zähle abgeschlossene Segmente für MaxVisibleSetups
            // Ein Segment beginnt wo _pullbackNr[bar]==1 und endet wo _levelArr==0 folgt
            int segmentCount = 0;
            for (int b = 0; b < total; b++)
                if (_pullbackNr[b] == 1) segmentCount++;

            int skipSegments = _maxVisibleSetups > 0
                ? Math.Max(0, segmentCount - _maxVisibleSetups)
                : 0;

            int seenSegments = 0;
            int segStart     = -1;
            decimal segLevel = 0;

            for (int b = 0; b < total; b++)
            {
                bool hasLevel = _levelArr[b] > 0;

                if (_pullbackNr[b] == 1)
                {
                    seenSegments++;
                    segStart = b;
                    segLevel = _levelArr[b];
                }

                // Segment endet wenn kein Level mehr oder letzter Bar
                bool segEnds = segStart >= 0
                    && (!hasLevel || b == total - 1)
                    && seenSegments > skipSegments;

                if (segEnds && segStart >= 0 && seenSegments > skipSegments)
                {
                    int endBar = hasLevel ? b : b - 1;
                    int x1 = ChartInfo.GetXByBar(segStart);
                    int x2 = ChartInfo.GetXByBar(endBar) + 10;
                    DrawHLine(context, penLevel, segLevel, x1, x2, region);
                }

                if (!hasLevel) segStart = -1;
            }

            // ── SL / TP: direkt aus _slArr scannen (kein _signalBars-Liste → kein Race) ──
            // Für MaxVisibleSetups: letzte N Signale zählen und ältere überspringen
            int sigCount = 0;
            for (int b = 0; b < total; b++)
                if (_slArr[b] > 0) sigCount++;

            int sigSkip = _maxVisibleSetups > 0
                ? Math.Max(0, sigCount - _maxVisibleSetups)
                : 0;

            int sigSeen = 0;
            for (int sb = 0; sb < total; sb++)
            {
                if (_slArr[sb] <= 0 && _tpArr[sb] <= 0) continue;

                sigSeen++;
                if (sigSeen <= sigSkip) continue;

                int xS1    = ChartInfo.GetXByBar(sb);
                int xS2bar = Math.Min(sb + TpLineLength, total - 1);
                int xS2    = ChartInfo.GetXByBar(xS2bar);
                if (sb + TpLineLength > total - 1)
                    xS2 = region.Right - 5;   // Signal nahe Ende → bis Rand
                else
                    xS2 = Math.Max(xS2, xS1 + 40);

                if (_slArr[sb] > 0)
                {
                    DrawHLine(context, penSl, _slArr[sb], xS1, xS2, region);
                    int y   = ChartInfo.GetYByPrice(_slArr[sb], false);
                    if (y >= region.Top && y <= region.Bottom)
                        DrawLabel(context, font, SlLineColor,
                            $"SL  {_slArr[sb]:F2}", xS1 + 4, y);
                }

                if (ShowTp && _tpArr[sb] > 0)
                {
                    DrawHLine(context, penTp, _tpArr[sb], xS1, xS2, region);
                    int y   = ChartInfo.GetYByPrice(_tpArr[sb], false);
                    if (y >= region.Top && y <= region.Bottom)
                        DrawLabel(context, font, TpLineColor,
                            $"TP 1:{_rrRatio:F1}  {_tpArr[sb]:F2}", xS1 + 4, y);
                }
            }

            // ── BOS / CHoCH ───────────────────────────────────────────────────
            if (ShowBosChoch)
            {
                var penBos   = new RenderPen(ToGdi(BosColor),   LineWidth)
                    { DashStyle = System.Drawing.Drawing2D.DashStyle.Dash };
                var penChoch = new RenderPen(ToGdi(ChochColor), LineWidth)
                    { DashStyle = System.Drawing.Drawing2D.DashStyle.Dash };

                for (int bar = 0; bar < total; bar++)
                {
                    int bType = _bosArr[bar];
                    if (bType == 0) continue;

                    int x = ChartInfo.GetXByBar(bar);
                    if (x < region.Left - 20 || x > region.Right + 20) continue;

                    bool isBos   = bType == 1 || bType == 2;
                    bool isLong  = bType == 1 || bType == 3;
                    decimal lvl  = _bosPrArr[bar];

                    var   pen    = isBos ? penBos : penChoch;
                    var   clr    = isBos ? BosColor : ChochColor;
                    string label = isBos
                        ? (isLong ? "BOS ▲" : "BOS ▼")
                        : (isLong ? "CHoCH ▲" : "CHoCH ▼");

                    int x2 = ChartInfo.GetXByBar(Math.Min(bar + BosLineLength, total - 1));
                    DrawHLine(context, pen, lvl, x, x2, region);

                    int yLbl = ChartInfo.GetYByPrice(lvl, false);
                    if (yLbl >= region.Top && yLbl <= region.Bottom)
                        DrawLabel(context, font, clr, label, x + 4,
                            isLong ? yLbl - 14 : yLbl + 4);
                }
            }

            // ── Exact Match Punkte ────────────────────────────────────────────
            if (ShowExactMatch)
            {
                var bodyClr = ToGdi(MatchBodyColor);
                var wickClr = ToGdi(MatchWickColor);
                int r       = MatchDotRadius;

                for (int bar = 1; bar < total; bar++)
                {
                    int cnt = _matchCount[bar];
                    if (cnt <= 0) continue;

                    int x = ChartInfo.GetXByBar(bar);
                    if (x < region.Left - 20 || x > region.Right + 20) continue;

                    int idx = bar * MAX_MATCHES;
                    for (int i = 0; i < cnt; i++)
                    {
                        decimal price = _matchPrices[idx + i];
                        int     y     = ChartInfo.GetYByPrice(price, false);
                        if (y < region.Top || y > region.Bottom) continue;

                        var clr = _matchIsBody[idx + i] ? bodyClr : wickClr;
                        // Gefüllter Kreis via FillRectangle-Annäherung (Diamant)
                        for (int dy = -r; dy <= r; dy++)
                        {
                            int hw = r - Math.Abs(dy);
                            if (hw <= 0) continue;
                            context.FillRectangle(clr,
                                new System.Drawing.Rectangle(x - hw, y + dy, hw * 2, 1));
                        }
                    }
                }
            }

            // ── Nummern-Labels ────────────────────────────────────────────────
            var labelClr = ToGdi(LabelColor);
            for (int bar = 0; bar < total; bar++)
            {
                int nr = _pullbackNr[bar];
                if (nr <= 0) continue;

                int x = ChartInfo.GetXByBar(bar) - 4;
                if (x < region.Left - 20 || x > region.Right + 20) continue;

                bool isLong = _setupDir[bar] > 0;
                int  y      = isLong
                    ? ChartInfo.GetYByPrice(_cachedLow[bar],  false) + 14
                    : ChartInfo.GetYByPrice(_cachedHigh[bar], false) - 24;

                if (y < region.Top || y > region.Bottom) continue;
                context.DrawString(nr.ToString(), font, labelClr, x, y);
            }

            // ── HH / HL / LH / LL ────────────────────────────────────────────
            if (ShowHhll)
            {
                var fontHhll = new RenderFont("Arial", HhllLabelSize);

                // Nur letzten Swing jedes Typs finden
                int lastHH = -1, lastLH = -1, lastHL = -1, lastLL = -1;
                for (int b = 0; b < total; b++)
                {
                    if (_hiType[b] == 1) lastHH = b;
                    if (_hiType[b] == 2) lastLH = b;
                    if (_loType[b] == 1) lastHL = b;
                    if (_loType[b] == 2) lastLL = b;
                }

                void DrawSwing(int swingBar, decimal price, bool isHigh,
                    System.Windows.Media.Color wpfColor, string label)
                {
                    if (swingBar < 0) return;

                    var gdiColor = ToGdi(wpfColor);
                    int xSwing   = ChartInfo.GetXByBar(swingBar);
                    int ySwing   = ChartInfo.GetYByPrice(price, false);

                    // Label über/unter Swing-Punkt
                    int yLabel = isHigh ? ySwing - 14 : ySwing + 4;
                    if (yLabel >= region.Top && yLabel <= region.Bottom)
                        DrawLabel(context, fontHhll, wpfColor, label, xSwing - 10, yLabel);

                    if (!ShowHhllLines) return;

                    // Horizontale Linie nach LINKS bis zur ersten Kerze die den Preis berührt
                    int touchBar = -1;
                    for (int b = swingBar - 1; b >= 0; b--)
                    {
                        if (isHigh  && _cachedHigh[b] >= price) { touchBar = b; break; }
                        if (!isHigh && _cachedLow[b]  <= price) { touchBar = b; break; }
                    }

                    int xLeft = touchBar >= 0
                        ? ChartInfo.GetXByBar(touchBar)
                        : region.Left;

                    if (ySwing >= region.Top && ySwing <= region.Bottom)
                    {
                        var pen = new RenderPen(gdiColor, 1)
                            { DashStyle = System.Drawing.Drawing2D.DashStyle.Dash };
                        context.DrawLine(pen, xLeft, ySwing, xSwing, ySwing);
                    }
                }

                DrawSwing(lastHH, lastHH >= 0 ? _cachedHigh[lastHH] : 0, true,  HhColor, "HH");
                DrawSwing(lastLH, lastLH >= 0 ? _cachedHigh[lastLH] : 0, true,  LhColor, "LH");
                DrawSwing(lastHL, lastHL >= 0 ? _cachedLow[lastHL]  : 0, false, HlColor, "HL");
                DrawSwing(lastLL, lastLL >= 0 ? _cachedLow[lastLL]  : 0, false, LlColor, "LL");
            }

            // ── Logo ─────────────────────────────────────────────────────────
            var logoFont = new RenderFont("Arial", 9);
            var logoCl   = System.Drawing.Color.FromArgb(140, 200, 200, 200);
            const string logo = "© Copyright Created by PAIMEI 2026 | PaiPullback v1.7";
            var  logoSz  = context.MeasureString(logo, logoFont);
            int  logoX   = region.Left + 4;
            int  sigY    = region.Bottom - (int)logoSz.Height - 22;
            // Signatur mit schwarzem Hintergrund
            context.FillRectangle(System.Drawing.Color.FromArgb(180, 10, 10, 10),
                new System.Drawing.Rectangle(logoX - 2, sigY - 1,
                    (int)logoSz.Width + 4, (int)logoSz.Height + 2));
            context.DrawString(logo, logoFont, logoCl, logoX, sigY);

            // Logo-Bitmap 100px über Signatur
            if (_logoScanlines.Count > 0)
            {
                int lx = logoX;
                int ly = sigY - _logoRenderedH - 100;
                foreach (var (dx, dy, w, col) in _logoScanlines)
                    context.FillRectangle(col,
                        new System.Drawing.Rectangle(lx + dx, ly + dy, w, 1));
            }
        }

        // ══════════════════════════════════════════════════════════════════════
        //  HELPER
        // ══════════════════════════════════════════════════════════════════════

        private void StartSetup(int bar, bool isLong, decimal level)
        {
            _inSetup       = true;
            _setupLong     = isLong;
            _setupLevel    = level;
            _setupStartBar = bar;
            _pbCount       = 1;

            _pullbackNr[bar] = 1;
            _setupDir[bar]   = isLong ? 1 : -1;
            _levelArr[bar]   = level;
            _pb[bar]         = BaseCandleColor;
        }

        private void DrawHLine(RenderContext context, RenderPen pen, decimal price,
            int x1, int x2, System.Drawing.Rectangle region)
        {
            int y = ChartInfo.GetYByPrice(price, false);
            if (y < region.Top || y > region.Bottom) return;
            context.DrawLine(pen, x1, y, x2, y);
        }

        private void DrawLabel(RenderContext context, RenderFont font,
            System.Windows.Media.Color color, string text, int lx, int ly)
        {
            var sz = context.MeasureString(text, font);
            ly -= (int)sz.Height / 2;
            context.FillRectangle(System.Drawing.Color.FromArgb(170, 10, 10, 10),
                new System.Drawing.Rectangle(lx - 2, ly - 1,
                    (int)sz.Width + 4, (int)sz.Height + 2));
            context.DrawString(text, font, ToGdi(color), lx, ly);
        }

        private void Grow(int bar)
        {
            if (bar < _atr.Length) return;
            int n = bar + CHUNK;
            Array.Resize(ref _lookHigh,   n);
            Array.Resize(ref _lookLow,    n);
            Array.Resize(ref _atr,        n);
            Array.Resize(ref _cachedLow,  n);
            Array.Resize(ref _cachedHigh, n);
            Array.Resize(ref _pullbackNr, n);
            Array.Resize(ref _setupDir,   n);
            Array.Resize(ref _levelArr,   n);
            Array.Resize(ref _slArr,      n);
            Array.Resize(ref _tpArr,      n);
            Array.Resize(ref _bosArr,     n);
            Array.Resize(ref _bosPrArr,   n);
            Array.Resize(ref _swingHiArr, n);
            Array.Resize(ref _swingLoArr, n);
            Array.Resize(ref _matchCount,  n);
            Array.Resize(ref _matchPrices, n * MAX_MATCHES);
            Array.Resize(ref _matchIsBody, n * MAX_MATCHES);
            Array.Resize(ref _hiType,      n);
            Array.Resize(ref _hiPrevBar,   n);
            Array.Resize(ref _loType,      n);
            Array.Resize(ref _loPrevBar,   n);
        }

        private static System.Drawing.Color ToGdi(System.Windows.Media.Color c)
            => System.Drawing.Color.FromArgb(c.A, c.R, c.G, c.B);

        // ══════════════════════════════════════════════════════════════════════
        //  LOGO — eingebettet als Base64, Scanline-Rendering (aus PaiNotes)
        // ══════════════════════════════════════════════════════════════════════

        private const int _logoSize = 48;

        private System.Drawing.Bitmap?            _logoBitmap   = null;
        private List<(int dx, int dy, int w, System.Drawing.Color col)>
                                                  _logoScanlines = new();
        private int _logoRenderedW = 0, _logoRenderedH = 0;

        private const string _embeddedLogoB64 =
            "/9j/4AAQSkZJRgABAQAAAQABAAD/4gHYSUNDX1BST0ZJTEUAAQEAAAHIAAAAAAQwAABtbnRyUkdCIFhZ" +
            "WiAH4AABAAEAAAAAAABhY3NwAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAQAA9tYAAQAAAADTLQAA" +
            "AAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAlkZXNjAAAA8AAA" +
            "ACRyWFlaAAABFAAAABRnWFlaAAABKAAAABRiWFlaAAABPAAAABR3dHB0AAABUAAAABRyVFJDAAABZAAA" +
            "AChnVFJDAAABZAAAAChiVFJDAAABZAAAAChjcHJ0AAABjAAAADxtbHVjAAAAAAAAAAEAAAAMZW5VUwAA" +
            "AAgAAAAcAHMAUgBHAEJYWVogAAAAAAAAb6IAADj1AAADkFhZWiAAAAAAAABimQAAt4UAABjaWFlaIAAA" +
            "AAAAACSgAAAPhAAAts9YWVogAAAAAAAA9tYAAQAAAADTLXBhcmEAAAAAAAQAAAACZmYAAPKnAAANWQAA" +
            "E9AAAApbAAAAAAAAAABtbHVjAAAAAAAAAAEAAAAMZW5VUwAAACAAAAAcAEcAbwBvAGcAbABlACAASQBu" +
            "AGMALgAgADIAMAAxADb/2wBDAAUDBAQEAwUEBAQFBQUGBwwIBwcHBw8LCwkMEQ8SEhEPERETFhwXExQa" +
            "FRERGCEYGh0dHx8fExciJCIeJBweHx7/2wBDAQUFBQcGBw4ICA4eFBEUHh4eHh4eHh4eHh4eHh4eHh4e" +
            "Hh4eHh4eHh4eHh4eHh4eHh4eHh4eHh4eHh4eHh4eHh7/wAARCABIAE8DASIAAhEBAxEB/8QAHAABAAIC" +
            "AwEAAAAAAAAAAAAAAAUGBAcBAgMI/8QAMBAAAQQCAQIFAQcFAQAAAAAAAQACAwQFEQYSIQcTMUFhFBUi" +
            "MlGBgpEXQnGhscH/xAAbAQEAAgMBAQAAAAAAAAAAAAAAAQMCBQYHBP/EACcRAAICAgAEBQUAAAAAAAAA" +
            "AAABAgMEEQUGEjEhIkFRkRMjYcHw/9oADAMBAAIRAxEAPwD4yREQBERAERctHU4NHudIDhFOcxqwxZH6" +
            "qpXjr15nPYI2fhY+N3S4f6a79yg0AREQBERAEREBkY2sbmQr1BI2PzpGs6neg2dbVz8O+HHlWXtig8Y2" +
            "PDMFy5ZuyHymxNka0g6b2eSRpvvohU7H1RZe90j/AC4IW9cr9bIGwNAe5JIAH/mytreG/OsLaw39Ps/9" +
            "oUcbeuCWHKtuF7oZiA1nns0BJED7di3ZIWM21F9Pcux41ytirXqO/F/gpHMsRaw8+Zw9xxkmxWWdCXa7" +
            "HrDvvb+fLBVWW0fHprYPEDmdfzo5HRX6kD3Ru6mvkZC5ryD7jbXLVyldiqSSekERFJARFZXcJz0kNebH" +
            "12ZJliFszBVd1P0RvXQdOOu47AjY0obS7mUYSnvpW9FaXrVgltWoq0LeqWV4Yxv5uJ0AvZ+MyTHFr8fb" +
            "a5p0QYXAg/wrfwjAWcZK3P5WI13Rg/RV5QWySSHYEnT7Nb67PqenW++sbLFXFyZfiYtmVdGqtbbNucO4" +
            "tg7nG79aelUuY/iTHZCVjma+seI+hgeR3LHTEuI36ABVXxNhr8o8O7WefjsdWy+CswtknpVWVxNVmJaG" +
            "uawBpLHgaOt6do+ijochPXbK2CxNE2ZhjlDHkeYw+rXa9R2HYqcpbm8IOdRtaHS2XY+rEN6291jq/wCN" +
            "J/RajGyrbLopv32eg8Z4JhYfD75xSb8vS/Va0n892afvyzfYMJsSvkmu2XTvL3bcQ0dIcSe52XP/AIUQ" +
            "s3MzxTXeiud14GCGH5a3+79x279ywlujzUIiIArXw7kkNaFmHzL5BQ6+qCw0Fz6rie5A92E9y0d/cd9g" +
            "1RFjOCmumXYux8izGsVtT00bclnycVbzIMlLZpE6bPXnc6F36+x+Do/CjiSSSTsn1JKoOKyuSxUxlx12" +
            "eq52ury3kB+vZw9HD4Km2c5zBeX2K+MsuIA3JSYP1+6AtbZw9t+WXydpic31xj96rx94/wB+yzVoZbNh" +
            "kEET5ZXnTWMGyT/hdeYcvrY3htjg+OhinsT222r99kvU0ODHMELBrR0HO27etucB7FVDIctzt2q+o642" +
            "Cu/8UdaJsQcPyJaASPgkqCV+Nhql9Te2avjXMTz6/o1x6Y+u+7CIi+05kIiIAiIgCIiAIiIAiIgCIiA/" +
            "/9k=";

        private void LoadLogo()
        {
            try
            {
                _logoBitmap?.Dispose();
                _logoBitmap = null;
                _logoScanlines.Clear();
                _logoRenderedW = _logoRenderedH = 0;

                byte[] bytes = Convert.FromBase64String(_embeddedLogoB64);
                using var ms = new System.IO.MemoryStream(bytes);
                System.Drawing.Image source = System.Drawing.Image.FromStream(ms);

                float scale  = Math.Min((float)_logoSize / source.Width,
                                        (float)_logoSize / source.Height);
                int   scaledW = Math.Max(1, (int)(source.Width  * scale));
                int   scaledH = Math.Max(1, (int)(source.Height * scale));

                _logoBitmap    = new System.Drawing.Bitmap(source, new System.Drawing.Size(scaledW, scaledH));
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
                int  runStart = -1;
                System.Drawing.Color runColor = System.Drawing.Color.Transparent;

                for (int col = 0; col <= _logoBitmap.Width; col++)
                {
                    System.Drawing.Color px = col < _logoBitmap.Width
                        ? _logoBitmap.GetPixel(col, row)
                        : System.Drawing.Color.Transparent;
                    bool visible = px.A > 10;

                    if (visible && runStart == -1)
                    {
                        runStart = col; runColor = px;
                    }
                    else if (runStart >= 0 && (!visible || ColorDist(px, runColor) > 25))
                    {
                        _logoScanlines.Add((runStart, row, col - runStart,
                            System.Drawing.Color.FromArgb(runColor.A, runColor.R, runColor.G, runColor.B)));
                        runStart = visible ? col : -1;
                        if (visible) runColor = px;
                    }
                }
            }
        }

        private static int ColorDist(System.Drawing.Color a, System.Drawing.Color b)
            => Math.Abs(a.R - b.R) + Math.Abs(a.G - b.G) + Math.Abs(a.B - b.B);
    }
}
