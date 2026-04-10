//   Letzte Aenderung am 14.03.2026 / Bezeichnungen geändert und hinzugefügt Copyright bei Rendering eingefügt ─────────────
namespace ATAS.Indicators.Technical
{
  #region INCLUDES
  using System;
  using System.Collections.Generic;
  using System.ComponentModel;
  using System.ComponentModel.DataAnnotations;
  using System.Drawing;
  using System.Drawing.Drawing2D;
  using System.IO;
  using ATAS.Indicators;
  using ATAS.Indicators.Drawing;
  using OFT.Rendering.Context;
  using OFT.Rendering.Tools;
  #endregion

  #region VARIABLES
  using Color = System.Drawing.Color;

  [DisplayName("LineOverloadCL")]
  public class LineOverloadCL : Indicator
  {
    private const string sVersion = "1.2";

    // ── Manual string inputs (unchanged) ─────────────────────────────────────
    private string sKPValues = "";
    private string sMQValues = "";
    private string sBlindSpots = "";
    private string sDarkPool = "";
    private string sCTLevels = "";
    private string sManciniSupport = "";
    private string sManciniResist = "";

    // ── File path inputs (new) ────────────────────────────────────────────────
    private string sKPFile         = "";
    private string sMQFile         = "";
    private string sBlindSpotsFile = "";
    private string sDarkPoolFile   = "";
    private string sCTFile         = "";

    // ── FileSystemWatchers ────────────────────────────────────────────────────
    private FileSystemWatcher _watcherKP;
    private FileSystemWatcher _watcherMQ;
    private FileSystemWatcher _watcherBS;
    private FileSystemWatcher _watcherDP;
    private FileSystemWatcher _watcherCT;

    // ── Dirty flag: watcher sets it, next OnCalculate reloads ─────────────────
    private volatile bool _filesDirty = false;

    private struct days
    {
      public int idx;
      public string label;
      public string ticker;
      public decimal price;
      public decimal price2;
      public Color c;
      public string source;
    }
    private List<days> lsS = new List<days>();

    private int iFontSize = 11;
    private int iLineWidth = 2;

    private bool bShowText = true;
    private int _lastBar = -1;
    private int currBar = 0;
    private int prevBar = 0;
    private bool _lastBarCounted;
    private bool bFirstDisplay = false;

//  Bezeichnungen geändert und hinzugefügt "01", "02" ────────────

    Color cBL = Color.DeepPink;
    Color cmin = Color.Red;
    Color cmax = Color.Red;
    Color ckvo2 = Color.Cyan;
    Color crange = Color.Lime;
    Color ckvo1 = Color.GreenYellow;
    Color cDP = Color.PeachPuff;
    Color cGex = Color.Green;
    Color cResist = Color.OrangeRed;
    Color cWall = Color.White;
    Color cManSupp = Color.OrangeRed;
    Color cManRest = Color.Lime;
    Color cDefault = Color.White;
    Color c01 = Color.Gold;
    Color c02 = Color.LimeGreen;
    Color c03 = Color.DodgerBlue;

    public LineOverloadCL() :
        base(true)
    {
      EnableCustomDrawing = true;
      DenyToChangePanel = true;
      SubscribeToDrawingEvents(DrawingLayouts.Historical);
    }
    #endregion

    #region SETTINGS

//  Falls Bezeichnungen geändert werden, dann NUR in DISPLAY ändern Killpips Values nach Killpips Levels ────────────
//  oder sMQValues in QQQ 2 NQ ────────────

    [Display(GroupName = "Values", Name = "Killpips Levels")]
    public string KPValues { get => sKPValues; set { sKPValues = value; RecalculateValues(); } }

    [Display(GroupName = "Values", Name = "QQQ 2 NQ")]
    public string MQValues { get => sMQValues; set { sMQValues = value; RecalculateValues(); } }

    [Display(GroupName = "Values", Name = "Blind Spots")]
    public string BlindSpots { get => sBlindSpots; set { sBlindSpots = value; RecalculateValues(); } }

    [Display(GroupName = "Values", Name = "Dark Pool")]
    public string DarkPool { get => sDarkPool; set { sDarkPool = value; RecalculateValues(); } }

    [Display(GroupName = "Values", Name = "CT Levels")]
    public string CTLevels { get => sCTLevels; set { sCTLevels = value; RecalculateValues(); } }

    [Display(GroupName = "Values", Name = "Mancini Support")]
    public string ManciniSupport { get => sManciniSupport; set { sManciniSupport = value; RecalculateValues(); } }

