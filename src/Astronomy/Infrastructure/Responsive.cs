using System.Windows;
using System.Windows.Controls;

namespace Astronomy.Infrastructure;

/// <summary>
/// Anpassar sidorna till små fönster: de fasta sidopanelerna (300 bildpunkter och uppåt) blir smalare,
/// så att himlen, diagrammen och kartorna får mer plats. I stora fönster är allt som vanligt.
/// </summary>
public static class Responsive
{
    /// <summary>Under den här sidbredden används de smalare panelerna.</summary>
    public const double NarrowPage = 1120;

    private const double MinPanel = 256;

    /// <summary>Kopplar sidan till sin egen bredd. Anropas en gång när sidan skapas.</summary>
    public static void Attach(FrameworkElement page)
    {
        var columns = new List<(ColumnDefinition Column, double Wide)>();
        Collect(page, columns);
        if (columns.Count == 0) return;

        bool? narrow = null;
        page.SizeChanged += (_, e) =>
        {
            bool now = e.NewSize.Width < NarrowPage;
            if (now == narrow) return;
            narrow = now;
            foreach (var (column, wide) in columns)
                column.Width = new GridLength(now ? Math.Max(MinPanel, Math.Round(wide * 0.8)) : wide);
        };
    }

    private static void Collect(DependencyObject node, List<(ColumnDefinition, double)> columns)
    {
        if (node is Grid grid)
            foreach (var column in grid.ColumnDefinitions)
                if (column.Width.IsAbsolute && column.Width.Value >= 300)
                    columns.Add((column, column.Width.Value));

        foreach (var child in LogicalTreeHelper.GetChildren(node))
            if (child is DependencyObject d)
                Collect(d, columns);
    }
}
