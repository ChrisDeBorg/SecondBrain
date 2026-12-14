using Avalonia;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Media;
using SecondBrain.Models;
using SecondBrain.Time;
using System;
using System.Collections.Generic;
using System.Globalization;
using System.Text;

namespace SecondBrain.Controls;

public class TimelineCanvas : Control
{
    public event Action<string>? ItemDoubleClicked;

    public static readonly StyledProperty<IReadOnlyList<TimelineEntry>?> ItemsProperty =
        AvaloniaProperty.Register<TimelineCanvas, IReadOnlyList<TimelineEntry>?>(nameof(Items));

    public static readonly StyledProperty<TimelineEntry?> SelectedItemProperty =
        AvaloniaProperty.Register<TimelineCanvas, TimelineEntry?>(nameof(SelectedItem));

    public IReadOnlyList<TimelineEntry>? Items
    {
        get => GetValue(ItemsProperty);
        set => SetValue(ItemsProperty, value);
    }

    public TimelineEntry? SelectedItem
    {
        get => GetValue(SelectedItemProperty);
        set => SetValue(SelectedItemProperty, value);
    }

    // Viewport-Zustand: Zentrum in astronomischen Jahren + Zoom (Pixel pro Jahr)
    private double _centerYear = 2025.0;
    private double _pixelsPerYear = 45.0;

    private bool _isPanning;
    private Point _lastPointerPos;
    private double _scrollY = 0.0;


    private readonly Typeface _fontRegular = new("Inter, Segoe UI, sans-serif");
    private readonly Typeface _fontBold = new("Inter, Segoe UI, sans-serif", FontStyle.Normal, FontWeight.SemiBold);

    static TimelineCanvas()
    {
        AffectsRender<TimelineCanvas>(ItemsProperty, SelectedItemProperty);
    }

    public TimelineCanvas()
    {
        ClipToBounds = true;
    }

    // --- Koordinaten-Transformation ---
    private double YearToX(double astroYear) =>
        (Bounds.Width * 0.5) + (astroYear - _centerYear) * _pixelsPerYear;

    private double XToYear(double x) =>
        _centerYear + (x - (Bounds.Width * 0.5)) / _pixelsPerYear;

    // --- Maus-Interaktion: Zoom um den Mauszeiger & Panning ---
    protected override void OnPointerWheelChanged(PointerWheelEventArgs e)
    {
        base.OnPointerWheelChanged(e);

        // Mit Shift + Mausrad vertikal scrollen
        if (e.KeyModifiers.HasFlag(KeyModifiers.Shift))
        {
            _scrollY = Math.Max(0.0, _scrollY - e.Delta.Y * 38.0);
            InvalidateVisual();
            e.Handled = true;
            return;
        }

        // Ohne Shift: Horizontal um den Mauszeiger zoomen
        double mouseX = e.GetPosition(this).X;
        double yearUnderMouse = XToYear(mouseX);

        double zoomFactor = e.Delta.Y > 0 ? 1.25 : 0.8;
        _pixelsPerYear = Math.Clamp(_pixelsPerYear * zoomFactor, 0.0005, 500_000.0);

        _centerYear = yearUnderMouse - (mouseX - (Bounds.Width * 0.5)) / _pixelsPerYear;

        InvalidateVisual();
        e.Handled = true;
    }


    protected override void OnPointerPressed(PointerPressedEventArgs e)
    {
        base.OnPointerPressed(e);

        var pos = e.GetPosition(this);
        if (e.ClickCount == 2)
        {
            var hit = HitTestItem(pos);
            if (hit is not null)
            {
                ItemDoubleClicked?.Invoke(hit.Id);
                e.Handled = true;
                return;
            }
        }

        _lastPointerPos = pos;
        _isPanning = true;
        e.Pointer.Capture(this);
    }


