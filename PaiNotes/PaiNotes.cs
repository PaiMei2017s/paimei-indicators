// ============================================================
//  PaiNotes – ATAS Indikator
//  Zeigt den Inhalt einer Textdatei live im Chart an.
//
//  v1.1: Automatischer Zeilenumbruch (Word Wrap) +
//        Logo-Anzeige (PNG/JPG, unten rechts in der Box)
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
using System.Linq;
using ATAS.Indicators;
using OFT.Rendering.Context;
using OFT.Rendering.Settings;
using OFT.Rendering.Tools;

[DisplayName("PaiNotes")]
[Category("PaiMei")]
[Description("Copyright Created by PAIMEI 2026 | PaiNotes v1.5 – Logo eingebettet")]
public class PaiNotes : Indicator
{
    // ─────────────────────────────────────────────
    //  Parameter – Datei
    // ─────────────────────────────────────────────

    private string _filePath = @"C:\Temp\PaiMei\notes.txt";

    [Display(Name = "Textdatei-Pfad / Text File Path", GroupName = "1. Datei / File", Order = 1)]
    public string FilePath
    {
        get => _filePath;
        set { _filePath = value; SetupWatcher(); LoadFile(); }
    }

    [Display(Name = "Neu laden / Reload (Toggle)", GroupName = "1. Datei / File", Order = 2)]
    public bool ReloadNow
    {
        get => false;
        set { if (value) { LoadFile(); RedrawChart(); } }
    }

    // ─────────────────────────────────────────────
    //  Parameter – Position
    // ─────────────────────────────────────────────

    private int _position = 0;
    private int _offsetX  = 10;
    private int _offsetY  = 10;
    private int _maxWidth = 400;
    private int _padding  = 8;

    [Display(Name = "Position (0=OL 1=OR 2=UL 3=UR 4=Manuel)",
             GroupName = "2. Position", Order = 1)]
    [Range(0, 4)]
    public int Position
    { get => _position; set { _position = Math.Clamp(value, 0, 4); } }

    [Display(Name = "Offset X (px)", GroupName = "2. Position", Order = 2)]
    [Range(0, 2000)]
    public int OffsetX { get => _offsetX; set { _offsetX = Math.Max(0, value); } }

    [Display(Name = "Offset Y (px)", GroupName = "2. Position", Order = 3)]
    [Range(0, 2000)]
    public int OffsetY { get => _offsetY; set { _offsetY = Math.Max(0, value); } }

    [Display(Name = "Max. Breite / Max Width (px)",
             Description = "Maximale Breite der Box in Pixel.\n" +
                           "Zeilen die breiter sind werden automatisch umgebrochen.",
             GroupName = "2. Position", Order = 4)]
    [Range(100, 2000)]
    public int MaxWidth { get => _maxWidth; set { _maxWidth = Math.Max(100, value); } }

    [Display(Name = "Innenabstand / Padding (px)", GroupName = "2. Position", Order = 5)]
    [Range(2, 30)]
    public int Padding { get => _padding; set { _padding = Math.Clamp(value, 2, 30); } }

    // ─────────────────────────────────────────────
    //  Parameter – Schrift
    // ─────────────────────────────────────────────

    private float _fontSize   = 11f;
    private Color _fontColor  = Color.FromArgb(255, 255, 240, 180);
    private Color _titleColor = Color.FromArgb(255, 120, 220, 255);
    private bool  _boldTitle  = true;
    private const string FontName = "Arial";

    [Display(Name = "Schriftgroesse / Font Size",     GroupName = "3. Schrift / Font", Order = 1)]
    [Range(7f, 24f)]
    public float FontSize  { get => _fontSize;  set { _fontSize  = value; } }

    [Display(Name = "Textfarbe / Text Color",          GroupName = "3. Schrift / Font", Order = 2)]
    public Color FontColor  { get => _fontColor;  set { _fontColor  = value; } }

    [Display(Name = "Titelzeile Farbe / Title Color",   GroupName = "3. Schrift / Font", Order = 3)]
    public Color TitleColor { get => _titleColor; set { _titleColor = value; } }

