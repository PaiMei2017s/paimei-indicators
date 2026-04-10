// ============================================================
//  PaiWyckoff — ATAS Indikator
//
//  Erkennt Wyckoff-Events und handelt automatisch:
//  SHORT: Buying Climax (BC) + Upthrust
//  LONG:  Selling Climax (SC) + Spring
//
//  Erkennungslogik identisch zu WyckoffSignals v2.0
//
//  Version : 1.0
//  Autor   : PaiMei / Claude
// ============================================================

using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.ComponentModel.DataAnnotations;
using System.Drawing;
using System.Net.Http;
using System.Text;
using System.Threading.Tasks;
using ATAS.DataFeedsCore;
using ATAS.Indicators;
using ATAS.Indicators.Drawing;
using OFT.Rendering.Context;
using OFT.Rendering.Tools;
using MediaColor = System.Windows.Media.Color;

namespace PaiMeiIndicators
{
    [DisplayName("PaiWyckoff")]
    [Description("Wyckoff Autotrader: SHORT bei BC+Upthrust, LONG bei SC+Spring. v1.0")]
    [Category("PaiMei")]
    public class PaiWyckoff : Indicator
    {
        private static readonly HttpClient _http = new HttpClient { Timeout = TimeSpan.FromSeconds(5) };
        // ─── ① SPRING ────────────────────────────────────────────────────────────

        [Display(Name = "Spring aktiv",            GroupName = "① Spring (Long)", Order = 1)]
        public bool SpringAktiv { get; set; } = true;

        [Display(Name = "Lookback (Bars)",          GroupName = "① Spring (Long)", Order = 2)]
        [Range(2, 200)]
        public int SpringLookback { get; set; } = 20;

        [Display(Name = "Min. Ausbruch (Ticks)",    GroupName = "① Spring (Long)", Order = 3)]
        [Range(1, 100)]
        public int SpringMinTicks { get; set; } = 1;

        [Display(Name = "Volumen-Bestätigung",      GroupName = "① Spring (Long)", Order = 4)]
        public bool SpringVolume { get; set; } = false;

        [Display(Name = "Signal-Farbe",             GroupName = "① Spring (Long)", Order = 5)]
        public Color SpringFarbe { get; set; } = Color.FromArgb(255, 50, 220, 100);

        // ─── ② SELLING CLIMAX ────────────────────────────────────────────────────

        [Display(Name = "SC aktiv",                GroupName = "② Selling Climax (Long)", Order = 1)]
        public bool ScAktiv { get; set; } = true;

        [Display(Name = "Kerzenspanne × Faktor",   GroupName = "② Selling Climax (Long)", Order = 2)]
        [Range(1f, 10f)]
        public float ScSpreadMult { get; set; } = 2.0f;

        [Display(Name = "Volumen × Faktor",        GroupName = "② Selling Climax (Long)", Order = 3)]
        [Range(1f, 10f)]
        public float ScVolMult { get; set; } = 1.5f;

        [Display(Name = "Signal-Farbe",            GroupName = "② Selling Climax (Long)", Order = 4)]
        public Color ScFarbe { get; set; } = Color.FromArgb(255, 0, 200, 255);

        // ─── ③ UPTHRUST ──────────────────────────────────────────────────────────

        [Display(Name = "Upthrust aktiv",          GroupName = "③ Upthrust (Short)", Order = 1)]
        public bool UpthrustAktiv { get; set; } = true;

        [Display(Name = "Lookback (Bars)",          GroupName = "③ Upthrust (Short)", Order = 2)]
        [Range(2, 200)]
        public int UpthrustLookback { get; set; } = 20;

        [Display(Name = "Min. Ausbruch (Ticks)",    GroupName = "③ Upthrust (Short)", Order = 3)]
        [Range(1, 100)]
        public int UpthrustMinTicks { get; set; } = 1;

        [Display(Name = "Volumen-Bestätigung",      GroupName = "③ Upthrust (Short)", Order = 4)]
        public bool UpthrustVolume { get; set; } = false;

        [Display(Name = "Signal-Farbe",             GroupName = "③ Upthrust (Short)", Order = 5)]
        public Color UpthrustFarbe { get; set; } = Color.FromArgb(255, 220, 50, 80);

        // ─── ④ BUYING CLIMAX ─────────────────────────────────────────────────────

