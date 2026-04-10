// ============================================================
//  Market Metrics — ATAS Indikator
//  Port von Pine Script v6 (© gambcl)
//  Zeigt ATR und ADX als kompakte Tabelle im Chart
//
//  Version : 1.0
//  Autor   : PaiMei / Claude
// ============================================================

using System;
using System.ComponentModel;
using System.ComponentModel.DataAnnotations;
using System.Drawing;
using ATAS.Indicators;
using OFT.Rendering.Context;
using OFT.Rendering.Settings;
using OFT.Rendering.Tools;

namespace ATAS.Indicators.Custom
{
    [DisplayName("Market Metrics")]
    [Description("ATR Volatilität + ADX Trend als kompakte Tabelle")]
    [Category("PaiMei")]
    public class MarketMetrics : Indicator
    {
        // ════════════════════════════════════════════════════
        //  POSITION ENUM
        // ════════════════════════════════════════════════════

        public enum TablePosition
        {
            TopLeft, TopCenter, TopRight,
            MiddleLeft, MiddleCenter, MiddleRight,
            BottomLeft, BottomCenter, BottomRight
        }

        // ════════════════════════════════════════════════════
        //  ATR SETTINGS
        // ════════════════════════════════════════════════════

        private bool _showAtr        = true;
        private int  _atrLength      = 14;
        private int  _atrRefBars     = 1;

        // ATR Volatility Thresholds
        private bool    _atrShowWarnings  = true;
        private float   _atrLowThresh     = 10f;
        private float   _atrHighThresh    = 30f;
        private float   _atrExtremeThresh = 50f;
        private Color   _atrNormalText    = Color.White;
        private Color   _atrLowText       = Color.Gray;
        private Color   _atrHighText      = Color.Red;
        private Color   _atrHighBg        = Color.Yellow;
        private Color   _atrExtremeText   = Color.Yellow;
        private Color   _atrExtremeBg     = Color.Red;

        [Display(Name = "ATR anzeigen",              GroupName = "1. ATR",              Order = 1)]
        public bool ShowAtr { get => _showAtr; set { _showAtr = value; RedrawChart(); } }
        [Display(Name = "ATR Periode",               GroupName = "1. ATR",              Order = 2)] [Range(1,100)]
        public int AtrLength { get => _atrLength; set { _atrLength = value; RecalculateValues(); } }
        [Display(Name = "Reference Bars Back",       GroupName = "1. ATR",              Order = 3)] [Range(0,10)]
        public int AtrRefBars { get => _atrRefBars; set { _atrRefBars = value; RecalculateValues(); } }

        [Display(Name = "Volatilitäts-Warnungen",    GroupName = "2. ATR Schwellwerte", Order = 1)]
        public bool AtrShowWarnings { get => _atrShowWarnings; set { _atrShowWarnings = value; RedrawChart(); } }
        [Display(Name = "Schwelle Niedrig",          GroupName = "2. ATR Schwellwerte", Order = 2)]
        public float AtrLowThresh { get => _atrLowThresh; set { _atrLowThresh = value; RedrawChart(); } }
        [Display(Name = "Schwelle Hoch",             GroupName = "2. ATR Schwellwerte", Order = 3)]
        public float AtrHighThresh { get => _atrHighThresh; set { _atrHighThresh = value; RedrawChart(); } }
        [Display(Name = "Schwelle Extrem",           GroupName = "2. ATR Schwellwerte", Order = 4)]
        public float AtrExtremeThresh { get => _atrExtremeThresh; set { _atrExtremeThresh = value; RedrawChart(); } }

        [Display(Name = "Farbe Normal",              GroupName = "3. ATR Farben",       Order = 1)]
        public Color AtrNormalText { get => _atrNormalText; set { _atrNormalText = value; RedrawChart(); } }
        [Display(Name = "Farbe Niedrig",             GroupName = "3. ATR Farben",       Order = 2)]
        public Color AtrLowText { get => _atrLowText; set { _atrLowText = value; RedrawChart(); } }
        [Display(Name = "Farbe Hoch (Text)",         GroupName = "3. ATR Farben",       Order = 3)]
        public Color AtrHighText { get => _atrHighText; set { _atrHighText = value; RedrawChart(); } }
        [Display(Name = "Farbe Hoch (Hintergrund)",  GroupName = "3. ATR Farben",       Order = 4)]
        public Color AtrHighBg { get => _atrHighBg; set { _atrHighBg = value; RedrawChart(); } }
        [Display(Name = "Farbe Extrem (Text)",       GroupName = "3. ATR Farben",       Order = 5)]
        public Color AtrExtremeText { get => _atrExtremeText; set { _atrExtremeText = value; RedrawChart(); } }
        [Display(Name = "Farbe Extrem (Hintergrund)",GroupName = "3. ATR Farben",       Order = 6)]
        public Color AtrExtremeBg { get => _atrExtremeBg; set { _atrExtremeBg = value; RedrawChart(); } }

