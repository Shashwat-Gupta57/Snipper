using System.Windows;
using System.Windows.Controls;

namespace Snipper.App;

/// <summary>The screen edge Snipper appears from. Left and right make it vertical.</summary>
public enum Edge { Top, Bottom, Left, Right }

/// <summary>The black island: the toolbar, the recording bar and the results.</summary>
public sealed class Island : Border
{
    /// <summary>Between the island and its edge.</summary>
    public const double Gap = 10;

    /// <summary>Taken from the settings once, so a change there doesn't disturb an island that is already showing.</summary>
    public Edge Edge { get; } = Settings.Current.Edge;
    public bool Vertical => Edge is Edge.Left or Edge.Right;
    /// <summary>On the far side of the screen, where leaving means moving right or down.</summary>
    public bool Far => Edge is Edge.Right or Edge.Bottom;

    /// <summary>The direction it opens and closes in.</summary>
    public DependencyProperty LengthProperty => Vertical ? HeightProperty : WidthProperty;
    public double ActualLength => Vertical ? ActualHeight : ActualWidth;
    public double ActualThickness => Vertical ? ActualWidth : ActualHeight;
    public Orientation Orientation => Vertical ? Orientation.Vertical : Orientation.Horizontal;

    /// <summary>Against the edge, in the middle of it.</summary>
    public void Attach(FrameworkElement element)
    {
        element.HorizontalAlignment = Edge switch { Edge.Left => HorizontalAlignment.Left, Edge.Right => HorizontalAlignment.Right, _ => HorizontalAlignment.Center };
        element.VerticalAlignment = Edge switch { Edge.Top => VerticalAlignment.Top, Edge.Bottom => VerticalAlignment.Bottom, _ => VerticalAlignment.Center };
        element.Margin = new(Edge == Edge.Left ? Gap : 0, Edge == Edge.Top ? Gap : 0, Edge == Edge.Right ? Gap : 0, Edge == Edge.Bottom ? Gap : 0);
    }
}
