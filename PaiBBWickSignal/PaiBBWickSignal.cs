// PaiBBWickSignal v1.4
// SELL: oberer Wick berührt/durchsticht oberes BB, Close < Upper BB
// BUY:  unterer Wick berührt/durchsticht unteres BB, Close > Lower BB
// TP/SL Linien via OnRender (identisches Pattern wie WickPaiPocSignal)
// © PaiMei 2026

using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.ComponentModel.DataAnnotations;
using System.Drawing;
using System.Windows.Media;
using ATAS.Indicators;
using ATAS.Indicators.Technical;
using OFT.Rendering.Context;
using OFT.Rendering.Tools;

using WpfColor  = System.Windows.Media.Color;
using WpfColors = System.Windows.Media.Colors;
using DColor    = System.Drawing.Color;

namespace ATAS.Indicators.Technical
{
    [DisplayName("PaiBBWickSignal v1.4")]
    [Category("PaiMei")]
    [Description("BB Wick BUY/SELL mit OnRender TP/SL Linien (PaiMei 2026)")]
    public class PaiBBWickSignal : Indicator
    {
        // ─────────────────────────────────────────────────────────────────
        // SIGNAL RECORD
        // ─────────────────────────────────────────────────────────────────
        private record SignalBar(int Bar, decimal Price, bool IsLong, decimal Sl, decimal Tp);
        private readonly List<SignalBar> _signalBars = new();

        // ─────────────────────────────────────────────────────────────────
        // SETTINGS — BOLLINGER BAND
        // ─────────────────────────────────────────────────────────────────
        private int     _bbPeriod = 20;
        private decimal _bbMult   = 2.0m;

        [Display(Name = "BB Periode", GroupName = "Bollinger Band", Order = 1)]
        [Range(2, 200)]
        public int BBPeriod
        {
            get => _bbPeriod;
            set { _bbPeriod = Math.Clamp(value, 2, 200); RecalculateValues(); }
        }

        [Display(Name = "BB Multiplikator", GroupName = "Bollinger Band", Order = 2)]
        [Range(0.1, 5.0)]
        public decimal BBMultiplier
        {
            get => _bbMult;
            set { _bbMult = Math.Clamp(value, 0.1m, 5.0m); RecalculateValues(); }
        }

        // ─────────────────────────────────────────────────────────────────
        // SETTINGS — SIGNAL FILTER
        // ─────────────────────────────────────────────────────────────────
        private bool _requireWickOnly  = true;
        private bool _requireCloseBack = true;
        private bool _requirePrevWick  = false;
        private bool _enableSell       = true;
        private bool _enableBuy        = true;
        private int  _arrowOffset      = 3;

        [Display(Name = "Nur Wick (Körper muss inner BB bleiben)", GroupName = "Signal Filter", Order = 10)]
        public bool RequireWickOnly
        {
            get => _requireWickOnly;
            set { _requireWickOnly = value; RecalculateValues(); }
        }

        [Display(Name = "Close muss wieder inner BB sein", GroupName = "Signal Filter", Order = 11)]
        public bool RequireCloseBack
        {
            get => _requireCloseBack;
            set { _requireCloseBack = value; RecalculateValues(); }
        }

        [Display(Name = "Vorherige Kerze muss BB-Wick haben", GroupName = "Signal Filter", Order = 12)]
        public bool RequirePrevWick
        {
            get => _requirePrevWick;
            set { _requirePrevWick = value; RecalculateValues(); }
        }

        [Display(Name = "SELL Signal aktiv", GroupName = "Signal Filter", Order = 13)]
        public bool EnableSell
        {
            get => _enableSell;
            set { _enableSell = value; RecalculateValues(); }
        }

        [Display(Name = "BUY Signal aktiv", GroupName = "Signal Filter", Order = 14)]
        public bool EnableBuy
        {
            get => _enableBuy;
            set { _enableBuy = value; RecalculateValues(); }
        }

        [Display(Name = "Pfeil Abstand (Punkte)", GroupName = "Signal Filter", Order = 15)]
        [Range(0, 50)]
        public int ArrowOffset
        {
            get => _arrowOffset;
            set { _arrowOffset = Math.Clamp(value, 0, 50); }
        }