    [Display(Name = "Titelzeile fett / Title Bold",    GroupName = "3. Schrift / Font", Order = 4)]
    public bool BoldTitle   { get => _boldTitle;  set { _boldTitle  = value; } }

    // ─────────────────────────────────────────────
    //  Parameter – Hintergrund
    // ─────────────────────────────────────────────

    private Color _bgColor     = Color.FromArgb(200, 12, 18, 30);
    private Color _borderColor = Color.FromArgb(180, 80, 140, 200);
    private int   _borderWidth = 1;
    private int   _lineSpacing = 3;

    [Display(Name = "Hintergrund / Background Color",    GroupName = "4. Hintergrund / Background", Order = 1)]
    public Color BgColor     { get => _bgColor;     set { _bgColor     = value; } }

    [Display(Name = "Rahmenfarbe / Border Color",         GroupName = "4. Hintergrund / Background", Order = 2)]
    public Color BorderColor { get => _borderColor; set { _borderColor = value; } }

    [Display(Name = "Rahmendicke / Border Width (0=off)", GroupName = "4. Hintergrund / Background", Order = 3)]
    [Range(0, 4)]
    public int BorderWidth   { get => _borderWidth; set { _borderWidth = Math.Max(0, value); } }

    [Display(Name = "Zeilenabstand / Line Spacing (px)",  GroupName = "4. Hintergrund / Background", Order = 4)]
    [Range(0, 20)]
    public int LineSpacing   { get => _lineSpacing; set { _lineSpacing = Math.Max(0, value); } }

    // ─────────────────────────────────────────────
    //  Parameter – Trennlinie
    // ─────────────────────────────────────────────

    private string _separatorChar  = "─";
    private Color  _separatorColor = Color.FromArgb(140, 100, 100, 120);

    [Display(Name = "Trennzeichen / Separator Char",
             Description = "Zeilen die NUR dieses Zeichen enthalten werden als Trennlinie gerendert.",
             GroupName = "5. Trennlinie / Separator", Order = 1)]
    public string SeparatorChar  { get => _separatorChar;  set { _separatorChar  = value; } }

    [Display(Name = "Trennlinie Farbe / Separator Color",    GroupName = "5. Trennlinie / Separator", Order = 2)]
    public Color SeparatorColor { get => _separatorColor; set { _separatorColor = value; } }

    // ─────────────────────────────────────────────
    //  Parameter – Logo (eingebettet, Größe fest 48px)
    // ─────────────────────────────────────────────

    private const int _logoSize = 48;

    // ─────────────────────────────────────────────
    //  State
    // ─────────────────────────────────────────────

    private List<string>       _lines       = new();
    private FileSystemWatcher? _watcher     = null;
    private volatile bool      _needsReload = false;
    private Bitmap?            _logoBitmap  = null;
    // Pre-berechnete Scanlines: (dx, dy, width, color)
    private List<(int dx, int dy, int w, Color col)> _logoScanlines = new();
    private int _logoRenderedW = 0, _logoRenderedH = 0;

    // ── Eingebettetes Logo (Base64-kodiertes PNG) ──
    // Fest im DLL kompiliert — keine externe Datei nötig.
    // Kann durch einen externen Dateipfad überschrieben werden.
    private const string _embeddedLogoB64 =
        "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" +
        "/9k=";

    // ─────────────────────────────────────────────
    //  Konstruktor
    // ─────────────────────────────────────────────

    public PaiNotes()
    {
        EnableCustomDrawing = true;
        DenyToChangePanel   = true;
        SubscribeToDrawingEvents(DrawingLayouts.Final);
        DataSeries[0] = new ValueDataSeries("_dummy")
            { IsHidden = true, ShowZeroValue = false };

        SetupWatcher();
        LoadFile();
        LoadLogo();
    }

    // ─────────────────────────────────────────────
    //  OnCalculate
    // ─────────────────────────────────────────────

    protected override void OnCalculate(int bar, decimal value)
    {
        if (_needsReload)
        {
            _needsReload = false;
            LoadFile();
        }
    }

