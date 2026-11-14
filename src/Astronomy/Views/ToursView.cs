using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using Astronomy.Astro;

namespace Astronomy.Views;

/// <summary>Guidade turer: programmet styr himlen och berättar, steg för steg.</summary>
public sealed class ToursView : UserControl
{
    public ToursView()
    {
        var root = new DockPanel();
        var head = new Border
        {
            Background = (Brush)Application.Current.FindResource("SurfaceBrush"), BorderBrush = (Brush)Application.Current.FindResource("BorderBrush"),
            BorderThickness = new Thickness(0, 0, 0, 1), Padding = new Thickness(20, 12, 20, 12),
        };
        var hs = new StackPanel();
        hs.Children.Add(new TextBlock { Text = "Guidade turer", FontSize = 19, FontWeight = FontWeights.SemiBold });
        hs.Children.Add(new TextBlock
        {
            Text = "Luta dig tillbaka: programmet visar himlen och berättar. Du kan dra och zooma som vanligt under tiden, och flyga till det du ser.",
            Style = (Style)Application.Current.FindResource("Muted"), Margin = new Thickness(0, 3, 0, 0), TextWrapping = TextWrapping.Wrap,
        });
        head.Child = hs;
        DockPanel.SetDock(head, Dock.Top);
        root.Children.Add(head);

        var list = new WrapPanel { Margin = new Thickness(20, 16, 20, 20) };
        foreach (var tour in Tours.All)
        {
            var s = new StackPanel();
            s.Children.Add(new TextBlock { Text = tour.Title, FontSize = 17, FontWeight = FontWeights.SemiBold, TextWrapping = TextWrapping.Wrap });
            s.Children.Add(new TextBlock { Text = $"{tour.Steps.Count} steg · ungefär {tour.Minutes}", Style = (Style)Application.Current.FindResource("Muted"), FontSize = 12, Margin = new Thickness(0, 2, 0, 8) });
            s.Children.Add(new TextBlock { Text = tour.Summary, TextWrapping = TextWrapping.Wrap, FontSize = 13, LineHeight = 19 });
            var start = new Button { Content = "Starta turen", Style = (Style)Application.Current.FindResource("PrimaryButton"), HorizontalAlignment = HorizontalAlignment.Left, Margin = new Thickness(0, 14, 0, 0) };
            start.Click += (_, _) => MainWindow.Instance.StartTour(tour);
            s.Children.Add(start);
            list.Children.Add(new Border { Style = (Style)Application.Current.FindResource("Card"), Child = s, Width = 360, Margin = new Thickness(0, 0, 16, 16) });
        }
        root.Children.Add(new ScrollViewer { VerticalScrollBarVisibility = ScrollBarVisibility.Auto, Content = list });
        Content = root;
    }
}
