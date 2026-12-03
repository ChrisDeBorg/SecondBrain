using Avalonia;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Media;
using SecondBrain.Models;
using System;
using System.Collections.Generic;
using System.Collections.Specialized;
using System.Globalization;
using System.Linq;

namespace SecondBrain.Controls;

public sealed class RelationGraphCanvas : Control
{
    private sealed class GraphNode
    {
        public required string Id { get; init; }
        public required string Label { get; init; }
        public required string EntityType { get; init; }
        public required Color Color { get; init; }
        public Point Position { get; set; }
        public Vector Velocity { get; set; }
        public double Radius { get; set; } = 24;
    }

    private sealed class GraphEdge
    {
        public required GraphNode Source { get; init; }
        public required GraphNode Target { get; init; }
        public required string Label { get; init; }
        public int Strength { get; init; } = 2;
    }

    private readonly List<GraphNode> _nodes = new();
    private readonly List<GraphEdge> _edges = new();

    private Vector _panOffset = new(0, 0);
    private double _zoom = 1.0;

    private GraphNode? _draggedNode;
    private GraphNode? _hoveredNode;
    private bool _isPanning;
    private Point _lastPointerPos;

    public event Action<string>? NodeDoubleClicked;

    public static readonly StyledProperty<IEnumerable<EntityBase>?> EntitiesProperty =
    AvaloniaProperty.Register<RelationGraphCanvas, IEnumerable<EntityBase>?>(nameof(Entities));

    public static readonly StyledProperty<IEnumerable<RelationItem>?> RelationsProperty =
        AvaloniaProperty.Register<RelationGraphCanvas, IEnumerable<RelationItem>?>(nameof(Relations));
    private INotifyCollectionChanged? _entitiesCollection;

    public IEnumerable<EntityBase>? Entities
    {
        get => GetValue(EntitiesProperty);
        set => SetValue(EntitiesProperty, value);
    }

    public IEnumerable<RelationItem>? Relations
    {
        get => GetValue(RelationsProperty);
        set => SetValue(RelationsProperty, value);
    }

    protected override void OnPropertyChanged(AvaloniaPropertyChangedEventArgs change)
    {
        base.OnPropertyChanged(change);

        if (change.Property == EntitiesProperty)
        {
            if (_entitiesCollection is not null)
                _entitiesCollection.CollectionChanged -= OnCollectionChanged;

            _entitiesCollection = Entities as INotifyCollectionChanged;
            if (_entitiesCollection is not null)
                _entitiesCollection.CollectionChanged += OnCollectionChanged;

            RefreshFromProperties();
        }
        else if (change.Property == RelationsProperty)
        {
            RefreshFromProperties();
        }
    }
    private void OnCollectionChanged(object? sender, System.Collections.Specialized.NotifyCollectionChangedEventArgs e)
    {
        RefreshFromProperties();
    }

    public void RefreshFromProperties()
    {
        var entityList = (Entities ?? Enumerable.Empty<EntityBase>()).ToList();

        // Nimmt explizite Relations, falls gebunden; sonst automatisch alle Relations aus den Entities selbst
        //var relationList = Relations is not null
        //    ? Relations
        //    : entityList.SelectMany(e => e.Relations ?? Enumerable.Empty<RelationItem>());

        SetGraphData(entityList, Relations ?? Enumerable.Empty<RelationItem>());
    }


    public RelationGraphCanvas()
    {
        ClipToBounds = true;
    }

