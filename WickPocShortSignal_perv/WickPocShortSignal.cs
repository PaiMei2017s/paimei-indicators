using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.ComponentModel.DataAnnotations;
using System.Drawing;
using ATAS.DataFeedsCore;
using ATAS.Indicators;
using ATAS.Indicators.Drawing;
using OFT.Rendering.Context;
using OFT.Rendering.Tools;

namespace PaiMeiIndicators
{
    [DisplayName("Wick POC Short Signal")]
    [Description("Short-Signal: Bearish Kerze mit vPOC im oberen Wick + Ask-Imbalance im Wick. Autotrader optional. v1.0")]
    public class WickPocShortSignal : Indicator
    {
        // ─── ① SETUP ─────────────────────────────────────────────────────────────

        [Display(Name = "Tick-Größe", GroupName = "① Setup", Order = 1,
                 Description = "z.B. 0.25 für NQ/ES, 0.01 für MNQ")]
        public decimal TickGroesse { get; set; } = 0.25m;

        [Display(Name = "Kerzenrichtung", GroupName = "① Setup", Order = 2)]
        public KerzenModus KerzenRichtung { get; set; } = KerzenModus.Farbe;

        public enum KerzenModus
        {
            [Display(Name = "Farbe (Renko/Range)")] Farbe = 0,
            [Display(Name = "Midpoint (Zeit-Charts)")] Midpoint = 1,
        }

        [Display(Name = "vPOC im oberen Wick (%)", GroupName = "① Setup", Order = 3,
                 Description = "vPOC muss in den oberen X% der Kerzen-Range liegen. z.B. 65 = obere 35%")]
        [Range(50, 95)]
        public int VpocWickProzent { get; set; } = 65;

        [Display(Name = "Ask-Imbalance Minimum (%)", GroupName = "① Setup", Order = 4,
                 Description = "Im Wick-Bereich muss Ask-Volumen mindestens X% größer als Bid sein")]
        [Range(10, 200)]
        public int ImbalanceProzent { get; set; } = 60;

        [Display(Name = "Mindest-Wick-Größe (Ticks)", GroupName = "① Setup", Order = 5,
                 Description = "Oberer Wick muss mindestens X Ticks lang sein")]
        [Range(1, 100)]
        public int MinWickTicks { get; set; } = 4;

        [Display(Name = "Vorherige Kerze steigend", GroupName = "① Setup", Order = 6,
                 Description = "Bestätigung: Kerze vor der Signalkerze muss bullish sein")]
        public bool VorKerzeBullish { get; set; } = true;

        // ─── ② AUTO-TRADING ──────────────────────────────────────────────────────

        [Display(Name = "Auto-Trading aktiv", GroupName = "② Auto-Trading", Order = 1)]
        public bool AutoTradingEnabled { get; set; } = false;

        [Display(Name = "Kontraktanzahl", GroupName = "② Auto-Trading", Order = 2)]
        [Range(1, 100)]
        public int Contracts { get; set; } = 1;

        // ─── ③ SL / TP ───────────────────────────────────────────────────────────

        [Display(Name = "SL Modus", GroupName = "③ SL / TP", Order = 1)]
        public SlTpModus SlModus { get; set; } = SlTpModus.Automatisch;

        [Display(Name = "TP Modus", GroupName = "③ SL / TP", Order = 2)]
        public SlTpModus TpModus { get; set; } = SlTpModus.Automatisch;

        [Display(Name = "SL Puffer auto (Ticks über Hoch)", GroupName = "③ SL / TP", Order = 3)]
        [Range(1, 50)]
        public int SlPufferTicks { get; set; } = 2;

        [Display(Name = "Min TP Verhältnis auto (2 = 2:1)", GroupName = "③ SL / TP", Order = 4)]
        [Range(1, 10)]
        public int MinTpVerhaeltnis { get; set; } = 2;

        [Display(Name = "SL manuell (Ticks vom Entry)", GroupName = "③ SL / TP", Order = 5)]
        [Range(1, 9999)]
        public int SlManuelTicks { get; set; } = 20;

        [Display(Name = "TP manuell (Ticks vom Entry)", GroupName = "③ SL / TP", Order = 6)]
        [Range(1, 9999)]
        public int TpManuelTicks { get; set; } = 40;

        public enum SlTpModus
        {
            [Display(Name = "Automatisch")] Automatisch = 0,
            [Display(Name = "Manuell (Ticks)")] Manuell = 1,
        }