        // ─────────────────────────────────────────────────────────────────
        // SETTINGS — SL / TP
        // ─────────────────────────────────────────────────────────────────
        private bool      _showTpSl      = true;
        private int       _linienLaenge  = 0;
        private bool      _labelAn       = true;

        // Auto-Modus
        private decimal   _slPoints      = 10m;
        private decimal   _rrRatio       = 2.0m;
        private int       _maxSlAutoTicks = 20;

        // Manuell-Modus
        private decimal   _tickGroesse   = 0.25m;
        private int       _slManuelTicks = 8;
        private int       _tpManuelTicks = 16;
        private SlTpModus _slModus       = SlTpModus.Automatisch;
        private SlTpModus _tpModus       = SlTpModus.Automatisch;

        public enum SlTpModus
        {
            [Display(Name = "Automatisch")]     Automatisch = 0,
            [Display(Name = "Manuell (Ticks)")] Manuell     = 1,
        }

        [Display(Name = "SL/TP Linien anzeigen", GroupName = "SL / TP", Order = 30)]
        public bool ShowTpSl
        {
            get => _showTpSl;
            set { _showTpSl = value; RecalculateValues(); }
        }

        [Display(Name = "SL Modus", GroupName = "SL / TP", Order = 31)]
        public SlTpModus SlModus
        {
            get => _slModus;
            set { _slModus = value; RecalculateValues(); }
        }

        [Display(Name = "TP Modus", GroupName = "SL / TP", Order = 32)]
        public SlTpModus TpModus
        {
            get => _tpModus;
            set { _tpModus = value; RecalculateValues(); }
        }

        [Display(Name = "Tick-Größe", GroupName = "SL / TP", Order = 33,
                 Description = "z.B. 0.25 für NQ/ES, 0.01 für MNQ")]
        public decimal TickGroesse
        {
            get => _tickGroesse;
            set { _tickGroesse = Math.Max(0.001m, value); RecalculateValues(); }
        }

        [Display(Name = "SL Abstand vom Wick (Punkte) [Auto]", GroupName = "SL / TP", Order = 34,
                 Description = "Automatisch: SL = Wick-Spitze + dieser Wert")]
        [Range(1.0, 200.0)]
        public decimal SlPoints
        {
            get => _slPoints;
            set { _slPoints = Math.Clamp(value, 1m, 200m); RecalculateValues(); }
        }

        [Display(Name = "RR Ratio (TP = SL-Dist × RR) [Auto]", GroupName = "SL / TP", Order = 35)]
        [Range(0.5, 20.0)]
        public decimal RRRatio
        {
            get => _rrRatio;
            set { _rrRatio = Math.Clamp(value, 0.5m, 20m); RecalculateValues(); }
        }

        [Display(Name = "Max SL Auto (Ticks)", GroupName = "SL / TP", Order = 36,
                 Description = "Auto-Modus: Signal wird übersprungen wenn SL-Distanz größer. 0 = kein Limit.")]
        [Range(0, 9999)]
        public int MaxSlAutoTicks
        {
            get => _maxSlAutoTicks;
            set { _maxSlAutoTicks = Math.Max(0, value); RecalculateValues(); }
        }

        [Display(Name = "SL manuell (Ticks vom Entry)", GroupName = "SL / TP", Order = 37)]
        [Range(1, 9999)]
        public int SlManuelTicks
        {
            get => _slManuelTicks;
            set { _slManuelTicks = Math.Max(1, value); RecalculateValues(); }
        }

        [Display(Name = "TP manuell (Ticks vom Entry)", GroupName = "SL / TP", Order = 38)]
        [Range(1, 9999)]
        public int TpManuelTicks
        {
            get => _tpManuelTicks;
            set { _tpManuelTicks = Math.Max(1, value); RecalculateValues(); }
        }

        [Display(Name = "Linienlänge (Bars, 0 = bis aktueller Bar)", GroupName = "SL / TP", Order = 39,
                 Description = "0 = Linie zieht bis zum aktuellen Bar mit")]
        [Range(0, 500)]
        public int LinienLaenge
        {
            get => _linienLaenge;
            set { _linienLaenge = Math.Clamp(value, 0, 500); }
        }

