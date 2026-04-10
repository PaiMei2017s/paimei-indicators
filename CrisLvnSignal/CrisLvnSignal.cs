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
using PaiMeiIndicators;

namespace CrisLvnVbk
{
    [DisplayName("Cris LVN Signal")]
    [Description("Long/Short entry an LVN. Funktioniert auf allen Märkten und Timeframes.")]
    public class CrisLvnSignal : Indicator
    {
        // ─── ① SETUP ─────────────────────────────────────────────────────────────

        [Display(Name = "Tick-Größe", GroupName = "① Setup", Order = 1,
                 Description = "z.B. 0.25 für ES, 0.01 für MNQ, 0.25 für CL")]
        public decimal TickGroesse { get; set; } = 0.25m;

        [Display(Name = "LVN-Toleranz in Ticks", GroupName = "① Setup", Order = 2)]
        [Range(1, 50)]
        public int LvnToleranzTicks { get; set; } = 5;

        [Display(Name = "vPOC im Wick (%)", GroupName = "① Setup", Order = 3,
                 Description = "Short: vPOC im oberen X%. Long: im unteren X%.")]
        [Range(50, 95)]
        public int VpocWickProzent { get; set; } = 60;

        [Display(Name = "Kerzenrichtung", GroupName = "① Setup", Order = 4)]
        public KerzenModus KerzenRichtung { get; set; } = KerzenModus.Farbe;

        public enum KerzenModus
        {
            [Display(Name = "Farbe (für Renko/Range)")] Farbe = 0,
            [Display(Name = "Midpoint (für Zeit-Charts 1m/5m...)")] Midpoint = 1,
        }

        // ─── ② AUTO-TRADING ──────────────────────────────────────────────────────

        [Display(Name = "Short aktiv", GroupName = "② Auto-Trading", Order = 1)]
        public bool ShortAktiv { get; set; } = true;

        [Display(Name = "Long aktiv", GroupName = "② Auto-Trading", Order = 2)]
        public bool LongAktiv { get; set; } = true;

        [Display(Name = "Auto-Trading aktiv", GroupName = "② Auto-Trading", Order = 3)]
        public bool AutoTradingEnabled { get; set; } = false;

        [Display(Name = "Kontraktanzahl", GroupName = "② Auto-Trading", Order = 4)]
        [Range(1, 100)]
        public int Contracts { get; set; } = 1;

        // ─── ③ SL/TP ─────────────────────────────────────────────────────────────

        [Display(Name = "SL Modus", GroupName = "③ SL / TP", Order = 1)]
        public SlTpModus SlModus { get; set; } = SlTpModus.Automatisch;

        [Display(Name = "TP Modus", GroupName = "③ SL / TP", Order = 2)]
        public SlTpModus TpModus { get; set; } = SlTpModus.Automatisch;

        [Display(Name = "SL Puffer auto (Ticks über/unter Hoch/Tief)", GroupName = "③ SL / TP", Order = 3)]
        [Range(1, 50)]
        public int SlPufferTicks { get; set; } = 2;

        [Display(Name = "Min TP Verhältnis auto (2 = 2:1)", GroupName = "③ SL / TP", Order = 4)]
        [Range(1, 10)]
        public int MinTpVerhaeltnis { get; set; } = 2;

        [Display(Name = "SL manuell (Ticks vom Entry)", GroupName = "③ SL / TP", Order = 5,
                 Description = "Nur aktiv wenn SL Modus = Manuell")]
        [Range(1, 9999)]
        public int SlManuelTicks { get; set; } = 20;

        [Display(Name = "TP manuell (Ticks vom Entry)", GroupName = "③ SL / TP", Order = 6,
                 Description = "Nur aktiv wenn TP Modus = Manuell")]
        [Range(1, 9999)]
        public int TpManuelTicks { get; set; } = 40;

        public enum SlTpModus
        {
            [Display(Name = "Automatisch")] Automatisch = 0,
            [Display(Name = "Manuell (Ticks)")] Manuell = 1,
        }

