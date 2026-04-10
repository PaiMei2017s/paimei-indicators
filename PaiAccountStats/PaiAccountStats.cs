// ============================================================
//  PaiAccountStats — ATAS Indikator
//
//  Account HUD  +  Session / Rolling Statistik  +  Webhooks
//
//  Account-Block : Account, Balance, Available, Open/Closed PnL
//  Session Stats : Win Rate, Trades, Profit Factor, Max DD, Streak
//  Rolling Stats : gleiche Metriken für letzte N Trades
//  Webhooks      : bei Daily-Loss- oder Drawdown-Schwelle → n8n
//
//  Version : 1.0
//  Autor   : PaiMei / Claude
// ============================================================

using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.ComponentModel.DataAnnotations;
using System.Drawing;
using System.Linq;
using System.Net.Http;
using System.Text;
using ATAS.Indicators;
using OFT.Rendering.Context;
using OFT.Rendering.Tools;

namespace PaiMeiIndicators
{
    [DisplayName("PaiAccountStats")]
    [Category("PaiMei")]
    [Description("Account HUD + Session/Rolling Statistik + Threshold Webhooks. v1.0")]
    public class PaiAccountStats : Indicator
    {
        // ─── ① ROLLING ───────────────────────────────────────────────────────

        [Display(Name = "Rolling Fenster (Trades)", GroupName = "① Rolling", Order = 1,
                 Description = "Anzahl der letzten Trades für Rolling-Statistik")]
        [Range(5, 100)]
        public int RollingWindow { get; set; } = 20;

        // ─── ② WEBHOOKS ──────────────────────────────────────────────────────

        [Display(Name = "Webhook aktiv", GroupName = "② Webhooks", Order = 1)]
        public bool WebhookEnabled { get; set; } = false;

        [Display(Name = "Webhook URL", GroupName = "② Webhooks", Order = 2)]
        public string WebhookUrl { get; set; } =
            "https://n8n.srv1386793.hstgr.cloud/webhook/account-stats";

        [Display(Name = "Daily Loss Schwelle ($)", GroupName = "② Webhooks", Order = 3,
                 Description = "Webhook feuert wenn Session-P&L diesen Wert unterschreitet. " +
                               "Negativ eingeben, z.B. -1000")]
        public decimal DailyLossThreshold { get; set; } = -1000m;

        [Display(Name = "Drawdown Schwelle ($)", GroupName = "② Webhooks", Order = 4,
                 Description = "Webhook feuert wenn Session-Drawdown diesen Betrag überschreitet, " +
                               "z.B. 500")]
        [Range(0, 100000)]
        public decimal DrawdownThreshold { get; set; } = 500m;

        [Display(Name = "Webhook Cooldown (Sek.)", GroupName = "② Webhooks", Order = 5,
                 Description = "Mindestabstand in Sekunden zwischen zwei Webhooks derselben Art")]
        [Range(30, 3600)]
        public int WebhookCooldown { get; set; } = 120;

        // ─── ③ ANZEIGE ───────────────────────────────────────────────────────

        [Display(Name = "HUD Position", GroupName = "③ Anzeige", Order = 1)]
        public HudPos HudPosition { get; set; } = HudPos.ObenLinks;

        [Display(Name = "HUD Offset X (px)", GroupName = "③ Anzeige", Order = 2)]
        [Range(-2000, 2000)]
        public int HudOffsetX { get; set; } = 10;

        [Display(Name = "HUD Offset Y (px)", GroupName = "③ Anzeige", Order = 3)]
        [Range(-2000, 2000)]
        public int HudOffsetY { get; set; } = 10;

        [Display(Name = "HUD Breite (px)", GroupName = "③ Anzeige", Order = 4,
                 Description = "Breite der HUD-Box – vergrößern wenn Account-ID abgeschnitten wird")]
        [Range(200, 600)]
        public int HudBreite { get; set; } = 320;

        [Display(Name = "Schriftgröße", GroupName = "③ Anzeige", Order = 4)]
        [Range(8, 16)]
        public int FontSize { get; set; } = 10;

        [Display(Name = "HUD Hintergrund Alpha", GroupName = "③ Anzeige", Order = 5)]
        [Range(0, 255)]
        public int BgAlpha { get; set; } = 210;

        [Display(Name = "Session Stats anzeigen", GroupName = "③ Anzeige", Order = 6)]
        public bool ShowSession { get; set; } = true;

        [Display(Name = "Rolling Stats anzeigen", GroupName = "③ Anzeige", Order = 7)]
        public bool ShowRolling { get; set; } = true;

