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
    Color AccentColor
);
