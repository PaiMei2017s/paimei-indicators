// ============================================================================================================================
//  Zero-Lag MA Trend Levels  [ChartPrime]  —  ATAS Port
//  Pine Script v5  →  C# / ATAS  by PaiMei / Claude
//  Version 1.7  —  RangeDataSeries für Fill (nach MACloud-Referenz)
// ============================================================================================================================

using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.ComponentModel.DataAnnotations;
using System.Drawing;
using ATAS.Indicators;
using OFT.Rendering.Context;
using OFT.Rendering.Settings;
using OFT.Rendering.Tools;

namespace ATAS.Indicators.Custom
{
    [DisplayName("Zero-Lag MA Trend Levels")]
    [Description("Port of ChartPrime's Zero-Lag MA Trend Levels from Pine Script v5")]
    [Category("PaiMei")]
    public class ZeroLagMATrendLevels : Indicator
    {
        // ════════════════════════════════════════════════════════════════════
        //  SETTINGS
        // ════════════════════════════════════════════════════════════════════

        private int   _length     = 15;
        private bool  _showLevels = true;
        private Color _colorUp    = Color.FromArgb(0x30, 0xD4, 0x53);
        private Color _colorDn    = Color.FromArgb(0x40, 0x43, 0xF1);

        [Display(Name = "Length", GroupName = "Settings", Order = 1)]
        public int Length
        {
            get => _length;
            set { _length = Math.Max(2, value); RecalculateValues(); }
        }

        [Display(Name = "Show Trend Levels", GroupName = "Settings", Order = 2)]
        public bool ShowLevels
        {
            get => _showLevels;
            set { _showLevels = value; RedrawChart(); }
        }

        [Display(Name = "Up Color (+)", GroupName = "Colors", Order = 10)]
        public Color ColorUp
        {
            get => _colorUp;
            set { _colorUp = value; RecalculateValues(); }
        }

        [Display(Name = "Down Color (-)", GroupName = "Colors", Order = 11)]
        public Color ColorDn
        {
            get => _colorDn;
            set { _colorDn = value; RecalculateValues(); }
        }

        // ════════════════════════════════════════════════════════════════════
        //  INTERNE TYPEN
        // ════════════════════════════════════════════════════════════════════

        private class TrendBox
        {
            public int     StartBar;
            public int     EndBar;   // -1 = aktiv (offen)
            public decimal Top;
            public decimal Bot;
            public decimal Price;
            public Color   Col;
        }

        // ════════════════════════════════════════════════════════════════════
        //  DATA SERIES
        // ════════════════════════════════════════════════════════════════════

        // Fill zwischen ZLMA und EMA — je eine RangeDataSeries pro Richtung
        private readonly RangeDataSeries _bullishRange;
        private readonly RangeDataSeries _bearishRange;

        // Linien
        private readonly ValueDataSeries _zlmaPlot;
        private readonly ValueDataSeries _emaPlot;

        // Signal-Dots
        private readonly ValueDataSeries _diamondUp;
        private readonly ValueDataSeries _diamondDn;

        // ════════════════════════════════════════════════════════════════════
        //  INTERNAL CALCULATION SERIES (nicht gerendert)
        // ════════════════════════════════════════════════════════════════════

        private readonly ValueDataSeries _ema1     = new ValueDataSeries("_ema1");
        private readonly ValueDataSeries _zlma     = new ValueDataSeries("_zlma");
        private readonly ValueDataSeries _atr      = new ValueDataSeries("_atr");
        private readonly ValueDataSeries _signalUp = new ValueDataSeries("_sigUp");
        private readonly ValueDataSeries _signalDn = new ValueDataSeries("_sigDn");

        // ════════════════════════════════════════════════════════════════════
        //  STATE
        // ════════════════════════════════════════════════════════════════════

        private readonly List<TrendBox> _boxes = new List<TrendBox>();
        private int _activeBoxIdx = -1;

        private readonly List<(int bar, decimal price, bool up)> _arrows
            = new List<(int, decimal, bool)>();

        // ════════════════════════════════════════════════════════════════════
        //  CONSTRUCTOR
        // ════════════════════════════════════════════════════════════════════

