using System.Collections.ObjectModel;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;

namespace NotionLite;

public partial class MainWindow : Window
{
    private readonly DatabaseService _db = new();
    private List<NotePage> _allRootPages = new();
    private NotePage? _currentPage;
    private bool _isLoadingPage;

    public MainWindow()
    {
        InitializeComponent();
        ReloadTree();
        if (_allRootPages.Count > 0)
            SelectPage(_allRootPages[0]);
        else
            CreatePage(parentId: null);
    }

    private void ReloadTree(string filter = "")
    {
        _allRootPages = _db.LoadAllPagesTree();
        if (string.IsNullOrWhiteSpace(filter))
        {
            PagesTree.ItemsSource = _allRootPages;
            return;
        }

        var matches = new List<NotePage>();
        void Collect(IEnumerable<NotePage> nodes)
        {
            foreach (var n in nodes)
            {
                if (n.Title.Contains(filter, StringComparison.OrdinalIgnoreCase) ||
                    n.Blocks.Any(b => b.Content.Contains(filter, StringComparison.OrdinalIgnoreCase)))
                {
                    matches.Add(n);
                }
                Collect(n.Children);
            }
        }
        Collect(_allRootPages);
        PagesTree.ItemsSource = matches;
    }

    private void CreatePage(string? parentId)
    {
        var page = new NotePage
        {
            ParentId = parentId,
            Icon = "📝",
            Title = "New Page",
            Blocks =
            {
                new NoteBlock { SortOrder = 0, Type = BlockType.Paragraph, Content = "Start typing..." }
            }
        };

        _db.SavePage(page);
        ReloadTree(SearchBox.Text);
        SelectPage(page);
    }

    private void SelectPage(NotePage page)
    {
        _currentPage = page;
        _isLoadingPage = true;
        IconBox.Text = page.Icon;
        TitleBox.Text = page.Title;
        _isLoadingPage = false;
        RenderBlocks();
    }

    private void RenderBlocks()
    {
        BlocksPanel.Children.Clear();
        if (_currentPage is null) return;

        for (int i = 0; i < _currentPage.Blocks.Count; i++)
        {
            var block = _currentPage.Blocks[i];
            BlocksPanel.Children.Add(BuildBlockControl(block));
        }
    }