    protected override void OnPointerMoved(PointerEventArgs e)
    {
        base.OnPointerMoved(e);
        if (!_isPanning) return;

        var currentPos = e.GetPosition(this);
        double deltaX = currentPos.X - _lastPointerPos.X;
        _lastPointerPos = currentPos;

        _centerYear -= deltaX / _pixelsPerYear;

        double deltaY = currentPos.Y - _lastPointerPos.Y;
        _lastPointerPos = currentPos;

        _centerYear -= deltaX / _pixelsPerYear;
        _scrollY = Math.Max(0.0, _scrollY - deltaY);

        InvalidateVisual();
    }

    protected override void OnPointerReleased(PointerReleasedEventArgs e)
    {
        base.OnPointerReleased(e);
        if (_isPanning)
        {
            _isPanning = false;
            e.Pointer.Capture(null);
            Cursor = Cursor.Default;
        }
    }

    // --- Rendering ---
    public override void Render(DrawingContext context)
    {
        base.Render(context);

        double width = Bounds.Width;
        double height = Bounds.Height;
        if (width <= 0 || height <= 0) return;

        // 1. Ruhiger, augenschonender Hintergrund
        context.FillRectangle(new SolidColorBrush(Color.Parse("#16181D")), new Rect(0, 0, width, height));

        double visibleStartYear = XToYear(0);
        double visibleEndYear = XToYear(width);

        // 2. Dynamisches Zeitraster & Achse zeichnen
        DrawTimeGrid(context, width, height, visibleStartYear, visibleEndYear);

        // 3. "Heute"-Linie (2. Dezember 2026)
        double todayAstro = AstroTimeConverter.FromDateTime(DateTime.Now);
        if (todayAstro >= visibleStartYear && todayAstro <= visibleEndYear)
        {
            double todayX = YearToX(todayAstro);
            var todayPen = new Pen(new SolidColorBrush(Color.FromArgb(140, 235, 180, 90)), 1.5, new DashStyle([4, 4], 0));
            context.DrawLine(todayPen, new Point(todayX, 32), new Point(todayX, height));
        }

        // 4. Entitäten / Zeitbalken zeichnen
        if (Items is null || Items.Count == 0) return;

        var trackRows = BuildTrackRows(Items);
        double rowHeight = 38.0;
        double startY = 48.0;

        using (context.PushClip(new Rect(0, 32, width, Math.Max(0, height - 32))))
        {
            for (int i = 0; i < Items.Count; i++)
            {
                var item = Items[i];
                var span = item.TimeSpan;

                if (span.LatestEnd < visibleStartYear || span.EarliestStart > visibleEndYear)
                    continue;


                string key = GetTrackKey(item);

                int rowIndex = trackRows[key];
                double y = startY + rowIndex * rowHeight - _scrollY;

                if (y + rowHeight < 32.0 || y > height)
                    continue;

                DrawFuzzySpan(context, item, y, rowHeight - 8);
            }
        }
    }

    private void DrawTimeGrid(DrawingContext context, double width, double height, double startYear, double endYear)
    {
        // Passenden Schrittabstand anhand der Zoom-Stufe wählen (mind. ~90px Abstand)
        double minYearsPerTick = 90.0 / _pixelsPerYear;
        double step = GetNiceStep(minYearsPerTick);

        double firstTick = Math.Floor(startYear / step) * step;

        var gridPen = new Pen(new SolidColorBrush(Color.FromArgb(30, 255, 255, 255)), 1.0);
        var axisPen = new Pen(new SolidColorBrush(Color.FromArgb(80, 255, 255, 255)), 1.0);
        var textBrush = new SolidColorBrush(Color.FromArgb(170, 220, 225, 235));

        // Kopfzeile trennen
        context.DrawLine(axisPen, new Point(0, 32), new Point(width, 32));

        for (double y = firstTick; y <= endYear; y += step)
        {
            double x = YearToX(y);
            context.DrawLine(gridPen, new Point(x, 32), new Point(x, height));

            string label = AstroTimeConverter.Format(y, includeMonth: step < 1.0);
            var formatted = new FormattedText(
                label,
                CultureInfo.CurrentCulture,
                FlowDirection.LeftToRight,
                _fontRegular,
                11,
                textBrush
            );

            context.DrawText(formatted, new Point(x + 5, 10));
        }
    }