        // ─── ④ ANZEIGE ───────────────────────────────────────────────────────────

        [Display(Name = "Signal-Pfeil anzeigen", GroupName = "④ Anzeige", Order = 1)]
        public bool PfeilAn { get; set; } = true;

        [Display(Name = "Signal-Farbe", GroupName = "④ Anzeige", Order = 2)]
        public Color SignalFarbe { get; set; } = Color.OrangeRed;

        [Display(Name = "HUD anzeigen", GroupName = "④ Anzeige", Order = 3)]
        public bool HudAn { get; set; } = true;

        [Display(Name = "HUD Position", GroupName = "④ Anzeige", Order = 4)]
        public HudPos HudPosition { get; set; } = HudPos.UntenLinks;

        [Display(Name = "HUD Offset X (px)", GroupName = "④ Anzeige", Order = 5)]
        [Range(-2000, 2000)]
        public int HudOffsetX { get; set; } = 10;

        [Display(Name = "HUD Offset Y (px)", GroupName = "④ Anzeige", Order = 6)]
        [Range(-2000, 2000)]
        public int HudOffsetY { get; set; } = -10;

        [Display(Name = "HUD Schriftgröße", GroupName = "④ Anzeige", Order = 7)]
        [Range(8, 20)]
        public int HudFontSize { get; set; } = 11;

        [Display(Name = "HUD Hintergrund-Alpha", GroupName = "④ Anzeige", Order = 8)]
        [Range(0, 255)]
        public int HudBgAlpha { get; set; } = 200;

        public enum HudPos { ObenLinks = 0, ObenRechts = 1, UntenLinks = 2, UntenRechts = 3 }

        // ─── INTERNE FELDER ──────────────────────────────────────────────────────

        private int    _lastSignalBar  = -1;
        private int    _winCount       = 0;
        private int    _lossCount      = 0;
        private bool   _warInPos       = false;
        private string _letzterFehler  = "";
        private decimal _letzterSl     = 0m;
        private decimal _letzterTp     = 0m;
        private string _letzterTyp     = "";

        // Alle Signal-Bars für Pfeil-Rendering
        private readonly List<(int Bar, decimal High)> _signalBars = new();

        // Für Debug-HUD
        private bool   _dbgBearish     = false;
        private bool   _dbgVpocOk      = false;
        private bool   _dbgImbOk       = false;
        private bool   _dbgWickOk      = false;
        private decimal _dbgVpoc       = 0m;
        private decimal _dbgSchwelle   = 0m;
        private decimal _dbgImbRatio   = 0m;

        // ─── CONSTRUCTOR ─────────────────────────────────────────────────────────

        public WickPocShortSignal() : base(true)
        {
            DenyToChangePanel = true;
            EnableCustomDrawing = true;
            SubscribeToDrawingEvents(DrawingLayouts.Final);
            DataSeries[0].IsHidden = true;
        }

        // ─── BERECHNUNG ──────────────────────────────────────────────────────────

