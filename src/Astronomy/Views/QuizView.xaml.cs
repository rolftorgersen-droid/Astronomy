using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using Astronomy.Astro;
using Astronomy.Services;

namespace Astronomy.Views;

/// <summary>Quiz med frågor från programmets alla avsnitt. Svarsalternativen blandas varje gång.</summary>
public partial class QuizView : UserControl
{
    private readonly Random _rnd = new();
    private List<QuizQuestion> _questions = [];
    private int _index, _score;
    private string _topic = "";
    private string[] _shuffled = [];
    private int _correctShown;
    private bool _answered;

    public QuizView()
    {
        InitializeComponent();
        ShowTopics();
    }

    private Style St(string key) => (Style)FindResource(key);
    private Brush Br(string key) => (Brush)FindResource(key);

    private void Back_Click(object sender, RoutedEventArgs e) => ShowTopics();

    // ------------------------------------------------------------ ämnen

    private void ShowTopics()
    {
        BackButton.Visibility = Visibility.Collapsed;
        SubText.Text = "Tio frågor per ämne – testa vad du har lärt dig";
        Host.Children.Clear();
        var wrap = new WrapPanel();
        var topics = QuizBank.Topics.Append(("mix", "Blandat", "Tio frågor från alla ämnen"));
        foreach (var (topic, title, about) in topics)
        {
            int count = topic == "mix" ? QuizBank.All.Length : QuizBank.All.Count(q => q.Topic == topic);
            AppSettings.Current.QuizBest.TryGetValue(topic, out var best);
            var card = new Border
            {
                Style = St("Card"), Width = 250, Margin = new Thickness(0, 0, 14, 14), Cursor = Cursors.Hand,
            };
            var sp = new StackPanel();
            sp.Children.Add(new TextBlock { Text = title, FontSize = 17, FontWeight = FontWeights.SemiBold });
            sp.Children.Add(new TextBlock { Text = about, Style = St("Muted"), FontSize = 12.5, Margin = new Thickness(0, 4, 0, 10), TextWrapping = TextWrapping.Wrap, Height = 36 });
            sp.Children.Add(new TextBlock
            {
                Text = best > 0 ? $"Bästa resultat: {best} av 10" : $"{count} frågor i banken",
                FontSize = 12, Foreground = best >= 8 ? Br("GoodBrush") : Br("MutedBrush"),
            });
            card.Child = sp;
            var hover = Br("HoverBrush");
            var normal = card.Background;
            card.MouseEnter += (_, _) => card.Background = hover;
            card.MouseLeave += (_, _) => card.Background = normal;
            string t = topic;
            card.MouseLeftButtonUp += (_, _) => Start(t);
            wrap.Children.Add(card);
        }
        Host.Children.Add(wrap);
    }

    // ------------------------------------------------------------ frågor

    private void Start(string topic)
    {
        _topic = topic;
        var pool = topic == "mix" ? QuizBank.All.ToList() : QuizBank.All.Where(q => q.Topic == topic).ToList();
        _questions = pool.OrderBy(_ => _rnd.Next()).Take(10).ToList();
        _index = 0;
        _score = 0;
        BackButton.Visibility = Visibility.Visible;
        ShowQuestion();
    }

    private void ShowQuestion()
    {
        var q = _questions[_index];
        _answered = false;
        var title = topicTitle();
        SubText.Text = $"{title} · fråga {_index + 1} av {_questions.Count} · {_score} rätt hittills";
        Host.Children.Clear();

        var progress = new ProgressBar { Maximum = _questions.Count, Value = _index, Margin = new Thickness(0, 0, 0, 20) };
        Host.Children.Add(progress);
        Host.Children.Add(new TextBlock { Text = q.Question, FontSize = 21, FontWeight = FontWeights.SemiBold, TextWrapping = TextWrapping.Wrap, Margin = new Thickness(0, 0, 0, 18) });

        // Blanda alternativen
        var order = Enumerable.Range(0, q.Options.Length).OrderBy(_ => _rnd.Next()).ToArray();
        _shuffled = order.Select(i => q.Options[i]).ToArray();
        _correctShown = Array.IndexOf(order, q.Correct);

        var buttons = new List<Button>();
        for (int i = 0; i < _shuffled.Length; i++)
        {
            int choice = i;
            var b = new Button
            {
                Style = St("BaseButton"), HorizontalContentAlignment = HorizontalAlignment.Left, Padding = new Thickness(18, 12, 18, 12),
                Margin = new Thickness(0, 0, 0, 10), FontSize = 15, FontWeight = FontWeights.Normal,
                Content = new TextBlock { Text = $"{(char)('A' + i)}.  {_shuffled[i]}", TextWrapping = TextWrapping.Wrap },
            };
            b.Click += (_, _) => Answer(choice, buttons);
            buttons.Add(b);
            Host.Children.Add(b);
        }
    }