    private void DrawFuzzySpan(DrawingContext context, TimelineEntry item, double y, double barHeight)
    {
        var span = item.TimeSpan;
        double xEarliest = YearToX(span.EarliestStart);
        double xCoreStart = YearToX(span.CoreStart);
        double xCoreEnd = YearToX(span.CoreEnd);
        double xLatest = YearToX(span.LatestEnd);

        double totalWidth = xLatest - xEarliest;
        var baseColor = item.AccentColor;


        // 1. Sichtbaren Bereich auf den Bildschirm klemmen (wichtig für 432.000-J.-Balken bei starkem Zoom!)
        double drawStart = Math.Max(xEarliest, -50.0);
        double drawEnd = Math.Min(xLatest, Bounds.Width + 50.0);
        double drawWidth = Math.Max(2.0, drawEnd - drawStart);


        // Fall A: Punktereignis oder bei aktuellem Zoom schmaler als 6 Pixel -> als Raute/Punkt zeichnen
        if (span.IsPoint || totalWidth < 6.0)
        {
            double midX = (xCoreStart + xCoreEnd) * 0.5;
            double midY = y + barHeight * 0.5;
            double r = 5.5;

            var diamond = new StreamGeometry();
            using (var ctx = diamond.Open())
            {
                ctx.BeginFigure(new Point(midX, midY - r), true);
                ctx.LineTo(new Point(midX + r, midY));
                ctx.LineTo(new Point(midX, midY + r));
                ctx.LineTo(new Point(midX - r, midY));
                ctx.EndFigure(true);
            }

            context.DrawGeometry(new SolidColorBrush(baseColor), null, diamond);
            DrawLabel(context, item.Title, midX + 10, y + 4);
            return;
        }

        // Fall B: Zeitraum mit weichen Gradient-Rändern (Unschärfe)
        double stop1 = Math.Clamp((xCoreStart - xEarliest) / totalWidth, 0.0, 1.0);
        double stop2 = Math.Clamp((xCoreEnd - xEarliest) / totalWidth, 0.0, 1.0);

        var gradientBrush = new LinearGradientBrush
        {
            StartPoint = new RelativePoint(0, 0.5, RelativeUnit.Relative),
            EndPoint = new RelativePoint(1, 0.5, RelativeUnit.Relative),
            GradientStops =
            [
                new GradientStop(Color.FromArgb(0, baseColor.R, baseColor.G, baseColor.B), 0.0),
                new GradientStop(Color.FromArgb(190, baseColor.R, baseColor.G, baseColor.B), stop1),
                new GradientStop(Color.FromArgb(190, baseColor.R, baseColor.G, baseColor.B), stop2),
                new GradientStop(Color.FromArgb(0, baseColor.R, baseColor.G, baseColor.B), 1.0)
            ]
        };

        var rect = new Rect(xEarliest, y, totalWidth, barHeight);
        context.FillRectangle(gradientBrush, rect, 4.0f);

        // Dezente Kern-Umrandung, wenn der Kern sichtbar breit ist
        if (xCoreEnd - xCoreStart > 4.0)
        {
            var corePen = new Pen(new SolidColorBrush(Color.FromArgb(220, baseColor.R, baseColor.G, baseColor.B)), 1.0);
            context.DrawRectangle(null, corePen, new Rect(xCoreStart, y, xCoreEnd - xCoreStart, barHeight), 3.0f);
        }

        // Titel sauber links im Kern platzieren
        //double textX = Math.Max(xCoreStart + 6, 8);
        //DrawLabel(context, $"{item.Title} ({span.DisplayText})", textX, y + 6);
        // 2. Text rechts am Balkenende abschneiden (Clip), damit Station A nicht Station B überschreibt
        // Label nur zeichnen, wenn der Balken bei aktuellem Zoom mindestens 30 Pixel breit ist
        double visibleBarWidth = Math.Min(xLatest, Bounds.Width) - Math.Max(xEarliest, 0);
        if (visibleBarWidth >= 30.0)
        {
            double textX = Math.Max(xCoreStart + 6, 8);
            double maxTextWidth = Math.Max(0, Math.Min(xLatest, Bounds.Width) - textX - 6);
            if (maxTextWidth > 20)
            {
                using (context.PushClip(new Rect(textX, y, maxTextWidth, barHeight)))
                {
                    DrawLabel(context, $"{item.Title} ({span.DisplayText})", textX, y + 6);
                }
            }
        }

    }