        [Display(Name = "BC aktiv",                GroupName = "④ Buying Climax (Short)", Order = 1)]
        public bool BcAktiv { get; set; } = true;

        [Display(Name = "Kerzenspanne × Faktor",   GroupName = "④ Buying Climax (Short)", Order = 2)]
        [Range(1f, 10f)]
        public float BcSpreadMult { get; set; } = 2.0f;

        [Display(Name = "Volumen × Faktor",        GroupName = "④ Buying Climax (Short)", Order = 3)]
        [Range(1f, 10f)]
        public float BcVolMult { get; set; } = 1.5f;

        [Display(Name = "Signal-Farbe",            GroupName = "④ Buying Climax (Short)", Order = 4)]
        public Color BcFarbe { get; set; } = Color.FromArgb(255, 255, 165, 0);

        // ─── ⑤ VOLUMEN-FILTER ────────────────────────────────────────────────────

        [Display(Name = "Volumen Lookback (Bars)", GroupName = "⑤ Volumen-Filter", Order = 1)]
        [Range(5, 100)]
        public int VolLookback { get; set; } = 20;

        // ─── ⑥ AUTO-TRADING ──────────────────────────────────────────────────────

        [Display(Name = "Auto-Trading aktiv",      GroupName = "⑥ Auto-Trading", Order = 1)]
        public bool AutoTradingEnabled { get; set; } = false;

        [Display(Name = "Long aktiv (SC + Spring)", GroupName = "⑥ Auto-Trading", Order = 2)]
        public bool LongAktiv { get; set; } = true;

        [Display(Name = "Short aktiv (BC + Upthrust)", GroupName = "⑥ Auto-Trading", Order = 3)]
        public bool ShortAktiv { get; set; } = true;

        [Display(Name = "Kontraktanzahl",          GroupName = "⑥ Auto-Trading", Order = 4)]
        [Range(1, 100)]
        public int Contracts { get; set; } = 1;

        // ─── ⑦ SL / TP ───────────────────────────────────────────────────────────

        [Display(Name = "SL Modus",                GroupName = "⑦ SL / TP", Order = 1)]
        public SlTpModus SlModus { get; set; } = SlTpModus.Automatisch;

        [Display(Name = "TP Modus",                GroupName = "⑦ SL / TP", Order = 2)]
        public SlTpModus TpModus { get; set; } = SlTpModus.Automatisch;

        [Display(Name = "SL Puffer auto (Ticks)",  GroupName = "⑦ SL / TP", Order = 3,
                 Description = "Long: Ticks unter Kerzentief / Short: Ticks über Kerzenhoch")]
        [Range(1, 50)]
        public int SlPufferTicks { get; set; } = 2;

        [Display(Name = "Min TP Verhältnis (2=2:1)", GroupName = "⑦ SL / TP", Order = 4)]
        [Range(1, 10)]
        public int MinTpVerhaeltnis { get; set; } = 2;

        [Display(Name = "SL manuell (Ticks)",      GroupName = "⑦ SL / TP", Order = 5)]
        [Range(1, 9999)]
        public int SlManuelTicks { get; set; } = 20;

        [Display(Name = "TP manuell (Ticks)",      GroupName = "⑦ SL / TP", Order = 6)]
        [Range(1, 9999)]
        public int TpManuelTicks { get; set; } = 40;

        public enum SlTpModus
        {
            [Display(Name = "Automatisch")] Automatisch = 0,
            [Display(Name = "Manuell (Ticks)")] Manuell = 1,
        }

        // ─── ⑧ HUD ───────────────────────────────────────────────────────────────

        [Display(Name = "HUD anzeigen",            GroupName = "⑧ HUD", Order = 1)]
        public bool HudAn { get; set; } = true;

        [Display(Name = "HUD Position",            GroupName = "⑧ HUD", Order = 2)]
        public HudPos HudPosition { get; set; } = HudPos.UntenLinks;

        [Display(Name = "HUD Offset X (px)",       GroupName = "⑧ HUD", Order = 3)]
        [Range(-2000, 2000)]
        public int HudOffsetX { get; set; } = 10;

        [Display(Name = "HUD Offset Y (px)",       GroupName = "⑧ HUD", Order = 4)]
        [Range(-2000, 2000)]
        public int HudOffsetY { get; set; } = -10;

