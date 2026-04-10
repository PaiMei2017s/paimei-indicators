// ============================================================
//  TMA Trend Shift + Levels — ATAS Indikator
//  Port von Pine Script v6
//  TMA Bänder + ATR Trailing Stop + Dynamic S/R Levels
//
//  Version : 1.0
//  Autor   : PaiMei / Claude
// ============================================================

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
    [DisplayName("TMA Trend Shift + Levels")]
    [Description("TMA Bänder, ATR Trailing Stop, Dynamic S/R Levels und Trend-Shift Signale")]
    [Category("PaiMei")]
    public class TMAShift : Indicator
    {
        // ════════════════════════════════════════════════════
        //  TMA SETTINGS
        // ════════════════════════════════════════════════════

        private int   _tmaPeriod   = 33;
        private int   _atrPeriod   = 256;
        private float _atrMultOuter = 2.5f;
        private float _atrMultInner = 1.5f;
        private bool  _showBands   = true;
        private bool  _showZones   = true;
        private Color _bullZoneCol = Color.FromArgb(35, 220, 60, 60);    // Rot (untere Zone)
        private Color _bearZoneCol = Color.FromArgb(35, 60, 220, 60);    // Grün (obere Zone)

        [Display(Name = "TMA Periode",             GroupName = "1. TMA Bänder", Order = 1)] [Range(1,100)]
        public int TmaPeriod { get => _tmaPeriod; set { _tmaPeriod = value; RecalculateValues(); } }
        [Display(Name = "ATR Periode (Bänder)",    GroupName = "1. TMA Bänder", Order = 2)] [Range(1,500)]
        public int AtrPeriod { get => _atrPeriod; set { _atrPeriod = value; RecalculateValues(); } }
        [Display(Name = "ATR Mult Outer",          GroupName = "1. TMA Bänder", Order = 3)]
        public float AtrMultOuter { get => _atrMultOuter; set { _atrMultOuter = value; RecalculateValues(); } }
        [Display(Name = "ATR Mult Inner",          GroupName = "1. TMA Bänder", Order = 4)]
        public float AtrMultInner { get => _atrMultInner; set { _atrMultInner = value; RecalculateValues(); } }
        [Display(Name = "Bänder anzeigen",         GroupName = "1. TMA Bänder", Order = 5)]
        public bool ShowBands { get => _showBands; set { _showBands = value; RedrawChart(); } }
        [Display(Name = "Reversal Zones anzeigen", GroupName = "1. TMA Bänder", Order = 6)]
        public bool ShowZones { get => _showZones; set { _showZones = value; RedrawChart(); } }
        [Display(Name = "Untere Zone Farbe",       GroupName = "1. TMA Bänder", Order = 7)]
        public Color BullZoneCol { get => _bullZoneCol; set { _bullZoneCol = value; RedrawChart(); } }
        [Display(Name = "Obere Zone Farbe",        GroupName = "1. TMA Bänder", Order = 8)]
        public Color BearZoneCol { get => _bearZoneCol; set { _bearZoneCol = value; RedrawChart(); } }

        // ════════════════════════════════════════════════════
        //  ATR TRAIL SETTINGS
        // ════════════════════════════════════════════════════

        private int   _trailPeriod = 14;
        private float _trailMult   = 3.0f;
        private bool  _showTrail   = true;
        private bool  _showSignals = true;
        private Color _trailUpCol  = Color.Lime;
        private Color _trailDnCol  = Color.Red;
        private Color _signalUpCol = Color.Lime;
        private Color _signalDnCol = Color.Red;

        [Display(Name = "ATR Trail Periode",       GroupName = "2. ATR Trail",  Order = 1)] [Range(1,100)]
        public int TrailPeriod { get => _trailPeriod; set { _trailPeriod = value; RecalculateValues(); } }
        [Display(Name = "ATR Trail Multiplier",    GroupName = "2. ATR Trail",  Order = 2)]
        public float TrailMult { get => _trailMult; set { _trailMult = value; RecalculateValues(); } }
        [Display(Name = "Trail anzeigen",          GroupName = "2. ATR Trail",  Order = 3)]
        public bool ShowTrail { get => _showTrail; set { _showTrail = value; RedrawChart(); } }
        [Display(Name = "Trend-Shift Signale",     GroupName = "2. ATR Trail",  Order = 4)]
        public bool ShowSignals { get => _showSignals; set { _showSignals = value; RecalculateValues(); } }
        [Display(Name = "Trail Bullish Farbe",     GroupName = "2. ATR Trail",  Order = 5)]
        public Color TrailUpCol { get => _trailUpCol; set { _trailUpCol = value; RedrawChart(); } }
        [Display(Name = "Trail Bearish Farbe",     GroupName = "2. ATR Trail",  Order = 6)]
        public Color TrailDnCol { get => _trailDnCol; set { _trailDnCol = value; RedrawChart(); } }
        [Display(Name = "Signal Up Farbe",         GroupName = "2. ATR Trail",  Order = 7)]
        public Color SignalUpCol { get => _signalUpCol; set { _signalUpCol = value; RedrawChart(); } }
        [Display(Name = "Signal Down Farbe",       GroupName = "2. ATR Trail",  Order = 8)]
        public Color SignalDnCol { get => _signalDnCol; set { _signalDnCol = value; RedrawChart(); } }

        // ════════════════════════════════════════════════════
        //  S/R LEVELS SETTINGS
        // ════════════════════════════════════════════════════

        private bool  _showLevels   = true;
        private int   _maxLevels    = 8;
        private int   _levelWidth   = 1;
        private bool  _extendRight  = true;
        private bool  _showLvlLabels = true;
        private Color _colorAbove   = Color.Red;
        private Color _colorMiddle  = Color.White;
        private Color _colorBelow   = Color.Lime;

        [Display(Name = "S/R Levels anzeigen",     GroupName = "3. S/R Levels", Order = 1)]
        public bool ShowLevels { get => _showLevels; set { _showLevels = value; RecalculateValues(); } }
        [Display(Name = "Max Levels",              GroupName = "3. S/R Levels", Order = 2)] [Range(1,21)]
        public int MaxLevels { get => _maxLevels; set { _maxLevels = value; RecalculateValues(); } }
        [Display(Name = "Liniendicke",             GroupName = "3. S/R Levels", Order = 3)] [Range(1,4)]
        public int LevelWidth { get => _levelWidth; set { _levelWidth = value; RedrawChart(); } }
        [Display(Name = "Nach rechts verlängern",  GroupName = "3. S/R Levels", Order = 4)]
        public bool ExtendRight { get => _extendRight; set { _extendRight = value; RedrawChart(); } }
        [Display(Name = "Labels anzeigen",         GroupName = "3. S/R Levels", Order = 5)]
        public bool ShowLvlLabels { get => _showLvlLabels; set { _showLvlLabels = value; RedrawChart(); } }
        [Display(Name = "Resistance Farbe",        GroupName = "3. S/R Levels", Order = 6)]
        public Color ColorAbove { get => _colorAbove; set { _colorAbove = value; RedrawChart(); } }
        [Display(Name = "Middle Farbe",            GroupName = "3. S/R Levels", Order = 7)]
        public Color ColorMiddle { get => _colorMiddle; set { _colorMiddle = value; RedrawChart(); } }
        [Display(Name = "Support Farbe",           GroupName = "3. S/R Levels", Order = 8)]
        public Color ColorBelow { get => _colorBelow; set { _colorBelow = value; RedrawChart(); } }

        // ════════════════════════════════════════════════════
        //  INTERNE TYPEN
        // ════════════════════════════════════════════════════

        private class SRLevel
        {
            public int     StartBar;
            public decimal Price;
            public Color   Col;
            public string  Label;
        }

        private class FlipSignal
        {
            public int  Bar;
            public bool IsUp;
        }

        // ════════════════════════════════════════════════════
        //  STATE
        // ════════════════════════════════════════════════════

        // TMA Arrays
        private decimal[] _wma, _tma, _atrBand;
        private decimal[] _outerUp, _outerDn, _innerUp, _innerDn;

        // ATR Trail Arrays
        private decimal[] _trailAtr, _trail;
        private int[]     _trend;   // 1 = up, -1 = down

        // S/R Levels
        private readonly List<decimal>   _levelPrices = new List<decimal>();
        private readonly List<SRLevel>   _srLevels    = new List<SRLevel>();
        private readonly List<FlipSignal> _flips       = new List<FlipSignal>();

        // ════════════════════════════════════════════════════
        //  CONSTRUCTOR
        // ════════════════════════════════════════════════════

        public TMAShift() : base(true)
        {
            EnableCustomDrawing = true;
            DenyToChangePanel   = true;
            SubscribeToDrawingEvents(DrawingLayouts.Historical);

            DataSeries[0] = new ValueDataSeries("_dummy")
                { IsHidden = true, ShowZeroValue = false };
        }

        // ════════════════════════════════════════════════════
        //  OnCalculate
        // ════════════════════════════════════════════════════

        protected override void OnCalculate(int bar, decimal value)
        {
            if (bar == 0)
            {
                int sz = CurrentBar + 200;
                _wma      = new decimal[sz];
                _tma      = new decimal[sz];
                _atrBand  = new decimal[sz];
                _outerUp  = new decimal[sz]; _outerDn = new decimal[sz];
                _innerUp  = new decimal[sz]; _innerDn = new decimal[sz];
                _trailAtr = new decimal[sz];
                _trail    = new decimal[sz];
                _trend    = new int[sz];
                _levelPrices.Clear();
                _srLevels.Clear();
                _flips.Clear();
                return;
            }

            // Resize if needed
            if (bar >= _wma.Length)
            {
                int ns = bar + 200;
                Array.Resize(ref _wma,      ns); Array.Resize(ref _tma,      ns);
                Array.Resize(ref _atrBand,  ns);
                Array.Resize(ref _outerUp,  ns); Array.Resize(ref _outerDn,  ns);
                Array.Resize(ref _innerUp,  ns); Array.Resize(ref _innerDn,  ns);
                Array.Resize(ref _trailAtr, ns); Array.Resize(ref _trail,    ns);
                Array.Resize(ref _trend,    ns);
            }

            decimal close = GetCandle(bar).Close;
            decimal high  = GetCandle(bar).High;
            decimal low   = GetCandle(bar).Low;

            // ── WMA ───────────────────────────────────────────────────────
            // WMA(src, n): weights = n, n-1, ..., 1
            if (bar >= _tmaPeriod - 1)
            {
                decimal wSum = 0, wTot = 0;
                for (int i = 0; i < _tmaPeriod; i++)
                {
                    int w = _tmaPeriod - i;
                    wSum += GetCandle(bar - i).Close * w;
                    wTot += w;
                }
                _wma[bar] = wSum / wTot;
            }
            else
                _wma[bar] = close;

            // ── TMA = SMA(WMA, 2) ─────────────────────────────────────────
            _tma[bar] = bar > 0 ? (_wma[bar] + _wma[bar - 1]) / 2m : _wma[bar];

            // ── ATR für Bänder (Wilder) ───────────────────────────────────
            decimal prevClose = bar > 0 ? GetCandle(bar - 1).Close : close;
            decimal tr  = Math.Max(high - low,
                          Math.Max(Math.Abs(high - prevClose),
                                   Math.Abs(low  - prevClose)));

            if (bar < _atrPeriod)
            {
                decimal s = 0; for (int i = 1; i <= bar; i++) {
                    var c = GetCandle(i); var p = GetCandle(i-1);
                    s += Math.Max(c.High-c.Low, Math.Max(Math.Abs(c.High-p.Close), Math.Abs(c.Low-p.Close)));
                }
                _atrBand[bar] = bar > 0 ? s / bar : tr;
            }
            else
                _atrBand[bar] = (_atrBand[bar - 1] * (_atrPeriod - 1) + tr) / _atrPeriod;

            decimal atr = _atrBand[bar];
            _outerUp[bar] = _tma[bar] + atr * (decimal)_atrMultOuter;
            _outerDn[bar] = _tma[bar] - atr * (decimal)_atrMultOuter;
            _innerUp[bar] = _tma[bar] + atr * (decimal)_atrMultInner;
            _innerDn[bar] = _tma[bar] - atr * (decimal)_atrMultInner;

            // ── ATR Trail ─────────────────────────────────────────────────
            decimal trailAtr;
            if (bar < _trailPeriod)
            {
                decimal s = 0; for (int i = 1; i <= bar; i++) {
                    var c = GetCandle(i); var p = GetCandle(i-1);
                    s += Math.Max(c.High-c.Low, Math.Max(Math.Abs(c.High-p.Close), Math.Abs(c.Low-p.Close)));
                }
                trailAtr = bar > 0 ? s / bar * (decimal)_trailMult : tr * (decimal)_trailMult;
            }
            else
                trailAtr = (_trailAtr[bar - 1] * (_trailPeriod - 1) +
                            Math.Max(high - low, Math.Max(Math.Abs(high - prevClose),
                                     Math.Abs(low - prevClose)))) / _trailPeriod * (decimal)_trailMult;

            _trailAtr[bar] = trailAtr;

            // Trail Stop Logik (Pine: Chandelier)
            if (bar == 0)
            {
                _trail[bar] = close + trailAtr;
                _trend[bar] = -1;
            }
            else
            {
                decimal prevTrail = _trail[bar - 1];
                int     prevTrend = _trend[bar - 1];
                decimal prevC     = GetCandle(bar - 1).Close;

                if (close > prevTrail && prevC > prevTrail)
                {
                    _trail[bar] = Math.Max(prevTrail, close - trailAtr);
                    _trend[bar] = 1;
                }
                else if (close < prevTrail && prevC < prevTrail)
                {
                    _trail[bar] = Math.Min(prevTrail, close + trailAtr);
                    _trend[bar] = -1;
                }
                else if (close > prevTrail)
                {
                    _trail[bar] = close - trailAtr;
                    _trend[bar] = 1;
                }
                else
                {
                    _trail[bar] = close + trailAtr;
                    _trend[bar] = -1;
                }

                // ── Flip-Erkennung ────────────────────────────────────────
                bool flipUp   = _trend[bar] ==  1 && prevTrend == -1;
                bool flipDown = _trend[bar] == -1 && prevTrend ==  1;

                if (flipUp || flipDown)
                {
                    _flips.Add(new FlipSignal { Bar = bar, IsUp = flipUp });

                    // S/R Levels aus Trail-Werten beim Flip
                    if (_showLevels)
                    {
                        AddLevel(prevTrail, close);
                        AddLevel(_trail[bar], close);
                        RebuildSRLevels(close);
                    }
                }
            }
        }

        // ════════════════════════════════════════════════════
        //  S/R Level Logik
        // ════════════════════════════════════════════════════

        private void AddLevel(decimal price, decimal currentClose)
        {
            decimal tol = price * 0.0001m;
            foreach (var p in _levelPrices)
                if (Math.Abs(p - price) < tol) return;  // Duplikat

            _levelPrices.Add(price);
            _levelPrices.Sort();

            // Trim auf MaxLevels: entferne jeweils das am weitesten entfernte
            while (_levelPrices.Count > _maxLevels)
            {
                decimal distBot = Math.Abs(_levelPrices[0] - currentClose);
                decimal distTop = Math.Abs(_levelPrices[_levelPrices.Count - 1] - currentClose);
                if (distBot >= distTop)
                    _levelPrices.RemoveAt(0);
                else
                    _levelPrices.RemoveAt(_levelPrices.Count - 1);
            }
        }

        private void RebuildSRLevels(decimal currentClose)
        {
            _srLevels.Clear();
            int total = _levelPrices.Count;
            if (total == 0) return;

            int half = total / 2;
            for (int i = 0; i < total; i++)
            {
                Color col;
                string lbl;
                if (i > half)       { col = _colorAbove; lbl = $"R{total - i}"; }
                else if (i < half)  { col = _colorBelow; lbl = $"S{i + 1}"; }
                else                { col = _colorMiddle; lbl = "MID"; }

                _srLevels.Add(new SRLevel
                {
                    StartBar = CurrentBar,
                    Price    = _levelPrices[i],
                    Col      = col,
                    Label    = lbl,
                });
            }
        }

        // ════════════════════════════════════════════════════
        //  OnRender
        // ════════════════════════════════════════════════════

        protected override void OnRender(RenderContext context, DrawingLayouts layout)
        {
            if (ChartInfo is null || _tma is null) return;
            if (layout != DrawingLayouts.Historical) return;

            var region   = ChartInfo.Region;
            int startBar = Math.Max(1, CurrentBar - 2000);

            // ── TMA Bänder + Fills ────────────────────────────────────────
            for (int bar = startBar; bar <= CurrentBar; bar++)
            {
                if (bar >= _tma.Length || _tma[bar] == 0) continue;

                int x1 = ChartInfo.GetXByBar(bar - 1);
                int x2 = ChartInfo.GetXByBar(bar);
                if (x2 < region.Left || x1 > region.Right) continue;

                if (_showBands)
                {
                    // Outer bands
                    DrawLine(context, x1, x2, _outerUp[bar-1], _outerUp[bar], Color.FromArgb(160, 130, 0, 200), 2);
                    DrawLine(context, x1, x2, _outerDn[bar-1], _outerDn[bar], Color.FromArgb(160, 130, 0, 200), 2);
                    // Inner bands
                    DrawLine(context, x1, x2, _innerUp[bar-1], _innerUp[bar], Color.FromArgb(100, 60, 180, 60), 1);
                    DrawLine(context, x1, x2, _innerDn[bar-1], _innerDn[bar], Color.FromArgb(100, 180, 60, 60), 1);
                    // TMA midline
                    DrawLine(context, x1, x2, _tma[bar-1], _tma[bar], Color.FromArgb(160, 100, 0, 60), 2);
                }

                if (_showZones && bar < _outerUp.Length && _outerUp[bar] > 0)
                {
                    // Upper zone (inner→outer)
                    DrawFill(context, x1, x2, _innerUp[bar-1], _innerUp[bar],
                                              _outerUp[bar-1], _outerUp[bar], _bearZoneCol);
                    // Lower zone (inner→outer)
                    DrawFill(context, x1, x2, _innerDn[bar-1], _innerDn[bar],
                                              _outerDn[bar-1], _outerDn[bar], _bullZoneCol);
                }

                // ATR Trail
                if (_showTrail && _trail[bar] > 0 && _trail[bar-1] > 0)
                {
                    Color tc = _trend[bar] == 1 ? _trailUpCol : _trailDnCol;
                    DrawLine(context, x1, x2, _trail[bar-1], _trail[bar], tc, 2);
                }
            }

            // ── Trend-Shift Signale ───────────────────────────────────────
            if (_showSignals)
            {
                var font = new RenderFont("Arial", 9);
                foreach (var f in _flips)
                {
                    int x = ChartInfo.GetXByBar(f.Bar);
                    if (x < region.Left || x > region.Right) continue;

                    if (f.Bar >= _trail.Length) continue;
                    var candle = GetCandle(f.Bar);

                    if (f.IsUp)
                    {
                        int y = ChartInfo.GetYByPrice(candle.Low, false) + 4;
                        context.DrawString("▲ Trend Shift", font, _signalUpCol, x - 30, y);
                        context.FillEllipse(_signalUpCol,
                            new Rectangle(x - 5, y + 14, 10, 10));
                    }
                    else
                    {
                        int y = ChartInfo.GetYByPrice(candle.High, false) - 22;
                        context.DrawString("▼ Trend Shift", font, _signalDnCol, x - 30, y);
                        context.FillEllipse(_signalDnCol,
                            new Rectangle(x - 5, y - 12, 10, 10));
                    }
                }
            }

            // ── S/R Levels ────────────────────────────────────────────────
            if (_showLevels && _srLevels.Count > 0)
            {
                var font = new RenderFont("Arial", 8);

                foreach (var lvl in _srLevels)
                {
                    int xStart = ChartInfo.GetXByBar(lvl.StartBar);
                    int xEnd   = _extendRight
                        ? ChartInfo.GetXByBar(CurrentBar + 5)
                        : region.Right;

                    int y = ChartInfo.GetYByPrice(lvl.Price, false);
                    if (y < region.Top || y > region.Bottom) continue;

                    int xs = Math.Max(xStart, region.Left);
                    int xe = Math.Min(xEnd, region.Right);

                    var pen = new RenderPen(Color.FromArgb(180, lvl.Col.R, lvl.Col.G, lvl.Col.B),
                                           _levelWidth)
                    {
                        DashStyle = System.Drawing.Drawing2D.DashStyle.Dash
                    };
                    context.DrawLine(pen, xs, y, xe, y);

                    if (_showLvlLabels)
                    {
                        string lbl = $"{lvl.Label}  {Math.Round(lvl.Price, 2):F2}";
                        var    sz  = context.MeasureString(lbl, font);
                        context.DrawString(lbl, font,
                            Color.FromArgb(200, lvl.Col.R, lvl.Col.G, lvl.Col.B),
                            xe + 3, y - (int)(sz.Height / 2));
                    }
                }
            }

            // ── Signatur ──────────────────────────────────────────────────
            try
            {
                var sig = ChartInfo.ChartContainer.Region;
                context.DrawString(
                    "©  Copyright Created by PAIMEI 2026  |  TMA Trend Shift + Levels  v1.0",
                    new RenderFont("Arial", 9), Color.FromArgb(140, 255, 255, 255),
                    sig.Left + 7, sig.Bottom - 95);
            }
            catch
            {
                context.DrawString(
                    "©  Copyright Created by PAIMEI 2026  |  TMA Trend Shift + Levels  v1.0",
                    new RenderFont("Arial", 9), Color.FromArgb(140, 255, 255, 255),
                    region.Left + 7, region.Bottom - 20);
            }
        }

        // ════════════════════════════════════════════════════
        //  Render Helfer
        // ════════════════════════════════════════════════════

        private void DrawLine(RenderContext ctx, int x1, int x2,
                              decimal p1, decimal p2, Color col, int width)
        {
            if (p1 == 0 || p2 == 0) return;
            int y1 = ChartInfo.GetYByPrice(p1, false);
            int y2 = ChartInfo.GetYByPrice(p2, false);
            ctx.DrawLine(new RenderPen(col, width), x1, y1, x2, y2);
        }

        private void DrawFill(RenderContext ctx, int x1, int x2,
                              decimal a1, decimal a2, decimal b1, decimal b2, Color col)
        {
            if (a1 == 0 || a2 == 0 || b1 == 0 || b2 == 0) return;
            int ya1 = ChartInfo.GetYByPrice(a1, false);
            int ya2 = ChartInfo.GetYByPrice(a2, false);
            int yb1 = ChartInfo.GetYByPrice(b1, false);
            int yb2 = ChartInfo.GetYByPrice(b2, false);
            ctx.FillPolygon(col, new[] {
                new Point(x1, ya1), new Point(x2, ya2),
                new Point(x2, yb2), new Point(x1, yb1)
            });
        }
    }
}
