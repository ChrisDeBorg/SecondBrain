using Avalonia.Media;
using SecondBrain.Models;
using System;
using System.Collections.Generic;
using System.Text;

public sealed record TimelineEntry(
    string Id,
    string Title,
    string Category,
    FuzzyTimeSpan TimeSpan,
    Color AccentColor,
    string? VariantGroup = null,
    string? Description = null,
    IReadOnlyList<TimelineSubPhase>? SubPhases = null,
    string? Track = null,
    bool PinToTop = false
);


public sealed record TimelineSubPhase(
    string Label,
    FuzzyTimeSpan Span,
    Color Color
);