        // ─── ④ ANZEIGE ───────────────────────────────────────────────────────────

        [Display(Name = "HUD Position", GroupName = "④ Anzeige", Order = 1)]
        public HudPos HudPosition { get; set; } = HudPos.UntenRechts;

        [Display(Name = "HUD Offset X (px)", GroupName = "④ Anzeige", Order = 2)]
        [Range(-2000, 2000)]
        public int HudOffsetX { get; set; } = -120;

        [Display(Name = "HUD Offset Y (px)", GroupName = "④ Anzeige", Order = 3)]
        [Range(-2000, 2000)]
        public int HudOffsetY { get; set; } = -20;

        public enum HudPos { ObenLinks = 0, ObenRechts = 1, UntenLinks = 2, UntenRechts = 3 }

        // ─── ⑤ HUD ZEILEN ────────────────────────────────────────────────────────

        [Display(Name = "Status anzeigen", GroupName = "⑤ HUD Zeilen", Order = 1)]
        public bool ZeileStatusAn { get; set; } = true;
        [Display(Name = "Status Farbe", GroupName = "⑤ HUD Zeilen", Order = 2)]
        public Color ZeileStatusFarbe { get; set; } = Color.White;
        [Display(Name = "Status Schriftgröße", GroupName = "⑤ HUD Zeilen", Order = 3)]
        [Range(7, 24)] public int ZeileStatusGroesse { get; set; } = 10;

        [Display(Name = "Stats anzeigen (W/L)", GroupName = "⑤ HUD Zeilen", Order = 4)]
        public bool ZeileStatsAn { get; set; } = true;
        [Display(Name = "Stats Farbe", GroupName = "⑤ HUD Zeilen", Order = 5)]
        public Color ZeileStatsFarbe { get; set; } = Color.LightGray;
        [Display(Name = "Stats Schriftgröße", GroupName = "⑤ HUD Zeilen", Order = 6)]
        [Range(7, 24)] public int ZeileStatsGroesse { get; set; } = 9;

        [Display(Name = "Modus anzeigen (Auto/LVN)", GroupName = "⑤ HUD Zeilen", Order = 7)]
        public bool ZeileModusAn { get; set; } = true;
        [Display(Name = "Modus Farbe", GroupName = "⑤ HUD Zeilen", Order = 8)]
        public Color ZeileModusFarbe { get; set; } = Color.LimeGreen;
        [Display(Name = "Modus Schriftgröße", GroupName = "⑤ HUD Zeilen", Order = 9)]
        [Range(7, 24)] public int ZeileModusGroesse { get; set; } = 9;

        [Display(Name = "Debug anzeigen", GroupName = "⑤ HUD Zeilen", Order = 10)]
        public bool ZeileDebugAn { get; set; } = true;
        [Display(Name = "Debug Farbe", GroupName = "⑤ HUD Zeilen", Order = 11)]
        public Color ZeileDebugFarbe { get; set; } = Color.Gray;
        [Display(Name = "Debug Schriftgröße", GroupName = "⑤ HUD Zeilen", Order = 12)]
        [Range(7, 24)] public int ZeileDebugGroesse { get; set; } = 8;

        // ─── INTERNE FELDER ──────────────────────────────────────────────────────

        private int _winCount = 0;
        private int _lossCount = 0;
        private bool _warInPos = false;
        private decimal _letztePnl = 0m;
        private DateTime _lastTradeDate = DateTime.MinValue;
        private int _lastSignalBar = -1;
        private string _letzterFehler = "";
        private decimal _letzterSl = 0m;
        private decimal _letzterTp = 0m;
        private string _letzterTyp = "";

        public CrisLvnSignal() : base(true)
        {
            DenyToChangePanel = true;
            EnableCustomDrawing = true;
            SubscribeToDrawingEvents(DrawingLayouts.Final);
            DataSeries[0].IsHidden = true;
        }

        // ─── LVN LESEN ───────────────────────────────────────────────────────────

