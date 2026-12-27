using System.Globalization;
using System.Text;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Media;

namespace QuickWhiteboard;

public enum DrawingTool
{
    Pen,
    Marker,
    Highlighter,
    Eraser
}

public sealed class DrawingSurface : Grid
{
    public static IReadOnlyList<Color> Palette { get; } = new[]
    {
        Color.Parse("#E53935"),
        Color.Parse("#1C7FFF"),
        Color.Parse("#00A85A"),
        Colors.White,
        Colors.Black
    };

    private readonly List<InkStroke> _strokes = new();
    private readonly CursorRenderer _cursorLayer;
    private InkStroke? _currentStroke;
    private int? _activePointerId;
    private bool _eraseCurrentPointer;
    private Point _cursorPosition;
    private bool _showToolCursor;

    public Color StrokeColor { get; set; } = Palette[0];
    public double StrokeWidth { get; set; } = 4;
    public double PressureSensitivity { get; set; } = 1;
    public double HighlighterOpacity { get; set; } = 0.18;
    public double EraserRadius { get; set; } = 15;
    public DrawingTool Tool { get; set; } = DrawingTool.Pen;
    public bool IsErasing => Tool == DrawingTool.Eraser;
    public int StrokeCount => _strokes.Count;
    public event Action? Changed;

    public DrawingSurface()
    {
        // Transparent pixels still need to participate in hit testing so an
        // empty part of the overlay can start a stroke.
        Background = Brushes.Transparent;
        // The renderer draws a size-aware tool outline. Hiding the platform
        // arrow keeps the pointer feedback consistent across operating systems.
        Cursor = new Cursor(StandardCursorType.None);
        Focusable = true;
        ClipToBounds = true;
        _cursorLayer = new CursorRenderer(this) { IsHitTestVisible = false };
        Children.Add(_cursorLayer);
    }

    public void Undo()
    {
        if (_strokes.Count == 0)
            return;

        var stroke = _strokes[^1];
        _strokes.RemoveAt(_strokes.Count - 1);
        if (stroke.Visual is not null)
            Children.Remove(stroke.Visual);
        Changed?.Invoke();
    }

    public void Clear()
    {
        if (_strokes.Count == 0)
            return;

        foreach (var stroke in _strokes)
            if (stroke.Visual is not null)
                Children.Remove(stroke.Visual);
        _strokes.Clear();
        _currentStroke = null;
        Changed?.Invoke();
    }

    public string ExportSvg()
    {
        var width = Math.Max(1, Bounds.Width);
        var height = Math.Max(1, Bounds.Height);
        var svg = new StringBuilder();
        svg.Append("<svg xmlns=\"http://www.w3.org/2000/svg\" width=\"")
            .Append(Format(width)).Append("\" height=\"").Append(Format(height))
            .Append("\" viewBox=\"0 0 ").Append(Format(width)).Append(' ')
            .Append(Format(height)).Append("\">\n");

        foreach (var stroke in _strokes)
        {
            if (stroke.Points.Count == 0)
                continue;

            if (stroke.Color.A < byte.MaxValue)
            {
                AppendTranslucentStrokeSvg(svg, stroke);
                continue;
            }

            var color = stroke.Color;
            if (stroke.Points.Count == 1)
            {
                var point = stroke.Points[0];
                svg.Append("  <circle cx=\"").Append(Format(point.X))
                    .Append("\" cy=\"").Append(Format(point.Y))
                    .Append("\" r=\"").Append(Format(stroke.Widths[0] / 2))
                    .Append("\" fill=\"#")
                    .Append(color.R.ToString("X2", CultureInfo.InvariantCulture))
                    .Append(color.G.ToString("X2", CultureInfo.InvariantCulture))
                    .Append(color.B.ToString("X2", CultureInfo.InvariantCulture))
                    .Append("\" fill-opacity=\"").Append(Format(color.A / 255d))
                    .Append("\"/>\n");
                continue;
            }

            for (var i = 1; i < stroke.Points.Count; i++)
            {
                var start = stroke.Points[i - 1];
                var end = stroke.Points[i];
                var segmentWidth = (stroke.Widths[i - 1] + stroke.Widths[i]) / 2;
                svg.Append("  <path d=\"M ")
                    .Append(Format(start.X)).Append(' ').Append(Format(start.Y))
                    .Append(" L ").Append(Format(end.X)).Append(' ').Append(Format(end.Y))
                    .Append("\" fill=\"none\" stroke=\"#")
                    .Append(color.R.ToString("X2", CultureInfo.InvariantCulture))
                    .Append(color.G.ToString("X2", CultureInfo.InvariantCulture))
                    .Append(color.B.ToString("X2", CultureInfo.InvariantCulture))
                    .Append("\" stroke-opacity=\"").Append(Format(color.A / 255d))
                    .Append("\" stroke-width=\"").Append(Format(segmentWidth))
                    .Append("\" stroke-linecap=\"round\" stroke-linejoin=\"round\"/>\n");
            }
        }

        svg.Append("</svg>\n");
        return svg.ToString();
    }