    [Display(GroupName = "Values", Name = "Mancini Resist")]
    public string ManciniResist { get => sManciniResist; set { sManciniResist = value; RecalculateValues(); } }

    // ── File Path Properties (new) ────────────────────────────────────────────

    [Display(GroupName = "File Paths (auto-reload)", Name = "Killpips File")]
    public string KPFile
    {
      get => sKPFile;
      set { sKPFile = value; SetupWatcher(ref _watcherKP, value); _filesDirty = true; }
    }

    [Display(GroupName = "File Paths (auto-reload)", Name = "PaiOptions File")]
    public string MQFile
    {
      get => sMQFile;
      set { sMQFile = value; SetupWatcher(ref _watcherMQ, value); _filesDirty = true; }
    }

    [Display(GroupName = "File Paths (auto-reload)", Name = "Blind Spots File")]
    public string BlindSpotsFile
    {
      get => sBlindSpotsFile;
      set { sBlindSpotsFile = value; SetupWatcher(ref _watcherBS, value); _filesDirty = true; }
    }

    [Display(GroupName = "File Paths (auto-reload)", Name = "Dark Pool File")]
    public string DarkPoolFile
    {
      get => sDarkPoolFile;
      set { sDarkPoolFile = value; SetupWatcher(ref _watcherDP, value); _filesDirty = true; }
    }

    [Display(GroupName = "File Paths (auto-reload)", Name = "CT Levels File")]
    public string CTFile
    {
      get => sCTFile;
      set { sCTFile = value; SetupWatcher(ref _watcherCT, value); _filesDirty = true; }
    }

    [Display(GroupName = "Options", Name = "Show Text")]
    public bool ShowText { get => bShowText; set { bShowText = value; RecalculateValues(); } }

    [Display(GroupName = "Options", Name = "Text Font Size")]
    public int FontSize { get => iFontSize; set { iFontSize = value; RecalculateValues(); } }

    [Display(GroupName = "Options", Name = "Line Width")]
    public int LineWidth { get => iLineWidth; set { iLineWidth = value; RecalculateValues(); } }

    [Display(GroupName = "Colors", Name = "Gex/VIX Color")]
    public Color Gex { get => cGex; set { cGex = value; RecalculateValues(); } }
    [Display(GroupName = "Colors", Name = "Resistance Color")]
    public Color Resist { get => cResist; set { cResist = value; RecalculateValues(); } }
    [Display(GroupName = "Colors", Name = "Wall Color")]
    public Color call { get => cWall; set { cWall = value; RecalculateValues(); } }
    [Display(GroupName = "Colors", Name = "crange Color")]
    public Color range { get => crange; set { crange = value; RecalculateValues(); } }
    [Display(GroupName = "Colors", Name = "BL/RD Color")]
    public Color cBLa { get => cBL; set { cBL = value; RecalculateValues(); } }
    [Display(GroupName = "Colors", Name = "Min/Support Color")]
    public Color Min { get => cmin; set { cmin = value; RecalculateValues(); } }
    [Display(GroupName = "Colors", Name = "Max Color")]
    public Color Max { get => cmax; set { cmax = value; RecalculateValues(); } }
    [Display(GroupName = "Colors", Name = "kvo2 Color")]
    public Color kvo2 { get => ckvo2; set { ckvo2 = value; RecalculateValues(); } }
    [Display(GroupName = "Colors", Name = "DarkPool Color")]
    public Color DP { get => cDP; set { cDP = value; RecalculateValues(); } }
    [Display(GroupName = "Colors", Name = "ckvo1 Color")]
    public Color kvo1 { get => ckvo1; set { ckvo1 = value; RecalculateValues(); } }
    [Display(GroupName = "Colors", Name = "Default Color")]
    public Color Default { get => cDefault; set { cDefault = value; RecalculateValues(); } }
    [Display(GroupName = "Colors", Name = "Mancini Support Color")]
    public Color ManSupp { get => cManSupp; set { cManSupp = value; RecalculateValues(); } }
    [Display(GroupName = "Colors", Name = "Mancini Resist Color")]
    public Color ManRest { get => cManRest; set { cManRest = value; RecalculateValues(); } }
    [Display(GroupName = "Colors", Name = "01 Color")]
    public Color Prefix01 { get => c01; set { c01 = value; RecalculateValues(); } }
    [Display(GroupName = "Colors", Name = "02 Color")]
    public Color Prefix02 { get => c02; set { c02 = value; RecalculateValues(); } }
    [Display(GroupName = "Colors", Name = "03 Color")]
    public Color Prefix03 { get => c03; set { c03 = value; RecalculateValues(); } }