        public ZeroLagMATrendLevels() : base(true)
        {
            EnableCustomDrawing = true;
            SubscribeToDrawingEvents(DrawingLayouts.Historical);

            // ── Bullish Fill (ZLMA > EMA) ─────────────────────────────────
            _bullishRange = new RangeDataSeries("BullishRange", "Bullish Fill")
            {
                DrawAbovePrice = false,
            };

            // ── Bearish Fill (ZLMA < EMA) ─────────────────────────────────
            _bearishRange = new RangeDataSeries("BearishRange", "Bearish Fill")
            {
                DrawAbovePrice = false,
            };

            // ── ZLMA Linie ────────────────────────────────────────────────
            _zlmaPlot = new ValueDataSeries("ZLMA", "ZLMA")
            {
                VisualType    = VisualMode.Line,
                Width         = 2,
                ShowZeroValue = false,
                DrawAbovePrice = false,
            };

            // ── EMA Linie ─────────────────────────────────────────────────
            _emaPlot = new ValueDataSeries("EMA", "EMA")
            {
                VisualType    = VisualMode.Line,
                Width         = 1,
                ShowZeroValue = false,
                DrawAbovePrice = false,
            };

            // ── Signal Dots ───────────────────────────────────────────────
            _diamondUp = new ValueDataSeries("Signal Up", "Signal ▲")
            {
                VisualType    = VisualMode.Dots,
                Width         = 5,
                ShowZeroValue = false,
            };

            _diamondDn = new ValueDataSeries("Signal Down", "Signal ▼")
            {
                VisualType    = VisualMode.Dots,
                Width         = 5,
                ShowZeroValue = false,
            };

            // Reihenfolge: Index 0 muss belegt werden
            DataSeries[0] = _bullishRange;
            DataSeries.Add(_bearishRange);
            DataSeries.Add(_zlmaPlot);
            DataSeries.Add(_emaPlot);
            DataSeries.Add(_diamondUp);
            DataSeries.Add(_diamondDn);
        }

        // ════════════════════════════════════════════════════════════════════
        //  OnCalculate
        // ════════════════════════════════════════════════════════════════════

        protected override void OnCalculate(int bar, decimal value)
        {
            if (bar == 0)
            {
                _boxes.Clear();
                _activeBoxIdx = -1;
                _arrows.Clear();

                var c0       = GetCandle(0).Close;
                _ema1[0]     = c0;
                _zlma[0]     = c0;
                _zlmaPlot[0] = c0;
                _emaPlot[0]  = c0;
                return;
            }

            var candle = GetCandle(bar);
            var close  = candle.Close;

            // ── EMA ───────────────────────────────────────────────────────
            decimal k   = 2m / (_length + 1m);
            decimal ema = _ema1[bar - 1] + k * (close - _ema1[bar - 1]);
            _ema1[bar]  = ema;

            // ── ZLMA ──────────────────────────────────────────────────────
            decimal correction = close + (close - ema);
            decimal zlma       = _zlma[bar - 1] + k * (correction - _zlma[bar - 1]);
            _zlma[bar] = zlma;

            // ── ATR(200) ──────────────────────────────────────────────────
            decimal atr = CalcATR(bar, 200);
            _atr[bar]   = atr;

            // ── Plot Lines ────────────────────────────────────────────────
            _zlmaPlot[bar] = zlma;
            _emaPlot[bar]  = ema;

            if (bar >= 3)
                _zlmaPlot.Colors[bar] = zlma > _zlma[bar - 3] ? _colorUp
                                      : zlma < _zlma[bar - 3] ? _colorDn
                                      : Color.Gray;
            _emaPlot.Colors[bar]   = ema < zlma ? _colorUp : _colorDn;
            _diamondUp.Colors[bar] = _colorUp;
            _diamondDn.Colors[bar] = _colorDn;

            // ── RangeDataSeries Fill ──────────────────────────────────────
            // Bullish: ZLMA oben, EMA unten
            // Bearish: EMA oben, ZLMA unten
            // Wie MACloud: beide immer befüllt, Farbe unterscheidet sie
            if (zlma >= ema)
            {
                _bullishRange[bar].Upper = zlma;
                _bullishRange[bar].Lower = ema;
                _bearishRange[bar].Upper = 0;
                _bearishRange[bar].Lower = 0;
            }
            else
            {
                _bearishRange[bar].Upper = ema;
                _bearishRange[bar].Lower = zlma;
                _bullishRange[bar].Upper = 0;
                _bullishRange[bar].Lower = 0;
            }

            // ── Crossover / Crossunder ────────────────────────────────────
            bool sigUp = _zlma[bar - 1] <= _ema1[bar - 1] && zlma > ema;
            bool sigDn = _zlma[bar - 1] >= _ema1[bar - 1] && zlma < ema;

            _signalUp[bar]  = sigUp ? 1m : 0m;
            _signalDn[bar]  = sigDn ? 1m : 0m;
            _diamondUp[bar] = sigUp ? zlma : 0m;
            _diamondDn[bar] = sigDn ? zlma : 0m;

            // ── Trend Level Boxes ─────────────────────────────────────────
            if (_showLevels)
            {
                if (sigUp || sigDn)
                {
                    // Vorherige Box schließen
                    if (_activeBoxIdx >= 0)
                        _boxes[_activeBoxIdx].EndBar = bar - 1;

                    var box = sigUp
                        ? new TrendBox { StartBar = bar, EndBar = -1,
                                         Top = zlma, Bot = zlma - atr,
                                         Price = close, Col = _colorUp }
                        : new TrendBox { StartBar = bar, EndBar = -1,
                                         Top = zlma + atr, Bot = zlma,
                                         Price = close, Col = _colorDn };

                    _boxes.Add(box);
                    _activeBoxIdx = _boxes.Count - 1;
                }

                // Re-entry Arrows
                if (_activeBoxIdx >= 0 && bar > 1
                    && _signalUp[bar - 1] == 0m && _signalDn[bar - 1] == 0m
                    && !sigUp && !sigDn)
                {
                    var  box  = _boxes[_activeBoxIdx];
                    var  prev = GetCandle(bar - 1);

                    if (prev.High >= box.Bot && candle.High < box.Bot && ema > zlma)
                        _arrows.Add((bar - 1, prev.High, false));

                    if (prev.Low <= box.Top && candle.Low > box.Top && ema < zlma)
                        _arrows.Add((bar - 1, prev.Low, true));
                }
            }
        }