    public void SetGraphData(IEnumerable<EntityBase> entities, IEnumerable<RelationItem> relations)
    {
        var oldPositions = _nodes.ToDictionary(n => n.Id, n => n.Position);

        _nodes.Clear();
        _edges.Clear();

        var entityList = entities.ToList();
        int count = Math.Max(1, entityList.Count);
        double initialRadius = Math.Min(260, 80 + count * 18);

        int index = 0;
        foreach (var e in entityList)
        {
            double angle = 2.0 * Math.PI * index / count;
            index++;

            var pos = oldPositions.TryGetValue(e.Id, out var existing)
                ? existing
                : new Point(Math.Cos(angle) * initialRadius, Math.Sin(angle) * initialRadius);

            var color = Color.TryParse(e.ColorHex, out var c) ? c : Color.Parse("#5B8DEF");

            _nodes.Add(new GraphNode
            {
                Id = e.Id,
                Label = e.Name,
                EntityType = e.EntityType,
                Color = color,
                Position = pos
            });
        }

        var nodeMap = _nodes.ToDictionary(n => n.Id);
        foreach (var r in relations)
        {
            if (nodeMap.TryGetValue(r.SourceEntityId, out var src) &&
                nodeMap.TryGetValue(r.TargetEntityId, out var tgt) &&
                src != tgt)
            {
                _edges.Add(new GraphEdge
                {
                    Source = src,
                    Target = tgt,
                    Label = r.RelationType,
                    Strength = r.Strength
                });
            }
        }

        foreach (var node in _nodes)
        {
            int degree = _edges.Count(edge => edge.Source == node || edge.Target == node);
            node.Radius = Math.Clamp(22 + degree * 2.5, 22, 38);
        }

        if (oldPositions.Count < _nodes.Count)
            RunForceLayout(120);

        InvalidateVisual();
    }
    private void RunForceLayout(int iterations)
    {
        if (_nodes.Count <= 1) return;

        const double repulsion = 18000.0;
        const double springLength = 175.0;
        const double springStiffness = 0.035;
        const double centerGravity = 0.015;
        const double damping = 0.82;

        for (int step = 0; step < iterations; step++)
        {
            foreach (var a in _nodes)
            {
                foreach (var b in _nodes)
                {
                    if (ReferenceEquals(a, b)) continue;

                    var delta = a.Position - b.Position;
                    double distSq = Math.Max(400.0, delta.X * delta.X + delta.Y * delta.Y);
                    double dist = Math.Sqrt(distSq);
                    double force = (repulsion * 0.5) / distSq;
                    var push = (delta / dist) * force;

                    a.Velocity += push;
                }
            }

            foreach (var edge in _edges)
            {
                var delta = edge.Target.Position - edge.Source.Position;
                double dist = Math.Max(1.0, Math.Sqrt(delta.X * delta.X + delta.Y * delta.Y));
                double displacement = dist - springLength;
                var pull = (delta / dist) * (displacement * springStiffness);

                edge.Source.Velocity += pull;
                edge.Target.Velocity -= pull;
            }

            foreach (var node in _nodes)
            {
                node.Velocity -= new Vector(node.Position.X * centerGravity, node.Position.Y * centerGravity);
                node.Velocity *= damping;
                node.Position += node.Velocity;
            }
        }
    }

    private Point WorldToScreen(Point world)
    {
        var center = new Point(Bounds.Width * 0.5, Bounds.Height * 0.5);
        return new Point(
            center.X + _panOffset.X + world.X * _zoom,
            center.Y + _panOffset.Y + world.Y * _zoom
        );
    }

    private Point ScreenToWorld(Point screen)
    {
        var center = new Point(Bounds.Width * 0.5, Bounds.Height * 0.5);
        return new Point(
            (screen.X - center.X - _panOffset.X) / _zoom,
            (screen.Y - center.Y - _panOffset.Y) / _zoom
        );
    }

    private GraphNode? HitTestNode(Point screenPos)
    {
        var worldPos = ScreenToWorld(screenPos);
        foreach (var n in Enumerable.Reverse(_nodes))
        {
            var d = worldPos - n.Position;
            if (d.X * d.X + d.Y * d.Y <= n.Radius * n.Radius)
                return n;
        }
        return null;
    }

    protected override void OnPointerPressed(PointerPressedEventArgs e)
    {
        base.OnPointerPressed(e);
        var pos = e.GetPosition(this);
        _lastPointerPos = pos;

        var hit = HitTestNode(pos);
        if (e.ClickCount == 2 && hit is not null)
        {
            NodeDoubleClicked?.Invoke(hit.Id);
            return;
        }

        if (hit is not null)
            _draggedNode = hit;
        else
            _isPanning = true;

        e.Pointer.Capture(this);
    }

    protected override void OnPointerMoved(PointerEventArgs e)
    {
        base.OnPointerMoved(e);
        var pos = e.GetPosition(this);
        var delta = pos - _lastPointerPos;
        _lastPointerPos = pos;

        if (_draggedNode is not null)
        {
            _draggedNode.Position += new Vector(delta.X / _zoom, delta.Y / _zoom);
            InvalidateVisual();
            return;
        }

        if (_isPanning)
        {
            _panOffset += new Vector(delta.X, delta.Y);
            InvalidateVisual();
            return;
        }

        var hovered = HitTestNode(pos);
        if (hovered != _hoveredNode)
        {
            _hoveredNode = hovered;
            Cursor = hovered is not null ? new Cursor(StandardCursorType.Hand) : Cursor.Default;
            InvalidateVisual();
        }
    }

    protected override void OnPointerReleased(PointerReleasedEventArgs e)
    {
        base.OnPointerReleased(e);
        _draggedNode = null;
        _isPanning = false;
        e.Pointer.Capture(null);
    }