    #endregion

    #region RENDER
    protected override void OnRender(RenderContext context, DrawingLayouts layout)
    {
      if (ChartInfo is null || InstrumentInfo is null)
        return;

      foreach (var l in lsS)
      {
        var xH = ChartInfo.PriceChartContainer.GetXByBar(CurrentBar, false);
        var yH = ChartInfo.PriceChartContainer.GetYByPrice(l.price, false);
        var yH2 = ChartInfo.PriceChartContainer.GetYByPrice(l.price2, false);
        var yWidth = ChartInfo.ChartContainer.Region.Width;
        RenderPen KPPen = new RenderPen(l.c, 2, DashStyle.Dash);
        RenderPen MQPen = new RenderPen(l.c, 1, DashStyle.Solid);
        RenderPen BSPen = new RenderPen(l.c, 3, DashStyle.DashDot);
        RenderPen Pen = new RenderPen(l.c, 1, DashStyle.DashDotDot);
        var rectPen = new Pen(new SolidBrush(l.c)) { Width = 2 };

        if (l.price2 > 0)
        {
          DrawingRectangle dr = new DrawingRectangle(1, l.price, CurrentBar, l.price2, rectPen, new SolidBrush(l.c));
          if (!Rectangles.Contains(dr))
            Rectangles.Add(dr);
        }
        else
        {
          if (l.source == "KP")
            context.DrawLine(KPPen, 0, yH, xH, yH);
          else if (l.source == "MQ")
            context.DrawLine(MQPen, 0, yH, xH, yH);
          else if (l.source == "BS")
            context.DrawLine(BSPen, 0, yH, xH, yH);
          else
            context.DrawLine(Pen, 0, yH, xH, yH);
        }
        if (bShowText)
          context.DrawString(l.label, new RenderFont("Arial", iFontSize), l.c, xH+30, yH-15);
      }

      // ── Signature ─────────────────────────────────────────────────────────
      var region = ChartInfo.ChartContainer.Region;
      context.DrawString(
        "©  Created by Trader Oracle / Modified by PAIMEI 2026",
        new RenderFont("Arial", 9),
        Color.FromArgb(187,255,255),
        region.Left + 7,
        region.Bottom - 95);
    }
    #endregion

    #region WATCHER SETUP

    private void SetupWatcher(ref FileSystemWatcher watcher, string filePath)
    {
      watcher?.Dispose();
      watcher = null;

      if (string.IsNullOrWhiteSpace(filePath)) return;

      try
      {
        string dir  = Path.GetDirectoryName(filePath);
        string file = Path.GetFileName(filePath);
        if (string.IsNullOrEmpty(dir) || string.IsNullOrEmpty(file)) return;

        watcher = new FileSystemWatcher(dir, file)
        {
          NotifyFilter        = NotifyFilters.LastWrite | NotifyFilters.Size,
          EnableRaisingEvents = true
        };
        watcher.Changed += (s, e) => { _filesDirty = true; RecalculateValues(); };
      }
      catch { /* ignore invalid paths */ }
    }

    #endregion

    #region FILE READING

    private string ReadFileSafe(string path)
    {
      try
      {
        using var fs = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.ReadWrite);
        using var sr = new StreamReader(fs);
        return sr.ReadToEnd().Trim();
      }
      catch { return ""; }
    }

    #endregion

    #region LOAD MANCINI

    private void LoadMancini(String sLevels, Color cl)
    {
      try
      {
        int i = 0;
        string[] sb = sLevels.Split(", ");
        string price = string.Empty;
        foreach (string s in sb)
        {
          String sa = s.Replace("(major)", "").Trim();
          days a = new days();
          a.idx = i;
          if (s.Contains("-"))
          {
            a.price = Convert.ToDecimal(sa.Split("-")[0].Trim());
            if (sa.Split("-")[1].Trim().Length == 2)
              a.price2 = Convert.ToDecimal(sa.Substring(0, 2) + sa.Split("-")[1].Trim());
            else
              a.price2 = Convert.ToDecimal(sa.Split("-")[1].Trim());
          }
          else
          {
            a.price = Convert.ToDecimal(sa.Substring(0, 4).Trim());
          }
          a.label = s.Contains("major") ? "Mancini MAJOR" : "Mancini";
          a.c = cl;
          lsS.Add(a);
        }
        i++;
      }
      catch (Exception ex)
      {
      }
    }

    #endregion

