using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Windows.Foundation;

namespace TakiOneWUI.Presentation.Controls;

/// <summary>
/// Panel de filas que se reacomoda automáticamente: coloca los hijos de izquierda a derecha y
/// salta a una nueva fila cuando no caben, evitando recortes al reducir la ventana.
/// Compatible con la sintaxis de StackPanel (Spacing, Orientation) para migración directa.
/// </summary>
public sealed partial class WrapPanel : Panel
{
    public static readonly DependencyProperty SpacingProperty =
        DependencyProperty.Register(nameof(Spacing), typeof(double), typeof(WrapPanel),
            new PropertyMetadata(8d, OnLayoutPropertyChanged));

    public static readonly DependencyProperty LineSpacingProperty =
        DependencyProperty.Register(nameof(LineSpacing), typeof(double), typeof(WrapPanel),
            new PropertyMetadata(8d, OnLayoutPropertyChanged));

    public static readonly DependencyProperty OrientationProperty =
        DependencyProperty.Register(nameof(Orientation), typeof(Orientation), typeof(WrapPanel),
            new PropertyMetadata(Orientation.Horizontal));

    /// <summary>Espacio horizontal entre elementos de una misma fila (mínimo táctil recomendado: 8-12).</summary>
    public double Spacing
    {
        get => (double)GetValue(SpacingProperty);
        set => SetValue(SpacingProperty, value);
    }

    /// <summary>Espacio vertical entre filas.</summary>
    public double LineSpacing
    {
        get => (double)GetValue(LineSpacingProperty);
        set => SetValue(LineSpacingProperty, value);
    }

    /// <summary>Se conserva solo por compatibilidad de sintaxis; siempre fluye en horizontal.</summary>
    public Orientation Orientation
    {
        get => (Orientation)GetValue(OrientationProperty);
        set => SetValue(OrientationProperty, value);
    }

    private static void OnLayoutPropertyChanged(DependencyObject d, DependencyPropertyChangedEventArgs e)
    {
        if (d is WrapPanel panel)
        {
            panel.InvalidateMeasure();
        }
    }

    protected override Size MeasureOverride(Size availableSize)
    {
        double maxWidth = double.IsInfinity(availableSize.Width) ? double.PositiveInfinity : availableSize.Width;
        double lineWidth = 0;
        double lineHeight = 0;
        double totalWidth = 0;
        double totalHeight = 0;
        var lineHasItems = false;

        foreach (var child in Children)
        {
            child.Measure(new Size(maxWidth, availableSize.Height));
            var size = child.DesiredSize;
            var needed = lineHasItems ? lineWidth + Spacing + size.Width : size.Width;

            if (lineHasItems && needed > maxWidth)
            {
                totalWidth = Math.Max(totalWidth, lineWidth);
                totalHeight += lineHeight + LineSpacing;
                lineWidth = size.Width;
                lineHeight = size.Height;
            }
            else
            {
                lineWidth = needed;
                lineHeight = Math.Max(lineHeight, size.Height);
            }

            lineHasItems = true;
        }

        if (lineHasItems)
        {
            totalWidth = Math.Max(totalWidth, lineWidth);
            totalHeight += lineHeight;
        }

        return new Size(totalWidth, totalHeight);
    }

    protected override Size ArrangeOverride(Size finalSize)
    {
        double x = 0;
        double y = 0;
        double lineHeight = 0;
        var lineHasItems = false;

        foreach (var child in Children)
        {
            var size = child.DesiredSize;
            if (lineHasItems && x + Spacing + size.Width > finalSize.Width)
            {
                y += lineHeight + LineSpacing;
                x = 0;
                lineHeight = 0;
                lineHasItems = false;
            }

            if (lineHasItems)
            {
                x += Spacing;
            }

            child.Arrange(new Rect(x, y, size.Width, size.Height));
            x += size.Width;
            lineHeight = Math.Max(lineHeight, size.Height);
            lineHasItems = true;
        }

        return new Size(finalSize.Width, Math.Max(finalSize.Height, y + lineHeight));
    }
}
