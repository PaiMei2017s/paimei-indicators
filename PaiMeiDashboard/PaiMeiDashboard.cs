// ============================================================
//  PaiMeiDashboard — ATAS Indikator
//
//  Zeigt alle PaiMei-Indikatoren in einem zentralen Dashboard
//  4 feste Slots am unteren Chartrand
//
//  Status-Dateien: C:\Temp\PaiMei\*.txt
//
//  Version : 1.1
//  Autor   : PaiMei / Claude
// ============================================================

using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.ComponentModel.DataAnnotations;
using System.Drawing;
using System.IO;
using ATAS.Indicators;
using OFT.Rendering.Context;
using OFT.Rendering.Tools;

namespace PaiMeiIndicators
{
    [DisplayName("PaiMei Dashboard")]
    [Description("Zentrales Dashboard für alle PaiMei-Indikatoren. Liest Status aus C:\\Temp\\PaiMei\\. v1.0")]
    [Category("PaiMei")]
    public class PaiMeiDashboard : Indicator
    {
        // ─── EINSTELLUNGEN ────────────────────────────────────────────────────────

        [Display(Name = "Status-Ordner", GroupName = "① Setup", Order = 1,
                 Description = "Ordner in dem alle Indikatoren ihre Status-Dateien ablegen")]
        public string StatusOrdner { get; set; } = @"C:\Temp\PaiMei";

        [Display(Name = "Slot Breite (px)", GroupName = "① Setup", Order = 2)]
        [Range(200, 500)]
        public int SlotBreite { get; set; } = 275;

        [Display(Name = "Slot Abstand (px)", GroupName = "① Setup", Order = 3)]
        [Range(0, 50)]
        public int SlotAbstand { get; set; } = 8;

        [Display(Name = "Slot Offset Y von unten (px)", GroupName = "① Setup", Order = 4)]
        [Range(0, 500)]
        public int SlotOffsetY { get; set; } = 30;

        [Display(Name = "Schriftgröße", GroupName = "① Setup", Order = 5)]
        [Range(8, 16)]
        public int FontSize { get; set; } = 10;

        [Display(Name = "Hintergrund-Alpha", GroupName = "① Setup", Order = 6)]
        [Range(0, 255)]
        public int BgAlpha { get; set; } = 210;

        [Display(Name = "Rahmen anzeigen", GroupName = "① Setup", Order = 7)]
        public bool RahmenAn { get; set; } = true;

        [Display(Name = "Offline-Timeout (Sekunden)", GroupName = "① Setup", Order = 8,
                 Description = "Nach X Sekunden ohne Update gilt ein Indikator als OFFLINE")]
        [Range(5, 300)]
        public int OfflineTimeout { get; set; } = 30;

        // ─── SLOT FARBEN ─────────────────────────────────────────────────────────

        [Display(Name = "WickPaiPoc Farbe",   GroupName = "② Slot-Farben", Order = 1)]
        public Color WickFarbe    { get; set; } = Color.FromArgb(255, 220,  80,  50);

        [Display(Name = "IsolatedPOC Farbe",  GroupName = "② Slot-Farben", Order = 2)]
        public Color IsoPocFarbe  { get; set; } = Color.FromArgb(255,  50, 180, 220);

        [Display(Name = "PaiWyckoff Farbe",   GroupName = "② Slot-Farben", Order = 3)]
        public Color WyckoffFarbe { get; set; } = Color.FromArgb(255, 180, 120, 255);

        [Display(Name = "CrisLvnSignal Farbe",GroupName = "② Slot-Farben", Order = 4)]
        public Color CrisFarbe    { get; set; } = Color.FromArgb(255,  80, 220, 120);

        [Display(Name = "PinBarPro Farbe",    GroupName = "② Slot-Farben", Order = 5)]
        public Color PinBarFarbe  { get; set; } = Color.FromArgb(255, 180,  80, 220);

        // ─── CONSTRUCTOR ─────────────────────────────────────────────────────────

        public PaiMeiDashboard() : base(true)
        {
            DenyToChangePanel = true;
            EnableCustomDrawing = true;
            SubscribeToDrawingEvents(DrawingLayouts.Final);
            DataSeries[0].IsHidden = true;
        }

        protected override void OnCalculate(int bar, decimal value) { }

        // ─── STATUS LESEN ────────────────────────────────────────────────────────

        private Dictionary<string, string> LeseStatus(string dateiName)
        {
            var result = new Dictionary<string, string>();
            try
            {
                string pfad = Path.Combine(StatusOrdner, dateiName);
                if (!File.Exists(pfad)) return result;

                // Timeout prüfen
                var alter = DateTime.Now - File.GetLastWriteTime(pfad);
                if (alter.TotalSeconds > OfflineTimeout)
                {
                    result["_offline"] = "true";
                    return result;
                }

                foreach (var line in File.ReadAllLines(pfad))
                {
                    int idx = line.IndexOf('=');
                    if (idx > 0)
                        result[line.Substring(0, idx).Trim()] =
                            line.Substring(idx + 1).Trim();
                }
            }
            catch { result["_error"] = "true"; }
            return result;
        }