    #region LOAD EVERYTHING ELSE

    private void LoadFromService(String sLevels, string source)
    {
      string sDesc = string.Empty;
      string sPrice = string.Empty;

      try
      {
        int i = 0;
        sLevels = sLevels.Replace(" ", "").Replace(";", ",");
        string[] sb = sLevels.Split(",");
        string price = string.Empty, desc = string.Empty;
        foreach (string sr in sb)
        {
          if (i % 2 != 0)
            price = sr;
          else
            desc = sr;

          if (!string.IsNullOrEmpty(price) && !string.IsNullOrEmpty(desc))
          {
            Color cl = Color.Lime;
            if (desc.Contains("range") || desc.Contains("HVL") || desc.Contains("HV") || desc.Contains("VAL"))
              cl = crange;
            if (desc.ToLower().Contains("min") || desc.Contains("Support") ||
              desc.ToLower().Contains("l1") || desc.ToLower().Contains("l2") || desc.ToLower().Contains("l3") || desc.ToLower().Contains("l4") || desc.ToLower().Contains("l5"))
              cl = cmin;
            else if (desc.Contains("kvo1"))
              cl = ckvo1;
            else if (desc.Contains("BL") || desc.Contains("RD") || desc.Contains("SD"))
              cl = cBL;
            else if (desc.Contains("kvo2"))
              cl = ckvo2;
            else if (desc.ToLower().Contains("max") || desc.Contains("Extreme") ||
              desc.ToLower().Contains("h4") || desc.ToLower().Contains("h5") || desc.ToLower().Contains("h3") || desc.ToLower().Contains("h2"))
              cl = cmax;
            else if (desc.Contains("GEX") || desc.Contains("VIX") ||
              desc.ToLower().Contains("mid"))
              cl = cGex;
            else if (desc.Contains("Resist"))
              cl = cResist;
            else if (desc.Contains("Wall"))
              cl = cWall;
            else if (desc.StartsWith("01"))
              cl = c01;
            else if (desc.StartsWith("02"))
              cl = c02;
            else if (desc.StartsWith("03"))
              cl = c03;
            days a = new days();
            a.idx = i;
            a.price = Convert.ToDecimal(price);
            a.label = desc;
            a.c = cl;
            a.source = source;
            lsS.Add(a);
            price = string.Empty;
            desc = string.Empty;
          }
          i++;
        }
      }
      catch (Exception ex)
      {
      }
    }

    #endregion

    #region RELOAD ALL

    private void ReloadAllLevels()
    {
      lsS.Clear();
      Rectangles.Clear();

      string kp = !string.IsNullOrWhiteSpace(sKPFile) ? ReadFileSafe(sKPFile) : sKPValues;
      LoadFromService(kp, "KP");

      string mq = !string.IsNullOrWhiteSpace(sMQFile) ? ReadFileSafe(sMQFile) : sMQValues;
      LoadFromService(mq, "MQ");

      string bs = !string.IsNullOrWhiteSpace(sBlindSpotsFile) ? ReadFileSafe(sBlindSpotsFile) : sBlindSpots;
      LoadFromService(bs, "BS");

      string dp = !string.IsNullOrWhiteSpace(sDarkPoolFile) ? ReadFileSafe(sDarkPoolFile) : sDarkPool;
      LoadFromService(dp, "DP");

      string ct = !string.IsNullOrWhiteSpace(sCTFile) ? ReadFileSafe(sCTFile) : sCTLevels;
      LoadFromService(ct, "CT");

      LoadMancini(sManciniSupport, cManSupp);
      LoadMancini(sManciniResist, cManRest);
    }

    #endregion

    protected override void OnCalculate(int bar, decimal value)
    {
      if (bar == 0)
      {
        Rectangles.Clear();
        _lastBarCounted = false;
        bFirstDisplay = false;
        return;
      }

      if (!bFirstDisplay || _filesDirty)
      {
        bFirstDisplay = true;
        _filesDirty = false;
        ReloadAllLevels();
      }

      if (_lastBar != bar)
      {
        if (_lastBarCounted)
        {
        }
        _lastBar = bar;
      }
      else
      {
        if (!_lastBarCounted)
          _lastBarCounted = true;
      }
    }

    protected virtual void Dispose(bool disposing)
    {
      if (disposing)
      {
        _watcherKP?.Dispose();
        _watcherMQ?.Dispose();
        _watcherBS?.Dispose();
        _watcherDP?.Dispose();
        _watcherCT?.Dispose();
      }
      base.Dispose();
    }
  }
}
