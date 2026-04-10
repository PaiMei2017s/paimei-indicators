// © Copyright Created by PAIMEI 2026 | PaiSignal v1.0
// Pullback Signal Indikator — nur Signal, SL, TP
// Arbeitet mit PaiPullback zusammen (Zählung + Struktur dort)
//
// Kernprinzip: barstate.isconfirmed
//   Signale werden NUR auf abgeschlossenen Kerzen berechnet.
//   Der live-bildende Bar (CurrentBar-1) wird komplett übersprungen.
//   → Kein Repainting, kein Refresh nötig.

using System;
using System.ComponentModel;
using System.ComponentModel.DataAnnotations;
using ATAS.Indicators;
using ATAS.Indicators.Drawing;
using OFT.Rendering.Context;
using OFT.Rendering.Tools;

namespace ATAS.Indicators
{
    [DisplayName("PaiSignal v1.0")]
    [Category("PaiMei")]
    [Description("© Copyright Created by PAIMEI 2026 | PaiSignal v1.0")]
    public class PaiSignal : Indicator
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

        // ══════════════════════════════════════════════════════════════════════
        //  PROPERTIES – Trendfilter
        // ══════════════════════════════════════════════════════════════════════

        [Display(Name = "Trendfilter deaktivieren",
                 Description = "An = Alle Setups ohne Trendfilter",
                 GroupName = "1. Trendfilter", Order = 0)]
        public bool DisableTrendFilter { get; set; } = false;

        [Display(Name = "Trend Lookback (Bars)",
                 Description = "Rolling-Window HH/HL Filter.\nIgnoriert wenn Trendfilter deaktiviert.",
                 GroupName = "1. Trendfilter", Order = 1)]
        public int TrendLookback
        {
            get => _trendLookback;
            set { _trendLookback = Math.Clamp(value, 2, 200); RecalculateValues(); }
        }

        // ══════════════════════════════════════════════════════════════════════
        //  PROPERTIES – Pattern
        // ══════════════════════════════════════════════════════════════════════

        [Display(Name = "Max. Pullback Kerzen (0 = unbegrenzt)",
                 GroupName = "2. Pattern", Order = 10)]
        public int MaxPullbackCandles
        {
            get => _maxPullbackCandles;
            set { _maxPullbackCandles = Math.Clamp(value, 0, 20); RecalculateValues(); }
        }

        [Display(Name = "Frühestes Signal (Kerze Nr.)",
                 GroupName = "2. Pattern", Order = 11)]
        public int MinSignalCandle
        {
            get => _minSignalCandle;
            set { _minSignalCandle = Math.Clamp(value, 2, 9); RecalculateValues(); }
        }

        [Display(Name = "Signal nur bei Trendkerze",
                 GroupName = "2. Pattern", Order = 12)]
        public bool RequireTrendClose
        {
            get => _requireTrendClose;
            set { _requireTrendClose = value; RecalculateValues(); }
        }

        [Display(Name = "Min. Kerzengröße Basekerze (Ticks)",
                 Description = "0 = deaktiviert",
                 GroupName = "2. Pattern", Order = 13)]
        [Range(0.0, 200.0)]
        public decimal MinCandleSizeTicks
        {
            get => _minCandleSizeTicks;
            set { _minCandleSizeTicks = Math.Clamp(value, 0, 200); RecalculateValues(); }
        }

        [Display(Name = "Long Setups aktiv",  GroupName = "3. Richtung", Order = 20)]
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

        // ══════════════════════════════════════════════════════════════════════
        //  PROPERTIES – Stop Loss
        // ══════════════════════════════════════════════════════════════════════

        [Display(Name = "ATR Stop Loss aktiv",
                 Description = "SL = Basekerze-Level ± ATR-Puffer\nAus = SL direkt auf Basekerze-Low/High",
                 GroupName = "4. Stop Loss", Order = 30)]
        public bool UseAtrSl { get; set; } = false;

        [Display(Name = "ATR Periode", GroupName = "4. Stop Loss", Order = 31)]
        public int AtrPeriod
        {
            get => _atrPeriod;
            set { _atrPeriod = Math.Clamp(value, 2, 200); RecalculateValues(); }
        }