        // ════════════════════════════════════════════════════
        //  ADX SETTINGS
        // ════════════════════════════════════════════════════

        private bool  _showAdx          = true;
        private int   _adxLength        = 14;
        private int   _adxSmoothing     = 14;
        private int   _adxRefBars       = 1;

        private bool  _adxShowWarnings  = true;
        private float _adxTrendThresh   = 20f;
        private float _adxStrongThresh  = 50f;
        private Color _adxNormalText    = Color.White;
        private Color _adxTrendText     = Color.White;
        private Color _adxTrendBg       = Color.FromArgb(0x4a, 0x14, 0x8c);
        private Color _adxStrongText    = Color.White;
        private Color _adxStrongBg      = Color.FromArgb(0x9c, 0x27, 0xb0);

        [Display(Name = "ADX anzeigen",              GroupName = "4. ADX",              Order = 1)]
        public bool ShowAdx { get => _showAdx; set { _showAdx = value; RedrawChart(); } }
        [Display(Name = "ADX Periode",               GroupName = "4. ADX",              Order = 2)] [Range(1,100)]
        public int AdxLength { get => _adxLength; set { _adxLength = value; RecalculateValues(); } }
        [Display(Name = "ADX Smoothing",             GroupName = "4. ADX",              Order = 3)] [Range(1,100)]
        public int AdxSmoothing { get => _adxSmoothing; set { _adxSmoothing = value; RecalculateValues(); } }
        [Display(Name = "Reference Bars Back",       GroupName = "4. ADX",              Order = 4)] [Range(0,10)]
        public int AdxRefBars { get => _adxRefBars; set { _adxRefBars = value; RecalculateValues(); } }

        [Display(Name = "Trend-Warnungen",           GroupName = "5. ADX Schwellwerte", Order = 1)]
        public bool AdxShowWarnings { get => _adxShowWarnings; set { _adxShowWarnings = value; RedrawChart(); } }
        [Display(Name = "Schwelle Trend",            GroupName = "5. ADX Schwellwerte", Order = 2)]
        public float AdxTrendThresh { get => _adxTrendThresh; set { _adxTrendThresh = value; RedrawChart(); } }
        [Display(Name = "Schwelle Starker Trend",    GroupName = "5. ADX Schwellwerte", Order = 3)]
        public float AdxStrongThresh { get => _adxStrongThresh; set { _adxStrongThresh = value; RedrawChart(); } }

        [Display(Name = "Farbe Normal",              GroupName = "6. ADX Farben",       Order = 1)]
        public Color AdxNormalText { get => _adxNormalText; set { _adxNormalText = value; RedrawChart(); } }
        [Display(Name = "Farbe Trend (Text)",        GroupName = "6. ADX Farben",       Order = 2)]
        public Color AdxTrendText { get => _adxTrendText; set { _adxTrendText = value; RedrawChart(); } }
        [Display(Name = "Farbe Trend (Hintergrund)", GroupName = "6. ADX Farben",       Order = 3)]
        public Color AdxTrendBg { get => _adxTrendBg; set { _adxTrendBg = value; RedrawChart(); } }
        [Display(Name = "Farbe Stark (Text)",        GroupName = "6. ADX Farben",       Order = 4)]
        public Color AdxStrongText { get => _adxStrongText; set { _adxStrongText = value; RedrawChart(); } }
        [Display(Name = "Farbe Stark (Hintergrund)", GroupName = "6. ADX Farben",       Order = 5)]
        public Color AdxStrongBg { get => _adxStrongBg; set { _adxStrongBg = value; RedrawChart(); } }

        // ════════════════════════════════════════════════════
        //  DISPLAY SETTINGS
        // ════════════════════════════════════════════════════

        private TablePosition _position   = TablePosition.TopRight;
        private float         _fontSize   = 10f;
        private Color         _borderCol  = Color.FromArgb(60, 255, 255, 255);

        [Display(Name = "Position",                  GroupName = "7. Anzeige",          Order = 1)]
        public TablePosition Position { get => _position; set { _position = value; RedrawChart(); } }
        [Display(Name = "Schriftgröße",              GroupName = "7. Anzeige",          Order = 2)] [Range(7f,16f)]
        public float FontSize { get => _fontSize; set { _fontSize = value; RedrawChart(); } }
        [Display(Name = "Rahmen-Farbe",              GroupName = "7. Anzeige",          Order = 3)]
        public Color BorderCol { get => _borderCol; set { _borderCol = value; RedrawChart(); } }