    protected override void OnPointerPressed(PointerPressedEventArgs e)
    {
        base.OnPointerPressed(e);

        var point = e.GetCurrentPoint(this);
        if (e.Pointer.Type == PointerType.Mouse && !point.Properties.IsLeftButtonPressed)
            return;

        _activePointerId = e.Pointer.Id;
        _eraseCurrentPointer = IsErasing;
        _cursorPosition = point.Position;
        _showToolCursor = _eraseCurrentPointer;
        if (_eraseCurrentPointer)
        {
            EraseAt(point.Position);
        }
        else
        {
            var color = StrokeColor;
            var width = Math.Clamp(StrokeWidth, 1, 32);
            if (Tool == DrawingTool.Marker)
                width *= 1.7;
            else if (Tool == DrawingTool.Highlighter)
            {
                width *= 2.4;
                var opacity = double.IsFinite(HighlighterOpacity)
                    ? Math.Clamp(HighlighterOpacity, 0.08, 0.45)
                    : 0.18;
                color = Color.FromArgb(
                    (byte)Math.Clamp(Math.Round(color.A * opacity), 1, 255),
                    color.R,
                    color.G,
                    color.B);
            }

            _currentStroke = new InkStroke(color, width);
            _currentStroke.Points.Add(point.Position);
            var hasPressure = e.Pointer.Type != PointerType.Mouse || point.Properties.PressureStage > 0;
            var pointWidth = PressureWidth(width, point.Properties.Pressure, hasPressure, PressureSensitivity);
            _currentStroke.Widths.Add(pointWidth);
            _currentStroke.CachedGeometry = BuildStrokeGeometry(_currentStroke);
            _strokes.Add(_currentStroke);
            AddStrokeVisual(_currentStroke, _strokes.Count - 1);
            Changed?.Invoke();
        }

        e.Pointer.Capture(this);
        e.Handled = true;
    }

    protected override void OnPointerMoved(PointerEventArgs e)
    {
        base.OnPointerMoved(e);
        var point = e.GetCurrentPoint(this);
        _cursorPosition = point.Position;
        _showToolCursor = _eraseCurrentPointer || _activePointerId != e.Pointer.Id;
        if (_activePointerId != e.Pointer.Id)
        {
            _cursorLayer.InvalidateVisual();
            return;
        }

        var position = point.Position;
        if (_eraseCurrentPointer)
        {
            EraseAt(position);
        }
        else if (_currentStroke is not null)
        {
            var previous = _currentStroke.Points[^1];
            var dx = position.X - previous.X;
            var dy = position.Y - previous.Y;
            var baseWidth = _currentStroke.Width;
            var hasPressure = e.Pointer.Type != PointerType.Mouse || point.Properties.PressureStage > 0;
            var width = PressureWidth(baseWidth, point.Properties.Pressure, hasPressure, PressureSensitivity);
            if (dx * dx + dy * dy >= 1 || Math.Abs(width - _currentStroke.Widths[^1]) >= 0.08)
            {
                _currentStroke.Points.Add(position);
                _currentStroke.Widths.Add(width);
                AppendStrokeGeometryPoint(_currentStroke);
                _currentStroke.Visual?.InvalidateVisual();
            }
        }

        e.Handled = true;
    }

    protected override void OnPointerReleased(PointerReleasedEventArgs e)
    {
        base.OnPointerReleased(e);
        if (_activePointerId != e.Pointer.Id)
            return;

        _cursorPosition = e.GetPosition(this);
        _activePointerId = null;
        _currentStroke = null;
        _eraseCurrentPointer = false;
        _showToolCursor = true;
        e.Pointer.Capture(null);
        _cursorLayer.InvalidateVisual();
        e.Handled = true;
    }

    protected override void OnPointerExited(PointerEventArgs e)
    {
        base.OnPointerExited(e);
        if (_activePointerId is null)
        {
            _showToolCursor = false;
            _cursorLayer.InvalidateVisual();
        }
    }

