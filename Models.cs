using System.Collections.ObjectModel;

namespace NotionLite;

public enum BlockType
{
    Heading1,
    Heading2,
    Paragraph,
    Checklist,
    Code
}

public class NoteBlock
{
    public string Id { get; set; } = Guid.NewGuid().ToString("N");
    public string PageId { get; set; } = string.Empty;
    public int SortOrder { get; set; }
    public BlockType Type { get; set; } = BlockType.Paragraph;
    public string Content { get; set; } = string.Empty;
    public bool IsChecked { get; set; }
}

public class NotePage
{
    public string Id { get; set; } = Guid.NewGuid().ToString("N");
    public string? ParentId { get; set; }
    public string Icon { get; set; } = "📄";
    public string Title { get; set; } = "Untitled";
    public DateTime UpdatedAt { get; set; } = DateTime.UtcNow;
    public ObservableCollection<NotePage> Children { get; set; } = new();
    public List<NoteBlock> Blocks { get; set; } = new();
}