        // ════════════════════════════════════════════════════
        //  INTERNAL CALCULATION SERIES
        // ════════════════════════════════════════════════════

        private readonly ValueDataSeries _atrSeries = new ValueDataSeries("_atr") { IsHidden = true };
        private readonly ValueDataSeries _adxSeries = new ValueDataSeries("_adx") { IsHidden = true };
        private readonly ValueDataSeries _dmPlus    = new ValueDataSeries("_dm+") { IsHidden = true };
        private readonly ValueDataSeries _dmMinus   = new ValueDataSeries("_dm-") { IsHidden = true };
        private readonly ValueDataSeries _trSeries  = new ValueDataSeries("_tr")  { IsHidden = true };

        // ════════════════════════════════════════════════════
        //  CONSTRUCTOR
        // ════════════════════════════════════════════════════

        public MarketMetrics() : base(true)
        {
            EnableCustomDrawing = true;
            DenyToChangePanel   = true;
            SubscribeToDrawingEvents(DrawingLayouts.Historical);

            DataSeries[0] = new ValueDataSeries("_dummy") { IsHidden = true, ShowZeroValue = false };
        }

        // ════════════════════════════════════════════════════
        //  OnCalculate
        // ════════════════════════════════════════════════════

        protected override void OnCalculate(int bar, decimal value)
        {
            if (bar == 0) return;

            var curr = GetCandle(bar);
            var prev = GetCandle(bar - 1);

            // ── ATR (Wilder) ──────────────────────────────────────────────
            decimal tr = Math.Max(curr.High - curr.Low,
                         Math.Max(Math.Abs(curr.High - prev.Close),
                                  Math.Abs(curr.Low  - prev.Close)));
            _trSeries[bar] = tr;

            if (bar < _atrLength)
            {
                decimal sum = 0;
                for (int i = 1; i <= bar; i++) sum += _trSeries[i];
                _atrSeries[bar] = sum / bar;
            }
            else
            {
                _atrSeries[bar] = (_atrSeries[bar - 1] * (_atrLength - 1) + tr) / _atrLength;
            }

            // ── DMI / ADX ─────────────────────────────────────────────────
            decimal highDiff = curr.High - prev.High;
            decimal lowDiff  = prev.Low  - curr.Low;

            decimal dmPlus  = (highDiff > lowDiff && highDiff > 0) ? highDiff : 0;
            decimal dmMinus = (lowDiff > highDiff && lowDiff  > 0) ? lowDiff  : 0;

            if (bar < _adxLength)
            {
                _dmPlus[bar]  = dmPlus;
                _dmMinus[bar] = dmMinus;
            }
            else
            {
                _dmPlus[bar]  = _dmPlus[bar  - 1] - _dmPlus[bar  - 1] / _adxLength + dmPlus;
                _dmMinus[bar] = _dmMinus[bar - 1] - _dmMinus[bar - 1] / _adxLength + dmMinus;
            }

            decimal atrVal   = _atrSeries[bar] == 0 ? 1 : _atrSeries[bar];
            decimal diPlus   = 100 * _dmPlus[bar]  / atrVal;
            decimal diMinus  = 100 * _dmMinus[bar] / atrVal;
            decimal diSum    = diPlus + diMinus;
            decimal dx       = diSum == 0 ? 0 : 100 * Math.Abs(diPlus - diMinus) / diSum;

            if (bar < _adxLength + _adxSmoothing)
                _adxSeries[bar] = dx;
            else
                _adxSeries[bar] = (_adxSeries[bar - 1] * (_adxSmoothing - 1) + dx) / _adxSmoothing;
        }

        // ════════════════════════════════════════════════════
        //  Farb-Helfer
        // ════════════════════════════════════════════════════

        private (Color text, Color bg) GetAtrColors(decimal atr)
        {
            if (!_atrShowWarnings) return (_atrNormalText, Color.Transparent);
            float v = (float)atr;
            if (v > _atrExtremeThresh) return (_atrExtremeText, _atrExtremeBg);
            if (v > _atrHighThresh)    return (_atrHighText,    _atrHighBg);
            if (v < _atrLowThresh)     return (_atrLowText,     Color.Transparent);
            return (_atrNormalText, Color.Transparent);
        }

        private (Color text, Color bg) GetAdxColors(decimal adx)
        {
            if (!_adxShowWarnings) return (_adxNormalText, Color.Transparent);
            float v = (float)adx;
            if (v > _adxStrongThresh) return (_adxStrongText, _adxStrongBg);
            if (v > _adxTrendThresh)  return (_adxTrendText,  _adxTrendBg);
            return (_adxNormalText, Color.Transparent);
        }