    internal static double PressureWidth(double baseWidth, float pressure, bool hasPressure, double sensitivity)
    {
        // Ordinary mouse events carry a neutral default. PressureStage marks
        // devices such as Force Touch trackpads that provide real pressure.
        if (!hasPressure || !float.IsFinite(pressure))
            return baseWidth;

        var normalized = Math.Clamp((double)pressure, 0, 1);
        var response = double.IsFinite(sensitivity) ? Math.Clamp(sensitivity, 0, 2) : 1;
        var factor = 1 + (normalized - 0.5) * 1.5 * response;
        return baseWidth * Math.Clamp(factor, 0.15, 1.85);
    }

    private void EraseAt(Point point)
    {
        var radius = Math.Clamp(EraserRadius, 1, 64);
        var changed = false;
        for (var index = _strokes.Count - 1; index >= 0; index--)
        {
            var stroke = _strokes[index];
            var remainingPieces = EraseCircle(stroke, point, radius);
            if (remainingPieces.Count == 1 && ReferenceEquals(remainingPieces[0], stroke))
                continue;

            _strokes.RemoveAt(index);
            _strokes.InsertRange(index, remainingPieces);
            if (stroke.Visual is not null)
                Children.Remove(stroke.Visual);
            for (var pieceIndex = 0; pieceIndex < remainingPieces.Count; pieceIndex++)
                AddStrokeVisual(remainingPieces[pieceIndex], index + pieceIndex);
            changed = true;
        }

        _cursorLayer.InvalidateVisual();
        if (changed)
            Changed?.Invoke();
    }

    private static List<InkStroke> EraseCircle(InkStroke stroke, Point center, double radius)
    {
        var radiusSquared = radius * radius;
        if (stroke.Points.Count == 1)
            return DistanceSquared(center, stroke.Points[0]) <= radiusSquared
                ? new List<InkStroke>()
                : new List<InkStroke> { stroke };

        if (stroke.Points.Count < 2)
            return new List<InkStroke> { stroke };

        var pieces = new List<InkStroke>();
        InkStroke? currentPiece = null;
        var changed = false;

        for (var i = 1; i < stroke.Points.Count; i++)
        {
            var start = stroke.Points[i - 1];
            var end = stroke.Points[i];
            var dx = end.X - start.X;
            var dy = end.Y - start.Y;
            var offsetX = start.X - center.X;
            var offsetY = start.Y - center.Y;
            var a = dx * dx + dy * dy;
            var b = 2 * (offsetX * dx + offsetY * dy);
            var c = offsetX * offsetX + offsetY * offsetY - radiusSquared;
            var cuts = new List<double> { 0, 1 };

            if (a > 0)
            {
                var discriminant = b * b - 4 * a * c;
                if (discriminant > 0)
                {
                    var root = Math.Sqrt(discriminant);
                    AddCut(cuts, (-b - root) / (2 * a));
                    AddCut(cuts, (-b + root) / (2 * a));
                }
            }

            cuts.Sort();
            for (var cutIndex = 1; cutIndex < cuts.Count; cutIndex++)
            {
                var from = cuts[cutIndex - 1];
                var to = cuts[cutIndex];
                if (to - from < 1e-9)
                    continue;

                var middle = Interpolate(start, end, (from + to) / 2);
                if (DistanceSquared(center, middle) <= radiusSquared)
                {
                    changed = true;
                    if (currentPiece is not null)
                    {
                        pieces.Add(currentPiece);
                        currentPiece = null;
                    }
                    continue;
                }

                var pieceStart = Interpolate(start, end, from);
                var pieceEnd = Interpolate(start, end, to);
                var pieceStartWidth = Interpolate(stroke.Widths[i - 1], stroke.Widths[i], from);
                var pieceEndWidth = Interpolate(stroke.Widths[i - 1], stroke.Widths[i], to);
                if (currentPiece is null || DistanceSquared(currentPiece.Points[^1], pieceStart) > 1e-6)
                {
                    if (currentPiece is not null)
                        pieces.Add(currentPiece);
                    currentPiece = new InkStroke(stroke.Color, stroke.Width);
                    currentPiece.Points.Add(pieceStart);
                    currentPiece.Widths.Add(pieceStartWidth);
                }

                AddDistinctPoint(currentPiece.Points, currentPiece.Widths, pieceEnd, pieceEndWidth);
            }
        }

        if (currentPiece is not null)
            pieces.Add(currentPiece);

        return changed ? pieces : new List<InkStroke> { stroke };
    }

