import os, sys

root = sys.argv[1] if len(sys.argv) > 1 else "."


def P(rel):
    return os.path.join(root, rel.replace("/", os.sep))


def read(rel):
    with open(P(rel), encoding="utf-8", newline="") as f:
        return f.read().replace("\r\n", "\n")


def write(rel, text):
    with open(P(rel), "w", encoding="utf-8", newline="") as f:
        f.write(text)


def rep(rel, old, new, count=1):
    t = read(rel)
    if old not in t:
        sys.exit("niet gevonden in %s: %r" % (rel, old[:70]))
    write(rel, t.replace(old, new, count))


# ---- achtergrondlaag mag de indeling nooit meer beinvloeden: eigen paneel zonder eigen grootte, over alle rijen
rep("MovingBackground.cs", "public sealed class BackgroundLayer : Grid", "public sealed class BackgroundLayer : Panel")
rep("MovingBackground.cs", "        Grid.SetRowSpan(this, 2);\n", "")
rep("MovingBackground.cs", "    /// <summary>Connects the layer to the main window", '''    protected override Size MeasureOverride(Size availableSize)
    {
        foreach (UIElement c in InternalChildren) c.Measure(new Size(0, 0));
        return new Size(0, 0);
    }

    protected override Size ArrangeOverride(Size finalSize)
    {
        foreach (UIElement c in InternalChildren) c.Arrange(new Rect(0, 0, finalSize.Width, finalSize.Height));
        return finalSize;
    }

    /// <summary>Connects the layer to the main window''')
rep("MainWindow.Background.cs", "            Root.Children.Insert(0, _bgLayer);", "            Root.Children.Insert(0, _bgLayer);\n            Grid.SetRow(_bgLayer, 0);\n            Grid.SetRowSpan(_bgLayer, Math.Max(1, Root.RowDefinitions.Count));")

# ---- tabbladen en vakken: meer ruimte, minder zware randen
rep("MainWindow.BrowserTabs.cs", '<Setter Property="Margin" Value="1,0,0,0"/>', '<Setter Property="Margin" Value="5,0,0,0"/>')
rep("MainWindow.BrowserTabs.cs", '<ContentPresenter Margin="12,8,6,8" VerticalAlignment="Center"/>', '<ContentPresenter Margin="16,10,8,10" VerticalAlignment="Center"/>')
rep("MainWindow.BrowserTabs.cs", "Margin = new Thickness(4, 0, 0, 4), Padding = new Thickness(9, 5, 9, 5),", "Margin = new Thickness(10, 0, 0, 6), Padding = new Thickness(11, 7, 11, 7),")
rep("MainWindow.BrowserTabs.cs", "Padding = new Thickness(10, 4, 10, 0), Child = strip", "Padding = new Thickness(20, 8, 20, 0), Child = strip")
rep("MainWindow.xaml", 'CornerRadius="18" Margin="0,0,0,10"', 'CornerRadius="18" Margin="4,0,4,16"')
rep("App.Palette.cs", 'if (dark) { Put("Panel", "#A61A1B20"); Put("Side", "#4D000000"); }\n            else { Put("Panel", "#B3FFFFFF"); Put("Side", "#66FFFFFF"); }', 'if (dark) { Put("Panel", "#A61A1B20"); Put("Side", "#4D000000"); Put("Line", "#1AFFFFFF"); }\n            else { Put("Panel", "#B3FFFFFF"); Put("Side", "#66FFFFFF"); Put("Line", "#16000000"); }')
rep("SleekMail.csproj", "<Version>5.4.0</Version>", "<Version>5.4.1</Version>")
print("patch 5.5 toegepast")