    private void DrawLabel(DrawingContext context, string text, double x, double y)
    {
        var formatted = new FormattedText(
            text,
            CultureInfo.CurrentCulture,
            FlowDirection.LeftToRight,
            _fontBold,
            12,
            Brushes.WhiteSmoke
        );
        context.DrawText(formatted, new Point(x, y));
    }

    private static double GetNiceStep(double rawStep)
    {
                
        double[] steps = [
                1.0 / 365.25,     // 1 Tag
                7.0 / 365.25,     // 1 Woche
                1.0 / 12.0,       // 1 Monat
                0.25,             // 1 Quartal
                1, 2, 5, 10, 25, 50, 100, 250, 500, 1000, 2500, 5000
                ];

        foreach (double s in steps)
        {
            if (s >= rawStep) return s;
        }
        return 10000;
    }

    public void ZoomToSpan(FuzzyTimeSpan span)
    {
        if (Bounds.Width <= 0) return;

        double duration = Math.Max(1.0, span.LatestEnd - span.EarliestStart);
        _centerYear = (span.EarliestStart + span.LatestEnd) * 0.5;
        _pixelsPerYear = Math.Clamp((Bounds.Width * 0.78) / duration, 0.0005, 500_000.0);
        InvalidateVisual();
    }

    private static string GetTrackKey(TimelineEntry item) =>
        string.IsNullOrWhiteSpace(item.Track)
            ? item.Id
            : item.Track.Trim().ToLowerInvariant();
    private static Dictionary<string, int> BuildTrackRows(IReadOnlyList<TimelineEntry> items)
    {
        var rowMap = new Dictionary<string, int>();
        int nextRow = 0;

        foreach (var item in items)
        {
            if (!item.PinToTop) continue;
            string key = GetTrackKey(item);
            if (!rowMap.ContainsKey(key))
                rowMap[key] = nextRow++;
        }

        foreach (var item in items)
        {
            string key = GetTrackKey(item);
            if (!rowMap.ContainsKey(key))
                rowMap[key] = nextRow++;
        }

        return rowMap;
    }

    private TimelineEntry? HitTestItem(Point pos)
    {
        if (Items is null || Items.Count == 0 || pos.Y < 32.0)
            return null;

        var trackRows = BuildTrackRows(Items);
        double rowHeight = 38.0;
        double startY = 48.0;

        foreach (var item in Items)
        {
            string key = GetTrackKey(item);
            int rowIndex = trackRows[key];
            double y = startY + rowIndex * rowHeight - _scrollY;
            double barHeight = rowHeight - 8.0;

            if (pos.Y < y || pos.Y > y + barHeight)
                continue;

            double xStart = Math.Max(YearToX(item.TimeSpan.EarliestStart), -50.0);
            double xEnd = Math.Min(YearToX(item.TimeSpan.LatestEnd), Bounds.Width + 50.0);

            // Mindest-Klickbreite von 10 px für sehr kurze Events
            if (xEnd - xStart < 10.0)
            {
                double mid = (xStart + xEnd) * 0.5;
                xStart = mid - 5.0;
                xEnd = mid + 5.0;
            }

            if (pos.X >= xStart && pos.X <= xEnd)
                return item;
        }

        return null;
    }

}