    protected override void OnPointerWheelChanged(PointerWheelEventArgs e)
    {
        base.OnPointerWheelChanged(e);
        double factor = e.Delta.Y > 0 ? 1.12 : 0.89;
        _zoom = Math.Clamp(_zoom * factor, 0.25, 3.0);
        InvalidateVisual();
    }

    public override void Render(DrawingContext context)
    {
        base.Render(context);

        context.FillRectangle(new SolidColorBrush(Color.Parse("#16181D")), new Rect(Bounds.Size));

        if (_nodes.Count == 0)
        {
            var emptyText = new FormattedText(
                "Noch keine Entitäten für den Beziehungs-Graph vorhanden.",
                CultureInfo.CurrentCulture,
                FlowDirection.LeftToRight,
                Typeface.Default,
                14,
                new SolidColorBrush(Color.Parse("#6C7589")));
            context.DrawText(emptyText, new Point(Bounds.Width * 0.5 - emptyText.Width * 0.5, Bounds.Height * 0.5));
            return;
        }

        var typeface = new Typeface("Inter", FontStyle.Normal, FontWeight.Medium);
        var edgePen = new Pen(new SolidColorBrush(Color.Parse("#3A4252")), 1.6);
        var edgeLabelBg = new SolidColorBrush(Color.Parse("#1E222B"));
        var edgeLabelBrush = new SolidColorBrush(Color.Parse("#9AA5B8"));

        foreach (var edge in _edges)
        {
            var p1 = WorldToScreen(edge.Source.Position);
            var p2 = WorldToScreen(edge.Target.Position);
            var dir = p2 - p1;
            double len = Math.Sqrt(dir.X * dir.X + dir.Y * dir.Y);
            if (len < 1) continue;

            var unit = dir / len;
            double targetR = edge.Target.Radius * _zoom;
            var arrowTip = p2 - unit * (targetR + 4);

            context.DrawLine(edgePen, p1, arrowTip);

            var perp = new Vector(-unit.Y, unit.X);
            var leftWing = arrowTip - unit * 9 + perp * 4.5;
            var rightWing = arrowTip - unit * 9 - perp * 4.5;
            context.DrawLine(edgePen, arrowTip, leftWing);
            context.DrawLine(edgePen, arrowTip, rightWing);

            if (_zoom > 0.55 && !string.IsNullOrWhiteSpace(edge.Label))
            {
                var mid = new Point((p1.X + p2.X) * 0.5, (p1.Y + p2.Y) * 0.5);
                var ft = new FormattedText(
                    edge.Label,
                    CultureInfo.CurrentCulture,
                    FlowDirection.LeftToRight,
                    typeface,
                    Math.Clamp(11 * _zoom, 9, 13),
                    edgeLabelBrush);

                var labelRect = new Rect(mid.X - ft.Width * 0.5 - 4, mid.Y - ft.Height * 0.5 - 2, ft.Width + 8, ft.Height + 4);
                context.FillRectangle(edgeLabelBg, labelRect, 4);
                context.DrawText(ft, new Point(mid.X - ft.Width * 0.5, mid.Y - ft.Height * 0.5));
            }
        }

        var textBrush = new SolidColorBrush(Color.Parse("#F0F3F8"));
        var subBrush = new SolidColorBrush(Color.Parse("#8892A4"));

        foreach (var node in _nodes)
        {
            var center = WorldToScreen(node.Position);
            double r = node.Radius * _zoom;
            bool isHovered = node == _hoveredNode;

            var fill = new SolidColorBrush(Color.FromArgb(isHovered ? (byte)245 : (byte)210, node.Color.R, node.Color.G, node.Color.B));
            var border = new Pen(new SolidColorBrush(isHovered ? Colors.White : Color.Parse("#2A303C")), isHovered ? 2.5 : 1.5);

            context.DrawEllipse(fill, border, center, r, r);

            var nameFt = new FormattedText(
                node.Label,
                CultureInfo.CurrentCulture,
                FlowDirection.LeftToRight,
                typeface,
                Math.Clamp(12.5 * _zoom, 10, 15),
                textBrush);

            context.DrawText(nameFt, new Point(center.X - nameFt.Width * 0.5, center.Y + r + 5));

            if (_zoom > 0.8)
            {
                var typeFt = new FormattedText(
                    node.EntityType,
                    CultureInfo.CurrentCulture,
                    FlowDirection.LeftToRight,
                    typeface,
                    10 * _zoom,
                    subBrush);
                context.DrawText(typeFt, new Point(center.X - typeFt.Width * 0.5, center.Y + r + 5 + nameFt.Height));
            }
        }
    }



}