    // ─────────────────────────────────────────────
    //  FileSystemWatcher
    // ─────────────────────────────────────────────

    private void SetupWatcher()
    {
        try
        {
            _watcher?.Dispose();
            _watcher = null;
            if (string.IsNullOrWhiteSpace(_filePath)) return;
            string? dir  = Path.GetDirectoryName(_filePath);
            string? file = Path.GetFileName(_filePath);
            if (string.IsNullOrEmpty(dir) || string.IsNullOrEmpty(file)) return;
            if (!Directory.Exists(dir)) return;
            _watcher = new FileSystemWatcher(dir, file)
            {
                NotifyFilter        = NotifyFilters.LastWrite | NotifyFilters.Size,
                EnableRaisingEvents = true
            };
            _watcher.Changed += (_, __) => _needsReload = true;
            _watcher.Created += (_, __) => _needsReload = true;
        }
        catch { }
    }

    // ─────────────────────────────────────────────
    //  Datei laden
    // ─────────────────────────────────────────────

    private void LoadFile()
    {
        try
        {
            if (string.IsNullOrWhiteSpace(_filePath) || !File.Exists(_filePath))
            {
                _lines = new List<string> { $"Datei nicht gefunden: {_filePath}" };
                return;
            }
            using var fs     = new FileStream(_filePath, FileMode.Open,
                                              FileAccess.Read, FileShare.ReadWrite);
            using var reader = new StreamReader(fs, System.Text.Encoding.UTF8, true);
            string content   = reader.ReadToEnd();

            _lines = content
                .Split(new[] { "\r\n", "\r", "\n" }, StringSplitOptions.None)
                .ToList();

            while (_lines.Count > 0 && string.IsNullOrWhiteSpace(_lines[^1]))
                _lines.RemoveAt(_lines.Count - 1);

            RedrawChart();
        }
        catch (Exception ex)
        {
            _lines = new List<string> { $"Fehler: {ex.Message}" };
        }
    }

    // ─────────────────────────────────────────────
    //  Logo laden
    //
    //  Priorität:
    //  1. Externer Dateipfad (wenn gesetzt und vorhanden)
    //  2. Eingebettetes Logo aus Base64 (immer verfügbar)
    // ─────────────────────────────────────────────

    private void LoadLogo()
    {
        try
        {
            _logoBitmap?.Dispose();
            _logoBitmap  = null;
            _logoScanlines.Clear();
            _logoRenderedW = _logoRenderedH = 0;

            

            Image? source = null;

            if (source == null)
            {
                try
                {
                    byte[] bytes = Convert.FromBase64String(_embeddedLogoB64);
                    using var ms = new System.IO.MemoryStream(bytes);
                    source = Image.FromStream(ms);
                }
                catch { }
            }

            if (source == null) return;

            float scale  = Math.Min((float)_logoSize / source.Width,
                                    (float)_logoSize / source.Height);
            int   scaledW = Math.Max(1, (int)(source.Width  * scale));
            int   scaledH = Math.Max(1, (int)(source.Height * scale));

            _logoBitmap    = new Bitmap(source, new Size(scaledW, scaledH));
            _logoRenderedW = scaledW;
            _logoRenderedH = scaledH;
            source.Dispose();

            PrecomputeScanlines();
        }
        catch { _logoBitmap = null; _logoScanlines.Clear(); }
    }

    // ─────────────────────────────────────────────
    //  Scanlines vorberechnen
    //
    //  Zerlegt das Bitmap in horizontale Farbsegmente.
    //  Transparente Pixel (Alpha < 10) werden übersprungen.
    //  Benachbarte Pixel mit ähnlicher Farbe werden zu einem
    //  Segment zusammengefasst → minimale FillRectangle-Aufrufe.
    // ─────────────────────────────────────────────