        [Display(Name = "HUD Schriftgröße",        GroupName = "⑧ HUD", Order = 5)]
        [Range(8, 20)]
        public int HudFontSize { get; set; } = 11;

        [Display(Name = "HUD Hintergrund-Alpha",   GroupName = "⑧ HUD", Order = 6)]
        [Range(0, 255)]
        public int HudBgAlpha { get; set; } = 200;

        public enum HudPos { ObenLinks = 0, ObenRechts = 1, UntenLinks = 2, UntenRechts = 3 }

        // ─── ⑨ WEBHOOK ───────────────────────────────────────────────────────────

        [Display(Name = "Webhook aktiv?", GroupName = "⑨ Webhook", Order = 1)]
        public bool UseWebhook { get; set; } = false;

        [Display(Name = "Webhook URL",    GroupName = "⑨ Webhook", Order = 2)]
        public string WebhookUrl { get; set; } = "https://n8n.srv1386793.hstgr.cloud/webhook/confluence-signal";

        // ─── INTERNE FELDER ──────────────────────────────────────────────────────

        private enum SignalTyp { Spring, SellingClimax, Upthrust, BuyingClimax }

        private class WSignal
        {
            public int       Bar   { get; set; }
            public SignalTyp Typ   { get; set; }
            public decimal   Price { get; set; }
            public bool      IsLong => Typ == SignalTyp.Spring || Typ == SignalTyp.SellingClimax;
        }

        private readonly List<WSignal> _signals = new();
        private readonly PaintbarsDataSeries _paintBars;

        private int    _lastSpringBar   = -1;
        private int    _lastScBar       = -1;
        private int    _lastUpthrustBar = -1;
        private int    _lastBcBar       = -1;
        private int    _lastTradeBar    = -1;
        private int    _winCount        = 0;
        private int    _lossCount       = 0;
        private bool   _warInPos        = false;
        private string _letzterFehler   = "";
        private string _letzterTyp      = "";
        private decimal _letzterSl      = 0m;
        private decimal _letzterTp      = 0m;

        // Debug Spring
        private bool    _dbgSpringVolOk  = false;
        private bool    _dbgSpringBreak  = false;
        private bool    _dbgSpringClose  = false;
        private decimal _dbgSpringRl     = 0m;

        // Debug SC
        private bool    _dbgScBigSpread  = false;
        private bool    _dbgScVolSpike   = false;
        private bool    _dbgScBear       = false;
        private decimal _dbgScSpread     = 0m;
        private decimal _dbgScAvgSpread  = 0m;

        // Debug Upthrust
        private bool    _dbgUtVolOk      = false;
        private bool    _dbgUtBreak      = false;
        private bool    _dbgUtClose      = false;
        private decimal _dbgUtRh         = 0m;

        // Debug BC
        private bool    _dbgBcBigSpread  = false;
        private bool    _dbgBcVolSpike   = false;
        private bool    _dbgBcBull       = false;

        // ─── CONSTRUCTOR ─────────────────────────────────────────────────────────

        public PaiWyckoff() : base(true)
        {
            DenyToChangePanel   = true;
            EnableCustomDrawing = true;
            SubscribeToDrawingEvents(DrawingLayouts.Final);

            _paintBars = new PaintbarsDataSeries("PaintBars", "PaiWyckoff Candles")
                { IsHidden = true };
            DataSeries[0] = _paintBars;
        }

        // ─── BERECHNUNG ──────────────────────────────────────────────────────────

