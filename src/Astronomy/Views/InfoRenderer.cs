using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Shapes;
using Astronomy.Astro;

namespace Astronomy.Views;

/// <summary>Ritar upp en <see cref="ObjectInfo"/> i en panel: rubrik, tabell, fakta, beskrivning och fördjupning.</summary>
public static class InfoRenderer
{
    private static T Res<T>(string key) => (T)Application.Current.FindResource(key);

    public static void Render(Panel host, ObjectInfo info, bool deepExpanded, Action<bool> expandedChanged, UIElement? buttons = null)
    {
        host.Children.Clear();
        var head = new DockPanel();
        head.Children.Add(new Ellipse
        {
            Width = 14, Height = 14, Margin = new Thickness(0, 4, 10, 0), VerticalAlignment = VerticalAlignment.Top,
            Fill = new SolidColorBrush(info.Accent),
        });
        head.Children.Add(new TextBlock { Text = info.Title, FontSize = 20, FontWeight = FontWeights.SemiBold, TextWrapping = TextWrapping.Wrap });
        host.Children.Add(head);
        if (info.Subtitle.Length > 0)
            host.Children.Add(new TextBlock { Text = info.Subtitle, Style = Res<Style>("Muted"), Margin = new Thickness(24, 2, 0, 0) });
        if (buttons is not null) host.Children.Add(buttons);

        if (info.Rows.Count > 0)
        {
            var t = Table(info.Rows);
            t.Margin = new Thickness(0, 10, 0, 0);
            host.Children.Add(t);
        }
        if (info.Facts.Count > 0)
        {
            host.Children.Add(new TextBlock { Text = "FAKTA", Style = Res<Style>("Label"), Margin = new Thickness(0, 14, 0, 6) });
            host.Children.Add(Table(info.Facts));
        }
        if (info.Description.Length > 0)
            host.Children.Add(new TextBlock
            {
                Text = info.Description, TextWrapping = TextWrapping.Wrap, FontSize = 13, LineHeight = 19,
                Foreground = Res<Brush>("TextBrush"), Margin = new Thickness(0, 14, 0, 0),
            });
        foreach (var (heading, text) in info.Sections)
        {
            host.Children.Add(new TextBlock { Text = heading, Style = Res<Style>("Label"), Margin = new Thickness(0, 16, 0, 6) });
            var sec = new StackPanel();
            AddRichText(sec, text);
            host.Children.Add(sec);
        }
        if (info.Deep.Count > 0)
        {
            var body = new StackPanel { Margin = new Thickness(2, 4, 2, 0) };
            foreach (var (heading, text) in info.Deep)
            {
                body.Children.Add(new TextBlock { Text = heading, Style = Res<Style>("H2"), Margin = new Thickness(0, 12, 0, 6) });
                AddRichText(body, text);
            }
            var exp = new Expander
            {
                Header = new TextBlock { Text = "Fördjupning – fysiken bakom", FontWeight = FontWeights.SemiBold, FontSize = 13.5 },
                Content = body, IsExpanded = deepExpanded, Margin = new Thickness(0, 16, 0, 0),
            };
            exp.Expanded += (_, _) => expandedChanged(true);
            exp.Collapsed += (_, _) => expandedChanged(false);
            host.Children.Add(exp);
        }
    }

    /// <summary>Text där rader som börjar med fyra mellanslag är formler (visas i eget typsnitt).</summary>
    public static void AddRichText(Panel host, string text)
    {
        var para = new List<string>();
        void Flush()
        {
            var t = string.Join("\n", para).Trim('\n');
            para.Clear();
            if (t.Length == 0) return;
            host.Children.Add(new TextBlock
            {
                Text = t, TextWrapping = TextWrapping.Wrap, FontSize = 12.5, LineHeight = 18.5,
                Foreground = Res<Brush>("MutedBrush"), Margin = new Thickness(0, 0, 0, 8),
            });
        }
        foreach (var line in text.Split('\n'))
        {
            if (line.StartsWith("    "))
            {
                Flush();
                host.Children.Add(new Border
                {
                    Background = Res<Brush>("Surface2Brush"), CornerRadius = new CornerRadius(6),
                    Padding = new Thickness(10, 6, 10, 6), Margin = new Thickness(0, 0, 0, 8),
                    Child = new TextBlock
                    {
                        Text = line.Trim(), FontFamily = Res<FontFamily>("MonoFont"), FontSize = 13,
                        Foreground = Res<Brush>("AccentBrush"), TextWrapping = TextWrapping.Wrap,
                    },
                });
            }
            else para.Add(line);
        }
        Flush();
    }

    public static Grid Table(List<(string Label, string Value)> rows)
    {
        var g = new Grid();
        g.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(140) });
        g.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
        for (int i = 0; i < rows.Count; i++)
        {
            g.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
            var l = new TextBlock { Text = rows[i].Label, Style = Res<Style>("Muted"), Margin = new Thickness(0, 3, 8, 3) };
            var v = new TextBlock { Text = rows[i].Value, TextWrapping = TextWrapping.Wrap, FontSize = 13, Margin = new Thickness(0, 3, 0, 3) };
            Grid.SetRow(l, i);
            Grid.SetRow(v, i);
            Grid.SetColumn(v, 1);
            g.Children.Add(l);
            g.Children.Add(v);
        }
        return g;
    }
}