        // ════════════════════════════════════════════════════════════════════
        //  ATR — Wilder Smoothing
        // ════════════════════════════════════════════════════════════════════

        private decimal CalcATR(int bar, int period)
        {
            if (bar == 0) return 0m;
            var curr   = GetCandle(bar);
            var prev   = GetCandle(bar - 1);
            decimal tr = Math.Max(curr.High - curr.Low,
                         Math.Max(Math.Abs(curr.High - prev.Close),
                                  Math.Abs(curr.Low  - prev.Close)));
            if (bar < period)
            {
                decimal sum = 0m;
                for (int i = 1; i <= bar; i++)
                {
                    var c = GetCandle(i);
                    var p = GetCandle(i - 1);
                    sum += Math.Max(c.High - c.Low,
                           Math.Max(Math.Abs(c.High - p.Close),
                                    Math.Abs(c.Low  - p.Close)));
                }
                return sum / bar;
            }
            return (_atr[bar - 1] * (period - 1) + tr) / period;
        }

        // ════════════════════════════════════════════════════════════════════
        //  OnRender — nur noch Boxes + Arrows (Fill erledigt RangeDataSeries)
        // ════════════════════════════════════════════════════════════════════

        protected override void OnRender(RenderContext context, DrawingLayouts layout)
        {
            if (ChartInfo is null) return;

            var region = ChartInfo.Region;

            if (_showLevels && _boxes.Count > 0)
                RenderBoxes(context, region);

            RenderArrows(context, region);
        }

        // ── Alle Boxes ────────────────────────────────────────────────────

        private void RenderBoxes(RenderContext context, Rectangle region)
        {
            var labelFont = new RenderFont("Arial", 8);

            foreach (var box in _boxes)
            {
                int xStart = ChartInfo.GetXByBar(box.StartBar);
                int xEnd   = box.EndBar < 0
                    ? ChartInfo.GetXByBar(CurrentBar + 4)
                    : ChartInfo.GetXByBar(box.EndBar);

                if (xStart > region.Right || xEnd < region.Left) continue;
                xStart = Math.Max(xStart, region.Left);
                xEnd   = Math.Min(xEnd,   region.Right);

                int yHigh = ChartInfo.GetYByPrice(box.Top, false);
                int yLow  = ChartInfo.GetYByPrice(box.Bot, false);
                if (yHigh > yLow) { int t = yHigh; yHigh = yLow; yLow = t; }

                int h    = Math.Max(1, yLow - yHigh);
                var rect = new Rectangle(xStart, yHigh, xEnd - xStart, h);

                context.FillRectangle(
                    Color.FromArgb(25, box.Col.R, box.Col.G, box.Col.B), rect);
                context.DrawRectangle(new RenderPen(box.Col, 1), rect);

                // Preis-Label nur bei aktiver (offener) Box
                if (box.EndBar < 0)
                {
                    string label = Math.Round(box.Price, 2).ToString("F2");
                    var    sz    = context.MeasureString(label, labelFont);
                    context.DrawString(label, labelFont, Color.WhiteSmoke,
                                       xEnd - (int)sz.Width - 3, yHigh + 2);
                }
            }
        }

        // ── Re-Entry Arrows ───────────────────────────────────────────────

        private void RenderArrows(RenderContext context, Rectangle region)
        {
            if (_arrows.Count == 0) return;

            var font = new RenderFont("Arial", 11);

            foreach (var (bar, price, up) in _arrows)
            {
                int x = ChartInfo.GetXByBar(bar);
                if (x < region.Left || x > region.Right) continue;

                int    y       = ChartInfo.GetYByPrice(price, false);
                Color  col     = up ? _colorUp : _colorDn;
                string sym     = up ? "▲" : "▼";
                int    offsetY = up ? 4 : -18;
                context.DrawString(sym, font, col, x - 6, y + offsetY);
            }
        }
    }
}