    private static void AddCut(List<double> cuts, double value)
    {
        if (value > 0 && value < 1)
            cuts.Add(value);
    }

    private static Point Interpolate(Point start, Point end, double t) =>
        new(start.X + (end.X - start.X) * t, start.Y + (end.Y - start.Y) * t);

    private static double Interpolate(double start, double end, double t) =>
        start + (end - start) * t;

    private static void AddDistinctPoint(List<Point> points, List<double> widths, Point point, double width)
    {
        if (points.Count == 0 || DistanceSquared(points[^1], point) > 1e-6)
        {
            points.Add(point);
            widths.Add(width);
        }
    }

    private static double DistanceSquared(Point first, Point second)
    {
        var dx = first.X - second.X;
        var dy = first.Y - second.Y;
        return dx * dx + dy * dy;
    }

    private void AddStrokeVisual(InkStroke stroke, int index)
    {
        var visual = new StrokeVisual(stroke) { IsHitTestVisible = false };
        stroke.Visual = visual;
        Children.Insert(Math.Clamp(index, 0, Children.Count - 1), visual);
    }

    private static void DrawStroke(DrawingContext context, InkStroke stroke)
    {
        if (stroke.Points.Count == 0)
            return;

        stroke.CachedGeometry ??= BuildStrokeGeometry(stroke);
        context.DrawGeometry(new SolidColorBrush(stroke.Color), null, stroke.CachedGeometry);
    }

    private static Geometry BuildStrokeGeometry(InkStroke stroke)
    {
        var geometry = new GeometryGroup { FillRule = FillRule.NonZero };
        for (var index = 0; index < stroke.Points.Count; index++)
            AppendStrokeGeometryPoint(stroke, geometry, index);

        return geometry;
    }

    private static void AppendStrokeGeometryPoint(InkStroke stroke)
    {
        if (stroke.CachedGeometry is not GeometryGroup geometry)
            return;

        AppendStrokeGeometryPoint(stroke, geometry, stroke.Points.Count - 1);
    }

    private static void AppendStrokeGeometryPoint(InkStroke stroke, GeometryGroup geometry, int index)
    {
        if (index < 0 || index >= stroke.Points.Count)
            return;

        if (index > 0)
        {
            var segment = CreateSegmentGeometry(
                stroke.Points[index - 1], stroke.Points[index],
                stroke.Widths[index - 1] / 2, stroke.Widths[index] / 2);
            if (segment is not null)
                geometry.Children.Add(segment);
        }

        geometry.Children.Add(CreateCircleGeometry(stroke.Points[index], stroke.Widths[index] / 2));
    }

    private static StreamGeometry CreateCircleGeometry(Point center, double radius)
    {
        var geometry = new StreamGeometry();
        using var builder = geometry.Open();
        AddCircle(builder, center, radius);
        return geometry;
    }

    private static StreamGeometry? CreateSegmentGeometry(
        Point start, Point end, double startRadius, double endRadius)
    {
        var dx = end.X - start.X;
        var dy = end.Y - start.Y;
        var length = Math.Sqrt(dx * dx + dy * dy);
        if (length < 1e-6)
            return null;

        var normalX = -dy / length;
        var normalY = dx / length;
        var geometry = new StreamGeometry();
        using var builder = geometry.Open();
        builder.BeginFigure(new Point(
            start.X + normalX * startRadius,
            start.Y + normalY * startRadius), true);
        builder.LineTo(new Point(
            start.X - normalX * startRadius,
            start.Y - normalY * startRadius));
        builder.LineTo(new Point(
            end.X - normalX * endRadius,
            end.Y - normalY * endRadius));
        builder.LineTo(new Point(
            end.X + normalX * endRadius,
            end.Y + normalY * endRadius));
        builder.EndFigure(true);
        return geometry;
    }

