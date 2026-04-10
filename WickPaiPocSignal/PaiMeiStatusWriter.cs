// ============================================================
//  PaiMeiStatusWriter — Hilfsklasse
//
//  Wird von allen PaiMei-Indikatoren eingebunden.
//  Schreibt den Indikator-Status in C:\Temp\PaiMei\*.txt
//  damit der PaiMeiDashboard diesen lesen kann.
//
//  Verwendung (im Indikator):
//    PaiMeiStatusWriter.Schreibe("wickpaipoc.txt", auto, pos, wl, info, signal);
// ============================================================

using System;
using System.IO;

namespace PaiMeiIndicators
{
    public static class PaiMeiStatusWriter
    {
        private const string StatusOrdner = @"C:\Temp\PaiMei";

        public static void Schreibe(
            string dateiName,
            bool   autoAn,
            string position,   // "Flat" / "LONG aktiv" / "SHORT aktiv"
            int    wins,
            int    losses,
            string info,       // Indikator-spezifisch z.B. "M5:12 M15:8"
            string signal)     // Letztes Signal z.B. "SHORT SL:100 TP:80"
        {
            try
            {
                if (!Directory.Exists(StatusOrdner))
                    Directory.CreateDirectory(StatusOrdner);

                int    tot = wins + losses;
                double q   = tot > 0 ? Math.Round(wins * 100.0 / tot, 1) : 0;
                string wl  = $"W:{wins} L:{losses} Q:{q}%";

                string pfad = Path.Combine(StatusOrdner, dateiName);
                File.WriteAllLines(pfad, new[]
                {
                    $"auto   = {(autoAn ? "AN" : "AUS")}",
                    $"pos    = {position}",
                    $"wl     = {wl}",
                    $"info   = {info}",
                    $"signal = {signal}",
                    $"time   = {DateTime.Now:HH:mm:ss}"
                });
            }
            catch { /* Dashboard zeigt OFFLINE wenn Datei fehlt */ }
        }
    }
}