        private List<decimal> LvnListe()
        {
            var l = new List<decimal>();
            try
            {
                var info = ChartInfo?.DrawingObjectsListInfo;
                if (info == null) return l;
                string[] candidates = { "HorizontalLines", "Lines", "DrawingObjects", "Objects" };
                foreach (var name in candidates)
                {
                    var prop = info.GetType().GetProperty(name);
                    if (prop == null) continue;
                    var coll = prop.GetValue(info) as System.Collections.IEnumerable;
                    if (coll == null) continue;
                    foreach (var item in coll)
                    {
                        if (item == null) continue;
                        foreach (var pn in new[] { "Price", "PriceLevel", "Value" })
                        {
                            var pp = item.GetType().GetProperty(pn);
                            if (pp == null) continue;
                            var v = pp.GetValue(item);
                            if (v is decimal d && d > 0) { l.Add(d); break; }
                            if (v is double db && db > 0) { l.Add((decimal)db); break; }
                        }
                    }
                    if (l.Count > 0) break;
                }
            }
            catch { }
            l.Sort();
            return l;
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

        private bool IstInPosition()
        {
            if (TradingManager?.Position == null) return false;
            return TradingManager.Position.Volume != 0;
        }

        // ─── BERECHNUNG ──────────────────────────────────────────────────────────

        protected override void OnCalculate(int bar, decimal value)
        {
            var candle = GetCandle(bar);
            if (candle == null) return;

            var today = GetCandle(CurrentBar - 1).Time.Date;
            if (today != _lastTradeDate) { _lastTradeDate = today; _lastSignalBar = -1; }

            if (bar == CurrentBar - 1) TrackPosition();
            if (bar != CurrentBar - 1) return;
            if (bar < 3) return;

            int targetBar = bar - 1;
            if (targetBar == _lastSignalBar) return;

            var c = GetCandle(targetBar);
            if (c == null) return;

            var lvns = LvnListe();
            if (lvns.Count == 0) return;

            decimal range = c.High - c.Low;
            if (range <= 0) return;

            decimal toleranz = LvnToleranzTicks * TickGroesse;
            decimal vpoc = c.MaxVolumePriceInfo.Price;
            bool posFrei = TradingManager?.Position == null || TradingManager.Position.Volume == 0;

            var cP1 = GetCandle(targetBar - 1);
            var cP2 = GetCandle(targetBar - 2);
            if (cP1 == null || cP2 == null) return;

            // ── SHORT ────────────────────────────────────────────────────────────
            if (ShortAktiv && IstBearish(c))
            {
                decimal schwelle = c.Low + range * (VpocWickProzent / 100m);
                if (vpoc >= schwelle)
                {
                    decimal lvnMatch = 0;
                    foreach (var lvn in lvns)
                        if (Math.Abs(c.High - lvn) <= toleranz)
                        { lvnMatch = lvn; break; }

                    if (lvnMatch > 0 && cP1.Close > cP2.Close)
                    {
                        decimal sl = SlModus == SlTpModus.Manuell
                            ? c.Close + SlManuelTicks * TickGroesse
                            : c.High + SlPufferTicks * TickGroesse;

                        decimal risiko = sl - c.Close;
                        if (risiko > 0)
                        {
                            decimal tp = TpModus == SlTpModus.Manuell
                                ? c.Close - TpManuelTicks * TickGroesse
                                : CalcTp(c.Close, false, risiko, lvns);

                            if (tp > 0 && tp < c.Close)
                            {
                                _lastSignalBar = targetBar;
                                _letzterTyp = "SHORT";
                                _letzterSl = sl; _letzterTp = tp;
                                if (AutoTradingEnabled && posFrei)
                                    PlaceOrder(false, sl, tp);
                                return;
                            }
                        }
                    }
                }
            }

            // ── LONG ─────────────────────────────────────────────────────────────
            if (LongAktiv && IstBullish(c))
            {
                decimal schwelle = c.Low + range * ((100 - VpocWickProzent) / 100m);
                if (vpoc <= schwelle)
                {
                    decimal lvnMatch = 0;
                    foreach (var lvn in lvns)
                        if (Math.Abs(c.Low - lvn) <= toleranz)
                        { lvnMatch = lvn; break; }

                    if (lvnMatch > 0 && cP1.Close < cP2.Close)
                    {
                        decimal sl = SlModus == SlTpModus.Manuell
                            ? c.Close - SlManuelTicks * TickGroesse
                            : c.Low - SlPufferTicks * TickGroesse;

                        decimal risiko = c.Close - sl;
                        if (risiko > 0)
                        {
                            decimal tp = TpModus == SlTpModus.Manuell
                                ? c.Close + TpManuelTicks * TickGroesse
                                : CalcTp(c.Close, true, risiko, lvns);

                            if (tp > 0 && tp > c.Close)
                            {
                                _lastSignalBar = targetBar;
                                _letzterTyp = "LONG";
                                _letzterSl = sl; _letzterTp = tp;
                                if (AutoTradingEnabled && posFrei)
                                    PlaceOrder(true, sl, tp);
                            }
                        }
                    }
                }
            }
        }

        // ─── TP AUTO ─────────────────────────────────────────────────────────────

        private decimal CalcTp(decimal entry, bool isLong, decimal risiko, List<decimal> lvns)
        {
            decimal tp2zu1 = isLong ? entry + risiko * MinTpVerhaeltnis : entry - risiko * MinTpVerhaeltnis;
            decimal naechste = 0;
            decimal minDist = decimal.MaxValue;
            foreach (var lvn in lvns)
            {
                if (isLong) { if (lvn <= entry) continue; } else { if (lvn >= entry) continue; }
                decimal d = isLong ? lvn - entry : entry - lvn;
                if (d < minDist) { minDist = d; naechste = lvn; }
            }
            if (naechste > 0)
            {
                decimal dist = isLong ? naechste - entry : entry - naechste;
                if (dist < risiko * 0.8m) return 0;
                return dist < risiko * MinTpVerhaeltnis ? naechste : tp2zu1;
            }
            return tp2zu1;
        }

        // ─── ORDER ───────────────────────────────────────────────────────────────

        private async void PlaceOrder(bool isLong, decimal sl, decimal tp)
        {
            if (TradingManager == null) { _letzterFehler = "TradingMgr null"; return; }
            try
            {
                var order = new Order
                {
                    Portfolio = TradingManager.Portfolio,
                    Security = TradingManager.Security,
                    Type = OrderTypes.Market,
                    Direction = isLong ? OrderDirections.Buy : OrderDirections.Sell,
                    QuantityToFill = Contracts,
                    Comment = isLong ? "CRIS LVN LONG" : "CRIS LVN SHORT"
                };
                _letzterFehler = "Sending...";
                await TradingManager.OpenOrderAsync(order, true, false, false);
                await System.Threading.Tasks.Task.Delay(1000);
                TradingManager.SetStopLoss(new PriceUnit(sl, PriceUnitTypes.Price));
                TradingManager.SetTakeProfit(new PriceUnit(tp, PriceUnitTypes.Price));
                _letzterFehler = $"{(isLong ? "LONG" : "SHORT")} OK SL:{sl:F2} TP:{tp:F2}";
            }
            catch (Exception ex) { _letzterFehler = $"ERR: {ex.Message}"; }
        }

        // ─── POSITION TRACKING ───────────────────────────────────────────────────

        private void TrackPosition()
        {
            bool inPos = IstInPosition();
            if (TradingManager != null && _warInPos && !inPos)
            {
                decimal pnl = TradingManager.Position?.RealizedPnL ?? 0m;
                if (pnl >= 0) _winCount++; else _lossCount++;
                _letztePnl = pnl;
            }
            _warInPos = inPos;
        }

        // ─── RENDERING ───────────────────────────────────────────────────────────

        protected override void OnRender(RenderContext context, DrawingLayouts layout)
        {
            if (ChartInfo == null || CurrentBar <= 0) return;
            var region = ChartInfo.Region;

            // ── PaiMei Dashboard Status (läuft immer) ────────────────────────────
            bool inPosD = IstInPosition();
            string posStrD = !inPosD ? "Flat"
                : (TradingManager?.Position?.Volume > 0 ? "LONG aktiv" : "SHORT aktiv");
            var lvnsDash = LvnListe();
            string infoD = $"LVN:{lvnsDash.Count} Tol:{LvnToleranzTicks}T";
            string sigD  = string.IsNullOrEmpty(_letzterTyp) ? ""
                : $"{_letzterTyp} SL:{_letzterSl:F2} TP:{_letzterTp:F2}";
            PaiMeiStatusWriter.Schreibe("crislvnsignal.txt",
                AutoTradingEnabled, posStrD, _winCount, _lossCount, infoD, sigD);

            int tot = _winCount + _lossCount;
            double q = tot > 0 ? Math.Round(_winCount * 100.0 / tot, 1) : 0;
            var lvns = LvnListe();

            string posText = !IstInPosition() ? "Flat"
                : TradingManager?.Position?.Volume > 0 ? "LONG aktiv" : "SHORT aktiv";
            Color posCol = !IstInPosition() ? Color.Gray
                : TradingManager?.Position?.Volume > 0 ? Color.LimeGreen : Color.OrangeRed;

            string mode = (ShortAktiv && LongAktiv) ? "L+S" : ShortAktiv ? "Short" : LongAktiv ? "Long" : "OFF";
            string atText = AutoTradingEnabled ? "Auto: AN" : "Auto: AUS";
            string slMode = $"SL:{(SlModus == SlTpModus.Manuell ? $"{SlManuelTicks}T" : "Auto")} TP:{(TpModus == SlTpModus.Manuell ? $"{TpManuelTicks}T" : "Auto")}";
            string kerze = KerzenRichtung == KerzenModus.Midpoint ? "Midpoint" : "Farbe";

            // Calcola posizione base
            int lineH = ZeileStatusGroesse + 4;
            int boxH = lineH * 15;
            int boxW = 440;
            int x, y;
            switch (HudPosition)
            {
                case HudPos.ObenRechts: x = region.Width - boxW - 8; y = 8; break;
                case HudPos.UntenLinks: x = 8; y = region.Height - boxH; break;
                case HudPos.UntenRechts: x = region.Width - boxW - 8; y = region.Height - boxH; break;
                default: x = 8; y = 8; break;
            }
            x += HudOffsetX; y += HudOffsetY;

            int cy = y;

            // Riga 1: Status
            if (ZeileStatusAn)
            {
                var f = new RenderFont("Arial", ZeileStatusGroesse);
                context.DrawString($"LVN Signal [{mode}]  |  {posText}", f, posCol, x, cy);
                cy += ZeileStatusGroesse + 4;
            }

            // Riga 2: Stats W/L
            if (ZeileStatsAn)
            {
                var f = new RenderFont("Arial", ZeileStatsGroesse);
                context.DrawString($"W:{_winCount} L:{_lossCount} Q:{q}%  |  {slMode}", f, ZeileStatsFarbe, x, cy);
                cy += ZeileStatsGroesse + 4;
            }

            // Riga 3: Modus
            if (ZeileModusAn)
            {
                var f = new RenderFont("Arial", ZeileModusGroesse);
                Color mc = AutoTradingEnabled ? Color.LimeGreen : Color.DimGray;
                context.DrawString($"{atText}  |  LVN:{lvns.Count}  |  Kerze:{kerze}", f, mc, x, cy);
                cy += ZeileModusGroesse + 4;
            }

            // Riga 4+: Debug
            if (ZeileDebugAn)
            {
                try
                {
                    var c = GetCandle(CurrentBar - 1);
                    if (c != null)
                    {
                        var f = new RenderFont("Arial", ZeileDebugGroesse);
                        int dlh = ZeileDebugGroesse + 3;
                        decimal range = c.High - c.Low;
                        decimal vpoc = c.MaxVolumePriceInfo.Price;
                        decimal mid = (c.High + c.Low) / 2m;
                        decimal schwS = range > 0 ? c.Low + range * (VpocWickProzent / 100m) : 0;
                        decimal schwL = range > 0 ? c.Low + range * ((100 - VpocWickProzent) / 100m) : 0;
                        bool bearish = IstBearish(c);
                        bool bullish = IstBullish(c);
                        decimal toleranz = LvnToleranzTicks * TickGroesse;
                        decimal lvnS = 0, lvnL = 0;
                        foreach (var lvn in lvns)
                        {
                            if (lvnS == 0 && Math.Abs(c.High - lvn) <= toleranz) lvnS = lvn;
                            if (lvnL == 0 && Math.Abs(c.Low - lvn) <= toleranz) lvnL = lvn;
                        }

                        // Linea separatrice
                        context.DrawString("── DEBUG ──────────────────────", f, ZeileDebugFarbe, x, cy); cy += dlh;

                        // LVN caricate
                        string lvnStr = lvns.Count > 0
                            ? string.Join(" | ", lvns.ConvertAll(l => l.ToString("F2")))
                            : "KEINE — Linien mit H zeichnen!";
                        context.DrawString($"LVN: {lvnStr}", f, Color.Cyan, x, cy); cy += dlh;

                        // Candela corrente
                        context.DrawString($"Kerze:  O:{c.Open:F2}  H:{c.High:F2}  L:{c.Low:F2}  C:{c.Close:F2}  Mid:{mid:F2}", f, ZeileDebugFarbe, x, cy); cy += dlh;
                        context.DrawString($"Delta: {c.Delta}  Vol: {c.Volume}  vPOC: {vpoc:F2}", f, ZeileDebugFarbe, x, cy); cy += dlh;

                        // Short check
                        bool shortOk = bearish && vpoc >= schwS && lvnS > 0;
                        context.DrawString(
                            $"SHORT: Bear:{bearish} vPOC:{vpoc:F2}≥{schwS:F2}:{vpoc >= schwS} LVN:{(lvnS > 0 ? lvnS.ToString("F2") : "KEINE")}",
                            f, shortOk ? Color.LimeGreen : Color.OrangeRed, x, cy); cy += dlh;

                        // Long check
                        bool longOk = bullish && vpoc <= schwL && lvnL > 0;
                        context.DrawString(
                            $"LONG:  Bull:{bullish} vPOC:{vpoc:F2}≤{schwL:F2}:{vpoc <= schwL} LVN:{(lvnL > 0 ? lvnL.ToString("F2") : "KEINE")}",
                            f, longOk ? Color.LimeGreen : Color.OrangeRed, x, cy); cy += dlh;

                        // Ultimo segnale
                        if (!string.IsNullOrEmpty(_letzterTyp))
                        {
                            Color sc = _letzterTyp == "LONG" ? Color.LimeGreen : Color.OrangeRed;
                            context.DrawString($"Letztes Signal: {_letzterTyp}  SL:{_letzterSl:F2}  TP:{_letzterTp:F2}", f, sc, x, cy); cy += dlh;
                        }

                        // TradingManager
                        string tmOk = TradingManager == null ? "NULL!" : "OK";
                        string vol = TradingManager?.Position?.Volume.ToString() ?? "n/a";
                        context.DrawString($"TradingMgr:{tmOk}  Pos.Vol:{vol}  InPos:{IstInPosition()}", f,
                            TradingManager == null ? Color.Red : Color.LimeGreen, x, cy); cy += dlh;

                        // Ultimo errore/stato
                        if (!string.IsNullOrEmpty(_letzterFehler))
                            context.DrawString($">> {_letzterFehler}", f, Color.Yellow, x, cy);
                    }
                }
                catch { }
            }
        }
    }
}
