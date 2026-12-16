using System.Windows;
using System.Windows.Controls;

namespace KreatonPackages;

/// <summary>
/// Cards in as many equal columns as fit (each at least <see cref="MinColumnWidth"/>), like the page's CSS grid:
/// every row is as tall as its tallest card and the cards in a row stretch to that height.
/// </summary>
public sealed class CardGrid : Panel
{
    public static readonly DependencyProperty MinColumnWidthProperty = DependencyProperty.Register(
        nameof(MinColumnWidth), typeof(double), typeof(CardGrid),
        new FrameworkPropertyMetadata(330.0, FrameworkPropertyMetadataOptions.AffectsMeasure));

    public static readonly DependencyProperty GapProperty = DependencyProperty.Register(
        nameof(Gap), typeof(double), typeof(CardGrid),
        new FrameworkPropertyMetadata(22.0, FrameworkPropertyMetadataOptions.AffectsMeasure));

    public double MinColumnWidth { get => (double)GetValue(MinColumnWidthProperty); set => SetValue(MinColumnWidthProperty, value); }
    public double Gap { get => (double)GetValue(GapProperty); set => SetValue(GapProperty, value); }

    double[] _rowHeights = [];

    (int Columns, double Width) Layout(double available)
    {
        if (double.IsInfinity(available) || available <= 0) available = MinColumnWidth * 2 + Gap;
        int columns = Math.Max(1, (int)((available + Gap) / (MinColumnWidth + Gap)));
        return (columns, Math.Max(0, (available - Gap * (columns - 1)) / columns));
    }

    protected override Size MeasureOverride(Size availableSize)
    {
        var (columns, width) = Layout(availableSize.Width);
        var visible = InternalChildren.Cast<UIElement>().Where(c => c.Visibility != Visibility.Collapsed).ToList();
        int rows = (visible.Count + columns - 1) / columns;
        _rowHeights = new double[rows];
        for (int i = 0; i < visible.Count; i++)
        {
            visible[i].Measure(new Size(width, double.PositiveInfinity));
            _rowHeights[i / columns] = Math.Max(_rowHeights[i / columns], visible[i].DesiredSize.Height);
        }
        foreach (UIElement c in InternalChildren)
            if (c.Visibility == Visibility.Collapsed) c.Measure(new Size(0, 0));
        double height = _rowHeights.Sum() + Gap * Math.Max(0, rows - 1);
        double total = double.IsInfinity(availableSize.Width) ? columns * width + Gap * (columns - 1) : availableSize.Width;
        return new Size(total, height);
    }

    protected override Size ArrangeOverride(Size finalSize)
    {
        var (columns, width) = Layout(finalSize.Width);
        double y = 0;
        int i = 0;
        foreach (UIElement c in InternalChildren)
        {
            if (c.Visibility == Visibility.Collapsed) { c.Arrange(new Rect()); continue; }
            int row = i / columns, col = i % columns;
            if (col == 0 && row > 0) y += _rowHeights[row - 1] + Gap;
            double h = row < _rowHeights.Length ? _rowHeights[row] : c.DesiredSize.Height;
            c.Arrange(new Rect(col * (width + Gap), y, width, h));
            i++;
        }
        return finalSize;
    }
}