        // ════════════════════════════════════════════════════
        //  OnRender
        // ════════════════════════════════════════════════════

        protected override void OnRender(RenderContext context, DrawingLayouts layout)
        {
            if (ChartInfo is null) return;
            if (layout != DrawingLayouts.Historical) return;
            if (!_showAtr && !_showAdx) return;

            int refBar = Math.Max(0, CurrentBar - _atrRefBars);
            decimal atrVal = refBar < _atrSeries.Count ? _atrSeries[refBar] : 0;
            decimal adxVal = refBar < _adxSeries.Count ? _adxSeries[refBar] : 0;

            decimal tick = InstrumentInfo?.TickSize ?? 0.25m;

            var font     = new RenderFont("Consolas", _fontSize);
            var boldFont = new RenderFont("Consolas", _fontSize);

            // Zeilen aufbauen
            var lines = new System.Collections.Generic.List<(string text, Color textCol, Color bgCol)>();

            if (_showAtr && atrVal > 0)
            {
                decimal ticks = tick > 0 ? Math.Round(atrVal / tick) : 0;
                string  txt   = $"ATR: {Math.Round(atrVal, 2):F2}P  {ticks}T";
                var (tc, bc)  = GetAtrColors(atrVal);
                lines.Add((txt, tc, bc));
            }

            if (_showAdx && adxVal > 0)
            {
                string  txt  = $"ADX: {Math.Round(adxVal, 1):F1}";
                var (tc, bc) = GetAdxColors(adxVal);
                lines.Add((txt, tc, bc));
            }

            if (lines.Count == 0) return;

            // Größen messen
            int padding = 6;
            int rowH    = 0;
            int maxW    = 0;
            foreach (var (txt, _, _) in lines)
            {
                var sz = context.MeasureString(txt, font);
                if ((int)sz.Width  > maxW) maxW = (int)sz.Width;
                if ((int)sz.Height > rowH) rowH = (int)sz.Height;
            }
            maxW += padding * 2;
            rowH += padding;

            var region = ChartInfo.Region;
            int totalH = rowH * lines.Count;

            // Position berechnen
            int x, y;
            switch (_position)
            {
                case TablePosition.TopLeft:     x = region.Left   + 8;                    y = region.Top    + 8; break;
                case TablePosition.TopCenter:   x = region.Left   + (region.Width - maxW) / 2; y = region.Top + 8; break;
                case TablePosition.TopRight:    x = region.Right  - maxW - 8;             y = region.Top    + 8; break;
                case TablePosition.MiddleLeft:  x = region.Left   + 8;                    y = region.Top    + (region.Height - totalH) / 2; break;
                case TablePosition.MiddleCenter:x = region.Left   + (region.Width - maxW) / 2; y = region.Top + (region.Height - totalH) / 2; break;
                case TablePosition.MiddleRight: x = region.Right  - maxW - 8;             y = region.Top    + (region.Height - totalH) / 2; break;
                case TablePosition.BottomLeft:  x = region.Left   + 8;                    y = region.Bottom - totalH - 8; break;
                case TablePosition.BottomCenter:x = region.Left   + (region.Width - maxW) / 2; y = region.Bottom - totalH - 8; break;
                default:                        x = region.Right  - maxW - 8;             y = region.Bottom - totalH - 8; break;
            }

            // Zeichnen
            for (int i = 0; i < lines.Count; i++)
            {
                var (txt, textCol, bgCol) = lines[i];
                var rect = new Rectangle(x, y + i * rowH, maxW, rowH);

                // Hintergrund
                if (bgCol != Color.Transparent)
                    context.FillRectangle(bgCol, rect);
                else
                    context.FillRectangle(Color.FromArgb(160, 20, 20, 20), rect);

                // Rahmen
                context.DrawRectangle(new RenderPen(_borderCol, 1), rect);

                // Text
                var sz = context.MeasureString(txt, font);
                int tx = x + padding;
                int ty = y + i * rowH + (rowH - (int)sz.Height) / 2;
                context.DrawString(txt, font, textCol, tx, ty);
            }

            // ── Signatur ──────────────────────────────────────────────────
            try
            {
                var sig = ChartInfo.ChartContainer.Region;
                context.DrawString(
                    "©  Copyright Created by PAIMEI 2026  |  Market Metrics  v1.0",
                    new RenderFont("Arial", 9), Color.FromArgb(140, 255, 255, 255),
                    sig.Left + 7, sig.Bottom - 95);
            }
            catch
            {
                context.DrawString(
                    "©  Copyright Created by PAIMEI 2026  |  Market Metrics  v1.0",
                    new RenderFont("Arial", 9), Color.FromArgb(140, 255, 255, 255),
                    region.Left + 7, region.Bottom - 20);
            }
        }
    }
}