        [Display(Name = "Preis-Label anzeigen", GroupName = "SL / TP", Order = 40)]
        public bool LabelAn
        {
            get => _labelAn;
            set { _labelAn = value; }
        }

        // ─────────────────────────────────────────────────────────────────
        // SETTINGS — DARSTELLUNG
        // ─────────────────────────────────────────────────────────────────
        private WpfColor _sellColor    = WpfColors.Red;
        private WpfColor _buyColor     = WpfColors.Lime;
        private DColor   _tpFarbe      = DColor.Cyan;
        private DColor   _slFarbe      = DColor.Tomato;
        private WpfColor _bbUpperColor = WpfColor.FromRgb(255,  80,  80);
        private WpfColor _bbLowerColor = WpfColor.FromRgb( 80, 200,  80);
        private WpfColor _bbMidColor   = WpfColor.FromRgb(150, 150, 150);

        [Display(Name = "SELL Pfeil Farbe",  GroupName = "Darstellung", Order = 40)]
        public WpfColor SellColor
        {
            get => _sellColor;
            set { _sellColor = value; ((ValueDataSeries)DataSeries[0]).Color = value; }
        }

        [Display(Name = "BUY Pfeil Farbe",   GroupName = "Darstellung", Order = 41)]
        public WpfColor BuyColor
        {
            get => _buyColor;
            set { _buyColor = value; ((ValueDataSeries)DataSeries[1]).Color = value; }
        }

        [Display(Name = "TP Linie Farbe",    GroupName = "Darstellung", Order = 42)]
        public DColor TpFarbe
        {
            get => _tpFarbe;
            set { _tpFarbe = value; }
        }

        [Display(Name = "SL Linie Farbe",    GroupName = "Darstellung", Order = 43)]
        public DColor SlFarbe
        {
            get => _slFarbe;
            set { _slFarbe = value; }
        }

        [Display(Name = "BB Oberes Band",    GroupName = "Darstellung", Order = 44)]
        public WpfColor BBUpperColor
        {
            get => _bbUpperColor;
            set { _bbUpperColor = value; ((ValueDataSeries)DataSeries[2]).Color = value; }
        }

        [Display(Name = "BB Mittleres Band", GroupName = "Darstellung", Order = 45)]
        public WpfColor BBMidColor
        {
            get => _bbMidColor;
            set { _bbMidColor = value; ((ValueDataSeries)DataSeries[3]).Color = value; }
        }

        [Display(Name = "BB Unteres Band",   GroupName = "Darstellung", Order = 46)]
        public WpfColor BBLowerColor
        {
            get => _bbLowerColor;
            set { _bbLowerColor = value; ((ValueDataSeries)DataSeries[4]).Color = value; }
        }

        // ─────────────────────────────────────────────────────────────────
        // DATA SERIES  (nur BB-Bänder + Pfeile — kein TP/SL als Series)
        // ─────────────────────────────────────────────────────────────────
        private readonly ValueDataSeries     _sellArrow;       // [0]
        private readonly ValueDataSeries     _buyArrow;        // [1]
        private readonly ValueDataSeries     _upperBandSeries; // [2]
        private readonly ValueDataSeries     _midBandSeries;   // [3]
        private readonly ValueDataSeries     _lowerBandSeries; // [4]
        private readonly PaintbarsDataSeries _paintBars;       // [5]