        [Display(Name = "ATR Multiplikator", GroupName = "4. Stop Loss", Order = 32)]
        [Range(0.1, 10.0)]
        public decimal AtrMultiplier
        {
            get => _atrMultiplier;
            set { _atrMultiplier = Math.Clamp(value, 0.1m, 10m); RecalculateValues(); }
        }

        // ══════════════════════════════════════════════════════════════════════
        //  PROPERTIES – Take Profit
        // ══════════════════════════════════════════════════════════════════════

        [Display(Name = "Take Profit anzeigen", GroupName = "5. Take Profit", Order = 40)]
        public bool ShowTp { get; set; } = true;

        [Display(Name = "RR Ratio (z.B. 2.0 = 1:2)", GroupName = "5. Take Profit", Order = 41)]
        [Range(0.5, 10.0)]
        public decimal RrRatio
        {
            get => _rrRatio;
            set { _rrRatio = Math.Clamp(value, 0.5m, 10m); RecalculateValues(); }
        }

        [Display(Name = "Linienlänge (Bars rechts)", GroupName = "5. Take Profit", Order = 42)]
        [Range(5, 100)]
        public int LineLength { get; set; } = 20;

        // ══════════════════════════════════════════════════════════════════════
        //  PROPERTIES – Farben
        // ══════════════════════════════════════════════════════════════════════

        [Display(Name = "Signal Long",  GroupName = "6. Farben", Order = 50)]
        public System.Windows.Media.Color LongColor { get; set; }
            = System.Windows.Media.Colors.LimeGreen;

        [Display(Name = "Signal Short", GroupName = "6. Farben", Order = 51)]
        public System.Windows.Media.Color ShortColor { get; set; }
            = System.Windows.Media.Colors.OrangeRed;

        [Display(Name = "SL Linie",     GroupName = "6. Farben", Order = 52)]
        public System.Windows.Media.Color SlColor { get; set; }
            = System.Windows.Media.Colors.OrangeRed;

        [Display(Name = "TP Linie",     GroupName = "6. Farben", Order = 53)]
        public System.Windows.Media.Color TpColor { get; set; }
            = System.Windows.Media.Colors.LimeGreen;

        [Display(Name = "Liniendicke",  GroupName = "6. Farben", Order = 54)]
        [Range(1, 4)]
        public int LineWidth { get; set; } = 1;

        [Display(Name = "Label Schriftgröße", GroupName = "6. Farben", Order = 55)]
        [Range(6, 20)]
        public int LabelSize { get; set; } = 9;

        // ══════════════════════════════════════════════════════════════════════
        //  DATA SERIES
        // ══════════════════════════════════════════════════════════════════════

        private readonly ValueDataSeries _longSig = new("Long Signal")
        {
            VisualType    = VisualMode.UpArrow,
            Width         = 2,
            ShowZeroValue = false
        };

        private readonly ValueDataSeries _shortSig = new("Short Signal")
        {
            VisualType    = VisualMode.DownArrow,
            Width         = 2,
            ShowZeroValue = false
        };

        // ══════════════════════════════════════════════════════════════════════
        //  PER-BAR ARRAYS
        // ══════════════════════════════════════════════════════════════════════

        private const int CHUNK = 50_000;

        private decimal[] _atr       = new decimal[CHUNK];
        private decimal[] _cacheLow  = new decimal[CHUNK];
        private decimal[] _cacheHigh = new decimal[CHUNK];

        // Signal-Daten — nur gesetzt wenn Signal feuert, sonst 0
        private decimal[] _slArr     = new decimal[CHUNK];
        private decimal[] _tpArr     = new decimal[CHUNK];
        private bool[]    _isLong    = new bool[CHUNK];

        // Redraw-Trigger: unsichtbare Series auf dem laufenden Bar
        // → ATAS sieht Änderung am aktuellen Bar → löst Redraw aus
        private readonly ValueDataSeries _trigger = new("_t")
            { IsHidden = true, ShowZeroValue = false };
        private decimal _triggerVal = 0;

        // ── Setup State ───────────────────────────────────────────────────────
        private bool    _inSetup;
        private bool    _setupLong;
        private decimal _setupLevel;
        private int     _pbCount;
        private int     _blockBar    = -1;
        private int     _signalBar   = -1;  // zuletzt gesetztes Signal → Trigger auf nächstem Bar

        // ══════════════════════════════════════════════════════════════════════
        //  KONSTRUKTOR
        // ══════════════════════════════════════════════════════════════════════