        protected override void OnCalculate(int bar, decimal value)
        {
            if (bar != CurrentBar - 1) return;
            if (bar < 3) return;

            var candle = GetCandle(bar);
            if (candle == null) return;

            TrackPosition();

            // Signalkerze ist bar-1 (letzte abgeschlossene)
            int targetBar = bar - 1;
            if (targetBar == _lastSignalBar) return;

            var c = GetCandle(targetBar);
            if (c == null) return;

            decimal range = c.High - c.Low;
            if (range <= 0) return;

            // ── Check 1: Bearish ─────────────────────────────────────────────────
            _dbgBearish = IstBearish(c);
            if (!_dbgBearish) return;

            // ── Check 2: Oberer Wick ─────────────────────────────────────────────
            decimal body_top    = Math.Max(c.Open, c.Close);
            decimal wick_oben   = c.High - body_top;
            decimal minWick     = MinWickTicks * TickGroesse;
            _dbgWickOk = wick_oben >= minWick;
            if (!_dbgWickOk) return;

            // ── Check 3: vPOC im oberen Wick ────────────────────────────────────
            _dbgVpoc      = c.MaxVolumePriceInfo?.Price ?? 0m;
            _dbgSchwelle  = c.Low + range * (VpocWickProzent / 100m);
            _dbgVpocOk    = _dbgVpoc >= _dbgSchwelle;
            if (!_dbgVpocOk) return;

            // ── Check 4: Ask-Imbalance im Wick-Bereich ───────────────────────────
            _dbgImbRatio = CalcWickImbalance(c, body_top);
            _dbgImbOk    = _dbgImbRatio >= ImbalanceProzent;
            if (!_dbgImbOk) return;

            // ── Check 5: Vorherige Kerze bullish (optional) ──────────────────────
            if (VorKerzeBullish)
            {
                var cPrev = GetCandle(targetBar - 1);
                if (cPrev == null || !IstBullish(cPrev)) return;
            }

            // ── Signal! ──────────────────────────────────────────────────────────
            decimal entry  = c.Close;
            decimal sl     = SlModus == SlTpModus.Manuell
                ? entry + SlManuelTicks * TickGroesse
                : c.High + SlPufferTicks * TickGroesse;

            decimal risiko = sl - entry;
            if (risiko <= 0) return;

            decimal tp = TpModus == SlTpModus.Manuell
                ? entry - TpManuelTicks * TickGroesse
                : entry - risiko * MinTpVerhaeltnis;

            if (tp >= entry) return;

            _lastSignalBar = targetBar;
            _letzterTyp    = "SHORT";
            _letzterSl     = sl;
            _letzterTp     = tp;

            // Signal-Bar für Pfeil-Rendering merken
            if (PfeilAn)
                _signalBars.Add((targetBar, c.High));

            if (AutoTradingEnabled)
                PlaceOrder(false, sl, tp);
        }

        // ─── IMBALANCE BERECHNUNG ────────────────────────────────────────────────

        private decimal CalcWickImbalance(IndicatorCandle c, decimal bodyTop)
        {
            // Iteriert durch alle Preisebenen im Wick (bodyTop bis High)
            // und summiert Bid und Ask — gibt Ask/Bid-Verhältnis in % zurück
            decimal totalBid = 0m;
            decimal totalAsk = 0m;

            try
            {
                // Preisebenen im Wick-Bereich durchlaufen
                decimal price = bodyTop + TickGroesse;
                while (price <= c.High + TickGroesse * 0.5m)
                {
                    var pvi = c.GetPriceVolumeInfo(price);
                    if (pvi != null)
                    {
                        totalBid += pvi.Bid;
                        totalAsk += pvi.Ask;
                    }
                    price += TickGroesse;
                }
            }
            catch { return 0m; }

            if (totalBid <= 0) return totalAsk > 0 ? 999m : 0m;

            // Verhältnis: wie viel % größer ist Ask als Bid?
            return Math.Round((totalAsk - totalBid) / totalBid * 100m, 1);
        }

        // ─── RICHTUNG ────────────────────────────────────────────────────────────

        private bool IstBearish(IndicatorCandle c)
        {
            if (KerzenRichtung == KerzenModus.Midpoint)
            {
                decimal mid = (c.High + c.Low) / 2m;
                return c.Open > mid && c.Close < mid;
            }
            return c.Close < c.Open;
        }

        private bool IstBullish(IndicatorCandle c)
        {
            if (KerzenRichtung == KerzenModus.Midpoint)
            {
                decimal mid = (c.High + c.Low) / 2m;
                return c.Open < mid && c.Close > mid;
            }
            return c.Close > c.Open;
        }