        // ─────────────────────────────────────────────────────────────────
        // CONSTRUCTOR
        // ─────────────────────────────────────────────────────────────────
        public PaiBBWickSignal() : base(true)
        {
            EnableCustomDrawing = true;
            SubscribeToDrawingEvents(DrawingLayouts.Final);

            _sellArrow = new ValueDataSeries("SELL Signal")
            {
                VisualType = VisualMode.DownArrow, Color = _sellColor,
                Width = 3, ShowZeroValue = false
            };
            _buyArrow = new ValueDataSeries("BUY Signal")
            {
                VisualType = VisualMode.UpArrow, Color = _buyColor,
                Width = 3, ShowZeroValue = false
            };
            _upperBandSeries = new ValueDataSeries("BB Oben")
            {
                VisualType = VisualMode.Line, Color = _bbUpperColor,
                Width = 1, ShowZeroValue = false
            };
            _midBandSeries = new ValueDataSeries("BB Mitte")
            {
                VisualType = VisualMode.Line, Color = _bbMidColor,
                Width = 1, ShowZeroValue = false,
                LineDashStyle = OFT.Rendering.Settings.LineDashStyle.Dash
            };
            _lowerBandSeries = new ValueDataSeries("BB Unten")
            {
                VisualType = VisualMode.Line, Color = _bbLowerColor,
                Width = 1, ShowZeroValue = false
            };
            _paintBars = new PaintbarsDataSeries("PaintBars");

            DataSeries[0] = _sellArrow;
            DataSeries.Add(_buyArrow);
            DataSeries.Add(_upperBandSeries);
            DataSeries.Add(_midBandSeries);
            DataSeries.Add(_lowerBandSeries);
            DataSeries.Add(_paintBars);
        }

        // ─────────────────────────────────────────────────────────────────
        // BOLLINGER BAND — manuelle Berechnung
        // ─────────────────────────────────────────────────────────────────
        private (decimal upper, decimal mid, decimal lower) CalcBB(int bar)
        {
            if (bar < _bbPeriod - 1) return (0m, 0m, 0m);
            decimal sum = 0m;
            for (int i = 0; i < _bbPeriod; i++) sum += GetCandle(bar - i).Close;
            decimal sma = sum / _bbPeriod;
            decimal varSum = 0m;
            for (int i = 0; i < _bbPeriod; i++)
            {
                decimal diff = GetCandle(bar - i).Close - sma;
                varSum += diff * diff;
            }
            decimal stdDev = (decimal)Math.Sqrt((double)(varSum / _bbPeriod));
            decimal band   = _bbMult * stdDev;
            return (sma + band, sma, sma - band);
        }

