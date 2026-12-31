using System.Windows;
using System.Windows.Controls;

namespace NexoThemes.UI.Controls;

/// <summary>Grade fluida: colunas de mesma largura que preenchem o espaço disponível.</summary>
public sealed class TilePanel : Panel
{
    public static readonly DependencyProperty MinTileProperty = DependencyProperty.Register(nameof(MinTile), typeof(double), typeof(TilePanel), new FrameworkPropertyMetadata(240d, FrameworkPropertyMetadataOptions.AffectsMeasure));
    public static readonly DependencyProperty GapProperty = DependencyProperty.Register(nameof(Gap), typeof(double), typeof(TilePanel), new FrameworkPropertyMetadata(16d, FrameworkPropertyMetadataOptions.AffectsMeasure));
    public double MinTile { get => (double)GetValue(MinTileProperty); set => SetValue(MinTileProperty, value); }
    public double Gap { get => (double)GetValue(GapProperty); set => SetValue(GapProperty, value); }

    (int Columns, double Width) Layout(double available)
    {
        if (double.IsInfinity(available)) available = MinTile * Math.Max(1, InternalChildren.Count);
        var n = Math.Max(1, (int)((available + Gap) / (MinTile + Gap)));
        return (n, Math.Max(0, (available - Gap * (n - 1)) / n));
    }

    protected override Size MeasureOverride(Size available)
    {
        var (n, width) = Layout(available.Width);
        double total = 0, row = 0;
        for (var i = 0; i < InternalChildren.Count; i++)
        {
            if (i % n == 0 && i > 0) { total += row + Gap; row = 0; }
            InternalChildren[i].Measure(new Size(width, double.PositiveInfinity));
            row = Math.Max(row, InternalChildren[i].DesiredSize.Height);
        }
        return new Size(double.IsInfinity(available.Width) ? n * width + (n - 1) * Gap : available.Width, total + row);
    }

    protected override Size ArrangeOverride(Size final)
    {
        var (n, width) = Layout(final.Width);
        double y = 0;
        for (var i = 0; i < InternalChildren.Count; i += n)
        {
            var row = InternalChildren.Cast<UIElement>().Skip(i).Take(n).ToList();
            var height = row.Max(c => c.DesiredSize.Height);
            for (var c = 0; c < row.Count; c++) row[c].Arrange(new Rect(c * (width + Gap), y, width, height));
            y += height + Gap;
        }
        return final;
    }
}