        [Display(Name = "Threshold-Status anzeigen", GroupName = "③ Anzeige", Order = 8)]
        public bool ShowThresholds { get; set; } = true;

        public enum HudPos { ObenLinks = 0, ObenRechts = 1, UntenLinks = 2, UntenRechts = 3 }

        // ─── INTERNE FELDER ──────────────────────────────────────────────────

        private readonly List<decimal> _sessionTrades = new();

        private decimal  _lastRealizedPnL  = 0m;
        private decimal  _sessionStartPnL  = decimal.MinValue;   // Sentinel
        private decimal  _peakSessionPnL   = 0m;
        private decimal  _sessionMaxDD     = 0m;
        private bool     _wasInPos         = false;

        // Webhook-State: je Typ ein "breached"-Flag + letzter Feuerzeitpunkt
        private bool     _dlBreached       = false;
        private bool     _ddBreached       = false;
        private DateTime _lastDlWebhook    = DateTime.MinValue;
        private DateTime _lastDdWebhook    = DateTime.MinValue;

        private static readonly HttpClient _http =
            new HttpClient { Timeout = TimeSpan.FromSeconds(5) };

        // ─── CONSTRUCTOR ─────────────────────────────────────────────────────

        public PaiAccountStats() : base(true)
        {
            DenyToChangePanel   = true;
            EnableCustomDrawing = true;
            SubscribeToDrawingEvents(DrawingLayouts.Final);
            DataSeries[0].IsHidden = true;
        }

        // ─── CALCULATE ───────────────────────────────────────────────────────

        protected override void OnCalculate(int bar, decimal value)
        {
            // Nur auf dem aktuellen und dem letzten geschlossenen Bar laufen
            if (bar != CurrentBar && bar != CurrentBar - 1) return;
            TrackTrades();
            if (WebhookEnabled) CheckThresholds();
        }

        // ─── TRADE TRACKING ──────────────────────────────────────────────────

        private void TrackTrades()
        {
            if (TradingManager == null) return;

            decimal realizedPnL = TradingManager.Position?.RealizedPnL ?? 0m;

            // Erster Aufruf: Startbasis setzen
            if (_sessionStartPnL == decimal.MinValue)
            {
                _sessionStartPnL = realizedPnL;
                _lastRealizedPnL = realizedPnL;
                _peakSessionPnL  = 0m;
                return;
            }

            bool inPos = TradingManager.Position?.Volume != 0;

            // Position gerade geschlossen → Trade erfassen
            if (_wasInPos && !inPos)
            {
                decimal tradePnL = realizedPnL - _lastRealizedPnL;
                _sessionTrades.Add(tradePnL);
                _lastRealizedPnL = realizedPnL;

                // Max Drawdown aktualisieren
                decimal sessionPnL = realizedPnL - _sessionStartPnL;
                if (sessionPnL > _peakSessionPnL)
                    _peakSessionPnL = sessionPnL;

                decimal dd = _peakSessionPnL - sessionPnL;
                if (dd > _sessionMaxDD) _sessionMaxDD = dd;
            }

            _wasInPos = inPos;
        }

        // ─── THRESHOLD CHECK & WEBHOOKS ──────────────────────────────────────

        private void CheckThresholds()
        {
            if (TradingManager == null) return;

            decimal sessionPnL = (TradingManager.Position?.RealizedPnL ?? 0m)
                - (_sessionStartPnL == decimal.MinValue ? 0m : _sessionStartPnL);

            // ── Daily Loss ───────────────────────────────────────────────────
            bool dlHit = DailyLossThreshold < 0 && sessionPnL <= DailyLossThreshold;
            if (dlHit)
            {
                if (!_dlBreached ||
                    (DateTime.Now - _lastDlWebhook).TotalSeconds >= WebhookCooldown)
                {
                    _dlBreached    = true;
                    _lastDlWebhook = DateTime.Now;
                    FireWebhook("daily_loss", sessionPnL, DailyLossThreshold);
                }
            }
            else { _dlBreached = false; }

            // ── Drawdown ─────────────────────────────────────────────────────
            bool ddHit = DrawdownThreshold > 0 && _sessionMaxDD >= DrawdownThreshold;
            if (ddHit)
            {
                if (!_ddBreached ||
                    (DateTime.Now - _lastDdWebhook).TotalSeconds >= WebhookCooldown)
                {
                    _ddBreached    = true;
                    _lastDdWebhook = DateTime.Now;
                    FireWebhook("drawdown", -_sessionMaxDD, -DrawdownThreshold);
                }
            }
            else { _ddBreached = false; }
        }