        // ─────────────────────────────────────────────────────────────────
        // CALCULATION
        // ─────────────────────────────────────────────────────────────────
        protected override void OnCalculate(int bar, decimal value)
        {
            if (bar == 0) _signalBars.Clear();

            _upperBandSeries[bar] = _midBandSeries[bar] = _lowerBandSeries[bar] = 0m;

            if (bar < _bbPeriod) return;

            var (upperBB, midBB, lowerBB) = CalcBB(bar);
            if (upperBB <= 0m) return;

            _upperBandSeries[bar] = upperBB;
            _midBandSeries[bar]   = midBB;
            _lowerBandSeries[bar] = lowerBB;

            // LATCH
            if (_sellArrow[bar] != 0m || _buyArrow[bar] != 0m) return;

            var     candle   = GetCandle(bar);
            decimal bodyHigh = Math.Max(candle.Open, candle.Close);
            decimal bodyLow  = Math.Min(candle.Open, candle.Close);

            // ── SELL ─────────────────────────────────────────────────────
            if (_enableSell)
            {
                bool wickTouchesUBB = candle.High >= upperBB;
                bool bodyOk         = !_requireWickOnly  || bodyHigh < upperBB;
                bool closeOk        = !_requireCloseBack || candle.Close < upperBB;
                bool prevWickOk     = true;
                if (_requirePrevWick && bar > 0)
                    prevWickOk = GetCandle(bar - 1).High >= _upperBandSeries[bar - 1];

                if (wickTouchesUBB && bodyOk && closeOk && prevWickOk)
                {
                    _sellArrow[bar] = candle.High + (decimal)_arrowOffset;
                    _paintBars[bar] = _sellColor;

                    decimal entry  = candle.Close;
                    decimal sl     = _slModus == SlTpModus.Manuell
                        ? entry + _slManuelTicks * _tickGroesse
                        : candle.High + _slPoints;
                    decimal slDist = sl - entry;
                    decimal risikoTicks = _tickGroesse > 0 ? slDist / _tickGroesse : 0m;
                    bool slZuGross = _slModus == SlTpModus.Automatisch
                        && _maxSlAutoTicks > 0 && risikoTicks > _maxSlAutoTicks;
                    if (slDist > 0 && !slZuGross)
                    {
                        decimal tp = _tpModus == SlTpModus.Manuell
                            ? entry - _tpManuelTicks * _tickGroesse
                            : entry - slDist * _rrRatio;
                        if (_signalBars.Count >= 2) _signalBars.RemoveAt(0);
                        _signalBars.Add(new SignalBar(bar, candle.High, false, sl, tp));
                    }
                }
            }

            // ── BUY ──────────────────────────────────────────────────────
            if (_enableBuy)
            {
                bool wickTouchesLBB = candle.Low <= lowerBB;
                bool bodyOk         = !_requireWickOnly  || bodyLow > lowerBB;
                bool closeOk        = !_requireCloseBack || candle.Close > lowerBB;
                bool prevWickOk     = true;
                if (_requirePrevWick && bar > 0)
                    prevWickOk = GetCandle(bar - 1).Low <= _lowerBandSeries[bar - 1];

                if (wickTouchesLBB && bodyOk && closeOk && prevWickOk)
                {
                    _buyArrow[bar]  = candle.Low - (decimal)_arrowOffset;
                    _paintBars[bar] = _buyColor;
                    decimal entry  = candle.Close;
                    decimal sl     = _slModus == SlTpModus.Manuell
                        ? entry - _slManuelTicks * _tickGroesse
                        : candle.Low - _slPoints;
                    decimal slDist = entry - sl;
                    decimal risikoTicks = _tickGroesse > 0 ? slDist / _tickGroesse : 0m;
                    bool slZuGross = _slModus == SlTpModus.Automatisch
                        && _maxSlAutoTicks > 0 && risikoTicks > _maxSlAutoTicks;
                    if (slDist > 0 && !slZuGross)
                    {
                        decimal tp = _tpModus == SlTpModus.Manuell
                            ? entry + _tpManuelTicks * _tickGroesse
                            : entry + slDist * _rrRatio;
                        if (_signalBars.Count >= 2) _signalBars.RemoveAt(0);
                        _signalBars.Add(new SignalBar(bar, candle.Low, true, sl, tp));
                    }
                }
            }
        }

        // ─────────────────────────────────────────────────────────────────
        // RENDER — TP/SL Linien + Labels (wie WickPaiPocSignal)
        // ─────────────────────────────────────────────────────────────────
        protected override void OnRender(RenderContext context, DrawingLayouts layout)
        {
            if (!_showTpSl) return;
            if (ChartInfo == null || CurrentBar <= 0) return;

            var region   = ChartInfo.Region;
            var fntLabel = new RenderFont("Arial", 9);

            foreach (var sig in _signalBars)
            {
                int xStart = ChartInfo.GetXByBar(sig.Bar);
                if (xStart < 0 || xStart > region.Width) continue;

                // Endpunkt: feste Länge oder bis aktueller Bar
                int endBar = _linienLaenge > 0
                    ? sig.Bar + _linienLaenge
                    : CurrentBar - 1;
                int xEnd = ChartInfo.GetXByBar(endBar);
                if (xEnd < xStart) xEnd = xStart + 40;  // Mindestlänge

                // SL Linie
                var penSl = new RenderPen(_slFarbe, 1);
                int ySl   = ChartInfo.GetYByPrice(sig.Sl);
                context.DrawLine(penSl, xStart, ySl, xEnd, ySl);

                // TP Linie
                var penTp = new RenderPen(_tpFarbe, 1);
                int yTp   = ChartInfo.GetYByPrice(sig.Tp);
                context.DrawLine(penTp, xStart, yTp, xEnd, yTp);

                // Labels am rechten Ende
                if (_labelAn)
                {
                    int labelX = xEnd + 3;
                    if (labelX < region.Width - 60)
                    {
                        context.DrawString($"SL {sig.Sl:F2}", fntLabel, _slFarbe, labelX, ySl - 7);
                        context.DrawString($"TP {sig.Tp:F2}", fntLabel, _tpFarbe, labelX, yTp - 7);
                    }
                }
            }
        }
    }
}
