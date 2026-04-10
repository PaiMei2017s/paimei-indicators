// ============================================================
//  WickPaiPocSignal — ATAS Indikator
//
//  SHORT: Bearish Kerze + vPOC im oberen Wick + Ask-Imbalance
//  LONG:  Bullish Kerze + vPOC im unteren Wick + Bid-Imbalance
//
//  Version : 1.3  (MaxSL Auto-Filter)
//  Autor   : PaiMei / Claude
// ============================================================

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
    [DisplayName("WickPaiPoc Signal")]
    [Description("SHORT: Bearish + vPOC oben + Ask-Imbalance | LONG: Bullish + vPOC unten + Bid-Imbalance. v1.3")]
    public class WickPaiPocSignal : Indicator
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

        [Display(Name = "vPOC Wick-Schwelle (%)", GroupName = "① Setup", Order = 3,
                 Description = "SHORT: vPOC muss in den oberen X% liegen. LONG: in den unteren X%. z.B. 65 = obere/untere 35%")]
        [Range(50, 95)]
        public int VpocWickProzent { get; set; } = 65;

        [Display(Name = "Imbalance Minimum (%)", GroupName = "① Setup", Order = 4,
                 Description = "SHORT: Ask > Bid um X% im oberen Wick. LONG: Bid > Ask um X% im unteren Wick.")]
        [Range(10, 200)]
        public int ImbalanceProzent { get; set; } = 60;

        [Display(Name = "Mindest-Wick-Größe (Ticks)", GroupName = "① Setup", Order = 5,
                 Description = "Relevanter Wick muss mindestens X Ticks lang sein")]
        [Range(1, 100)]
        public int MinWickTicks { get; set; } = 4;

        // ─── ② SHORT ─────────────────────────────────────────────────────────────

        [Display(Name = "Short aktiv", GroupName = "② Short Signal", Order = 1)]
        public bool ShortAktiv { get; set; } = true;

        [Display(Name = "Vorherige Kerze bullish", GroupName = "② Short Signal", Order = 2,
                 Description = "Bestätigung: Kerze vor der Signalkerze muss bullish sein")]
        public bool ShortVorKerzeBullish { get; set; } = true;

        [Display(Name = "Signal-Farbe Short", GroupName = "② Short Signal", Order = 3)]
        public Color ShortFarbe { get; set; } = Color.OrangeRed;

        // ─── ③ LONG ──────────────────────────────────────────────────────────────

        [Display(Name = "Long aktiv", GroupName = "③ Long Signal", Order = 1)]
        public bool LongAktiv { get; set; } = true;

        [Display(Name = "Vorherige Kerze bearish", GroupName = "③ Long Signal", Order = 2,
                 Description = "Bestätigung: Kerze vor der Signalkerze muss bearish sein")]
        public bool LongVorKerzeBearish { get; set; } = true;

        [Display(Name = "Signal-Farbe Long", GroupName = "③ Long Signal", Order = 3)]
        public Color LongFarbe { get; set; } = Color.LimeGreen;

        // ─── ④ AUTO-TRADING ──────────────────────────────────────────────────────

        [Display(Name = "Auto-Trading aktiv", GroupName = "④ Auto-Trading", Order = 1)]
        public bool AutoTradingEnabled { get; set; } = false;

        [Display(Name = "Kontraktanzahl", GroupName = "④ Auto-Trading", Order = 2)]
        [Range(1, 100)]
        public int Contracts { get; set; } = 1;

        // ─── ⑤ SL / TP ───────────────────────────────────────────────────────────

        [Display(Name = "SL Modus", GroupName = "⑤ SL / TP", Order = 1)]
        public SlTpModus SlModus { get; set; } = SlTpModus.Automatisch;

        [Display(Name = "TP Modus", GroupName = "⑤ SL / TP", Order = 2)]
        public SlTpModus TpModus { get; set; } = SlTpModus.Automatisch;

        [Display(Name = "SL Puffer auto (Ticks)", GroupName = "⑤ SL / TP", Order = 3,
                 Description = "Short: Ticks über Hoch | Long: Ticks unter Tief")]
        [Range(1, 50)]
        public int SlPufferTicks { get; set; } = 2;

        [Display(Name = "Min TP Verhältnis (2 = 2:1)", GroupName = "⑤ SL / TP", Order = 4)]
        [Range(1, 10)]
        public int MinTpVerhaeltnis { get; set; } = 2;

        [Display(Name = "SL manuell (Ticks vom Entry)", GroupName = "⑤ SL / TP", Order = 5)]
        [Range(1, 9999)]
        public int SlManuelTicks { get; set; } = 8;

        [Display(Name = "TP manuell (Ticks vom Entry)", GroupName = "⑤ SL / TP", Order = 6)]
        [Range(1, 9999)]
        public int TpManuelTicks { get; set; } = 16;

        [Display(Name = "Max SL Auto (Ticks)", GroupName = "⑤ SL / TP", Order = 7,
                 Description = "Auto-Modus: Signal wird übersprungen wenn SL-Distanz diesen Wert überschreitet. 0 = kein Limit.")]
        [Range(0, 9999)]
        public int MaxSlAutoTicks { get; set; } = 20;

        public enum SlTpModus
        {
            [Display(Name = "Automatisch")] Automatisch = 0,
            [Display(Name = "Manuell (Ticks)")] Manuell = 1,
        }

        // ─── ⑥ ANZEIGE ───────────────────────────────────────────────────────────

        [Display(Name = "Signal-Pfeil anzeigen", GroupName = "⑥ Anzeige", Order = 1)]
        public bool PfeilAn { get; set; } = true;

        [Display(Name = "HUD anzeigen", GroupName = "⑥ Anzeige", Order = 2)]
        public bool HudAn { get; set; } = true;

        [Display(Name = "HUD Position", GroupName = "⑥ Anzeige", Order = 3)]
        public HudPos HudPosition { get; set; } = HudPos.UntenLinks;

        [Display(Name = "HUD Offset X (px)", GroupName = "⑥ Anzeige", Order = 4)]
        [Range(-2000, 2000)]
        public int HudOffsetX { get; set; } = 10;

        [Display(Name = "HUD Offset Y (px)", GroupName = "⑥ Anzeige", Order = 5)]
        [Range(-2000, 2000)]
        public int HudOffsetY { get; set; } = -10;

        [Display(Name = "HUD Schriftgröße", GroupName = "⑥ Anzeige", Order = 6)]
        [Range(8, 20)]
        public int HudFontSize { get; set; } = 11;

        [Display(Name = "HUD Hintergrund-Alpha", GroupName = "⑥ Anzeige", Order = 7)]
        [Range(0, 255)]
        public int HudBgAlpha { get; set; } = 200;

        [Display(Name = "SL/TP Linien anzeigen", GroupName = "⑥ Anzeige", Order = 8,
                 Description = "Zeichnet horizontale SL- und TP-Linien ab der Signalkerze")]
        public bool SlTpLinienAn { get; set; } = true;

        [Display(Name = "SL/TP Linienlänge (Bars)", GroupName = "⑥ Anzeige", Order = 9,
                 Description = "Wie viele Bars die SL/TP-Linie nach rechts geht (0 = bis zum aktuellen Bar)")]
        [Range(0, 500)]
        public int SlTpLinienLaenge { get; set; } = 5;

        [Display(Name = "SL/TP Label anzeigen", GroupName = "⑥ Anzeige", Order = 10,
                 Description = "Preis-Label am rechten Ende der SL/TP-Linie")]
        public bool SlTpLabelAn { get; set; } = true;

        [Display(Name = "SL Farbe", GroupName = "⑥ Anzeige", Order = 11)]
        public Color SlFarbe { get; set; } = Color.Tomato;

        [Display(Name = "TP Farbe", GroupName = "⑥ Anzeige", Order = 12)]
        public Color TpFarbe { get; set; } = Color.Cyan;

        // ─── ⑦ FRÜHEINSTIEG ──────────────────────────────────────────────────────

        [Display(Name = "Früheinstieg aktiv", GroupName = "⑦ Früheinstieg", Order = 1,
                 Description = "Signal bereits auf der laufenden Kerze, ohne auf deren Schluss zu warten")]
        public bool FruehEinstiegAktiv { get; set; } = false;

        [Display(Name = "Mindest-Kerzendauer (%)", GroupName = "⑦ Früheinstieg", Order = 2,
                 Description = "Wie viel % der Kerze muss abgelaufen sein bevor ein Früheinstieg möglich ist (z.B. 50 = nach 30s bei M1)")]
        [Range(10, 90)]
        public int FruehEinstiegProzent { get; set; } = 50;

        public enum HudPos { ObenLinks = 0, ObenRechts = 1, UntenLinks = 2, UntenRechts = 3 }

        // ─── INTERNE FELDER ──────────────────────────────────────────────────────

        private int     _lastSignalBar = -1;
        private int     _winCount      = 0;
        private int     _lossCount     = 0;
        private bool    _warInPos      = false;
        private string  _letzterFehler = "";
        private decimal _letzterSl     = 0m;
        private decimal _letzterTp     = 0m;
        private string  _letzterTyp    = "";

        // Signal-Bars für Pfeil- und SL/TP-Rendering: Bar, Preis, isLong, SL, TP
        private readonly List<(int Bar, decimal Price, bool IsLong, decimal Sl, decimal Tp)> _signalBars = new();

        // Debug SHORT
        private bool    _dbgShortBearish  = false;
        private bool    _dbgShortWickOk   = false;
        private bool    _dbgShortVpocOk   = false;
        private bool    _dbgShortImbOk    = false;
        private decimal _dbgShortVpoc     = 0m;
        private decimal _dbgShortSchwelle = 0m;
        private decimal _dbgShortImbRatio = 0m;

        // Debug LONG
        private bool    _dbgLongBullish   = false;
        private bool    _dbgLongWickOk    = false;
        private bool    _dbgLongVpocOk    = false;
        private bool    _dbgLongImbOk     = false;
        private decimal _dbgLongVpoc      = 0m;
        private decimal _dbgLongSchwelle  = 0m;
        private decimal _dbgLongImbRatio  = 0m;

        // ─── CONSTRUCTOR ─────────────────────────────────────────────────────────

        public WickPaiPocSignal() : base(true)
        {
            DenyToChangePanel = true;
            EnableCustomDrawing = true;
            SubscribeToDrawingEvents(DrawingLayouts.Final);
            DataSeries[0].IsHidden = true;
        }

        // ─── BERECHNUNG ──────────────────────────────────────────────────────────

        protected override void OnCalculate(int bar, decimal value)
        {
            // ── Früheinstieg: auf laufender Kerze prüfen ─────────────────────────
            if (FruehEinstiegAktiv && bar == CurrentBar && bar >= 2)
            {
                var frC = GetCandle(bar);
                if (frC != null && _lastSignalBar != bar)
                {
                    // TimeFrame in Sekunden (ATAS liefert Minuten als String, z.B. "1" = M1)
                    int frTfSek = 60;
                    try { if (int.TryParse(ChartInfo?.TimeFrame?.ToString(), out int tfMin)) frTfSek = tfMin * 60; } catch { }

                    double frAbgelPct = frTfSek > 0
                        ? (DateTime.Now - frC.Time).TotalSeconds / frTfSek * 100.0
                        : 0;

                    if (frAbgelPct >= FruehEinstiegProzent)
                    {
                        decimal frRange   = frC.High - frC.Low;
                        decimal frMinWick = MinWickTicks * TickGroesse;
                        decimal frVpoc    = frC.MaxVolumePriceInfo?.Price ?? 0m;

                        if (ShortAktiv)
                        {
                            decimal frBodyTop  = Math.Max(frC.Open, frC.Close);
                            decimal frWickOben = frC.High - frBodyTop;
                            decimal frSchwelle = frC.Low + frRange * (VpocWickProzent / 100m);
                            bool frBearish     = IstBearish(frC);
                            bool frWickOk      = frWickOben >= frMinWick;
                            bool frVpocOk      = frVpoc >= frSchwelle;
                            decimal frImbRatio = frWickOk ? CalcImbalance(frC, frBodyTop, frC.High, true) : 0m;
                            bool frImbOk       = frImbRatio >= ImbalanceProzent;

                            if (frBearish && frWickOk && frVpocOk && frImbOk)
                            {
                                decimal entry  = frC.Close;
                                decimal sl     = SlModus == SlTpModus.Manuell
                                    ? entry + SlManuelTicks * TickGroesse
                                    : frC.High + SlPufferTicks * TickGroesse;
                                decimal risiko = sl - entry;
                                decimal risikoTicks = risiko / TickGroesse;
                                bool slZuGross = SlModus == SlTpModus.Automatisch
                                    && MaxSlAutoTicks > 0 && risikoTicks > MaxSlAutoTicks;
                                if (risiko > 0 && !slZuGross)
                                {
                                    decimal tp = TpModus == SlTpModus.Manuell
                                        ? entry - TpManuelTicks * TickGroesse
                                        : entry - risiko * MinTpVerhaeltnis;
                                    if (tp < entry)
                                    {
                                        _lastSignalBar = bar;
                                        _letzterTyp    = "SHORT";
                                        _letzterSl     = sl;
                                        _letzterTp     = tp;
                                        if (PfeilAn) _signalBars.Add((bar, frC.High, false, sl, tp));
                                        if (AutoTradingEnabled) PlaceOrder(false, sl, tp);
                                        return;
                                    }
                                }
                            }
                        }

                        if (LongAktiv)
                        {
                            decimal frBodyBot   = Math.Min(frC.Open, frC.Close);
                            decimal frWickUnten = frBodyBot - frC.Low;
                            decimal frSchwelle  = frC.Low + frRange * ((100 - VpocWickProzent) / 100m);
                            bool frBullish      = IstBullish(frC);
                            bool frWickOk       = frWickUnten >= frMinWick;
                            bool frVpocOk       = frVpoc <= frSchwelle;
                            decimal frImbRatio  = frWickOk ? CalcImbalance(frC, frC.Low, frBodyBot, false) : 0m;
                            bool frImbOk        = frImbRatio >= ImbalanceProzent;

                            if (frBullish && frWickOk && frVpocOk && frImbOk)
                            {
                                decimal entry  = frC.Close;
                                decimal sl     = SlModus == SlTpModus.Manuell
                                    ? entry - SlManuelTicks * TickGroesse
                                    : frC.Low - SlPufferTicks * TickGroesse;
                                decimal risiko = entry - sl;
                                decimal risikoTicks = risiko / TickGroesse;
                                bool slZuGross = SlModus == SlTpModus.Automatisch
                                    && MaxSlAutoTicks > 0 && risikoTicks > MaxSlAutoTicks;
                                if (risiko > 0 && !slZuGross)
                                {
                                    decimal tp = TpModus == SlTpModus.Manuell
                                        ? entry + TpManuelTicks * TickGroesse
                                        : entry + risiko * MinTpVerhaeltnis;
                                    if (tp > entry)
                                    {
                                        _lastSignalBar = bar;
                                        _letzterTyp    = "LONG";
                                        _letzterSl     = sl;
                                        _letzterTp     = tp;
                                        if (PfeilAn) _signalBars.Add((bar, frC.Low, true, sl, tp));
                                        if (AutoTradingEnabled) PlaceOrder(true, sl, tp);
                                        return;
                                    }
                                }
                            }
                        }
                    }
                }
            }

            // ── Normaler Trigger: nur auf der gerade geschlossenen Kerze ────────
            if (bar != CurrentBar - 1) return;
            if (bar < 3) return;

            var candle = GetCandle(bar);
            if (candle == null) return;

            TrackPosition();

            int targetBar = bar - 1;
            if (targetBar == _lastSignalBar) return;

            var c = GetCandle(targetBar);
            if (c == null) return;

            decimal range = c.High - c.Low;
            if (range <= 0) return;

            decimal minWick = MinWickTicks * TickGroesse;
            decimal vpoc    = c.MaxVolumePriceInfo?.Price ?? 0m;

            // ── SHORT CHECK ──────────────────────────────────────────────────────
            if (ShortAktiv)
            {
                decimal bodyTop   = Math.Max(c.Open, c.Close);
                decimal wickOben  = c.High - bodyTop;
                decimal schwelleS = c.Low + range * (VpocWickProzent / 100m);

                _dbgShortBearish  = IstBearish(c);
                _dbgShortWickOk   = wickOben >= minWick;
                _dbgShortVpoc     = vpoc;
                _dbgShortSchwelle = schwelleS;
                _dbgShortVpocOk   = vpoc >= schwelleS;
                _dbgShortImbRatio = _dbgShortWickOk ? CalcImbalance(c, bodyTop, c.High, true) : 0m;
                _dbgShortImbOk    = _dbgShortImbRatio >= ImbalanceProzent;

                if (_dbgShortBearish && _dbgShortWickOk && _dbgShortVpocOk && _dbgShortImbOk)
                {
                    bool vorKerzeOk = !ShortVorKerzeBullish ||
                        (GetCandle(targetBar - 1) is var cp && cp != null && IstBullish(cp));
                    if (vorKerzeOk)
                    {
                        decimal entry  = c.Close;
                        decimal sl     = SlModus == SlTpModus.Manuell
                            ? entry + SlManuelTicks * TickGroesse
                            : c.High + SlPufferTicks * TickGroesse;
                        decimal risiko = sl - entry;
                        decimal risikoTicks = risiko / TickGroesse;
                        bool slZuGross = SlModus == SlTpModus.Automatisch
                            && MaxSlAutoTicks > 0 && risikoTicks > MaxSlAutoTicks;
                        if (risiko > 0 && !slZuGross)
                        {
                            decimal tp = TpModus == SlTpModus.Manuell
                                ? entry - TpManuelTicks * TickGroesse
                                : entry - risiko * MinTpVerhaeltnis;
                            if (tp < entry)
                            {
                                _lastSignalBar = targetBar;
                                _letzterTyp    = "SHORT";
                                _letzterSl     = sl;
                                _letzterTp     = tp;
                                if (PfeilAn) _signalBars.Add((targetBar, c.High, false, sl, tp));
                                if (AutoTradingEnabled) PlaceOrder(false, sl, tp);
                                return;
                            }
                        }
                    }
                }
            }

            // ── LONG CHECK ───────────────────────────────────────────────────────
            if (LongAktiv)
            {
                decimal bodyBot   = Math.Min(c.Open, c.Close);
                decimal wickUnten = bodyBot - c.Low;
                decimal schwelleL = c.Low + range * ((100 - VpocWickProzent) / 100m);

                _dbgLongBullish   = IstBullish(c);
                _dbgLongWickOk    = wickUnten >= minWick;
                _dbgLongVpoc      = vpoc;
                _dbgLongSchwelle  = schwelleL;
                _dbgLongVpocOk    = vpoc <= schwelleL;
                _dbgLongImbRatio  = _dbgLongWickOk ? CalcImbalance(c, c.Low, bodyBot, false) : 0m;
                _dbgLongImbOk     = _dbgLongImbRatio >= ImbalanceProzent;

                if (_dbgLongBullish && _dbgLongWickOk && _dbgLongVpocOk && _dbgLongImbOk)
                {
                    bool vorKerzeOk = !LongVorKerzeBearish ||
                        (GetCandle(targetBar - 1) is var cp && cp != null && IstBearish(cp));
                    if (vorKerzeOk)
                    {
                        decimal entry  = c.Close;
                        decimal sl     = SlModus == SlTpModus.Manuell
                            ? entry - SlManuelTicks * TickGroesse
                            : c.Low - SlPufferTicks * TickGroesse;
                        decimal risiko = entry - sl;
                        decimal risikoTicks = risiko / TickGroesse;
                        bool slZuGross = SlModus == SlTpModus.Automatisch
                            && MaxSlAutoTicks > 0 && risikoTicks > MaxSlAutoTicks;
                        if (risiko > 0 && !slZuGross)
                        {
                            decimal tp = TpModus == SlTpModus.Manuell
                                ? entry + TpManuelTicks * TickGroesse
                                : entry + risiko * MinTpVerhaeltnis;
                            if (tp > entry)
                            {
                                _lastSignalBar = targetBar;
                                _letzterTyp    = "LONG";
                                _letzterSl     = sl;
                                _letzterTp     = tp;
                                if (PfeilAn) _signalBars.Add((targetBar, c.Low, true, sl, tp));
                                if (AutoTradingEnabled) PlaceOrder(true, sl, tp);
                            }
                        }
                    }
                }
            }
        }

        // ─── IMBALANCE BERECHNUNG ────────────────────────────────────────────────

        // isShort=true  → Ask > Bid im oberen Wick
        // isShort=false → Bid > Ask im unteren Wick
        private decimal CalcImbalance(IndicatorCandle c, decimal wickFrom, decimal wickTo, bool isShort)
        {
            decimal totalBid = 0m, totalAsk = 0m;
            try
            {
                decimal price = wickFrom + TickGroesse;
                decimal limit = wickTo  + TickGroesse * 0.5m;
                while (price <= limit)
                {
                    var pvi = c.GetPriceVolumeInfo(price);
                    if (pvi != null) { totalBid += pvi.Bid; totalAsk += pvi.Ask; }
                    price += TickGroesse;
                }
            }
            catch { return 0m; }

            if (isShort)
            {
                // Ask > Bid?
                if (totalBid <= 0) return totalAsk > 0 ? 999m : 0m;
                return Math.Round((totalAsk - totalBid) / totalBid * 100m, 1);
            }
            else
            {
                // Bid > Ask?
                if (totalAsk <= 0) return totalBid > 0 ? 999m : 0m;
                return Math.Round((totalBid - totalAsk) / totalAsk * 100m, 1);
            }
        }

        // ─── RICHTUNG ────────────────────────────────────────────────────────────

        private bool IstBearish(IndicatorCandle c)
        {
            if (KerzenRichtung == KerzenModus.Midpoint)
                return c.Open > (c.High + c.Low) / 2m && c.Close < (c.High + c.Low) / 2m;
            return c.Close < c.Open;
        }

        private bool IstBullish(IndicatorCandle c)
        {
            if (KerzenRichtung == KerzenModus.Midpoint)
                return c.Open < (c.High + c.Low) / 2m && c.Close > (c.High + c.Low) / 2m;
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
                    Comment        = isLong ? "WICKPAIPOC LONG" : "WICKPAIPOC SHORT"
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
            string posStr = !inPosD ? "Flat"
                : (TradingManager?.Position?.Volume > 0 ? "LONG aktiv" : "SHORT aktiv");
            string info = $"Short:{(ShortAktiv?"AN":"AUS")} Long:{(LongAktiv?"AN":"AUS")}";
            string sigD = string.IsNullOrEmpty(_letzterTyp) ? ""
                : $"{_letzterTyp} SL:{_letzterSl:F2} TP:{_letzterTp:F2}";
            PaiMeiStatusWriter.Schreibe("wickpaipoc.txt",
                AutoTradingEnabled, posStr, _winCount, _lossCount, info, sigD);

            var region = ChartInfo.Region;

            // ── Pfeile + SL/TP-Linien ────────────────────────────────────────────
            if (PfeilAn || SlTpLinienAn)
            {
                var fntLabel = new RenderFont("Arial", 9);

                foreach (var sig in _signalBars)
                {
                    int xStart = ChartInfo.GetXByBar(sig.Bar);
                    if (xStart < 0 || xStart > region.Width) continue;

                    Color col = sig.IsLong ? LongFarbe : ShortFarbe;

                    // ── Pfeil ────────────────────────────────────────────────────
                    if (PfeilAn)
                    {
                        var pen = new RenderPen(col, 2);
                        int s   = 8;

                        if (sig.IsLong)
                        {
                            int y = ChartInfo.GetYByPrice(sig.Price - 3 * TickGroesse);
                            context.DrawLine(pen, xStart,     y,     xStart - s, y + s * 2);
                            context.DrawLine(pen, xStart,     y,     xStart + s, y + s * 2);
                            context.DrawLine(pen, xStart - s, y + s * 2, xStart + s, y + s * 2);
                        }
                        else
                        {
                            int y = ChartInfo.GetYByPrice(sig.Price + 3 * TickGroesse);
                            context.DrawLine(pen, xStart,     y,     xStart - s, y - s * 2);
                            context.DrawLine(pen, xStart,     y,     xStart + s, y - s * 2);
                            context.DrawLine(pen, xStart - s, y - s * 2, xStart + s, y - s * 2);
                        }
                    }

                    // ── SL/TP-Linien ─────────────────────────────────────────────
                    if (SlTpLinienAn && sig.Sl != 0m && sig.Tp != 0m)
                    {
                        // Endpunkt: fester Abstand oder bis zum aktuellen Bar
                        int endBar  = SlTpLinienLaenge > 0
                            ? sig.Bar + SlTpLinienLaenge
                            : CurrentBar - 1;
                        int xEnd = ChartInfo.GetXByBar(endBar);
                        if (xEnd < xStart) xEnd = xStart + 40; // Mindestlänge

                        // SL-Linie
                        var penSl = new RenderPen(SlFarbe, 1);
                        int ySl   = ChartInfo.GetYByPrice(sig.Sl);
                        context.DrawLine(penSl, xStart, ySl, xEnd, ySl);

                        // TP-Linie
                        var penTp = new RenderPen(TpFarbe, 1);
                        int yTp   = ChartInfo.GetYByPrice(sig.Tp);
                        context.DrawLine(penTp, xStart, yTp, xEnd, yTp);

                        // Labels am rechten Ende
                        if (SlTpLabelAn)
                        {
                            int labelX = xEnd + 3;
                            if (labelX < region.Width - 60)
                            {
                                context.DrawString($"SL {sig.Sl:F2}", fntLabel, SlFarbe, labelX, ySl - 7);
                                context.DrawString($"TP {sig.Tp:F2}", fntLabel, TpFarbe, labelX, yTp - 7);
                            }
                        }
                    }
                }
            }

            if (!HudAn) return;

            int lineH = HudFontSize + 7;
            var fnt   = new RenderFont("Arial", HudFontSize);
            var fntSm = new RenderFont("Arial", HudFontSize - 1);
            int estH  = lineH * 16;

            int hx, hy;
            switch (HudPosition)
            {
                case HudPos.ObenRechts:  hx = region.Width - 300; hy = 8; break;
                case HudPos.UntenLinks:  hx = 8; hy = region.Height - estH - 8; break;
                case HudPos.UntenRechts: hx = region.Width - 300; hy = region.Height - estH - 8; break;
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

            // Titel
            bool   inPos = TradingManager?.Position?.Volume != 0;
            string posT  = !inPos ? "Flat"
                : TradingManager.Position.Volume > 0 ? "LONG aktiv" : "SHORT aktiv";
            Color  posC  = !inPos ? Color.Gray
                : TradingManager.Position.Volume > 0 ? Color.LimeGreen : Color.OrangeRed;
            string atT   = AutoTradingEnabled ? "Auto: AN" : "Auto: AUS";

            DrawHudLine($"WickPaiPoc  |  {atT}", fnt,
                AutoTradingEnabled ? Color.LimeGreen : Color.White);

            int    tot = _winCount + _lossCount;
            double q   = tot > 0 ? Math.Round(_winCount * 100.0 / tot, 1) : 0;
            DrawHudLine($"W:{_winCount}  L:{_lossCount}  Q:{q}%  |  {posT}", fnt, posC);

            // ── SHORT DEBUG ──────────────────────────────────────────────────────
            DrawHudLine($"── SHORT {(ShortAktiv ? "" : "(inaktiv)")} ─────────────────────",
                fntSm, ShortAktiv ? Color.OrangeRed : Color.DimGray);

            if (ShortAktiv)
            {
                DrawHudLine($"Bearish:   {_dbgShortBearish}",
                    fntSm, _dbgShortBearish ? Color.LimeGreen : Color.OrangeRed);
                DrawHudLine($"Wick ok:   {_dbgShortWickOk}  (Min {MinWickTicks}T)",
                    fntSm, _dbgShortWickOk ? Color.LimeGreen : Color.OrangeRed);
                DrawHudLine($"vPOC:      {_dbgShortVpoc:F2}  ≥ {_dbgShortSchwelle:F2}  →  {_dbgShortVpocOk}",
                    fntSm, _dbgShortVpocOk ? Color.LimeGreen : Color.OrangeRed);
                DrawHudLine($"Ask-Imb:   {_dbgShortImbRatio:F1}%  ≥ {ImbalanceProzent}%  →  {_dbgShortImbOk}",
                    fntSm, _dbgShortImbOk ? Color.LimeGreen : Color.OrangeRed);
            }

            // ── LONG DEBUG ───────────────────────────────────────────────────────
            DrawHudLine($"── LONG {(LongAktiv ? "" : "(inaktiv)")} ──────────────────────",
                fntSm, LongAktiv ? Color.LimeGreen : Color.DimGray);

            if (LongAktiv)
            {
                DrawHudLine($"Bullish:   {_dbgLongBullish}",
                    fntSm, _dbgLongBullish ? Color.LimeGreen : Color.OrangeRed);
                DrawHudLine($"Wick ok:   {_dbgLongWickOk}  (Min {MinWickTicks}T)",
                    fntSm, _dbgLongWickOk ? Color.LimeGreen : Color.OrangeRed);
                DrawHudLine($"vPOC:      {_dbgLongVpoc:F2}  ≤ {_dbgLongSchwelle:F2}  →  {_dbgLongVpocOk}",
                    fntSm, _dbgLongVpocOk ? Color.LimeGreen : Color.OrangeRed);
                DrawHudLine($"Bid-Imb:   {_dbgLongImbRatio:F1}%  ≥ {ImbalanceProzent}%  →  {_dbgLongImbOk}",
                    fntSm, _dbgLongImbOk ? Color.LimeGreen : Color.OrangeRed);
            }

            // Letztes Signal
            if (!string.IsNullOrEmpty(_letzterTyp))
            {
                Color sc = _letzterTyp == "LONG" ? Color.LimeGreen : Color.OrangeRed;
                DrawHudLine($"Signal: {_letzterTyp}  SL:{_letzterSl:F2}  TP:{_letzterTp:F2}", fntSm, sc);
            }

            if (!string.IsNullOrEmpty(_letzterFehler))
                DrawHudLine($">> {_letzterFehler}", fntSm, Color.Yellow);
        }
    }
}