    private static void AddCircle(StreamGeometryContext builder, Point center, double radius)
    {
        if (radius <= 0)
            return;

        const double kappa = 0.5522847498307936;
        var control = radius * kappa;
        builder.BeginFigure(new Point(center.X + radius, center.Y), true);
        builder.CubicBezierTo(
            new Point(center.X + radius, center.Y + control),
            new Point(center.X + control, center.Y + radius),
            new Point(center.X, center.Y + radius));
        builder.CubicBezierTo(
            new Point(center.X - control, center.Y + radius),
            new Point(center.X - radius, center.Y + control),
            new Point(center.X - radius, center.Y));
        builder.CubicBezierTo(
            new Point(center.X - radius, center.Y - control),
            new Point(center.X - control, center.Y - radius),
            new Point(center.X, center.Y - radius));
        builder.CubicBezierTo(
            new Point(center.X + control, center.Y - radius),
            new Point(center.X + radius, center.Y - control),
            new Point(center.X + radius, center.Y));
        builder.EndFigure(true);
    }

    private static void AppendTranslucentStrokeSvg(StringBuilder svg, InkStroke stroke)
    {
        var color = $"#{stroke.Color.R:X2}{stroke.Color.G:X2}{stroke.Color.B:X2}";
        svg.Append("  <g opacity=\"").Append(Format(stroke.Color.A / 255d))
            .Append("\" fill=\"").Append(color)
            .Append("\" stroke=\"").Append(color)
            .Append("\" stroke-linecap=\"round\" stroke-linejoin=\"round\">\n");

        if (stroke.Points.Count == 1)
        {
            svg.Append("    <circle cx=\"").Append(Format(stroke.Points[0].X))
                .Append("\" cy=\"").Append(Format(stroke.Points[0].Y))
                .Append("\" r=\"").Append(Format(stroke.Widths[0] / 2))
                .Append("\"/>\n");
        }
        else
        {
            for (var index = 1; index < stroke.Points.Count; index++)
            {
                var start = stroke.Points[index - 1];
                var end = stroke.Points[index];
                var width = (stroke.Widths[index - 1] + stroke.Widths[index]) / 2;
                svg.Append("    <path d=\"M ").Append(Format(start.X)).Append(' ')
                    .Append(Format(start.Y)).Append(" L ").Append(Format(end.X)).Append(' ')
                    .Append(Format(end.Y)).Append("\" fill=\"none\" stroke-width=\"")
                    .Append(Format(width)).Append("\"/>\n");
            }

            for (var index = 0; index < stroke.Points.Count; index++)
            {
                svg.Append("    <circle cx=\"").Append(Format(stroke.Points[index].X))
                    .Append("\" cy=\"").Append(Format(stroke.Points[index].Y))
                    .Append("\" r=\"").Append(Format(stroke.Widths[index] / 2))
                    .Append("\"/>\n");
            }
        }

        svg.Append("  </g>\n");
    }

    private void DrawToolCursor(DrawingContext context)
    {
        if (!_showToolCursor)
            return;

        var radius = IsErasing
            ? Math.Clamp(EraserRadius, 1, 64)
            : Math.Clamp(StrokeWidth, 1, 32)
                * (Tool == DrawingTool.Marker ? 0.85 : Tool == DrawingTool.Highlighter ? 1.2 : 0.5);
        radius = IsErasing ? radius : Math.Clamp(radius, 2, 32);
        var center = _cursorPosition;
        if (IsErasing)
            context.DrawEllipse(
                new SolidColorBrush(Color.FromArgb(38, 63, 91, 125)),
                null,
                center,
                radius,
                radius);
        var outer = new Pen(Brushes.White, 2);
        var inner = new Pen(Brush.Parse("#D0000000"), 1);
        context.DrawEllipse(null, outer, center, radius, radius);
        context.DrawEllipse(null, inner, center, radius, radius);
        if (!IsErasing)
            context.DrawEllipse(new SolidColorBrush(Color.FromArgb(55, StrokeColor.R, StrokeColor.G, StrokeColor.B)), null, center, Math.Max(1.5, radius * 0.38), Math.Max(1.5, radius * 0.38));
    }

    private static string Format(double value) => value.ToString("0.###", CultureInfo.InvariantCulture);

    private sealed class StrokeVisual(InkStroke stroke) : Control
    {
        public override void Render(DrawingContext context)
        {
            base.Render(context);
            DrawStroke(context, stroke);
        }
    }

    private sealed class CursorRenderer(DrawingSurface owner) : Control
    {
        public override void Render(DrawingContext context)
        {
            base.Render(context);
            owner.DrawToolCursor(context);
        }
    }

    private sealed class InkStroke(Color color, double width)
    {
        public Color Color { get; } = color;
        public double Width { get; } = width;
        public List<Point> Points { get; } = new();
        public List<double> Widths { get; } = new();
        public Geometry? CachedGeometry { get; set; }
        public Control? Visual { get; set; }
    }
}
