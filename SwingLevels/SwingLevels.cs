// ============================================================
//  Swing Levels — ATAS Indikator
//  Port von Pine Script v6 (© gambcl)
//  Repliziert den NinjaTrader Swing Indikator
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
    [DisplayName("Swing Levels")]
    [Description("Swing High / Swing Low Levels nach NinjaTrader-Stil")]
    [Category("PaiMei")]
    public class SwingLevels : Indicator
    {
        // ════════════════════════════════════════════════════
        //  SETTINGS
        // ════════════════════════════════════════════════════

        private int   _length        = 5;
        private Color _highColor     = Color.Cyan;
        private Color _lowColor      = Color.Yellow;
        private int   _dotSize       = 4;
        private bool  _showHighs     = true;
        private bool  _showLows      = true;
        private bool  _extendLines   = true;

        [Display(Name = "Length",                GroupName = "Settings", Order = 1)] [Range(1, 100)]
        public int Length { get => _length; set { _length = Math.Max(1, value); RecalculateValues(); } }

        [Display(Name = "Swing High anzeigen",   GroupName = "Settings", Order = 2)]
        public bool ShowHighs { get => _showHighs; set { _showHighs = value; RecalculateValues(); } }

        [Display(Name = "Swing Low anzeigen",    GroupName = "Settings", Order = 3)]
        public bool ShowLows { get => _showLows; set { _showLows = value; RecalculateValues(); } }

        [Display(Name = "Linie verlängern",      GroupName = "Settings", Order = 4)]
        public bool ExtendLines { get => _extendLines; set { _extendLines = value; RedrawChart(); } }

        [Display(Name = "Swing High Farbe",      GroupName = "Colors",   Order = 1)]
        public Color HighColor { get => _highColor; set { _highColor = value; RedrawChart(); } }

        [Display(Name = "Swing Low Farbe",       GroupName = "Colors",   Order = 2)]
        public Color LowColor { get => _lowColor; set { _lowColor = value; RedrawChart(); } }

        [Display(Name = "Punkt-Größe (px)",      GroupName = "Colors",   Order = 3)] [Range(2, 12)]
        public int DotSize { get => _dotSize; set { _dotSize = value; RedrawChart(); } }

        // ════════════════════════════════════════════════════
        //  INTERNER TYP
        // ════════════════════════════════════════════════════

        private class SwingPoint
        {
            public int     Bar;       // Bar des Pivot-Punkts
            public decimal Price;     // Preis des Pivot
            public bool    IsHigh;    // true = High, false = Low
            public int     EndBar;    // -1 = noch aktiv (bis Kreuzung)
        }

        // ════════════════════════════════════════════════════
        //  STATE
        // ════════════════════════════════════════════════════

        private readonly List<SwingPoint> _swings = new List<SwingPoint>();

        // ════════════════════════════════════════════════════
        //  CONSTRUCTOR
        // ════════════════════════════════════════════════════

        public SwingLevels() : base(true)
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
            if (bar == 0) { _swings.Clear(); return; }
            if (bar < _length * 2 + 1) return;

            // Pivot-Bar liegt _length Bars vor aktuellem Bar
            int pivotBar = bar - _length;

            // ── Swing High ────────────────────────────────────────────────
            if (_showHighs)
            {
                decimal pivotHigh = GetCandle(pivotBar).High;
                bool    isHigh    = true;

                for (int i = pivotBar - _length; i <= pivotBar + _length; i++)
                {
                    if (i == pivotBar) continue;
                    if (i < 0 || i >= CurrentBar) continue;
                    if (GetCandle(i).High >= pivotHigh) { isHigh = false; break; }
                }

                if (isHigh)
                {
                    // Prüfen ob dieser Pivot schon existiert
                    bool exists = false;
                    foreach (var s in _swings)
                        if (s.IsHigh && s.Bar == pivotBar) { exists = true; break; }

                    if (!exists)
                        _swings.Add(new SwingPoint
                            { Bar = pivotBar, Price = pivotHigh, IsHigh = true, EndBar = -1 });
                }
            }

            // ── Swing Low ─────────────────────────────────────────────────
            if (_showLows)
            {
                decimal pivotLow = GetCandle(pivotBar).Low;
                bool    isLow    = true;

                for (int i = pivotBar - _length; i <= pivotBar + _length; i++)
                {
                    if (i == pivotBar) continue;
                    if (i < 0 || i >= CurrentBar) continue;
                    if (GetCandle(i).Low <= pivotLow) { isLow = false; break; }
                }

                if (isLow)
                {
                    bool exists = false;
                    foreach (var s in _swings)
                        if (!s.IsHigh && s.Bar == pivotBar) { exists = true; break; }

                    if (!exists)
                        _swings.Add(new SwingPoint
                            { Bar = pivotBar, Price = pivotLow, IsHigh = false, EndBar = -1 });
                }
            }

            // ── Kreuzungs-Check: aktive Swings beenden ────────────────────
            var candle = GetCandle(bar);
            foreach (var s in _swings)
            {
                if (s.EndBar >= 0) continue;  // bereits beendet
                if (bar <= s.Bar) continue;

                if (s.IsHigh && candle.High > s.Price)
                    s.EndBar = bar;
                else if (!s.IsHigh && candle.Low < s.Price)
                    s.EndBar = bar;
            }
        }

        // ════════════════════════════════════════════════════
        //  OnRender
        // ════════════════════════════════════════════════════

        protected override void OnRender(RenderContext context, DrawingLayouts layout)
        {
            if (ChartInfo is null || _swings.Count == 0) return;
            if (layout != DrawingLayouts.Historical) return;

            var region = ChartInfo.Region;

            foreach (var s in _swings)
            {
                int xStart = ChartInfo.GetXByBar(s.Bar);

                // Endpunkt: Kreuzung oder aktueller Bar (+ Verlängerung)
                int xEnd = s.EndBar >= 0
                    ? ChartInfo.GetXByBar(s.EndBar)
                    : (_extendLines
                        ? ChartInfo.GetXByBar(CurrentBar + 3)
                        : ChartInfo.GetXByBar(CurrentBar));

                if (xStart > region.Right || xEnd < region.Left) continue;

                int y   = ChartInfo.GetYByPrice(s.Price, false);
                if (y < region.Top || y > region.Bottom) continue;

                Color col = s.IsHigh ? _highColor : _lowColor;
                int   xs  = Math.Max(xStart, region.Left);
                int   xe  = Math.Min(xEnd,   region.Right);

                // Horizontale Linie (gestrichelt)
                var pen = new RenderPen(Color.FromArgb(180, col.R, col.G, col.B), 1)
                {
                    DashStyle = System.Drawing.Drawing2D.DashStyle.Dot
                };
                context.DrawLine(pen, xs, y, xe, y);

                // Pivot-Punkt als gefüllter Kreis
                int r = _dotSize;
                context.FillEllipse(col, new Rectangle(xStart - r, y - r, r * 2, r * 2));
            }

            // ── Signatur ──────────────────────────────────────────────────
            try
            {
                var sig = ChartInfo.ChartContainer.Region;
                context.DrawString(
                    "©  Copyright Created by PAIMEI 2026  |  Swing Levels  v1.0",
                    new RenderFont("Arial", 9), Color.FromArgb(140, 255, 255, 255),
                    sig.Left + 7, sig.Bottom - 95);
            }
            catch
            {
                context.DrawString(
                    "©  Copyright Created by PAIMEI 2026  |  Swing Levels  v1.0",
                    new RenderFont("Arial", 9), Color.FromArgb(140, 255, 255, 255),
                    region.Left + 7, region.Bottom - 20);
            }
        }
    }
}