    private string topicTitle() =>
        _topic == "mix" ? "Blandat" : QuizBank.Topics.FirstOrDefault(t => t.Topic == _topic).Title ?? "";

    private void Answer(int choice, List<Button> buttons)
    {
        if (_answered) return;
        _answered = true;
        var q = _questions[_index];
        bool right = choice == _correctShown;
        if (right) _score++;
        for (int i = 0; i < buttons.Count; i++)
        {
            buttons[i].IsHitTestVisible = false;
            if (i == _correctShown) { buttons[i].Background = new SolidColorBrush(Color.FromRgb(20, 83, 45)); buttons[i].BorderBrush = Br("GoodBrush"); }
            else if (i == choice) { buttons[i].Background = new SolidColorBrush(Color.FromRgb(90, 28, 28)); buttons[i].BorderBrush = Br("BadBrush"); }
            else buttons[i].Opacity = 0.5;
        }

        var box = new Border { Style = St("Card"), Margin = new Thickness(0, 8, 0, 0) };
        var sp = new StackPanel();
        sp.Children.Add(new TextBlock
        {
            Text = right ? "Rätt!" : "Inte riktigt.", FontSize = 17, FontWeight = FontWeights.SemiBold,
            Foreground = right ? Br("GoodBrush") : Br("BadBrush"),
        });
        sp.Children.Add(new TextBlock { Text = q.Explanation, TextWrapping = TextWrapping.Wrap, FontSize = 14, LineHeight = 21, Margin = new Thickness(0, 6, 0, 14) });
        var next = new Button
        {
            Style = St("PrimaryButton"), HorizontalAlignment = HorizontalAlignment.Left,
            Content = _index + 1 < _questions.Count ? "Nästa fråga" : "Se resultatet",
        };
        next.Click += (_, _) =>
        {
            _index++;
            if (_index < _questions.Count) ShowQuestion(); else ShowResult();
        };
        sp.Children.Add(next);
        box.Child = sp;
        Host.Children.Add(box);
        SubText.Text = $"{topicTitle()} · fråga {_index + 1} av {_questions.Count} · {_score} rätt hittills";
        next.Focus();
    }

    private void ShowResult()
    {
        int n = _questions.Count;
        var s = AppSettings.Current;
        s.QuizBest.TryGetValue(_topic, out var best);
        bool record = _score > best;
        if (record) { s.QuizBest[_topic] = _score; s.Save(); }

        Host.Children.Clear();
        SubText.Text = $"{topicTitle()} · klart";
        Host.Children.Add(new TextBlock { Text = $"{_score} av {n} rätt", FontSize = 40, FontWeight = FontWeights.Bold });
        string verdict = _score == n ? "Fullt hus – imponerande!"
            : _score >= n * 0.8 ? "Mycket bra – du kan det här."
            : _score >= n * 0.5 ? "Bra jobbat! Läs fördjupningen i programmet och försök igen."
            : "Det här ämnet finns det mer att upptäcka i – utforska programmet och gör om quizet.";
        Host.Children.Add(new TextBlock { Text = verdict, FontSize = 16, Margin = new Thickness(0, 6, 0, 4), TextWrapping = TextWrapping.Wrap });
        if (record) Host.Children.Add(new TextBlock { Text = "Nytt personligt rekord!", FontSize = 14, Foreground = Br("GoodBrush"), FontWeight = FontWeights.SemiBold });
        else if (best > 0) Host.Children.Add(new TextBlock { Text = $"Ditt bästa resultat: {best} av {n}", Style = St("Muted"), FontSize = 13 });

        var buttons = new StackPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(0, 22, 0, 0) };
        var again = new Button { Style = St("PrimaryButton"), Content = "Nya frågor i samma ämne" };
        again.Click += (_, _) => Start(_topic);
        var other = new Button { Content = "Välj ett annat ämne", Margin = new Thickness(10, 0, 0, 0) };
        other.Click += (_, _) => ShowTopics();
        buttons.Children.Add(again);
        buttons.Children.Add(other);
        Host.Children.Add(buttons);
    }
}