        protected override void OnCalculate(int bar, decimal value)
        {
            if (bar == 0)
            {
                _signals.Clear();
                _lastSpringBar = _lastScBar = _lastUpthrustBar = _lastBcBar = -1;
                return;
            }

            int maxLb = Math.Max(SpringLookback, UpthrustLookback);
            if (bar < maxLb + 1) return;

            var     candle = GetCandle(bar);
            decimal tick   = InstrumentInfo?.TickSize ?? 0.25m;

            // Durchschnittswerte
            decimal avgVol = 0m, avgSpread = 0m;
            for (int i = 1; i <= VolLookback && bar - i >= 0; i++)
            {
                var c = GetCandle(bar - i);
                avgVol    += c.Volume;
                avgSpread += c.High - c.Low;
            }
            avgVol    /= VolLookback;
            avgSpread /= VolLookback;

            decimal spread = candle.High - candle.Low;

            // ── ① SPRING ─────────────────────────────────────────────────────────
            if (SpringAktiv && _lastSpringBar != bar)
            {
                decimal rl = decimal.MaxValue;
                for (int i = 1; i <= SpringLookback && bar - i >= 0; i++)
                    if (GetCandle(bar - i).Low < rl) rl = GetCandle(bar - i).Low;

                bool volOk = !SpringVolume || candle.Volume > avgVol;
                if (bar == CurrentBar - 1)
                {
                    _dbgSpringRl    = rl;
                    _dbgSpringVolOk = volOk;
                    _dbgSpringBreak = candle.Low < rl - tick * SpringMinTicks;
                    _dbgSpringClose = candle.Close > rl;
                }
                if (candle.Low < rl - tick * SpringMinTicks
                    && candle.Close > rl && volOk)
                {
                    _lastSpringBar = bar;
                    AddSignal(bar, SignalTyp.Spring, candle.Low, SpringFarbe);
                    if (AutoTradingEnabled && LongAktiv && bar == CurrentBar - 1)
                        PlaceOrder(true, candle, tick);
                }
            }

            // ── ② SELLING CLIMAX ─────────────────────────────────────────────────
            if (ScAktiv && _lastScBar != bar)
            {
                bool bigSpread  = spread > avgSpread * (decimal)ScSpreadMult;
                bool volSpike   = candle.Volume > avgVol * (decimal)ScVolMult;
                bool bearCandle = candle.Close < candle.Open;

                if (bar == CurrentBar - 1)
                {
                    _dbgScSpread    = spread;
                    _dbgScAvgSpread = avgSpread * (decimal)ScSpreadMult;
                    _dbgScBigSpread = bigSpread;
                    _dbgScVolSpike  = volSpike;
                    _dbgScBear      = bearCandle;
                }
                if (bigSpread && volSpike && bearCandle)
                {
                    _lastScBar = bar;
                    AddSignal(bar, SignalTyp.SellingClimax, candle.Low, ScFarbe);
                    if (AutoTradingEnabled && LongAktiv && bar == CurrentBar - 1)
                        PlaceOrder(true, candle, tick);
                }
            }

            // ── ③ UPTHRUST ───────────────────────────────────────────────────────
            if (UpthrustAktiv && _lastUpthrustBar != bar)
            {
                decimal rh = decimal.MinValue;
                for (int i = 1; i <= UpthrustLookback && bar - i >= 0; i++)
                    if (GetCandle(bar - i).High > rh) rh = GetCandle(bar - i).High;

                bool volOk = !UpthrustVolume || candle.Volume > avgVol;
                if (bar == CurrentBar - 1)
                {
                    _dbgUtRh     = rh;
                    _dbgUtVolOk  = volOk;
                    _dbgUtBreak  = candle.High > rh + tick * UpthrustMinTicks;
                    _dbgUtClose  = candle.Close < rh;
                }
                if (candle.High > rh + tick * UpthrustMinTicks
                    && candle.Close < rh && volOk)
                {
                    _lastUpthrustBar = bar;
                    AddSignal(bar, SignalTyp.Upthrust, candle.High, UpthrustFarbe);
                    if (AutoTradingEnabled && ShortAktiv && bar == CurrentBar - 1)
                        PlaceOrder(false, candle, tick);
                }
            }

            // ── ④ BUYING CLIMAX ──────────────────────────────────────────────────
            if (BcAktiv && _lastBcBar != bar)
            {
                bool bigSpread  = spread > avgSpread * (decimal)BcSpreadMult;
                bool volSpike   = candle.Volume > avgVol * (decimal)BcVolMult;
                bool bullCandle = candle.Close > candle.Open;

                if (bar == CurrentBar - 1)
                {
                    _dbgBcBigSpread = bigSpread;
                    _dbgBcVolSpike  = volSpike;
                    _dbgBcBull      = bullCandle;
                }
                if (bigSpread && volSpike && bullCandle)
                {
                    _lastBcBar = bar;
                    AddSignal(bar, SignalTyp.BuyingClimax, candle.High, BcFarbe);
                    if (AutoTradingEnabled && ShortAktiv && bar == CurrentBar - 1)
                        PlaceOrder(false, candle, tick);
                }
            }

            // Position Tracking
            if (bar == CurrentBar - 1) TrackPosition();
        }

        // ─── SIGNAL REGISTRIERUNG ────────────────────────────────────────────────