        // ─── ORDER ───────────────────────────────────────────────────────────────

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
                    QuantityToFill = Contracts,
                    Comment        = "WICK POC SHORT"
                };
                _letzterFehler = "Sending...";
                await TradingManager.OpenOrderAsync(order, true, false, false);
                await System.Threading.Tasks.Task.Delay(1000);
                TradingManager.SetStopLoss(new PriceUnit(sl, PriceUnitTypes.Price));
                TradingManager.SetTakeProfit(new PriceUnit(tp, PriceUnitTypes.Price));
                _letzterFehler = $"SHORT OK  SL:{sl:F2}  TP:{tp:F2}";
            }
            catch (Exception ex) { _letzterFehler = $"ERR: {ex.Message}"; }
        }

        // ─── POSITION TRACKING ───────────────────────────────────────────────────

        private void TrackPosition()
        {
            if (TradingManager == null) return;
            bool inPos = TradingManager.Position?.Volume != 0;
            if (_warInPos && !inPos)
            {
                decimal pnl = TradingManager.Position?.RealizedPnL ?? 0m;
                if (pnl >= 0) _winCount++; else _lossCount++;
            }
            _warInPos = inPos;
        }

        // ─── RENDERING ───────────────────────────────────────────────────────────

        protected override void OnRender(RenderContext context, DrawingLayouts layout)
        {
            if (ChartInfo == null || CurrentBar <= 0) return;

            var region  = ChartInfo.Region;

            // ── Signal-Pfeile zeichnen ───────────────────────────────────────────
            if (PfeilAn)
            {
                foreach (var sig in _signalBars)
                {
                    int x = ChartInfo.GetXByBar(sig.Bar);
                    int y = ChartInfo.GetYByPrice(sig.High + 3 * TickGroesse);
                    if (x < 0 || x > region.Width) continue;

                    int s   = 8;
                    var pen = new RenderPen(SignalFarbe, 2);
                    context.DrawLine(pen, x,     y,     x - s, y - s * 2);
                    context.DrawLine(pen, x,     y,     x + s, y - s * 2);
                    context.DrawLine(pen, x - s, y - s * 2, x + s, y - s * 2);
                }
            }

            if (!HudAn) return;

            int lineH   = HudFontSize + 7;
            var fnt     = new RenderFont("Arial", HudFontSize);
            var fntSm   = new RenderFont("Arial", HudFontSize - 1);

            // Position
            int estH = lineH * 10;
            int hx, hy;
            switch (HudPosition)
            {
                case HudPos.ObenRechts:  hx = region.Width - 260; hy = 8; break;
                case HudPos.UntenLinks:  hx = 8; hy = region.Height - estH - 8; break;
                case HudPos.UntenRechts: hx = region.Width - 260; hy = region.Height - estH - 8; break;
                default:                 hx = 8; hy = 8; break;
            }
            hx += HudOffsetX;
            hy += HudOffsetY;

            int cy = hy;

            void DrawLine(string text, RenderFont f, Color col)
            {
                var sz = context.MeasureString(text, f);
                context.FillRectangle(Color.FromArgb(HudBgAlpha, 0, 0, 0),
                    new Rectangle(hx - 2, cy - 1, (int)sz.Width + 6, (int)sz.Height + 2));
                context.DrawString(text, f, col, hx, cy);
                cy += lineH;
            }

            // Status
            bool inPos  = TradingManager?.Position?.Volume != 0;
            Color posC  = inPos ? Color.OrangeRed : Color.Gray;
            string posT = inPos ? "SHORT aktiv" : "Flat";
            string atT  = AutoTradingEnabled ? "Auto: AN" : "Auto: AUS";
            DrawLine($"Wick POC Short  |  {atT}", fnt,
                AutoTradingEnabled ? Color.LimeGreen : Color.White);

            int    tot = _winCount + _lossCount;
            double q   = tot > 0 ? Math.Round(_winCount * 100.0 / tot, 1) : 0;
            DrawLine($"W:{_winCount}  L:{_lossCount}  Q:{q}%  |  {posT}", fnt, posC);

            // ── DEBUG ────────────────────────────────────────────────────────────
            DrawLine("── DEBUG ──────────────────────────", fntSm, Color.DimGray);

            DrawLine($"Bearish:   {_dbgBearish}",
                fntSm, _dbgBearish ? Color.LimeGreen : Color.OrangeRed);

            DrawLine($"Wick ok:   {_dbgWickOk}  (Min {MinWickTicks}T)",
                fntSm, _dbgWickOk ? Color.LimeGreen : Color.OrangeRed);

            DrawLine($"vPOC:      {_dbgVpoc:F2}  ≥ {_dbgSchwelle:F2}  →  {_dbgVpocOk}",
                fntSm, _dbgVpocOk ? Color.LimeGreen : Color.OrangeRed);

            DrawLine($"Imbalance: {_dbgImbRatio:F1}%  ≥ {ImbalanceProzent}%  →  {_dbgImbOk}",
                fntSm, _dbgImbOk ? Color.LimeGreen : Color.OrangeRed);

            if (!string.IsNullOrEmpty(_letzterTyp))
            {
                DrawLine($"Signal:  {_letzterTyp}  SL:{_letzterSl:F2}  TP:{_letzterTp:F2}",
                    fntSm, Color.Yellow);
            }

            if (!string.IsNullOrEmpty(_letzterFehler))
                DrawLine($">> {_letzterFehler}", fntSm, Color.Yellow);
        }
    }
}