        public PaiSignal()
        {
            EnableCustomDrawing = true;
            SubscribeToDrawingEvents(DrawingLayouts.Final);

            _longSig.Color  = System.Windows.Media.Colors.LimeGreen;
            _shortSig.Color = System.Windows.Media.Colors.OrangeRed;

            // Dummy auf Index 0 — ATAS erwartet DataSeries[0] als Haupt-Series
            DataSeries[0] = new ValueDataSeries("_dummy") { IsHidden = true, ShowZeroValue = false };
            DataSeries.Add(_longSig);
            DataSeries.Add(_shortSig);
            DataSeries.Add(_trigger);
        }

        // ══════════════════════════════════════════════════════════════════════
        //  RECALCULATE
        // ══════════════════════════════════════════════════════════════════════

        protected override void OnRecalculate()
        {
            _inSetup   = false;
            _blockBar  = -1;
            _signalBar = -1;
            Array.Clear(_slArr, 0, _slArr.Length);
            Array.Clear(_tpArr, 0, _tpArr.Length);
        }

        // ══════════════════════════════════════════════════════════════════════
        //  ON CALCULATE
        // ══════════════════════════════════════════════════════════════════════

        protected override void OnCalculate(int bar, decimal value)
        {
            Grow(bar);

            var c = GetCandle(bar);
            _cacheLow[bar]  = c.Low;
            _cacheHigh[bar] = c.High;

            // ATR für alle Bars berechnen (auch live)
            if (bar == 0) { _atr[0] = c.High - c.Low; return; }

            var prev = GetCandle(bar - 1);
            decimal tr = Math.Max(c.High - c.Low,
                         Math.Max(Math.Abs(c.High - prev.Close),
                                  Math.Abs(c.Low  - prev.Close)));
            _atr[bar] = tr / _atrPeriod + _atr[bar - 1] * (1m - 1m / _atrPeriod);

            // ══════════════════════════════════════════════════════════════════
            //  barstate.isconfirmed — NUR auf abgeschlossenen Kerzen
            // ══════════════════════════════════════════════════════════════════
            if (bar == CurrentBar - 1)
            {
                // Wenn vorheriger Bar ein Signal hatte → Redraw-Trigger auf laufendem Bar
                // ATAS löst OnRender aus wenn sich ein DataSeries-Wert am aktuellen Bar ändert
                if (_signalBar >= 0 && _signalBar < bar)
                {
                    _triggerVal        += 0.000001m;
                    _trigger[bar]       = _triggerVal;
                    _signalBar          = -1;
                }
                return;
            }

            if (bar < _trendLookback * 2 + _atrPeriod + 1) return;

            decimal tickSize = InstrumentInfo?.TickSize ?? 0.25m;

            bool isBull   = c.Close    >= c.Open;
            bool isBear   = c.Close    <  c.Open;
            bool prevBull = prev.Close >= prev.Open;
            bool prevBear = prev.Close <  prev.Open;

            // ── Rolling-Window HH/HL Trendfilter ─────────────────────────────
            bool trendUp, trendDn;
            if (DisableTrendFilter)
            {
                trendUp = trendDn = true;
            }
            else
            {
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
                trendUp = hiA > hiB && loA > loB;
                trendDn = hiA < hiB && loA < loB;
            }

            // ── Aktives Setup verarbeiten ────────────────────────────────────
            if (_inSetup)
            {
                _pbCount++;

                bool invalid = _setupLong
                    ? c.Close < _setupLevel
                    : c.Close > _setupLevel;

                bool signal = false;
                if (!invalid && _pbCount >= _minSignalCandle)
                {
                    bool trendOk = !_requireTrendClose
                        || (_setupLong ? isBull : isBear);
                    if (trendOk) signal = true;
                }

                if (invalid)
                {
                    _inSetup = false;
                }
                else if (signal)
                {
                    // ── Signal auf abgeschlossener Kerze → stabil, kein Refresh ──
                    if (_setupLong) _longSig[bar]  = c.Low  - tickSize * 3;
                    else            _shortSig[bar] = c.High + tickSize * 3;

                    decimal sl = _setupLong
                        ? _setupLevel - (UseAtrSl ? _atrMultiplier * _atr[bar] : 0)
                        : _setupLevel + (UseAtrSl ? _atrMultiplier * _atr[bar] : 0);
                    decimal dist = Math.Abs(c.Close - sl);
                    decimal tp   = _setupLong
                        ? c.Close + _rrRatio * dist
                        : c.Close - _rrRatio * dist;

                    _slArr[bar]  = sl;
                    _tpArr[bar]  = tp;
                    _isLong[bar] = _setupLong;

                    _inSetup   = false;
                    _blockBar  = bar;
                    _signalBar = bar;  // → Trigger auf nächstem Bar → sofortiger Redraw
                }
                else
                {
                    if (_maxPullbackCandles > 0 && _pbCount >= _maxPullbackCandles)
                        _inSetup = false;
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
        //  ON RENDER — SL / TP Linien und Labels
        // ══════════════════════════════════════════════════════════════════════

        protected override void OnRender(RenderContext context, DrawingLayouts layout)
        {
            if (layout != DrawingLayouts.Final) return;
            if (ChartInfo == null) return;

            var region = ChartInfo.Region;
            var font   = new RenderFont("Arial", LabelSize);

            var penSl = new RenderPen(ToGdi(SlColor), LineWidth)
                { DashStyle = System.Drawing.Drawing2D.DashStyle.Dot };
            var penTp = new RenderPen(ToGdi(TpColor), LineWidth)
                { DashStyle = System.Drawing.Drawing2D.DashStyle.Dot };

            int total = CurrentBar;

            for (int bar = 0; bar < total; bar++)
            {
                if (_slArr[bar] <= 0) continue;

                int x  = ChartInfo.GetXByBar(bar);
                if (x < region.Left - 20 || x > region.Right + 20) continue;

                int xEnd = bar + LineLength < total
                    ? ChartInfo.GetXByBar(bar + LineLength)
                    : region.Right - 5;

                // SL
                DrawHLine(context, penSl, _slArr[bar], x, xEnd, region);
                int ySl = ChartInfo.GetYByPrice(_slArr[bar], false);
                if (ySl >= region.Top && ySl <= region.Bottom)
                    DrawLabel(context, font, SlColor,
                        $"SL  {_slArr[bar]:F2}", x + 4, ySl);

                // TP
                if (ShowTp && _tpArr[bar] > 0)
                {
                    DrawHLine(context, penTp, _tpArr[bar], x, xEnd, region);
                    int yTp = ChartInfo.GetYByPrice(_tpArr[bar], false);
                    if (yTp >= region.Top && yTp <= region.Bottom)
                        DrawLabel(context, font, TpColor,
                            $"TP 1:{_rrRatio:F1}  {_tpArr[bar]:F2}", x + 4, yTp);
                }
            }

            // Logo
            var logoFont = new RenderFont("Arial", 9);
            var logoCl   = System.Drawing.Color.FromArgb(140, 200, 200, 200);
            const string logo = "© Copyright Created by PAIMEI 2026 | PaiSignal v1.0";
            var  logoSz  = context.MeasureString(logo, logoFont);
            int  logoX   = region.Left + 4;
            int  sigY    = region.Bottom - (int)logoSz.Height - 22;
            context.FillRectangle(System.Drawing.Color.FromArgb(180, 10, 10, 10),
                new System.Drawing.Rectangle(logoX - 2, sigY - 1,
                    (int)logoSz.Width + 4, (int)logoSz.Height + 2));
            context.DrawString(logo, logoFont, logoCl, logoX, sigY);
        }

        // ══════════════════════════════════════════════════════════════════════
        //  HELPER
        // ══════════════════════════════════════════════════════════════════════

        private void StartSetup(int bar, bool isLong, decimal level)
        {
            _inSetup    = true;
            _setupLong  = isLong;
            _setupLevel = level;
            _pbCount    = 1;
        }

        private void DrawHLine(RenderContext context, RenderPen pen,
            decimal price, int x1, int x2, System.Drawing.Rectangle region)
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
            Array.Resize(ref _atr,       n);
            Array.Resize(ref _cacheLow,  n);
            Array.Resize(ref _cacheHigh, n);
            Array.Resize(ref _slArr,     n);
            Array.Resize(ref _tpArr,     n);
            Array.Resize(ref _isLong,    n);
        }

        private static System.Drawing.Color ToGdi(System.Windows.Media.Color c)
            => System.Drawing.Color.FromArgb(c.A, c.R, c.G, c.B);
    }
}