    private UIElement BuildBlockControl(NoteBlock block)
    {
        var row = new Grid { Margin = new Thickness(0, 0, 0, 8) };
        row.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
        row.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });

        FrameworkElement editor = block.Type switch
        {
            BlockType.Heading1 => new TextBox
            {
                Text = block.Content,
                FontSize = 26,
                FontWeight = FontWeights.Bold,
                BorderThickness = new Thickness(0),
                Background = Brushes.Transparent,
                TextWrapping = TextWrapping.Wrap
            },
            BlockType.Heading2 => new TextBox
            {
                Text = block.Content,
                FontSize = 20,
                FontWeight = FontWeights.SemiBold,
                BorderThickness = new Thickness(0),
                Background = Brushes.Transparent,
                TextWrapping = TextWrapping.Wrap
            },
            BlockType.Code => new TextBox
            {
                Text = block.Content,
                FontFamily = new FontFamily("Cascadia Mono, Consolas"),
                FontSize = 13,
                Background = new SolidColorBrush((Color)ColorConverter.ConvertFromString("#F4F3EE")),
                Padding = new Thickness(12),
                BorderThickness = new Thickness(0),
                AcceptsReturn = true,
                TextWrapping = TextWrapping.Wrap
            },
            // BlockType.Checklist => BuildChecklistRow(block),
            _ => new TextBox
            {
                Text = block.Content,
                FontSize = 15,
                BorderThickness = new Thickness(0),
                Background = Brushes.Transparent,
                TextWrapping = TextWrapping.Wrap
            }
        };

        if (editor is TextBox tb)
        {
            tb.TextChanged += (_, _) =>
            {
                block.Content = tb.Text;
                PersistCurrentPage();
            };
        }

        var delBtn = new Button
        {
            Content = "×",
            Width = 24,
            Height = 24,
            Margin = new Thickness(6, 0, 0, 0),
            Background = Brushes.Transparent,
            BorderThickness = new Thickness(0)
        };
        delBtn.Click += (_, _) =>
        {
            _currentPage?.Blocks.Remove(block);
            PersistCurrentPage();
            RenderBlocks();
        };
        Grid.SetColumn(delBtn, 1);

        row.Children.Add(editor);
        row.Children.Add(delBtn);
        return row;
    }

    private UIElement BuildChecklistRow(NoteBlock block)
    {
        var panel = new DockPanel();
        var cb = new CheckBox
        {
            IsChecked = block.IsChecked,
            VerticalAlignment = VerticalAlignment.Center,
            Margin = new Thickness(0, 0, 8, 0)
        };
        var tb = new TextBox
        {
            Text = block.Content,
            FontSize = 15,
            BorderThickness = new Thickness(0),
            Background = Brushes.Transparent,
            TextWrapping = TextWrapping.Wrap
        };

        cb.Checked += (_, _) => { block.IsChecked = true; PersistCurrentPage(); };
        cb.Unchecked += (_, _) => { block.IsChecked = false; PersistCurrentPage(); };
        tb.TextChanged += (_, _) => { block.Content = tb.Text; PersistCurrentPage(); };

        panel.Children.Add(cb);
        panel.Children.Add(tb);
        return panel;
    }

    private void AddBlock(BlockType type)
    {
        if (_currentPage is null) return;
        _currentPage.Blocks.Add(new NoteBlock
        {
            PageId = _currentPage.Id,
            SortOrder = _currentPage.Blocks.Count,
            Type = type
        });
        PersistCurrentPage();
        RenderBlocks();
    }

    private void PersistCurrentPage()
    {
        if (_isLoadingPage || _currentPage is null) return;
        _db.SavePage(_currentPage);
    }

    private void PageMeta_Changed(object sender, TextChangedEventArgs e)
    {
        if (_isLoadingPage || _currentPage is null) return;
        _currentPage.Icon = string.IsNullOrWhiteSpace(IconBox.Text) ? "📄" : IconBox.Text.Trim();
        _currentPage.Title = string.IsNullOrWhiteSpace(TitleBox.Text) ? "Untitled" : TitleBox.Text;
        PersistCurrentPage();
        ReloadTree(SearchBox.Text);
    }

    private void PagesTree_SelectedItemChanged(object sender, RoutedPropertyChangedEventArgs<object> e)
    {
        if (e.NewValue is NotePage page)
            SelectPage(page);
    }

    private void SearchBox_TextChanged(object sender, TextChangedEventArgs e) => ReloadTree(SearchBox.Text);
    private void NewRootPage_Click(object sender, RoutedEventArgs e) => CreatePage(null);
    private void NewSubpage_Click(object sender, RoutedEventArgs e) => CreatePage(_currentPage?.Id);

    private void DeletePage_Click(object sender, RoutedEventArgs e)
    {
        if (_currentPage is null) return;
        _db.DeletePageRecursive(_currentPage.Id);
        _currentPage = null;
        ReloadTree(SearchBox.Text);
        if (_allRootPages.Count > 0)
            SelectPage(_allRootPages[0]);
        else
            CreatePage(null);
    }

    private void AddH1_Click(object sender, RoutedEventArgs e) => AddBlock(BlockType.Heading1);
    private void AddH2_Click(object sender, RoutedEventArgs e) => AddBlock(BlockType.Heading2);
    private void AddParagraph_Click(object sender, RoutedEventArgs e) => AddBlock(BlockType.Paragraph);
    private void AddChecklist_Click(object sender, RoutedEventArgs e) => AddBlock(BlockType.Checklist);
    private void AddCode_Click(object sender, RoutedEventArgs e) => AddBlock(BlockType.Code);
}