        private async void FireWebhook(string type, decimal value, decimal threshold)
        {
            try
            {
                string account  = GetAccountId();
                decimal balance = GetDecimalProp(TradingManager?.Portfolio,
                    "Balance", "Equity", "AccountBalance");
                var (sw, sl)    = CalcWL(_sessionTrades);
                double wr       = CalcWinRate(_sessionTrades);

                string json =
                    $"{{" +
                    $"\"event\":\"threshold_breach\"," +
                    $"\"type\":\"{type}\"," +
                    $"\"account\":\"{account}\"," +
                    $"\"balance\":{balance:F2}," +
                    $"\"value\":{value:F2}," +
                    $"\"threshold\":{threshold:F2}," +
                    $"\"session_trades\":{_sessionTrades.Count}," +
                    $"\"session_wins\":{sw}," +
                    $"\"session_losses\":{sl}," +
                    $"\"session_winrate\":{wr:F1}," +
                    $"\"session_maxdd\":{-_sessionMaxDD:F2}," +
                    $"\"timestamp\":\"{DateTime.UtcNow:O}\"" +
                    $"}}";

                var content = new StringContent(json, Encoding.UTF8, "application/json");
                await _http.PostAsync(WebhookUrl, content);
            }
            catch { }
        }

        // ─── STATISTIK ───────────────────────────────────────────────────────

        private static double CalcWinRate(IList<decimal> trades)
        {
            if (trades.Count == 0) return 0.0;
            return Math.Round(trades.Count(t => t > 0) * 100.0 / trades.Count, 1);
        }

        private static decimal CalcProfitFactor(IList<decimal> trades)
        {
            decimal sumWin  = trades.Where(t => t > 0).Sum();
            decimal sumLoss = Math.Abs(trades.Where(t => t < 0).Sum());
            if (sumLoss == 0m) return sumWin > 0m ? 99.0m : 0m;
            return Math.Round(sumWin / sumLoss, 2);
        }

        private static decimal CalcMaxDD(IList<decimal> trades)
        {
            decimal peak = 0m, equity = 0m, maxDD = 0m;
            foreach (var t in trades)
            {
                equity += t;
                if (equity > peak) peak = equity;
                decimal dd = peak - equity;
                if (dd > maxDD) maxDD = dd;
            }
            return maxDD;
        }

        private static (int wins, int losses) CalcWL(IList<decimal> trades)
        {
            int w = trades.Count(t => t > 0);
            return (w, trades.Count - w);
        }

        private static string StreakText(IList<decimal> trades)
        {
            if (trades.Count == 0) return "–";
            bool isWin = trades[trades.Count - 1] > 0;
            int  streak = 0;
            for (int i = trades.Count - 1; i >= 0; i--)
            {
                if ((trades[i] > 0) == isWin) streak++;
                else break;
            }
            return isWin ? $"▲ {streak}× Win" : $"▼ {streak}× Loss";
        }

        // ─── HILFSMETHODEN ───────────────────────────────────────────────────

        // Versucht mehrere mögliche Property-Namen für Portfolio-Werte
        private static decimal GetDecimalProp(object? obj, params string[] names)
        {
            if (obj == null) return 0m;
            foreach (var name in names)
            {
                try
                {
                    var prop = obj.GetType().GetProperty(name);
                    if (prop == null) continue;
                    var val = prop.GetValue(obj);
                    if (val is decimal d)  return d;
                    if (val is double  dbl) return (decimal)dbl;
                    if (val is float   f)   return (decimal)f;
                }
                catch { }
            }
            return 0m;
        }

        private string GetAccountId()
        {
            if (TradingManager?.Portfolio == null) return "–";
            // Versuche gängige Property-Namen
            foreach (var name in new[] { "AccountId", "Id", "Name", "Account" })
            {
                try
                {
                    var prop = TradingManager.Portfolio.GetType().GetProperty(name);
                    if (prop != null)
                    {
                        var val = prop.GetValue(TradingManager.Portfolio)?.ToString();
                        if (!string.IsNullOrEmpty(val)) return val;
                    }
                }
                catch { }
            }
            // Fallback: ToString() liefert manchmal "ID Bal:... Avl:... PnL:..."
            // → nur den ersten Token (bis zum ersten Leerzeichen) zurückgeben
            var full = TradingManager.Portfolio.ToString() ?? "–";
            var spaceIdx = full.IndexOf(' ');
            return spaceIdx > 0 ? full[..spaceIdx] : full;
        }

        // ─── RENDERING ───────────────────────────────────────────────────────