    private void PrecomputeScanlines()
    {
        _logoScanlines.Clear();
        if (_logoBitmap == null) return;

        for (int row = 0; row < _logoBitmap.Height; row++)
        {
            int   runStart = -1;
            Color runColor = Color.Transparent;

            for (int col = 0; col <= _logoBitmap.Width; col++)
            {
                Color px      = col < _logoBitmap.Width
                    ? _logoBitmap.GetPixel(col, row)
                    : Color.Transparent;
                bool  visible = px.A > 10;

                if (visible && runStart == -1)
                {
                    runStart = col;
                    runColor = px;
                }
                else if (runStart >= 0 &&
                         (!visible || ColorDist(px, runColor) > 25))
                {
                    _logoScanlines.Add((runStart, row, col - runStart,
                        Color.FromArgb(runColor.A, runColor.R, runColor.G, runColor.B)));
                    runStart = visible ? col : -1;
                    if (visible) runColor = px;
                }
            }
        }
    }

    private static int ColorDist(Color a, Color b)
        => Math.Abs(a.R - b.R) + Math.Abs(a.G - b.G) + Math.Abs(a.B - b.B);

    // ─────────────────────────────────────────────
    //  Word Wrap Helper
    //
    //  Bricht eine Zeile an Leerzeichen (Wortgrenzen) um.
    //  Einzelne Woerter laenger als MaxWidth werden hart
    //  (zeichenweise) umgebrochen.
    // ─────────────────────────────────────────────

    private List<string> WrapLine(string text, RenderFont font,
        int maxTextWidth, RenderContext context)
    {
        var result = new List<string>();
        if (string.IsNullOrEmpty(text)) { result.Add(""); return result; }

        // Passt komplett rein?
        if ((int)context.MeasureString(text, font).Width <= maxTextWidth)
        {
            result.Add(text);
            return result;
        }

        string[] words   = text.Split(' ');
        string   current = "";

        foreach (string word in words)
        {
            string candidate = string.IsNullOrEmpty(current)
                ? word : current + " " + word;

            if ((int)context.MeasureString(candidate, font).Width <= maxTextWidth)
            {
                current = candidate;
            }
            else
            {
                if (!string.IsNullOrEmpty(current))
                    result.Add(current);

                // Einzelwort zu lang → zeichenweise aufteilen
                if ((int)context.MeasureString(word, font).Width > maxTextWidth)
                {
                    string chunk = "";
                    foreach (char ch in word)
                    {
                        string trial = chunk + ch;
                        if ((int)context.MeasureString(trial, font).Width > maxTextWidth
                            && !string.IsNullOrEmpty(chunk))
                        {
                            result.Add(chunk);
                            chunk = ch.ToString();
                        }
                        else chunk = trial;
                    }
                    current = chunk;
                }
                else
                {
                    current = word;
                }
            }
        }

        if (!string.IsNullOrEmpty(current))
            result.Add(current);

        return result.Count > 0 ? result : new List<string> { text };
    }

    // ─────────────────────────────────────────────
    //  OnRender
    // ─────────────────────────────────────────────