        private void AddSignal(int bar, SignalTyp typ, decimal price, Color col)
        {
            _signals.Add(new WSignal { Bar = bar, Typ = typ, Price = price });
            _paintBars[bar] = System.Windows.Media.Color.FromArgb(col.A, col.R, col.G, col.B);

            // Webhook feuern
            if (UseWebhook && !string.IsNullOrEmpty(WebhookUrl) && bar == CurrentBar - 1)
                _ = SendWebhookAsync(typ, price);
        }

        // ─── WEBHOOK ─────────────────────────────────────────────────────────────

        private async Task SendWebhookAsync(SignalTyp typ, decimal price)
        {
            try
            {
                string eventName = typ switch
                {
                    SignalTyp.Spring        => "spring",
                    SignalTyp.SellingClimax => "selling_climax",
                    SignalTyp.Upthrust      => "upthrust",
                    SignalTyp.BuyingClimax  => "buying_climax",
                    _                       => "unknown"
                };

                string json = "{"
                    + $"\"indicator\":\"PaiWyckoff\",\"version\":\"1.0\","
                    + $"\"symbol\":\"{InstrumentInfo?.Instrument ?? "Unknown"}\","
                    + $"\"timeframe\":\"{ChartInfo?.TimeFrame?.ToString() ?? "Unknown"}\","
                    + $"\"time\":\"{DateTime.UtcNow:yyyy-MM-ddTHH:mm:ssZ}\","
                    + $"\"event\":\"{eventName}\","
                    + $"\"signalPrice\":{price.ToString("F2", System.Globalization.CultureInfo.InvariantCulture)}"
                    + "}";

                await _http.PostAsync(WebhookUrl,
                    new StringContent(json, Encoding.UTF8, "application/json")).ConfigureAwait(false);
            }
            catch { }
        }

        // ─── ORDER ───────────────────────────────────────────────────────────────

        private void PlaceOrder(bool isLong, IndicatorCandle candle, decimal tick)
        {
            if (_lastTradeBar == CurrentBar - 1) return;
            if (TradingManager?.Position?.Volume != 0) return;
            _lastTradeBar = CurrentBar - 1;

            decimal entry  = candle.Close;
            decimal sl, tp, risiko;

            if (isLong)
            {
                sl     = SlModus == SlTpModus.Manuell
                    ? entry - SlManuelTicks * tick
                    : candle.Low - SlPufferTicks * tick;
                risiko = entry - sl;
                tp     = TpModus == SlTpModus.Manuell
                    ? entry + TpManuelTicks * tick
                    : entry + risiko * MinTpVerhaeltnis;
            }
            else
            {
                sl     = SlModus == SlTpModus.Manuell
                    ? entry + SlManuelTicks * tick
                    : candle.High + SlPufferTicks * tick;
                risiko = sl - entry;
                tp     = TpModus == SlTpModus.Manuell
                    ? entry - TpManuelTicks * tick
                    : entry - risiko * MinTpVerhaeltnis;
            }

            if (risiko <= 0) return;

            _letzterTyp = isLong ? "LONG" : "SHORT";
            _letzterSl  = sl;
            _letzterTp  = tp;
            SendOrder(isLong, sl, tp);
        }