        protected override void OnRender(RenderContext context, DrawingLayouts layout)
        {
            if (ChartInfo == null) return;

            var region = ChartInfo.Region;
            int fs     = FontSize;
            int lineH  = fs + 7;
            var fnt    = new RenderFont("Arial", fs);
            var fntSm  = new RenderFont("Arial", fs - 1);

            // Spalte: Label endet nach ~130px, Wert beginnt dort
            int valCol = 130;

            // Geschätzte HUD-Höhe für Positionierung
            int estLines = 7;   // Titel + Account-Block
            if (ShowSession)   estLines += 7;
            if (ShowRolling)   estLines += 7;
            if (ShowThresholds) estLines += 4;
            int estH = estLines * lineH;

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

            Color bgDark = Color.FromArgb(BgAlpha, 10, 10, 20);
            Color bgHead = Color.FromArgb(BgAlpha, 20, 20, 40);
            Color bgSep  = Color.FromArgb(BgAlpha, 15, 15, 35);
            int   hudW   = HudBreite;    // Gesamtbreite des HUD (konfigurierbar)
            int   cy     = hy;

            // ─ Hintergrund-Bereich (einmal für das ganze HUD) ─────────────────
            context.FillRectangle(bgDark,
                new Rectangle(hx - 4, hy - 4, hudW + 8, estH + 8));

            // ── Hilfsfunktionen ───────────────────────────────────────────────

            void Row(string lbl, string val, Color valCol2,
                     Color? bg = null, bool labelBold = false)
            {
                if (bg.HasValue)
                    context.FillRectangle(bg.Value,
                        new Rectangle(hx - 4, cy, hudW + 8, lineH));
                context.DrawString(lbl, fnt,
                    Color.FromArgb(160, 180, 180, 200), hx, cy);
                context.DrawString(val, fnt, valCol2, hx + valCol, cy);
                cy += lineH;
            }

            void Sep(string title, Color col)
            {
                context.FillRectangle(bgSep,
                    new Rectangle(hx - 4, cy, hudW + 8, lineH));
                context.DrawString(title, fntSm, col, hx, cy);
                cy += lineH;
            }

            void Gap(int px = 4)
            {
                cy += px;
            }

            // ── Titel ─────────────────────────────────────────────────────────
            context.FillRectangle(bgHead,
                new Rectangle(hx - 4, cy, hudW + 8, lineH + 2));
            context.DrawString("PaiAccountStats", fnt,
                Color.FromArgb(255, 255, 210, 0), hx, cy);
            context.DrawString("v1.0", fntSm,
                Color.FromArgb(120, 180, 180, 180), hx + 120, cy + 2);
            cy += lineH + 2;
            Gap();

            // ── Account Block ─────────────────────────────────────────────────
            try
            {
                string accId  = GetAccountId();
                decimal bal   = GetDecimalProp(TradingManager?.Portfolio,
                    "Balance", "Equity", "AccountBalance");
                decimal avail = GetDecimalProp(TradingManager?.Portfolio,
                    "AvailableFunds", "Available", "FreeMargin", "Balance");
                decimal openP  = GetDecimalProp(TradingManager?.Position,
                    "UnrealizedPnL", "FloatingPnL", "UPL");
                decimal closedP = TradingManager?.Position?.RealizedPnL ?? 0m;

                Color pnlOpenC  = openP  >= 0 ? Color.LimeGreen : Color.OrangeRed;
                Color pnlCloseC = closedP >= 0 ? Color.LimeGreen : Color.OrangeRed;

                Row("Account",    accId,                          Color.White,  bg: bgDark);
                Row("Balance",    $"{bal:N2}",                    Color.White);
                Row("Available",  $"{avail:N2}",                  Color.White);
                Row("Open PnL",
                    $"{openP:+#,##0.00;-#,##0.00;0.00}",         pnlOpenC);
                Row("Closed PnL",
                    $"{closedP:+#,##0.00;-#,##0.00;0.00}",       pnlCloseC);
            }
            catch { }

            // ── Session Stats ─────────────────────────────────────────────────
            if (ShowSession)
            {
                Gap();
                var trades  = _sessionTrades;
                var (sw, sl) = CalcWL(trades);
                double wr    = CalcWinRate(trades);
                decimal pf   = CalcProfitFactor(trades);
                string strk  = StreakText(trades);
                Color strkC  = strk.StartsWith("▲") ? Color.LimeGreen
                             : strk == "–"           ? Color.Gray
                             : Color.OrangeRed;

                Sep($"── SESSION  ({trades.Count} Trades) ───────────────",
                    Color.FromArgb(200, 160, 160, 255));

                Row("Trades",
                    trades.Count == 0 ? "–" : $"{sw}W  {sl}L  ({trades.Count})",
                    sw >= sl ? Color.LimeGreen : Color.OrangeRed);
                Row("Win Rate",
                    trades.Count == 0 ? "–" : $"{wr:F1}%",
                    wr >= 50 ? Color.LimeGreen : Color.OrangeRed);
                Row("Profit Factor",
                    pf == 0m ? "–" : $"{pf:F2}",
                    pf >= 1m ? Color.LimeGreen : Color.OrangeRed);
                Row("Max DD",
                    _sessionMaxDD == 0m ? "–" : $"-{_sessionMaxDD:N0}",
                    _sessionMaxDD == 0m ? Color.Gray : Color.OrangeRed);
                Row("Streak",  strk, strkC);
            }

            // ── Rolling Stats ─────────────────────────────────────────────────
            if (ShowRolling)
            {
                Gap();
                var all      = _sessionTrades;
                var rolling  = all.Count > RollingWindow
                    ? all.Skip(all.Count - RollingWindow).ToList()
                    : all;

                var (rw, rl) = CalcWL(rolling);
                double rwr   = CalcWinRate(rolling);
                decimal rpf  = CalcProfitFactor(rolling);
                decimal rdd  = CalcMaxDD(rolling);
                string rstrk = StreakText(rolling);
                Color rstrkC = rstrk.StartsWith("▲") ? Color.LimeGreen
                             : rstrk == "–"           ? Color.Gray
                             : Color.OrangeRed;

                int n = Math.Min(rolling.Count, RollingWindow);
                Sep($"── ROLLING  ({n}/{RollingWindow}) ───────────────────",
                    Color.FromArgb(200, 160, 220, 160));

                Row("Trades",
                    rolling.Count == 0 ? "–" : $"{rw}W  {rl}L  ({rolling.Count})",
                    rw >= rl ? Color.LimeGreen : Color.OrangeRed);
                Row("Win Rate",
                    rolling.Count == 0 ? "–" : $"{rwr:F1}%",
                    rwr >= 50 ? Color.LimeGreen : Color.OrangeRed);
                Row("Profit Factor",
                    rpf == 0m ? "–" : $"{rpf:F2}",
                    rpf >= 1m ? Color.LimeGreen : Color.OrangeRed);
                Row("Max DD",
                    rdd == 0m ? "–" : $"-{rdd:N0}",
                    rdd == 0m ? Color.Gray : Color.OrangeRed);
                Row("Streak", rstrk, rstrkC);
            }

            // ── Threshold & Webhook Status ────────────────────────────────────
            if (ShowThresholds)
            {
                Gap();
                decimal sessionPnL = (TradingManager?.Position?.RealizedPnL ?? 0m)
                    - (_sessionStartPnL == decimal.MinValue ? 0m : _sessionStartPnL);

                Sep("── LIMITS ─────────────────────────────────",
                    Color.FromArgb(200, 220, 180, 100));

                // Daily Loss Anzeige mit Prozentbalken
                if (DailyLossThreshold < 0)
                {
                    double dlRatio = DailyLossThreshold != 0
                        ? Math.Clamp((double)(sessionPnL / DailyLossThreshold), 0.0, 1.0)
                        : 0.0;
                    Color dlCol = _dlBreached  ? Color.OrangeRed
                                : dlRatio > 0.7 ? Color.Yellow
                                : Color.LimeGreen;
                    Row("Daily P&L",
                        $"{sessionPnL:+#,##0.00;-#,##0.00;0.00}  /  {DailyLossThreshold:N0}",
                        dlCol);
                }

                // Drawdown Anzeige
                if (DrawdownThreshold > 0)
                {
                    double ddRatio = DrawdownThreshold != 0
                        ? Math.Clamp((double)(_sessionMaxDD / DrawdownThreshold), 0.0, 1.0)
                        : 0.0;
                    Color ddCol = _ddBreached  ? Color.OrangeRed
                                : ddRatio > 0.7 ? Color.Yellow
                                : Color.LimeGreen;
                    Row("Session DD",
                        $"{-_sessionMaxDD:+#,##0.00;-#,##0.00;0.00}  /  -{DrawdownThreshold:N0}",
                        ddCol);
                }

                // Webhook-Status
                if (WebhookEnabled)
                {
                    bool alert = _dlBreached || _ddBreached;
                    Row("Webhook",
                        alert ? "⚠ ALERT AKTIV" : "● Monitoring",
                        alert ? Color.OrangeRed : Color.FromArgb(180, 150, 200, 255));
                }
            }
        }
    }
}