        // ─── RENDERING ───────────────────────────────────────────────────────────

        protected override void OnRender(RenderContext context, DrawingLayouts layout)
        {
            if (ChartInfo == null) return;

            var region  = ChartInfo.Region;
            int lineH   = FontSize + 5;
            int slotH   = lineH * 7 + 16;
            int totalW  = 5 * SlotBreite + 4 * SlotAbstand;
            int startX  = (region.Width - totalW) / 2;  // zentriert
            int startY  = region.Height - slotH - SlotOffsetY;

            // Sicherstellen dass Slots nicht aus dem Bereich fallen
            if (startX < 4) startX = 4;
            if (startY < 4) startY = 4;

            // ── 4 Slots ─────────────────────────────────────────────────────────
            RenderSlot(context, startX + 0 * (SlotBreite + SlotAbstand), startY, slotH, lineH,
                "WickPaiPoc", "wickpaipoc.txt", WickFarbe);

            RenderSlot(context, startX + 1 * (SlotBreite + SlotAbstand), startY, slotH, lineH,
                "IsolatedPOC MTF", "isolatedpoc.txt", IsoPocFarbe);

            RenderSlot(context, startX + 2 * (SlotBreite + SlotAbstand), startY, slotH, lineH,
                "PaiWyckoff", "paiwyckoff.txt", WyckoffFarbe);

            RenderSlot(context, startX + 3 * (SlotBreite + SlotAbstand), startY, slotH, lineH,
                "CrisLvn Signal", "crislvnsignal.txt", CrisFarbe);

            RenderSlot(context, startX + 4 * (SlotBreite + SlotAbstand), startY, slotH, lineH,
                "PinBarProWH", "pinbarprowh.txt", PinBarFarbe);
        }

        private void RenderSlot(RenderContext ctx, int x, int y, int slotH, int lineH,
                                 string titel, string datei, Color akzent)
        {
            var status = LeseStatus(datei);
            bool offline = status.ContainsKey("_offline") || status.ContainsKey("_error") || status.Count == 0;

            // Hintergrund
            ctx.FillRectangle(Color.FromArgb(BgAlpha, 10, 10, 15),
                new Rectangle(x, y, SlotBreite, slotH));

            // Rahmen (Akzentfarbe oben, sonst grau)
            if (RahmenAn)
            {
                var penAkzent = new RenderPen(Color.FromArgb(200, akzent), 2);
                var penGray   = new RenderPen(Color.FromArgb(80, Color.Gray), 1);
                // Obere Linie in Akzentfarbe
                ctx.DrawLine(penAkzent, x, y, x + SlotBreite, y);
                // Rest grau
                ctx.DrawLine(penGray, x, y, x, y + slotH);
                ctx.DrawLine(penGray, x + SlotBreite, y, x + SlotBreite, y + slotH);
                ctx.DrawLine(penGray, x, y + slotH, x + SlotBreite, y + slotH);
            }

            int cy  = y + 6;
            int tx  = x + 8;
            var fnt = new RenderFont("Arial", FontSize);
            var fntSm = new RenderFont("Arial", FontSize - 1);

            void Line(string text, RenderFont f, Color col)
            {
                ctx.DrawString(text, f, col, tx, cy);
                cy += lineH;
            }

            // Titelzeile
            Line(titel, fnt, akzent);

            // Trennlinie
            ctx.DrawLine(new RenderPen(Color.FromArgb(60, Color.Gray), 1),
                x + 4, cy, x + SlotBreite - 4, cy);
            cy += 4;

            if (offline)
            {
                Line("● OFFLINE", fntSm, Color.FromArgb(120, Color.Gray));
                Line("Indikator nicht aktiv", fntSm, Color.FromArgb(80, Color.Gray));
                return;
            }

            // Status-Zeilen aus Datei
            Color onlineCol = Color.FromArgb(180, Color.LightGray);

            // Auto-Trading Status
            string auto = status.ContainsKey("auto") ? status["auto"] : "?";
            Color  autoC = auto == "AN" ? Color.LimeGreen : Color.DimGray;
            Line($"Auto: {auto}", fntSm, autoC);

            // Position
            string pos  = status.ContainsKey("pos") ? status["pos"] : "?";
            Color  posC = pos == "Flat" ? Color.Gray
                : pos.Contains("LONG") ? Color.LimeGreen : Color.OrangeRed;
            Line($"Pos:  {pos}", fntSm, posC);

            // W/L
            string wl = status.ContainsKey("wl") ? status["wl"] : "?";
            Line($"W/L:  {wl}", fntSm, onlineCol);

            // Indikator-spezifische Zeile
            string info = status.ContainsKey("info") ? status["info"] : "";
            if (!string.IsNullOrEmpty(info))
                Line(info, fntSm, Color.FromArgb(160, akzent));

            // Letztes Signal
            string sig = status.ContainsKey("signal") ? status["signal"] : "";
            if (!string.IsNullOrEmpty(sig))
            {
                Color sc = sig.Contains("LONG") ? Color.LimeGreen : Color.OrangeRed;
                Line(sig, fntSm, sc);
            }
        }
    }
}