        private async void SendOrder(bool isLong, decimal sl, decimal tp)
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
                    Comment        = isLong ? "PAIWYCKOFF LONG" : "PAIWYCKOFF SHORT"
                };
                _letzterFehler = "Sending...";
                await TradingManager.OpenOrderAsync(order, true, false, false);
                await System.Threading.Tasks.Task.Delay(1000);
                TradingManager.SetStopLoss(new PriceUnit(sl, PriceUnitTypes.Price));
                TradingManager.SetTakeProfit(new PriceUnit(tp, PriceUnitTypes.Price));
                _letzterFehler = $"{_letzterTyp} OK  SL:{sl:F2}  TP:{tp:F2}";
            }
            catch (Exception ex) { _letzterFehler = $"ERR: {ex.Message}"; }
        }

        // ─── POSITION TRACKING ───────────────────────────────────────────────────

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

        // ─── RENDERING ───────────────────────────────────────────────────────────

        protected override void OnRender(RenderContext context, DrawingLayouts layout)
        {
            if (ChartInfo == null || CurrentBar <= 0) return;

            // ── PaiMei Dashboard Status (läuft immer) ────────────────────────────
            bool inPosD = TradingManager?.Position?.Volume != 0;
            string posStrD = !inPosD ? "Flat"
                : (TradingManager?.Position?.Volume > 0 ? "LONG aktiv" : "SHORT aktiv");
            string infoD = $"Spring:{(SpringAktiv?"AN":"AUS")} SC:{(ScAktiv?"AN":"AUS")} UT:{(UpthrustAktiv?"AN":"AUS")} BC:{(BcAktiv?"AN":"AUS")}";
            string sigD  = string.IsNullOrEmpty(_letzterTyp) ? ""
                : $"{_letzterTyp} SL:{_letzterSl:F2} TP:{_letzterTp:F2}";
            PaiMeiStatusWriter.Schreibe("paiwyckoff.txt",
                AutoTradingEnabled, posStrD, _winCount, _lossCount, infoD, sigD);

            var region = ChartInfo.Region;

            // ── Signalpfeile ─────────────────────────────────────────────────────
            foreach (var sig in _signals)
            {
                int x = ChartInfo.GetXByBar(sig.Bar);
                if (x < 0 || x > region.Width) continue;

                Color  col  = GetFarbe(sig.Typ);
                string lbl  = GetLabel(sig.Typ);
                bool   bull = sig.IsLong;
                int    y    = bull
                    ? ChartInfo.GetYByPrice(sig.Price) + 4
                    : ChartInfo.GetYByPrice(sig.Price) - 20;

                var fntLbl = new RenderFont("Arial", 9);
                var sz     = context.MeasureString(lbl, fntLbl);
                string arrow = bull ? "▲" : "▼";
                context.DrawString($"{arrow} {lbl}", fntLbl, col,
                    x - (int)(sz.Width / 2), y);
            }

            // ── HUD ──────────────────────────────────────────────────────────────
            if (!HudAn) return;

            int lineH = HudFontSize + 7;
            var fnt   = new RenderFont("Arial", HudFontSize);
            var fntSm = new RenderFont("Arial", HudFontSize - 1);
            int estH  = lineH * 22;

            int hx, hy;
            switch (HudPosition)
            {
                case HudPos.ObenRechts:  hx = region.Width - 280; hy = 8; break;
                case HudPos.UntenLinks:  hx = 8; hy = region.Height - estH - 8; break;
                case HudPos.UntenRechts: hx = region.Width - 280; hy = region.Height - estH - 8; break;
                default:                 hx = 8; hy = 8; break;
            }
            hx += HudOffsetX;
            hy += HudOffsetY;

            int cy = hy;

            void DrawHudLine(string text, RenderFont f, Color col)
            {
                var sz = context.MeasureString(text, f);
                context.FillRectangle(Color.FromArgb(HudBgAlpha, 0, 0, 0),
                    new Rectangle(hx - 2, cy - 1, (int)sz.Width + 6, (int)sz.Height + 2));
                context.DrawString(text, f, col, hx, cy);
                cy += lineH;
            }

            // Statuszeile
            bool   inPos = TradingManager?.Position?.Volume != 0;
            string posT  = !inPos ? "Flat"
                : TradingManager.Position.Volume > 0 ? "LONG aktiv" : "SHORT aktiv";
            Color  posC  = !inPos ? Color.Gray
                : TradingManager.Position.Volume > 0 ? Color.LimeGreen : Color.OrangeRed;
            string atT   = AutoTradingEnabled ? "Auto: AN" : "Auto: AUS";

            DrawHudLine($"PaiWyckoff  |  {atT}", fnt,
                AutoTradingEnabled ? Color.LimeGreen : Color.White);

            int    tot = _winCount + _lossCount;
            double q   = tot > 0 ? Math.Round(_winCount * 100.0 / tot, 1) : 0;
            DrawHudLine($"W:{_winCount}  L:{_lossCount}  Q:{q}%  |  {posT}", fnt, posC);

            // ── SPRING DEBUG ─────────────────────────────────────────────────────
            DrawHudLine($"── SPRING {(SpringAktiv ? "" : "(inaktiv)")} ────────────────────",
                fntSm, SpringAktiv ? SpringFarbe : Color.DimGray);
            if (SpringAktiv)
            {
                DrawHudLine($"Ausbruch tief:  {_dbgSpringBreak}  (u. {_dbgSpringRl:F2})",
                    fntSm, _dbgSpringBreak ? Color.LimeGreen : Color.OrangeRed);
                DrawHudLine($"Close > Ref:    {_dbgSpringClose}",
                    fntSm, _dbgSpringClose ? Color.LimeGreen : Color.OrangeRed);
                DrawHudLine($"Volumen ok:     {_dbgSpringVolOk}",
                    fntSm, _dbgSpringVolOk ? Color.LimeGreen : Color.OrangeRed);
            }

            // ── SC DEBUG ─────────────────────────────────────────────────────────
            DrawHudLine($"── SELL CLIMAX {(ScAktiv ? "" : "(inaktiv)")} ─────────────────",
                fntSm, ScAktiv ? ScFarbe : Color.DimGray);
            if (ScAktiv)
            {
                DrawHudLine($"Spread:  {_dbgScSpread:F2}  ≥ {_dbgScAvgSpread:F2}  →  {_dbgScBigSpread}",
                    fntSm, _dbgScBigSpread ? Color.LimeGreen : Color.OrangeRed);
                DrawHudLine($"Vol ok:  {_dbgScVolSpike}   Bearish: {_dbgScBear}",
                    fntSm, (_dbgScVolSpike && _dbgScBear) ? Color.LimeGreen : Color.OrangeRed);
            }

            // ── UPTHRUST DEBUG ───────────────────────────────────────────────────
            DrawHudLine($"── UPTHRUST {(UpthrustAktiv ? "" : "(inaktiv)")} ───────────────────",
                fntSm, UpthrustAktiv ? UpthrustFarbe : Color.DimGray);
            if (UpthrustAktiv)
            {
                DrawHudLine($"Ausbruch hoch:  {_dbgUtBreak}  (ü. {_dbgUtRh:F2})",
                    fntSm, _dbgUtBreak ? Color.LimeGreen : Color.OrangeRed);
                DrawHudLine($"Close < Ref:    {_dbgUtClose}",
                    fntSm, _dbgUtClose ? Color.LimeGreen : Color.OrangeRed);
                DrawHudLine($"Volumen ok:     {_dbgUtVolOk}",
                    fntSm, _dbgUtVolOk ? Color.LimeGreen : Color.OrangeRed);
            }

            // ── BC DEBUG ─────────────────────────────────────────────────────────
            DrawHudLine($"── BUY CLIMAX {(BcAktiv ? "" : "(inaktiv)")} ──────────────────",
                fntSm, BcAktiv ? BcFarbe : Color.DimGray);
            if (BcAktiv)
            {
                DrawHudLine($"Spread:  {_dbgScSpread:F2}  ≥ {_dbgScAvgSpread:F2}  →  {_dbgBcBigSpread}",
                    fntSm, _dbgBcBigSpread ? Color.LimeGreen : Color.OrangeRed);
                DrawHudLine($"Vol ok:  {_dbgBcVolSpike}   Bullish: {_dbgBcBull}",
                    fntSm, (_dbgBcVolSpike && _dbgBcBull) ? Color.LimeGreen : Color.OrangeRed);
            }

            // Letzte Aktion
            if (!string.IsNullOrEmpty(_letzterTyp))
            {
                Color sc = _letzterTyp == "LONG" ? Color.LimeGreen : Color.OrangeRed;
                DrawHudLine($"► {_letzterTyp}  SL:{_letzterSl:F2}  TP:{_letzterTp:F2}", fntSm, sc);
            }

            if (!string.IsNullOrEmpty(_letzterFehler))
                DrawHudLine($">> {_letzterFehler}", fntSm, Color.Yellow);
        }

        // ─── HELPER ──────────────────────────────────────────────────────────────

        private Color GetFarbe(SignalTyp t) => t switch
        {
            SignalTyp.Spring        => SpringFarbe,
            SignalTyp.SellingClimax => ScFarbe,
            SignalTyp.Upthrust      => UpthrustFarbe,
            SignalTyp.BuyingClimax  => BcFarbe,
            _                       => Color.White
        };

        private string GetLabel(SignalTyp t) => t switch
        {
            SignalTyp.Spring        => "Spring",
            SignalTyp.SellingClimax => "SC",
            SignalTyp.Upthrust      => "Upthrust",
            SignalTyp.BuyingClimax  => "BC",
            _                       => ""
        };
    }
}