    protected override void OnRender(RenderContext context, DrawingLayouts layout)
    {
        if (ChartInfo is null || _lines.Count == 0) return;

        var region   = ChartInfo.Region;
        var font     = new RenderFont(FontName, _fontSize);
        var fontBold = new RenderFont(FontName, _fontSize, System.Drawing.FontStyle.Bold);

        var sampleSz = context.MeasureString("Ag", font);
        int lineH    = (int)sampleSz.Height + _lineSpacing;
        int sepH     = lineH / 2;

        // Nutzbare Textbreite = MaxWidth - Padding - ggf. Logo-Platz
        int logoW    = _logoRenderedW > 0 ? _logoRenderedW + _padding : 0;
        int maxTextW = Math.Max(40, _maxWidth - _padding * 2 - logoW);

        // ── Alle Zeilen mit Word Wrap aufloesen ───────────────────────────
        // (text, isTitle, isSep, isEmptyHalf)
        var dl = new List<(string text, bool isTitle, bool isSep, bool isEmpty)>();
        bool firstNonEmpty = true;

        foreach (var rawLine in _lines)
        {
            bool isSep = !string.IsNullOrWhiteSpace(_separatorChar)
                      && rawLine.Trim().Length > 0
                      && rawLine.Trim().All(c => c == _separatorChar[0]);
            if (isSep) { dl.Add(("", false, true, false)); continue; }

            if (string.IsNullOrWhiteSpace(rawLine))
            {
                dl.Add(("", false, false, true));
                continue;
            }

            bool isTitle  = firstNonEmpty;
            var  useFont  = isTitle && _boldTitle ? fontBold : font;
            var  wrapped  = WrapLine(rawLine, useFont, maxTextW, context);

            for (int wi = 0; wi < wrapped.Count; wi++)
                dl.Add((wrapped[wi], isTitle && wi == 0, false, false));

            firstNonEmpty = false;
        }

        // ── Box-Hoehe ─────────────────────────────────────────────────────
        int totalH = _padding * 2 + _lineSpacing;
        foreach (var (_, _, isSep, isEmpty) in dl)
            totalH += isSep ? sepH : (isEmpty ? lineH / 2 : lineH);

        if (_logoBitmap != null)
            totalH = Math.Max(totalH, _logoBitmap.Height + _padding * 2);

        // ── Box-Breite: breiteste Zeile ───────────────────────────────────
        int contentW = _padding * 2;
        foreach (var (txt, isTitle, isSep, isEmpty) in dl)
        {
            if (isSep || isEmpty || string.IsNullOrEmpty(txt)) continue;
            var useFont = isTitle && _boldTitle ? fontBold : font;
            var sz      = context.MeasureString(txt, useFont);
            contentW    = Math.Max(contentW, (int)sz.Width + _padding * 2 + logoW);
        }
        contentW = Math.Min(contentW, _maxWidth);

        // ── Position ─────────────────────────────────────────────────────
        int bx, by;
        switch (_position)
        {
            case 0: bx = region.Left  + _offsetX;
                    by = region.Top   + _offsetY; break;
            case 1: bx = region.Right - contentW - _offsetX;
                    by = region.Top   + _offsetY; break;
            case 2: bx = region.Left  + _offsetX;
                    by = region.Bottom - totalH - _offsetY; break;
            case 3: bx = region.Right - contentW - _offsetX;
                    by = region.Bottom - totalH  - _offsetY; break;
            default: bx = region.Left + _offsetX;
                     by = region.Top  + _offsetY; break;
        }
        bx = Math.Max(region.Left, Math.Min(bx, region.Right  - contentW));
        by = Math.Max(region.Top,  Math.Min(by, region.Bottom - totalH));

        // ── Hintergrund + Rahmen ──────────────────────────────────────────
        var bgRect = new Rectangle(bx, by, contentW, totalH);
        context.FillRectangle(_bgColor, bgRect);
        if (_borderWidth > 0)
            context.DrawRectangle(new RenderPen(_borderColor, _borderWidth), bgRect);

        // ── Logo: unten rechts in der Box ─────────────────────────────────
        if (_logoScanlines.Count > 0)
        {
            int lx = bx + contentW - _logoRenderedW  - _padding;
            int ly = by + totalH   - _logoRenderedH  - _padding;
            foreach (var (dx, dy, w, col) in _logoScanlines)
                context.FillRectangle(col,
                    new Rectangle(lx + dx, ly + dy, w, 1));
        }

        // ── Text rendern ──────────────────────────────────────────────────
        int ty = by + _padding;

        foreach (var (txt, isTitle, isSep, isEmpty) in dl)
        {
            if (isSep)
            {
                int lineY = ty + sepH / 2;
                context.DrawLine(new RenderPen(_separatorColor, 1),
                    bx + _padding, lineY, bx + contentW - _padding, lineY);
                ty += sepH;
                continue;
            }
            if (isEmpty) { ty += lineH / 2; continue; }

            Color col      = isTitle ? _titleColor : _fontColor;
            var   drawFont = isTitle && _boldTitle ? fontBold : font;

            context.DrawString(txt, drawFont, col, bx + _padding, ty);
            ty += lineH;
        }
    }

    // ─────────────────────────────────────────────
    //  Dispose
    // ─────────────────────────────────────────────

    public override void Dispose()
    {
        _watcher?.Dispose();
        _logoBitmap?.Dispose();
        base.Dispose();
    }
}
